from dataclasses import dataclass
from pathlib import Path
from tempfile import TemporaryDirectory
from typing import Protocol

from vision.domain.files import CheckedCopy, CheckResult, Lock, ReceivedFile, Refusal


class FileStore(Protocol):
    def fetch(self, key: str, target: Path) -> bool: ...

    def find_checked(self, key: str, checked_by: str) -> CheckedCopy | None: ...

    def keep_checked(self, key: str, source: Path, content_type: str, checked_by: str) -> CheckedCopy: ...


class Checker(Protocol):
    def check(self, file: ReceivedFile, source: Path, target: Path) -> str | Refusal | Lock: ...


@dataclass(frozen=True, slots=True)
class CheckFile:
    store: FileStore
    checker: Checker
    checked_by: str

    def run(self, file: ReceivedFile) -> CheckResult | None:
        key = str(file.upload_id)

        if known := self.store.find_checked(key, self.checked_by):
            return CheckResult(file.upload_id, self.checked_by, known)

        with TemporaryDirectory() as folder:
            source = Path(folder, "source")
            target = Path(folder, "target")

            if not self.store.fetch(key, source):
                return None

            checked = self.checker.check(file, source, target)
            outcome = (
                checked
                if isinstance(checked, Refusal | Lock)
                else self.store.keep_checked(key, target, checked, self.checked_by)
            )
            return CheckResult(file.upload_id, self.checked_by, outcome)
