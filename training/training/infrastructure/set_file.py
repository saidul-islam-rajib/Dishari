import re
from hashlib import file_digest
from pathlib import Path
from zipfile import BadZipFile, ZipFile

from PIL import Image, UnidentifiedImageError
from pydantic import BaseModel, ValidationError
from pydantic.alias_generators import to_camel

from training.domain.lessons import Lesson, LessonError, LessonSet, Side
from training.domain.pictures import Box, Truth
from training.infrastructure.settings import PackageSettings


class _Part(BaseModel, alias_generator=to_camel):
    pass


class _Names(_Part):
    dangers: tuple[str, ...]
    lookalikes: tuple[str, ...]


class _Box(_Part):
    type: str
    left: float
    top: float
    width: float
    height: float


class _Picture(_Part):
    file: str
    side: Side
    light: str
    weather: str
    hindrances: tuple[str, ...]
    boxes: tuple[_Box, ...]


class _Set(_Part):
    number: int
    names: _Names
    pictures: tuple[_Picture, ...]


def read_set(source: Path, folder: Path, settings: PackageSettings) -> LessonSet:
    try:
        with source.open("rb") as stream:
            fingerprint = file_digest(stream, "sha256").hexdigest()

        with ZipFile(source) as package:
            facts = _Set.model_validate_json(package.read(settings.facts))
            return _unpack(package, facts, fingerprint, folder, settings)
    except (BadZipFile, KeyError, OSError, ValidationError) as fault:
        raise LessonError(f"The set {source.name} can't be read.") from fault


def _unpack(package: ZipFile, facts: _Set, fingerprint: str, folder: Path, settings: PackageSettings) -> LessonSet:
    lessons, broken = [], []
    folder.mkdir(parents=True, exist_ok=True)

    for picture in facts.pictures:
        if not re.fullmatch(settings.picture, picture.file):
            raise LessonError(f"The name {picture.file!r} isn't allowed.")

        file = folder / Path(picture.file).name

        if not _keep(package, picture.file, file, settings):
            broken.append(picture.file)
            continue

        boxes = tuple(Box(box.type, box.left, box.top, box.width, box.height) for box in picture.boxes)
        lessons.append(Lesson(file, picture.side, Truth(boxes, picture.light, picture.weather, picture.hindrances)))

    return LessonSet(
        facts.number, fingerprint, facts.names.dangers, facts.names.lookalikes, tuple(lessons), tuple(broken)
    )


def _keep(package: ZipFile, name: str, file: Path, settings: PackageSettings) -> bool:
    try:
        if package.getinfo(name).file_size > settings.most_picture_bytes:
            return False

        file.write_bytes(package.read(name))

        with Image.open(file) as picture:
            if picture.width * picture.height > settings.most_picture_points:
                return False

            picture.load()
    except (BadZipFile, KeyError, OSError, UnidentifiedImageError, Image.DecompressionBombError):
        return False

    return True
