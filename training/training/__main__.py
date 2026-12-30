import argparse
import logging
import sys
from collections.abc import Sequence
from pathlib import Path

from training.application.course import teach_all
from training.domain.lessons import LessonError
from training.domain.scores import ScoreRules
from training.infrastructure.detector import find_device
from training.infrastructure.set_file import read_set
from training.infrastructure.settings import ScoreSettings, Settings
from training.infrastructure.teacher import Teacher

_log = logging.getLogger("training")


def main(arguments: Sequence[str] | None = None) -> int:
    logging.basicConfig(level=logging.INFO, format="%(asctime)s %(message)s", stream=sys.stdout)
    reader = argparse.ArgumentParser(prog="training", description="Teaches every model of the settings with one set")
    reader.add_argument("set", type=Path, help="the set that was downloaded from the dashboard")
    reader.add_argument("folder", type=Path, help="where the work is kept, so that a stopped run continues")
    chosen = reader.parse_args(arguments)
    settings = Settings()

    try:
        lessons = read_set(chosen.set, chosen.folder / "pictures", settings.package)
        rules = to_rules(settings.score, lessons.dangers, lessons.lookalikes)
        _log.info("Set %d has %d pictures. Learning on %s.", lessons.number, len(lessons.lessons), find_device())
        teacher = Teacher(settings.learning, settings.changes, rules)

        for model, taught in teach_all(teacher, settings.models, lessons, chosen.folder):
            _log.info("%s was best in round %d of %d: %.3f", model.name, taught.best_round, taught.rounds, taught.score)
    except LessonError as fault:
        _log.error("%s", fault)
        return 1

    return 0


def to_rules(settings: ScoreSettings, dangers: tuple[str, ...], lookalikes: tuple[str, ...]) -> ScoreRules:
    return ScoreRules(
        dangers=dangers,
        lookalikes=lookalikes,
        shared=settings.shared,
        spread=settings.spread,
        tail=settings.tail,
        fewest_holes=settings.fewest_holes,
        draws=settings.draws,
        seed=settings.seed,
    )


if __name__ == "__main__":
    sys.exit(main())
