from collections.abc import Iterator
from threading import Event

import pytest

from tests.containers import Kafka, Storage
from tests.running import Evidence
from vision.infrastructure.settings import Settings


@pytest.fixture(scope="session")
def kafka() -> Iterator[Kafka]:
    server = Kafka()

    with server.container:
        yield server


@pytest.fixture(scope="session")
def storage() -> Iterator[Storage]:
    server = Storage()

    with server.container:
        yield server


@pytest.fixture
def settings(monkeypatch: pytest.MonkeyPatch, kafka: Kafka, storage: Storage) -> Settings:
    name = f"t{id(monkeypatch)}"

    for key, value in {
        "STORAGE__ADDRESS": storage.address,
        "STORAGE__KEY": storage.vision_key,
        "STORAGE__RETRIES": "0",
        "MESSAGES__ADDRESS": kafka.address,
        "MESSAGES__SERVICE": name,
        "MESSAGES__LISTEN_TO": f"{name}.in",
        "MESSAGES__SEND_TO": f"{name}.out",
        "MESSAGES__RETRY_SECONDS": "[0.1, 0.2]",
        "HEALTH__PORT": "0",
    }.items():
        monkeypatch.setenv(key, value)

    return Settings()


@pytest.fixture
def evidence(settings: Settings, storage: Storage) -> Evidence:
    return Evidence(settings, storage)


@pytest.fixture
def stop() -> Iterator[Event]:
    event = Event()
    yield event
    event.set()
