from collections.abc import Iterator
from itertools import chain
from pathlib import Path
from typing import cast

import av
import numpy as np
from av.container import InputContainer
from av.error import FFmpegError
from av.video.frame import VideoFrame
from av.video.stream import VideoStream

from vision.domain.files import Refusal
from vision.imaging.decency import Guard
from vision.imaging.hiding import Hider
from vision.imaging.limits import RefusedError, VideoSettings
from vision.imaging.pixels import Pixels

CONTENT_TYPE = "video/mp4"
CONTAINER = "mov"
COLOURS = "rgb24"
STORED_COLOURS = "yuv420p"
QUARTER = 90
DEFAULT_RATE = 30


def remake(source: Path, target: Path, settings: VideoSettings, guard: Guard, hider: Hider) -> str:
    try:
        opened = av.open(source, format=CONTAINER, options={"protocol_whitelist": "file", "enable_drefs": "0"})
    except FFmpegError as error:
        raise RefusedError(Refusal.UNREADABLE) from error

    with opened as film:
        if not film.streams.video:
            raise RefusedError(Refusal.UNREADABLE)

        stream = film.streams.video[0]
        stream.codec_context.thread_count = settings.threads

        if stream.codec_context.width and stream.codec_context.height:
            settings.check(stream.codec_context.width, stream.codec_context.height)

        _write(hider.hide_all(guard.check_all(_read(film, stream, settings))), stream, target, settings)

    return CONTENT_TYPE


def _write(frames: Iterator[tuple[int, Pixels]], stream: VideoStream, target: Path, settings: VideoSettings) -> None:
    first = next(frames, None)

    if first is None or stream.time_base is None:
        raise RefusedError(Refusal.UNREADABLE)

    options = {"preset": settings.preset, "crf": str(settings.quality)}

    with av.open(target, "w", format="mp4", options={"movflags": "+faststart", "fflags": "+bitexact"}) as film:
        output = cast(
            "VideoStream", film.add_stream(settings.codec, rate=stream.average_rate or DEFAULT_RATE, options=options)
        )
        output.height, output.width = first[1].shape[:2]
        output.pix_fmt = STORED_COLOURS
        output.time_base = output.codec_context.time_base = stream.time_base
        output.codec_context.gop_size = settings.key_frame_every
        output.codec_context.thread_count = settings.threads

        for moment, pixels in chain([first], frames):
            frame = VideoFrame.from_ndarray(pixels, format=COLOURS)
            frame.pts, frame.time_base = moment, stream.time_base
            film.mux(output.encode(frame.reformat(format=STORED_COLOURS)))

        film.mux(output.encode(None))


def _read(film: InputContainer, stream: VideoStream, settings: VideoSettings) -> Iterator[tuple[int, Pixels]]:
    start: int | None = None
    last = -1

    for frame in _decode(film, stream):
        settings.check(frame.width, frame.height)

        if frame.pts is None:
            continue

        start = frame.pts if start is None else start
        moment = frame.pts - start

        if moment <= last:
            continue

        last = moment
        yield moment, _stand_up(frame, settings.fit(frame.width, frame.height))


def _decode(film: InputContainer, stream: VideoStream) -> Iterator[VideoFrame]:
    packets = film.demux(stream)

    while True:
        try:
            packet = next(packets)
        except (StopIteration, FFmpegError):
            return

        try:
            yield from packet.decode()
        except FFmpegError:
            continue


def _stand_up(frame: VideoFrame, size: tuple[int, int]) -> Pixels:
    pixels = frame.reformat(*size, format=COLOURS).to_ndarray().astype(np.uint8, copy=False)
    return np.ascontiguousarray(np.rot90(pixels, round(frame.rotation / QUARTER)))
