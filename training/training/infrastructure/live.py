import json
from collections.abc import Sequence
from hashlib import sha256
from pathlib import Path
from zipfile import BadZipFile, ZipFile

from pydantic import BaseModel, ValidationError
from pydantic.alias_generators import to_camel

from training.domain.lessons import LessonError, LessonSet, Side
from training.domain.scores import Report, ScoreRules, judge
from training.infrastructure.runner import Runner
from training.infrastructure.settings import ModelInput, ResultSettings


class _Part(BaseModel, alias_generator=to_camel):
    pass


class _Network(_Part):
    file: str
    sha256: str


class _Scores(_Part):
    level: float


class _Facts(_Part):
    network: _Network
    input: ModelInput
    dangers: tuple[str, ...]
    lookalikes: tuple[str, ...]
    scores: _Scores

    @property
    def types(self) -> Sequence[str]:
        return (*self.dangers, *self.lookalikes)


class LiveModel:
    def __init__(self, package: Path, folder: Path, settings: ResultSettings) -> None:
        try:
            with ZipFile(package) as opened:
                self._facts = _Facts.model_validate(json.loads(opened.read(settings.facts)))
                network = opened.read(self._facts.network.file)
        except (BadZipFile, KeyError, OSError, ValueError, ValidationError) as fault:
            raise LessonError(f"The model package {package.name} can't be read.") from fault

        if sha256(network).hexdigest() != self.sha256:
            raise LessonError(f"The model package {package.name} is damaged.")

        self._file = folder / f"live-{self.sha256}.onnx"
        self._file.write_bytes(network)

    @property
    def sha256(self) -> str:
        return self._facts.network.sha256

    def score(self, lessons: LessonSet, rules: ScoreRules, most_finds: int) -> Report:
        runner = Runner(self._file, self._facts.types, self._facts.input, most_finds)
        judged, _ = runner.find(lessons.on(Side.HIDDEN))
        return judge(judged, self._facts.scores.level, rules)
