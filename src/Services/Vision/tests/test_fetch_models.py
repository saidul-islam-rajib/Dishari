from hashlib import sha256
from pathlib import Path
from zipfile import ZipFile

import pytest

from vision import fetch_models
from vision.fetch_models import WrongModelError, fetch, main


def test_a_model_is_fetched_once_and_again_when_it_changed(tmp_path: Path) -> None:
    source, target = tmp_path / "source", tmp_path / "models" / "one.onnx"
    source.write_bytes(b"model")
    known = sha256(b"model").hexdigest()
    assert fetch(source.as_uri(), known, target)
    assert not fetch(source.as_uri(), known, target)
    target.write_bytes(b"damaged")
    assert fetch(source.as_uri(), known, target)
    assert target.read_bytes() == b"model"
    assert [path.name for path in target.parent.iterdir()] == ["one.onnx"]


def test_another_file_is_refused_and_the_old_one_stays(tmp_path: Path) -> None:
    source, target = tmp_path / "source", tmp_path / "one.onnx"
    source.write_bytes(b"other")
    target.write_bytes(b"old")
    with pytest.raises(WrongModelError):
        fetch(source.as_uri(), sha256(b"model").hexdigest(), target)
    assert target.read_bytes() == b"old"


def test_a_model_inside_a_package_is_taken_out(tmp_path: Path) -> None:
    source, target = tmp_path / "source.zip", tmp_path / "one.onnx"

    with ZipFile(source, "w") as package:
        package.writestr("folder/one.onnx", b"model")

    assert fetch(source.as_uri(), sha256(b"model").hexdigest(), target, "folder/one.onnx")
    assert target.read_bytes() == b"model"


def test_the_whole_list_is_fetched(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    source = tmp_path / "source"
    source.write_bytes(b"model")
    checksum = sha256(b"model").hexdigest()
    listed = f'[one]\nfile = "one.onnx"\naddress = "{source.as_uri()}"\nsha256 = "{checksum}"\n'
    (tmp_path / "models.toml").write_text(listed, encoding="utf-8")
    monkeypatch.setattr(fetch_models, "ROOT", tmp_path)
    monkeypatch.setattr(fetch_models, "MODELS", tmp_path / "models")
    main()
    main()
    assert capsys.readouterr().out.splitlines() == ["one.onnx fetched", "one.onnx is there"]
