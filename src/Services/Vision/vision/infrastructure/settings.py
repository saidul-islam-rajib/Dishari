import tomllib
from pathlib import Path

from pydantic import BaseModel, Field, NonNegativeInt, PositiveFloat, PositiveInt, SecretStr
from pydantic_settings import BaseSettings, PydanticBaseSettingsSource, SettingsConfigDict, TomlConfigSettingsSource

from vision.imaging.settings import ImagingSettings

ROOT = Path(__file__).parents[2]


class HealthSettings(BaseModel):
    port: NonNegativeInt
    beat_seconds: PositiveFloat


class StorageSettings(BaseModel):
    address: str = Field(min_length=1)
    key: SecretStr = Field(min_length=1)
    region: str
    name: str
    answer_seconds: PositiveInt
    retries: NonNegativeInt
    incoming: str
    checked: str
    models: str


class MessageSettings(BaseModel):
    address: str = Field(min_length=1)
    service: str
    listen_to: str
    send_to: str
    partitions: PositiveInt
    copies: PositiveInt
    poll_seconds: PositiveFloat
    send_seconds: PositiveFloat
    reconnect_ms: PositiveInt
    retry_seconds: list[PositiveFloat] = Field(min_length=1)


class SandboxSettings(BaseModel):
    seconds: PositiveFloat
    seconds_per_mb: PositiveFloat
    memory_mb: PositiveInt
    file_mb: PositiveInt
    tries: PositiveInt


class TelemetrySettings(BaseModel):
    endpoint: str | None = None
    every_seconds: PositiveFloat


class Settings(BaseSettings):
    model_config = SettingsConfigDict(env_nested_delimiter="__", toml_file=ROOT / "settings.toml", extra="ignore")

    source: str = "unknown"
    health: HealthSettings
    storage: StorageSettings
    messages: MessageSettings
    sandbox: SandboxSettings
    imaging: ImagingSettings
    telemetry: TelemetrySettings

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


def read_version() -> str:
    project = tomllib.loads((ROOT / "pyproject.toml").read_text(encoding="utf-8"))
    return str(project["project"]["version"])
