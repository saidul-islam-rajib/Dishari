import textwrap
import time
from pathlib import Path
from threading import Event, Timer
from uuid import uuid4

import pytest

from vision.domain.files import FileKind, ReceivedFile, Refusal
from vision.infrastructure.sandbox import Sandbox, SetupError, StoppedError
from vision.infrastructure.settings import SandboxSettings

FILE = ReceivedFile(uuid4(), FileKind.PICTURE, "image/jpeg")


def create(stop: Event, seconds: float = 20, memory_mb: int = 512) -> Sandbox:
    return Sandbox(SandboxSettings(seconds=seconds, memory_mb=memory_mb, file_mb=1, tries=2), stop, "work")


def run(sandbox: Sandbox, folder: Path, code: str) -> str | Refusal:
    start = "from vision import work\nimport json, sys, os, time\njob = json.loads(sys.argv[1])\n"
    limits = "work.limit(job['memory_bytes'], job['file_bytes'])\n"
    Path(folder, "work.py").write_text(start + limits + textwrap.dedent(code), encoding="utf-8")
    source = Path(folder, "source")
    source.write_bytes(b"content")
    return sandbox.check(FILE, source, Path(folder, "target"))


def test_the_answer_of_the_work_is_given(tmp_path: Path, stop: Event) -> None:
    assert run(create(stop), tmp_path, "print(json.dumps({'contentType': 'image/png'}))") == "image/png"
    assert run(create(stop), tmp_path, "print(json.dumps({'refusal': 'uploads.unreadable'}))") == Refusal.UNREADABLE


@pytest.mark.parametrize(
    "code",
    [
        "sys.exit(1)",
        "os.abort()",
        "x = bytearray(2_000_000_000)",
        "open(job['target'], 'wb').write(bytes(5_000_000))",
    ],
)
def test_a_file_that_breaks_the_work_twice_is_refused(tmp_path: Path, stop: Event, code: str) -> None:
    count = "open('tries', 'a').write('x')\n"
    assert run(create(stop), tmp_path, count + code) == Refusal.UNREADABLE
    assert Path(tmp_path, "tries").read_text(encoding="utf-8") == "xx"


def test_a_second_try_can_succeed(tmp_path: Path, stop: Event) -> None:
    code = "if not os.path.exists('again'): open('again', 'w'); os.abort()\nprint(json.dumps({'contentType': 'a/b'}))"
    assert run(create(stop), tmp_path, code) == "a/b"


def test_endless_work_is_ended(tmp_path: Path, stop: Event) -> None:
    started = time.monotonic()
    assert run(create(stop, seconds=0.5), tmp_path, "time.sleep(60)") == Refusal.UNREADABLE
    assert time.monotonic() - started < 10


def test_a_fault_of_the_setup_never_refuses_the_file(tmp_path: Path, stop: Event) -> None:
    with pytest.raises(SetupError, match="no model"):
        run(create(stop), tmp_path, "print('no model', file=sys.stderr); sys.exit(3)")


def test_stopping_ends_the_work_at_once(tmp_path: Path, stop: Event) -> None:
    Timer(0.5, stop.set).start()
    with pytest.raises(StoppedError):
        run(create(stop), tmp_path, "time.sleep(60)")


def test_the_work_never_sees_a_key(tmp_path: Path, stop: Event, monkeypatch: pytest.MonkeyPatch) -> None:
    monkeypatch.setenv("STORAGE__KEY", "secret")
    assert (
        run(create(stop), tmp_path, "print(json.dumps({'contentType': str('STORAGE__KEY' in os.environ)}))") == "False"
    )
