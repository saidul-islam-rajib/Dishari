from io import BytesIO
from pathlib import Path
from threading import Event
from uuid import UUID, uuid4

import numpy as np
import pytest
from PIL import Image

from tests.running import CHECKED_BY, Evidence, eventually, running
from tests.samples import IMAGING, film
from tests.test_message_loop import CopyChecker
from vision.domain.cuts import PictureMoment
from vision.imaging.cutting import FrameCutter
from vision.infrastructure.envelopes import PICTURES_WANTED
from vision.infrastructure.settings import Settings

TICKS_A_FRAME = 9000
FRAMES = 40
STEP = 6


def draw_film(path: Path) -> bytes:
    scenes = [np.full((240, 320, 3), STEP * number, np.uint8) for number in range(FRAMES)]
    return film(path, [number * TICKS_A_FRAME for number in range(FRAMES)], scenes=scenes)


def number_of(content: bytes) -> int:
    return round(float(np.asarray(Image.open(BytesIO(content))).mean()) / STEP)


@pytest.mark.parametrize(("at_ms", "frame"), [(0, 0), (100, 1), (1340, 13), (1360, 14), (3900, 39), (4050, 39)])
def test_the_picture_nearest_to_the_moment_is_cut(tmp_path: Path, at_ms: int, frame: int) -> None:
    video = tmp_path / "video"
    draw_film(video)
    moment = PictureMoment(uuid4(), at_ms)
    cut = FrameCutter(IMAGING.cut).cut(video, tmp_path, [moment])
    assert number_of(cut[moment.id].read_bytes()) == frame


def test_moments_in_any_order_are_cut_and_a_moment_after_the_end_is_left_out(tmp_path: Path) -> None:
    video = tmp_path / "video"
    draw_film(video)
    moments = [PictureMoment(uuid4(), at) for at in (3000, 500, 60_000, 500)]
    cut = FrameCutter(IMAGING.cut).cut(video, tmp_path, moments)
    assert [number_of(cut[moment.id].read_bytes()) for moment in moments if moment.id in cut] == [30, 5, 5]
    assert moments[2].id not in cut


def ask(evidence: Evidence, upload: UUID, *moments: tuple[UUID, int]) -> None:
    pictures = ", ".join(f'{{"id": "{name}", "atMs": {at}}}' for name, at in moments)
    evidence.send(f'{{"uploadId": "{upload}", "pictures": [{pictures}]}}'.encode(), PICTURES_WANTED)


def test_wanted_pictures_come_from_the_checked_copy(
    settings: Settings, evidence: Evidence, stop: Event, tmp_path: Path
) -> None:
    first, late = uuid4(), uuid4()

    with running(settings, CopyChecker(), stop):
        upload = evidence.upload(draw_film(tmp_path / "film"), "video/mp4", "Video")
        evidence.receive()
        ask(evidence, uuid4(), (uuid4(), 0))
        ask(evidence, upload, (first, 1000), (late, 90_000))
        message = evidence.receive()

    content = evidence.read_checked(first)
    assert number_of(content) == 10
    assert dict(message.headers() or [])["message-type"] == b"Platform.Vision.Contracts.Events.PicturesCut"
    assert message.key() == str(upload).encode()
    assert (
        message.value()
        == (
            f'{{"uploadId": "{upload}", "checkedBy": "{CHECKED_BY}", "pictures": '
            f'[{{"id": "{first}", "contentType": "image/jpeg", "bytes": {len(content)}}}]}}'
        ).encode()
    )


def test_an_ask_that_can_not_be_read_is_skipped(settings: Settings, evidence: Evidence, stop: Event) -> None:
    checker = CopyChecker()

    with running(settings, checker, stop):
        evidence.send(b'{"uploadId": "x", "pictures": 5}', PICTURES_WANTED)
        evidence.upload(b"picture")
        assert eventually(lambda: len(checker.checked) == 1)
