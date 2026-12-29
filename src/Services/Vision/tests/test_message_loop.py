import shutil
from pathlib import Path
from threading import Event
from uuid import uuid4

import pytest

from tests.containers import Kafka, Storage, find_free_port
from tests.running import CHECKED_BY, Evidence, eventually, running
from vision.domain.files import Lock, ReceivedFile, Refusal
from vision.infrastructure.sandbox import SetupError, StoppedError
from vision.infrastructure.settings import Settings
from vision.infrastructure.storage import S3FileStore


class CopyChecker:
    def __init__(self, *failures: Exception) -> None:
        self.failures = list(failures)
        self.checked: list[ReceivedFile] = []
        self.gate = Event()
        self.gate.set()

    def check(self, file: ReceivedFile, source: Path, target: Path) -> str | Refusal | Lock:
        self.checked.append(file)
        self.gate.wait(30)

        if self.failures:
            raise self.failures.pop(0)

        if source.read_bytes() == b"broken":
            return Refusal.UNREADABLE

        if source.read_bytes() == b"indecent":
            return Lock(0.9)

        shutil.copyfile(source, target)
        return file.content_type


def test_a_file_goes_in_and_a_checked_copy_comes_out(settings: Settings, evidence: Evidence, stop: Event) -> None:
    with running(settings, CopyChecker(), stop):
        upload = evidence.upload(b"picture")
        message = evidence.receive()

    assert message.key() == str(upload).encode()
    assert dict(message.headers() or [])["message-type"] == b"Platform.Vision.Contracts.Events.FileChecked"
    assert message.value() == (
        f'{{"uploadId": "{upload}", "checkedBy": "{CHECKED_BY}", "contentType": "image/jpeg", "bytes": 7}}'.encode()
    )
    assert evidence.read_checked(upload) == b"picture"


def test_a_broken_file_is_refused(settings: Settings, evidence: Evidence, stop: Event) -> None:
    with running(settings, CopyChecker(), stop):
        upload = evidence.upload(b"broken")
        message = evidence.receive()

    assert dict(message.headers() or [])["message-type"] == b"Platform.Vision.Contracts.Events.FileRefused"
    assert message.value() == (
        f'{{"uploadId": "{upload}", "checkedBy": "{CHECKED_BY}", "reason": "uploads.unreadable"}}'.encode()
    )


def test_an_indecent_file_is_locked_without_a_copy(settings: Settings, evidence: Evidence, stop: Event) -> None:
    with running(settings, CopyChecker(), stop):
        upload = evidence.upload(b"indecent")
        message = evidence.receive()

    assert dict(message.headers() or [])["message-type"] == b"Platform.Vision.Contracts.Events.FileLocked"
    assert message.value() == f'{{"uploadId": "{upload}", "checkedBy": "{CHECKED_BY}", "score": 0.9}}'.encode()
    assert S3FileStore(settings.storage).find_checked(str(upload), CHECKED_BY) is None


def test_the_same_message_twice_gives_the_same_answer_with_one_check(
    settings: Settings, evidence: Evidence, stop: Event
) -> None:
    checker = CopyChecker()

    with running(settings, checker, stop):
        upload = evidence.upload(b"picture")
        first = evidence.receive_content()
        evidence.announce(upload)
        assert evidence.receive_content() == first

    assert len(checker.checked) == 1


def test_other_unreadable_and_deleted_ones_are_skipped(settings: Settings, evidence: Evidence, stop: Event) -> None:
    with running(settings, CopyChecker(), stop):
        evidence.send(b"{}", "Platform.Evidence.Contracts.Events.SomethingElse")
        evidence.send(b"{ unreadable")
        evidence.send(b"[]")
        evidence.announce(uuid4())
        upload = evidence.upload(b"picture")
        assert evidence.receive_content()["uploadId"] == str(upload)


def test_a_failure_is_tried_again_and_nothing_is_lost(settings: Settings, evidence: Evidence, stop: Event) -> None:
    checker = CopyChecker(SetupError("no model"), RuntimeError("other"), OSError("disk"))

    with running(settings, checker, stop):
        first = evidence.upload(b"picture")
        second = evidence.upload(b"picture 2")
        assert {evidence.receive_content()["uploadId"] for _ in range(2)} == {str(first), str(second)}

    assert [file.upload_id for file in checker.checked] == [first] * 4 + [second]


def test_a_file_stopped_halfway_is_checked_after_the_restart(
    settings: Settings, evidence: Evidence, stop: Event
) -> None:
    checker = CopyChecker(StoppedError())

    with running(settings, checker, stop) as thread:
        upload = evidence.upload(b"picture")
        assert eventually(lambda: not checker.failures)
        stop.set()
        thread.join(30)
        assert not thread.is_alive()

    with running(settings, CopyChecker(), Event()):
        assert evidence.receive_content()["uploadId"] == str(upload)


def test_messages_that_come_during_a_long_check_wait_their_turn(
    settings: Settings, evidence: Evidence, stop: Event
) -> None:
    checker = CopyChecker()
    checker.gate.clear()

    with running(settings, checker, stop):
        first = evidence.upload(b"long")
        assert eventually(lambda: len(checker.checked) == 1)
        second = evidence.upload(b"short")
        stop.wait(1)
        assert len(checker.checked) == 1
        checker.gate.set()
        assert {evidence.receive_content()["uploadId"] for _ in range(2)} == {str(first), str(second)}


def test_two_copies_of_the_service_share_the_work(settings: Settings, evidence: Evidence, stop: Event) -> None:
    checkers = CopyChecker(), CopyChecker()
    checkers[0].gate.clear()

    with running(settings, checkers[0], stop):
        first = evidence.upload(b"long")
        assert eventually(lambda: len(checkers[0].checked) == 1)

        with running(settings, checkers[1], Event()):
            stop.wait(3)
            checkers[0].gate.set()
            seen = {evidence.receive_content()["uploadId"]}
            second = evidence.upload(b"next")

            while str(second) not in seen:
                seen.add(evidence.receive_content()["uploadId"])

    assert seen == {str(first), str(second)}


def test_kafka_that_starts_later_is_no_problem(
    settings: Settings, storage: Storage, stop: Event, monkeypatch: pytest.MonkeyPatch
) -> None:
    port = find_free_port()
    monkeypatch.setenv("MESSAGES__ADDRESS", f"localhost:{port}")
    monkeypatch.setenv("MESSAGES__SEND_SECONDS", "1")
    late = settings.__class__()

    with running(late, CopyChecker(), stop), Kafka(port).container:
        evidence = Evidence(late, storage)
        upload = evidence.upload(b"picture")
        assert evidence.receive_content()["uploadId"] == str(upload)
