import hashlib
import sys
import tomllib
import urllib.request
from io import BytesIO
from pathlib import Path
from zipfile import ZipFile

ROOT = Path(__file__).parents[1]
MODELS = Path(__file__).parent / "models"
WAIT_SECONDS = 120


class WrongModelError(Exception):
    pass


def fetch(address: str, sha256: str, target: Path, inside: str | None = None) -> bool:
    if target.is_file() and _measure(target.read_bytes()) == sha256:
        return False

    with urllib.request.urlopen(address, timeout=WAIT_SECONDS) as answer:
        content = answer.read()

    if inside is not None:
        content = ZipFile(BytesIO(content)).read(inside)

    if (found := _measure(content)) != sha256:
        raise WrongModelError(f"{target.name} has the checksum {found}")

    target.parent.mkdir(parents=True, exist_ok=True)
    fresh = target.with_suffix(".part")
    fresh.write_bytes(content)
    fresh.replace(target)
    return True


def main() -> None:
    for model in tomllib.loads((ROOT / "models.toml").read_text(encoding="utf-8")).values():
        is_new = fetch(model["address"], model["sha256"], MODELS / model["file"], model.get("inside"))
        sys.stdout.write(f"{model['file']} {'fetched' if is_new else 'is there'}\n")


def _measure(content: bytes) -> str:
    return hashlib.sha256(content).hexdigest()


if __name__ == "__main__":
    main()
