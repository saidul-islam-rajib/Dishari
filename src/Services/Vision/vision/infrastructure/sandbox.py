import json
import logging
import os
import subprocess
import sys
from dataclasses import asdict, dataclass
from pathlib import Path
from threading import Event
from typing import Any

from vision.domain.files import Lock, ReceivedFile, Refusal
from vision.imaging.settings import ImagingSettings
from vision.infrastructure.settings import ROOT, SandboxSettings
from vision.work import SETUP_FAULT

MEGABYTE = 1024 * 1024
LOOK_EVERY = 0.1
SHOWN_CHARACTERS = 2000

logger = logging.getLogger(__name__)


class StoppedError(Exception):
    pass


class SetupError(Exception):
    pass


@dataclass(frozen=True, slots=True)
class Job:
    kind: str
    source: str
    target: str
    imaging: dict[str, Any]
    memory_bytes: int
    file_bytes: int


class Sandbox:
    def __init__(
        self, settings: SandboxSettings, imaging: ImagingSettings, stop: Event, module: str = "vision.work"
    ) -> None:
        self._settings = settings
        self._imaging = imaging
        self._stop = stop
        self._module = module

    def check(self, file: ReceivedFile, source: Path, target: Path) -> str | Refusal | Lock:
        job = Job(
            file.kind.value,
            str(source),
            str(target),
            self._imaging.model_dump(),
            self._settings.memory_mb * MEGABYTE,
            self._settings.file_mb * MEGABYTE,
        )

        seconds = self._settings.seconds + self._settings.seconds_per_mb * source.stat().st_size / MEGABYTE

        for _ in range(self._settings.tries):
            if (answer := self._run(job, seconds)) is not None:
                return _read(answer)

        return Refusal.UNREADABLE

    def _run(self, job: Job, seconds: float) -> dict[str, Any] | None:
        folder = Path(job.source).parent
        answer = folder / "answer"
        notes = folder / "notes"

        with answer.open("wb") as output, notes.open("wb") as errors:
            child = subprocess.Popen(
                [sys.executable, "-m", self._module, json.dumps(asdict(job))],
                cwd=folder,
                env={"PYTHONPATH": str(ROOT), "PATH": os.defpath, "HOME": str(folder), "TMPDIR": str(folder)},
                stdin=subprocess.DEVNULL,
                stdout=output,
                stderr=errors,
            )
            code = self._wait(child, seconds)

        if code == 0:
            result: dict[str, Any] = json.loads(answer.read_bytes())
            return result

        reason = notes.read_text(errors="replace")[-SHOWN_CHARACTERS:]

        if code == SETUP_FAULT:
            raise SetupError(reason)

        logger.warning("A file could not be read, exit code %s: %s", code, reason)
        return None

    def _wait(self, child: subprocess.Popen[bytes], seconds: float) -> int | None:
        left = seconds

        while left > 0:
            try:
                return child.wait(LOOK_EVERY)
            except subprocess.TimeoutExpired:
                left -= LOOK_EVERY

                if self._stop.is_set():
                    child.kill()
                    child.wait()
                    raise StoppedError from None

        child.kill()
        child.wait()
        return None


def _read(answer: dict[str, Any]) -> str | Refusal | Lock:
    if "score" in answer:
        return Lock(float(answer["score"]))

    return Refusal(answer["refusal"]) if "refusal" in answer else str(answer["contentType"])
