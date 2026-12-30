import logging
from collections.abc import Sequence
from pathlib import Path
from typing import Protocol

from training.domain.lessons import LessonSet

_log = logging.getLogger(__name__)
_SHOWN = 12


class Named(Protocol):
    @property
    def name(self) -> str: ...


class School[TModel: Named, TTaught](Protocol):
    def teach(self, model: TModel, lessons: LessonSet, folder: Path) -> TTaught: ...


def teach_all[TModel: Named, TTaught](
    school: School[TModel, TTaught], models: Sequence[TModel], lessons: LessonSet, folder: Path
) -> list[tuple[TModel, TTaught]]:
    lessons.check()

    if lessons.broken:
        _log.warning("%d pictures are broken and are left out: %s", len(lessons.broken), ", ".join(lessons.broken))

    if lessons.missing:
        _log.warning("No learning picture shows these types: %s", ", ".join(lessons.missing))

    return [
        (model, school.teach(model, lessons, folder / f"{lessons.number}-{lessons.fingerprint[:_SHOWN]}" / model.name))
        for model in models
    ]
