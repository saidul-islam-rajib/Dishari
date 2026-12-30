from pathlib import Path

from pydantic import BaseModel, ConfigDict, Field
from pydantic_settings import (
    BaseSettings,
    PydanticBaseSettingsSource,
    SettingsConfigDict,
    TomlConfigSettingsSource,
)

FILE = Path(__file__).parents[2] / "settings.toml"


class Part(BaseModel):
    model_config = ConfigDict(frozen=True, extra="forbid")


class PackageSettings(Part):
    facts: str
    picture: str
    most_picture_bytes: int = Field(gt=0)
    most_picture_points: int = Field(gt=0)


class ResultSettings(Part):
    facts: str
    network: str


class ScoreSettings(Part):
    shared: float = Field(gt=0, le=1)
    spread: float = Field(gt=0)
    tail: float = Field(gt=0, lt=0.5)
    fewest_holes: int = Field(ge=1)
    draws: int = Field(ge=1)
    seed: int = Field(ge=0)
    wanted_right: float = Field(gt=0, le=1)


class LearningSettings(Part):
    rounds: int = Field(ge=1)
    patience: int = Field(ge=1)
    batch: int = Field(ge=1)
    rate: float = Field(gt=0)
    backbone_share: float = Field(ge=0, le=1)
    decay: float = Field(ge=0)
    warmup_steps: int = Field(ge=0)
    last_rate_share: float = Field(gt=0, le=1)
    longest_step: float = Field(gt=0)
    average: float = Field(ge=0, lt=1)
    soft_start: int = Field(ge=1)
    workers: int = Field(ge=0)
    seed: int = Field(ge=0)
    most_finds: int = Field(ge=1)


class ChangeSettings(Part):
    mirrored: float = Field(ge=0, le=1)
    brightness: float = Field(ge=0, lt=1)
    contrast: float = Field(ge=0, lt=1)
    blurred: float = Field(ge=0, le=1)
    most_blur: float = Field(ge=0)
    cropped: float = Field(ge=0, le=1)
    smallest_crop: float = Field(gt=0, le=1)
    fewest_left: float = Field(gt=0, le=1)


class ModelInput(Part):
    side: int = Field(ge=32)
    mean: tuple[float, float, float]
    deviation: tuple[float, float, float]


class ModelSettings(ModelInput):
    name: str
    weights: str
    revision: str = "main"
    licence: str
    source: str


class Settings(BaseSettings):
    model_config = SettingsConfigDict(toml_file=FILE, env_prefix="TRAINING_", env_nested_delimiter="__", frozen=True)

    package: PackageSettings
    result: ResultSettings
    score: ScoreSettings
    learning: LearningSettings
    changes: ChangeSettings
    models: tuple[ModelSettings, ...] = Field(min_length=1)

    @classmethod
    def settings_customise_sources(
        cls,
        settings_cls: type[BaseSettings],
        init_settings: PydanticBaseSettingsSource,
        env_settings: PydanticBaseSettingsSource,
        dotenv_settings: PydanticBaseSettingsSource,
        file_secret_settings: PydanticBaseSettingsSource,
    ) -> tuple[PydanticBaseSettingsSource, ...]:
        del dotenv_settings, file_secret_settings
        return init_settings, env_settings, TomlConfigSettingsSource(settings_cls)
