from fractions import Fraction
from pathlib import Path

import av
import pytest

from tests.samples import IMAGING, MARK, TICKS, CalmJudge, corners, film, picture, read_film, silence, turn_film
from vision.domain.files import Refusal
from vision.imaging import videos
from vision.imaging.decency import Guard
from vision.imaging.hiding import Hider
from vision.imaging.limits import RefusedError, VideoSettings

SETTINGS = VideoSettings(
    shortest_side=64,
    most_pixels=200_000,
    longest_side=400,
    codec="libx264",
    preset="ultrafast",
    quality=20,
    key_frame_every=5,
    threads=2,
)
UPRIGHT = ["red", "green", "blue", "grey"]


def remake(folder: Path, content: bytes) -> Path:
    source, target = Path(folder, "source"), Path(folder, "target")
    source.write_bytes(content)
    assert videos.remake(source, target, SETTINGS, Guard(CalmJudge(), 1), Hider([], IMAGING.hiding)) == "video/mp4"
    return target


def refuse(folder: Path, content: bytes) -> Refusal:
    with pytest.raises(RefusedError) as error:
        remake(folder, content)
    return error.value.refusal


def test_nothing_but_the_moving_picture_is_left(tmp_path: Path) -> None:
    content = film(tmp_path / "film", sound=True) + MARK.encode()
    assert content.count(MARK.encode()) > 1
    copy = remake(tmp_path, content)
    assert MARK.encode() not in copy.read_bytes()

    with av.open(copy) as opened:
        assert [stream.type for stream in opened.streams] == ["video"]
        assert set(opened.metadata) <= {"major_brand", "minor_version", "compatible_brands"}

    frames = read_film(copy)
    assert len(frames) == 10
    assert all(corners(pixels) == UPRIGHT for _, pixels in frames)


def test_every_frame_keeps_its_moment(tmp_path: Path) -> None:
    moments = [4500, 9000, 22500, 25200, 90000, 91000]
    copy = remake(tmp_path, film(tmp_path / "film", moments))
    expected = [Fraction(moment - moments[0], TICKS) for moment in moments]
    assert [moment for moment, _ in read_film(copy)] == pytest.approx(expected, abs=0.001)


def test_a_turned_video_stands_upright(tmp_path: Path) -> None:
    copy = remake(tmp_path, turn_film(film(tmp_path / "film")))
    pixels = read_film(copy)[0][1]
    assert pixels.shape == (320, 240, 3)
    assert corners(pixels) == ["blue", "red", "grey", "green"]


def test_a_large_video_becomes_smaller_with_even_sides(tmp_path: Path) -> None:
    copy = remake(tmp_path, film(tmp_path / "film", size=(500, 334)))
    assert read_film(copy)[0][1].shape == (266, 400, 3)


@pytest.mark.parametrize("size", [(62, 200), (500, 402)])
def test_a_tiny_and_a_huge_video_are_refused(tmp_path: Path, size: tuple[int, int]) -> None:
    assert refuse(tmp_path, film(tmp_path / "film", size=size)) == Refusal.WRONG_DIMENSIONS


def test_one_frame_is_enough(tmp_path: Path) -> None:
    assert len(read_film(remake(tmp_path, film(tmp_path / "film", [0])))) == 1


def test_a_newer_film_form_is_read(tmp_path: Path) -> None:
    assert len(read_film(remake(tmp_path, film(tmp_path / "film", codec="libx265")))) == 10


def test_a_video_that_was_cut_off_keeps_what_can_be_seen(tmp_path: Path) -> None:
    content = film(tmp_path / "film")
    frames = read_film(remake(tmp_path, content[:-20]))
    assert 0 < len(frames) < 10


def test_a_video_without_any_frame_is_refused(tmp_path: Path) -> None:
    content = film(tmp_path / "film")
    assert refuse(tmp_path, content[: content.index(b"mdat") + 4]) == Refusal.UNREADABLE


@pytest.mark.parametrize(
    "content",
    [b"", b"no video", b"#EXTM3U\n#EXTINF:1,\nfile:///etc/passwd\n", picture()],
)
def test_what_is_no_video_is_refused(tmp_path: Path, content: bytes) -> None:
    assert refuse(tmp_path, content) == Refusal.UNREADABLE


def test_a_video_with_sound_only_is_refused(tmp_path: Path) -> None:
    path = tmp_path / "film"

    with av.open(path, "w", format="mp4") as output:
        voice = output.add_stream("aac", rate=48_000)
        output.mux(voice.encode(silence()))
        output.mux(voice.encode(None))

    assert refuse(tmp_path, path.read_bytes()) == Refusal.UNREADABLE
