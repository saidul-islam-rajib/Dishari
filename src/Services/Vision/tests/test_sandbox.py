import os
import subprocess
import sys
import textwrap
import time
from pathlib import Path
from threading import Event, Timer
from uuid import uuid4

import pytest

from tests.samples import IMAGING, film, picture
from vision.domain.files import FileKind, Lock, ReceivedFile, Refusal
from vision.imaging.settings import ImagingSettings
from vision.infrastructure.sandbox import Sandbox, SetupError, StoppedError
from vision.infrastructure.settings import ROOT, SandboxSettings

FILE = ReceivedFile(uuid4(), FileKind.PICTURE, "image/jpeg")


def create(
    stop: Event, seconds: float = 20, memory_mb: int = 512, module: str = "work", imaging: ImagingSettings = IMAGING
) -> Sandbox:
    return Sandbox(
        SandboxSettings(seconds=seconds, seconds_per_mb=1, memory_mb=memory_mb, file_mb=1, tries=2),
        imaging,
        stop,
        module,
    )


def run(sandbox: Sandbox, folder: Path, code: str, content: bytes = b"content") -> str | Refusal | Lock:
    start = "from vision import work\nimport json, sys, os, time\njob = json.loads(sys.argv[1])\n"
    limits = "work.limit(job['memory_bytes'], job['file_bytes'])\n"
    Path(folder, "work.py").write_text(start + limits + textwrap.dedent(code), encoding="utf-8")
    source = Path(folder, "source")
    source.write_bytes(content)
    return sandbox.check(FILE, source, Path(folder, "target"))


def run_alone(folder: Path, code: str) -> str:
    environment = {"PYTHONPATH": str(ROOT), "PATH": os.defpath, "HOME": str(folder)}
    return subprocess.run(
        [sys.executable, "-c", textwrap.dedent(code)],
        env=environment,
        cwd=folder,
        capture_output=True,
        text=True,
        check=True,
    ).stdout.strip()


def test_the_answer_of_the_work_is_given(tmp_path: Path, stop: Event) -> None:
    assert run(create(stop), tmp_path, "print(json.dumps({'contentType': 'image/png'}))") == "image/png"
    assert run(create(stop), tmp_path, "print(json.dumps({'score': 0.9}))") == Lock(0.9)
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


@pytest.mark.parametrize(
    "code",
    [
        "import socket; socket.socket()",
        "import socket; socket.socketpair()",
        "import socket; socket.create_connection(('127.0.0.1', 9092))",
        "import signal; os.kill(os.getppid(), signal.SIGCONT)",
        "import subprocess; subprocess.run([sys.executable, '-c', 'import socket; socket.socket()'], check=True)",
    ],
)
def test_the_work_reaches_no_network_and_no_other_program(tmp_path: Path, stop: Event, code: str) -> None:
    done = "print(json.dumps({'contentType': 'reached'}))"
    refused = "print(json.dumps({'contentType': 'refused'}))"
    wrapped = f"import subprocess\ntry:\n    {code}\n    {done}\n"
    wrapped += f"except (PermissionError, subprocess.CalledProcessError):\n    {refused}"
    assert run(create(stop, memory_mb=4096), tmp_path, wrapped) == "refused"


def test_threads_that_already_run_are_closed_off_too(tmp_path: Path) -> None:
    code = """
    import socket, threading
    from vision.infrastructure.closing import close_network
    closed, answers = threading.Event(), []
    def work():
        closed.wait()
        try:
            socket.socket()
            answers.append("reached")
        except PermissionError:
            answers.append("refused")
    thread = threading.Thread(target=work)
    thread.start()
    close_network()
    closed.set()
    thread.join()
    print(answers[0])
    """
    assert run_alone(tmp_path, code) == "refused"


def test_the_keys_of_the_service_are_hidden_from_other_programs(tmp_path: Path) -> None:
    code = """
    import ctypes
    from vision.infrastructure.closing import hide_secrets
    read = lambda: ctypes.CDLL(None).prctl(3, 0, 0, 0, 0)
    before = read()
    hide_secrets()
    print(before, read())
    """
    assert run_alone(tmp_path, code) == "1 0"


def test_a_refused_request_to_the_system_is_an_error(tmp_path: Path) -> None:
    code = """
    from vision.infrastructure import closing
    try:
        closing._control(closing.SET_DUMPABLE, 99)
    except closing.ClosingError as error:
        print(error)
    """
    assert run_alone(tmp_path, code) == "EINVAL"


def test_the_real_work_runs_inside_the_limits(tmp_path: Path, stop: Event) -> None:
    sandbox = create(stop, memory_mb=4096, module="vision.work")
    source, target = Path(tmp_path, "source"), Path(tmp_path, "target")
    source.write_bytes(picture())
    assert sandbox.check(FILE, source, target) == "image/jpeg"
    source.write_bytes(film(tmp_path / "film"))
    assert sandbox.check(FILE, source, target) == Refusal.UNREADABLE
    video = ReceivedFile(uuid4(), FileKind.VIDEO, "video/mp4")
    assert sandbox.check(video, source, target) == "video/mp4"


def test_a_full_disk_is_a_fault_of_the_setup(tmp_path: Path, stop: Event) -> None:
    source = Path(tmp_path, "source")
    source.write_bytes(picture())
    with pytest.raises(SetupError, match="space"):
        create(stop, memory_mb=4096, module="vision.work").check(FILE, source, Path("/dev/full"))


def test_a_larger_file_gets_more_time(tmp_path: Path, stop: Event) -> None:
    code = "time.sleep(1)\nprint(json.dumps({'contentType': 'a/b'}))"
    assert run(create(stop, seconds=0.2), tmp_path, code) == Refusal.UNREADABLE
    large = b"0" * 5 * 1024 * 1024
    assert run(create(stop, seconds=0.2), tmp_path, code, large) == "a/b"


@pytest.mark.parametrize("name", ["faces", "plates", "decency"])
def test_a_missing_model_is_a_fault_of_the_setup(tmp_path: Path, stop: Event, name: str) -> None:
    part = getattr(IMAGING, name).model_copy(update={"model": "other.onnx"})
    imaging = IMAGING.model_copy(update={name: part})
    source = Path(tmp_path, "source")
    source.write_bytes(picture())
    with pytest.raises(SetupError, match=r"other\.onnx"):
        create(stop, memory_mb=4096, module="vision.work", imaging=imaging).check(FILE, source, tmp_path / "target")
