import argparse
import logging
import sys
from collections.abc import Sequence
from datetime import UTC, datetime
from pathlib import Path

from training.application.course import teach_all
from training.application.exam import examine
from training.domain.comparison import compare
from training.domain.lessons import LessonError
from training.domain.scores import ScoreRules
from training.infrastructure.detector import find_device
from training.infrastructure.live import LiveModel
from training.infrastructure.package import Against, Result, write_package
from training.infrastructure.runner import Runner, export
from training.infrastructure.set_file import read_set
from training.infrastructure.settings import ScoreSettings, Settings
from training.infrastructure.teacher import Teacher

_log = logging.getLogger("training")


def main(arguments: Sequence[str] | None = None) -> int:
    logging.basicConfig(level=logging.INFO, format="%(asctime)s %(message)s", stream=sys.stdout)
    reader = argparse.ArgumentParser(prog="training", description="Teaches every model of the settings with one set")
    reader.add_argument("set", type=Path, help="the set that was downloaded from the dashboard")
    reader.add_argument("folder", type=Path, help="where the work is kept, so that a stopped run continues")
    reader.add_argument("--live", type=Path, help="the package of the live model, so that both are scored alike")
    chosen = reader.parse_args(arguments)
    settings = Settings()

    try:
        lessons = read_set(chosen.set, chosen.folder / "pictures", settings.package)
        rules = to_rules(settings.score, lessons.dangers, lessons.lookalikes)
        _log.info("Set %d has %d pictures. Learning on %s.", lessons.number, len(lessons.lessons), find_device())
        live = LiveModel(chosen.live, chosen.folder, settings.result) if chosen.live else None
        teacher = Teacher(settings.learning, settings.changes, rules)

        candidates = {}
        networks = {}

        for model, taught in teach_all(teacher, settings.models, lessons, chosen.folder):
            _log.info("%s was best in round %d of %d: %.3f", model.name, taught.best_round, taught.rounds, taught.score)
            networks[model.name] = taught.folder / settings.result.network
            export(taught.detector, model.side, networks[model.name])
            runner = Runner(networks[model.name], lessons.types, model, settings.learning.most_finds)
            candidates[model.name] = examine(model.name, runner, lessons, settings.score.wanted_right, rules)

        verdict = compare(list(candidates.values()))
        winner = next(model for model in settings.models if model.name == verdict.winner.name)
        against = Against(live.sha256, live.score(lessons, rules, settings.learning.most_finds)) if live else None
        packed = write_package(
            chosen.folder,
            Result(winner, networks[winner.name], lessons, verdict, candidates, against),
            settings.result.facts,
            datetime.now(UTC),
        )
        _log.info("%s\n%s", packed.file, packed.table.read_text())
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
