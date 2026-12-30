import json
from collections.abc import Callable
from dataclasses import asdict
from pathlib import Path
from threading import Event
from uuid import UUID, uuid4

import numpy as np
import pytest

from tests.drawn_model import CELLS, SURE, facts, network
from tests.running import CHECKED_BY, Evidence, running
from tests.samples import IMAGING, film
from tests.test_message_loop import CopyChecker
from vision.application.look_through import LookThrough
from vision.domain.looks import DamagedModelError, Find, Look, LookingModel, Spot, WantedLook, keep_surest
from vision.imaging.looking import FilmReader, ModelShelf
from vision.imaging.pixels import Pixels
from vision.infrastructure.envelopes import LOOK_WANTED
from vision.infrastructure.sandbox import StoppedError
from vision.infrastructure.settings import Settings
from vision.infrastructure.storage import S3FileStore

FRAME = 9000
RED, GREEN, BLUE = (255, 0, 0), (0, 255, 0), (0, 0, 255)
CELL = 40


def road(*things: tuple[int, int, tuple[int, int, int]]) -> Pixels:
    pixels = np.full((CELL * CELLS, CELL * CELLS, 3), 120, np.uint8)

    for x, y, colour in things:
        pixels[y * CELL : (y + 1) * CELL, x * CELL : (x + 1) * CELL] = colour

    return pixels


def put(content: bytes) -> Callable[[Path], bool]:
    def fetch(target: Path) -> bool:
        target.write_bytes(content)
        return True

    return fetch


def draw(path: Path, scenes: list[Pixels]) -> bytes:
    size = (CELL * CELLS, CELL * CELLS)
    return film(path, [number * FRAME for number in range(len(scenes))], size, scenes=scenes)


def shelf() -> ModelShelf:
    return ModelShelf(IMAGING.looking)


def test_each_danger_above_the_level_is_found_at_its_place_and_no_lookalike() -> None:
    content = network()
    finder = shelf().take(facts(content), put(content))
    found = finder.find(road((1, 2, RED), (5, 6, GREEN), (3, 3, BLUE)))
    assert [(find.type, find.spot.left, find.spot.top) for find in found] == [
        ("pothole", 0.125, 0.25),
        ("water", 0.625, 0.75),
    ]
    assert all(find.certainty == pytest.approx(SURE) for find in found)
    assert all((find.spot.width, find.spot.height) == (0.125, 0.125) for find in found)
    assert finder.find(road()) == ()


def test_a_find_below_the_level_is_left_out() -> None:
    content = network()
    assert shelf().take(facts(content, level=0.96), put(content)).find(road((1, 2, RED))) == ()


@pytest.mark.parametrize("content", [b"", b"no network", network(types=2), network(corners=3)])
def test_a_file_that_is_no_fitting_network_is_damaged(content: bytes) -> None:
    with pytest.raises(DamagedModelError):
        shelf().take(facts(content), put(content))


def test_a_changed_or_missing_file_is_damaged() -> None:
    model = facts(network())

    for fetch in (put(network() + b"x"), lambda _: False):
        with pytest.raises(DamagedModelError):
            shelf().take(model, fetch)


def test_a_model_is_fetched_once_until_another_one_is_live() -> None:
    content, fetched = network(), []

    def fetch(target: Path) -> bool:
        fetched.append(target)
        return put(content)(target)

    kept = shelf()
    first = kept.take(facts(content), fetch)
    assert kept.take(facts(content), fetch) is first
    assert kept.take(facts(content, number=2), fetch) is not first
    assert len(fetched) == 2


def test_a_damaged_model_does_not_stay_on_the_shelf() -> None:
    content, kept = network(), shelf()

    with pytest.raises(DamagedModelError):
        kept.take(facts(content), put(b"broken"))

    assert kept.take(facts(content), put(content)).find(road((0, 0, RED)))


def test_a_film_is_read_at_even_moments(tmp_path: Path) -> None:
    draw(tmp_path / "film", [road()] * 12)
    assert [at for at, _ in FilmReader(IMAGING.looking).read(tmp_path / "film")] == [0, 300, 500, 800, 1000]


class Films:
    def __init__(self, film: bytes | None, model: bytes) -> None:
        self.film = film
        self.model = model

    def fetch_checked(self, key: str, target: Path) -> bool:
        del key
        return self.film is not None and put(self.film)(target)

    def fetch_model(self, key: str, target: Path) -> bool:
        assert key == "model-1"
        return put(self.model)(target)


def look(films: Films, go_on: Callable[[], None] = lambda: None, most: int = 100) -> LookThrough[Pixels]:
    return LookThrough(films, FilmReader(IMAGING.looking), shelf(), CHECKED_BY, most, go_on)


def test_a_film_gives_finds_for_each_picture(tmp_path: Path) -> None:
    content = network()
    scenes = [road((number // 3, 4, RED)) if number < 6 else road() for number in range(9)]
    upload = uuid4()
    result = look(Films(draw(tmp_path / "film", scenes), content)).run(WantedLook(upload, facts(content)))
    assert result is not None
    assert (result.upload_id, result.model, result.looked_by) == (upload, 1, CHECKED_BY)
    assert [(seen.at_ms, [find.spot.left for find in seen.finds]) for seen in result.looks] == [
        (0, [0]),
        (300, [0.125]),
        (500, [0.125]),
    ]
    assert result.size == (CELL * CELLS, CELL * CELLS)


def test_a_deleted_film_gives_nothing() -> None:
    content = network()
    assert look(Films(None, content)).run(WantedLook(uuid4(), facts(content))) is None


def test_a_stop_ends_a_long_film_between_two_pictures(tmp_path: Path) -> None:
    content, seen = network(), []

    def go_on() -> None:
        seen.append(1)
        if len(seen) == 2:
            raise StoppedError

    films = Films(draw(tmp_path / "film", [road()] * 30), content)

    with pytest.raises(StoppedError):
        look(films, go_on).run(WantedLook(uuid4(), facts(content)))

    assert len(seen) == 2


def test_only_the_surest_finds_of_a_film_are_kept_in_their_order() -> None:
    spot = Spot(0, 0, 1, 1)
    looks = [
        Look(at_ms, tuple(Find("pothole", certainty, spot) for certainty in seen))
        for at_ms, seen in ((0, (0.9, 0.5)), (300, (0.6,)), (500, ()), (800, (0.8, 0.95)))
    ]
    kept = keep_surest(looks, 3)
    assert [(look.at_ms, [find.certainty for find in look.finds]) for look in kept] == [(0, [0.9]), (800, [0.95, 0.8])]
    assert keep_surest(looks[2:3], 3) == ()


def ask(evidence: Evidence, upload: UUID, model: LookingModel) -> None:
    told = asdict(model)
    told["fileKey"] = told.pop("file_key")
    evidence.send(json.dumps({"uploadId": str(upload), "model": told}).encode(), LOOK_WANTED)


def test_a_film_goes_in_and_its_finds_come_out(
    settings: Settings, evidence: Evidence, stop: Event, tmp_path: Path
) -> None:
    content = network()
    evidence.files.put_object(Bucket="models", Key="model-1", Body=content)

    with running(settings, CopyChecker(), stop):
        upload = evidence.upload(draw(tmp_path / "film", [road((1, 2, RED)), road()]), "video/mp4", "Video")
        evidence.receive()
        ask(evidence, upload, facts(content))
        message = evidence.receive()

    assert message.key() == str(upload).encode()
    assert dict(message.headers() or [])["message-type"] == b"Platform.Vision.Contracts.Events.FilmLooked"
    seen = {"type": "pothole", "certainty": SURE, "left": 0.125, "top": 0.25, "width": 0.125, "height": 0.125}
    assert json.loads(message.value() or b"") == {
        "uploadId": str(upload),
        "model": 1,
        "lookedBy": CHECKED_BY,
        "width": CELL * CELLS,
        "height": CELL * CELLS,
        "looks": [{"atMs": 0, "finds": [seen]}],
    }


def test_a_damaged_model_holds_up_no_other_work(
    settings: Settings, evidence: Evidence, stop: Event, caplog: pytest.LogCaptureFixture
) -> None:
    with running(settings, CopyChecker(), stop):
        upload = evidence.upload(b"film", "video/mp4", "Video")
        evidence.receive()
        ask(evidence, uuid4(), facts(network()))
        ask(evidence, upload, facts(network(), number=77))
        evidence.send(b'{"uploadId": "x"}', LOOK_WANTED)
        after = evidence.upload(b"picture")
        assert evidence.receive_content()["uploadId"] == str(after)

    assert "The model 77 can not be used" in caplog.text


def test_a_model_comes_out_of_the_storage(settings: Settings, evidence: Evidence, tmp_path: Path) -> None:
    evidence.files.put_object(Bucket="models", Key="one", Body=b"network")
    store = S3FileStore(settings.storage)
    assert store.fetch_model("one", tmp_path / "model")
    assert (tmp_path / "model").read_bytes() == b"network"
    assert not store.fetch_model("two", tmp_path / "other")
