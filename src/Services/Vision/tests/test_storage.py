from pathlib import Path
from uuid import uuid4

import pytest
from botocore.exceptions import ClientError, EndpointConnectionError

from tests.running import Evidence
from vision.domain.files import CheckedCopy
from vision.infrastructure.settings import Settings
from vision.infrastructure.storage import S3FileStore


def test_a_checked_copy_is_found_only_by_the_version_that_made_it(settings: Settings, tmp_path: Path) -> None:
    store = S3FileStore(settings.storage)
    source = tmp_path / "copy"
    source.write_bytes(b"copy")
    key = str(uuid4())

    assert store.find_checked(key, "vision 1") is None
    assert store.keep_checked(key, source, "image/png", "vision 1") == CheckedCopy("image/png", 4)
    assert store.find_checked(key, "vision 1") == CheckedCopy("image/png", 4)
    assert store.find_checked(key, "vision 2") is None


def test_the_service_can_not_change_new_files_or_open_locked_ones(
    settings: Settings, evidence: Evidence, tmp_path: Path
) -> None:
    store = S3FileStore(settings.storage)
    key = str(evidence.upload(b"picture"))
    evidence.files.put_object(Bucket="locked", Key=key, Body=b"locked")

    with pytest.raises(ClientError):
        store._client.delete_object(Bucket="incoming", Key=key)
    with pytest.raises(ClientError):
        store._client.get_object(Bucket="locked", Key=key)

    assert store.fetch(key, tmp_path / "file")
    assert not store.fetch(str(uuid4()), tmp_path / "missing")


def test_a_wrong_key_or_a_storage_that_is_off_is_a_failure(
    settings: Settings, tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    del settings
    monkeypatch.setenv("STORAGE__KEY", "wrong")
    with pytest.raises(ClientError):
        S3FileStore(Settings().storage).fetch("file", tmp_path / "file")
    with pytest.raises(ClientError):
        S3FileStore(Settings().storage).find_checked("file", "vision")

    monkeypatch.setenv("STORAGE__ADDRESS", "http://localhost:1")
    with pytest.raises(EndpointConnectionError):
        S3FileStore(Settings().storage).fetch("file", tmp_path / "file")
