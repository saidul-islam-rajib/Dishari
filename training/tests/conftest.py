from pathlib import Path

import pytest

from tests.drawing import write_set
from tests.small_models import save_small_models
from training.domain.lessons import LessonSet
from training.infrastructure.set_file import read_set
from training.infrastructure.settings import ModelSettings, Settings


@pytest.fixture(scope="session")
def settings(tmp_path_factory: pytest.TempPathFactory) -> Settings:
    known = Settings()
    quick = {
        "rounds": 14,
        "batch": 8,
        "rate": 0.001,
        "backbone_share": 1,
        "warmup_steps": 5,
        "average": 0.8,
        "workers": 0,
    }
    return known.model_copy(
        update={
            "models": save_small_models(tmp_path_factory.mktemp("models")),
            "learning": known.learning.model_copy(update=quick),
            "score": known.score.model_copy(update={"draws": 20, "fewest_holes": 3}),
        }
    )


@pytest.fixture(scope="session")
def models(settings: Settings) -> tuple[ModelSettings, ...]:
    return settings.models


@pytest.fixture(scope="session")
def set_file(tmp_path_factory: pytest.TempPathFactory) -> Path:
    return write_set(tmp_path_factory.mktemp("set") / "set.zip", {"learning": 48, "tuning": 12, "hidden": 12})


@pytest.fixture(scope="session")
def lessons(set_file: Path, settings: Settings, tmp_path_factory: pytest.TempPathFactory) -> LessonSet:
    return read_set(set_file, tmp_path_factory.mktemp("pictures"), settings.package)
