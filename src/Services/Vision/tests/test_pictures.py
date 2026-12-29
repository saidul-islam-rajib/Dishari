from io import BytesIO
from pathlib import Path

import numpy as np
import pytest
from PIL import Image, ImageCms

from tests.samples import IMAGING, MARK, CalmJudge, corners, draw, picture
from vision.domain.files import Refusal
from vision.imaging import pictures
from vision.imaging.decency import Guard
from vision.imaging.hiding import Hider
from vision.imaging.limits import PictureSettings, RefusedError

SETTINGS = PictureSettings(shortest_side=64, most_pixels=1_000_000, longest_side=512, quality=90)
UPRIGHT = ["red", "green", "blue", "grey"]


def remake(folder: Path, content: bytes) -> Image.Image:
    source, target = Path(folder, "source"), Path(folder, "target")
    source.write_bytes(content)
    assert pictures.remake(source, target, SETTINGS, Guard(CalmJudge(), 1), Hider([], IMAGING.hiding)) == "image/jpeg"
    assert MARK.encode() not in target.read_bytes()
    return Image.open(target)


def refuse(folder: Path, content: bytes) -> Refusal:
    with pytest.raises(RefusedError) as error:
        remake(folder, content)
    return error.value.refusal


@pytest.mark.parametrize("form", ["JPEG", "PNG", "WEBP", "HEIF"])
def test_nothing_but_the_picture_is_left(tmp_path: Path, form: str) -> None:
    content = picture(form)
    assert MARK.encode() in content
    copy = remake(tmp_path, content)
    assert (copy.format, copy.size, corners(np.asarray(copy))) == ("JPEG", (320, 240), UPRIGHT)
    assert dict(copy.getexif()) == {}
    assert set(copy.info) <= {"jfif", "jfif_version", "jfif_unit", "jfif_density"}


@pytest.mark.parametrize(
    ("turn", "expected"),
    [(3, ["grey", "blue", "green", "red"]), (6, ["blue", "red", "grey", "green"]), (99, UPRIGHT)],
)
def test_a_turned_picture_stands_upright(tmp_path: Path, turn: int, expected: list[str]) -> None:
    assert corners(np.asarray(remake(tmp_path, picture(turn=turn)))) == expected


@pytest.mark.parametrize(
    ("size", "refusal"),
    [((63, 200), Refusal.WRONG_DIMENSIONS), ((1001, 1000), Refusal.WRONG_DIMENSIONS)],
)
def test_a_tiny_and_a_huge_picture_are_refused(tmp_path: Path, size: tuple[int, int], refusal: Refusal) -> None:
    assert refuse(tmp_path, picture("PNG", size)) == refusal
    assert not Path(tmp_path, "target").exists()


def test_the_limits_themselves_pass_and_a_large_picture_becomes_smaller(tmp_path: Path) -> None:
    assert remake(tmp_path, picture(size=(64, 64))).size == (64, 64)
    assert remake(tmp_path, picture(size=(1000, 1000))).size == (512, 512)
    assert remake(tmp_path, picture(size=(1000, 100))).size == (512, 50)


@pytest.mark.parametrize(
    "content",
    [b"", b"%PDF-1.7 no picture", b"<svg xmlns='http://www.w3.org/2000/svg'/>", b"GIF89a", picture()[:900]],
)
def test_what_is_no_whole_picture_is_refused(tmp_path: Path, content: bytes) -> None:
    assert refuse(tmp_path, content) == Refusal.UNREADABLE


def test_other_picture_forms_are_refused(tmp_path: Path) -> None:
    output = BytesIO()
    Image.fromarray(draw()).save(output, "TIFF")
    assert refuse(tmp_path, output.getvalue()) == Refusal.UNREADABLE


def test_see_through_parts_become_white(tmp_path: Path) -> None:
    output = BytesIO()
    Image.new("RGBA", (80, 80), (10, 20, 30, 0)).save(output, "PNG")
    assert np.asarray(remake(tmp_path, output.getvalue())).min() > 250


@pytest.mark.parametrize("profile", [ImageCms.ImageCmsProfile(ImageCms.createProfile("sRGB")).tobytes(), b"broken"])
def test_a_colour_profile_is_used_and_left_out(tmp_path: Path, profile: bytes) -> None:
    output = BytesIO()
    Image.fromarray(draw()).save(output, "JPEG", icc_profile=profile)
    copy = remake(tmp_path, output.getvalue())
    assert "icc_profile" not in copy.info
    assert corners(np.asarray(copy)) == UPRIGHT


@pytest.mark.parametrize("mode", ["L", "1", "P", "CMYK"])
def test_other_colour_kinds_are_read(tmp_path: Path, mode: str) -> None:
    output = BytesIO()
    Image.fromarray(draw()).convert(mode).save(output, "JPEG" if mode == "CMYK" else "PNG")
    assert remake(tmp_path, output.getvalue()).mode == "RGB"
