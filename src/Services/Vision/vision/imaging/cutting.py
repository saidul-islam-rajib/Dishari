from collections.abc import Iterable, Iterator
from fractions import Fraction
from pathlib import Path
from uuid import UUID

import av
from av.container import InputContainer
from av.error import FFmpegError
from av.video.frame import VideoFrame
from av.video.stream import VideoStream

from vision.domain.cuts import PictureMoment
from vision.imaging.limits import CutSettings

SECOND = 1000


class FrameCutter:
    content_type = "image/jpeg"

    def __init__(self, settings: CutSettings) -> None:
        self._settings = settings

    def cut(self, video: Path, folder: Path, moments: Iterable[PictureMoment]) -> dict[UUID, Path]:
        pictures: dict[UUID, Path] = {}

        with av.open(video) as film:
            stream = film.streams.video[0]

            for moment in moments:
                if (frame := self._find(film, stream, moment.at_ms)) is not None:
                    path = folder / f"{moment.id}.jpg"
                    frame.to_image().save(path, "JPEG", quality=self._settings.quality)
                    pictures[moment.id] = path

        return pictures

    def _find(self, film: InputContainer, stream: VideoStream, at_ms: int) -> VideoFrame | None:
        nearest = min(_read_around(film, stream, at_ms), key=lambda frame: _distance(frame, at_ms), default=None)
        return nearest if nearest and _distance(nearest, at_ms) <= self._settings.nearest_ms else None


def _read_around(film: InputContainer, stream: VideoStream, at_ms: int) -> Iterator[VideoFrame]:
    if stream.time_base is None:
        return

    try:
        film.seek(int(Fraction(at_ms, SECOND) / stream.time_base), stream=stream)

        for frame in film.decode(stream):
            if frame.time is not None:
                yield frame

                if frame.time * SECOND >= at_ms:
                    return
    except FFmpegError:
        return


def _distance(frame: VideoFrame, at_ms: int) -> float:
    return abs((frame.time or 0) * SECOND - at_ms)
