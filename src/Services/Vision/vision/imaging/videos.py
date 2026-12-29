from collections.abc import Iterator
from pathlib import Path
from typing import cast

import av
import numpy as np
from av.container import InputContainer
from av.error import FFmpegError
from av.video.frame import VideoFrame
from av.video.stream import VideoStream

from vision.domain.files import Refusal
from vision.imaging.limits import RefusedError, VideoSettings

CONTENT_TYPE = "video/mp4"
CONTAINER = "mov"
COLOURS = "rgb24"
STORED_COLOURS = "yuv420p"
QUARTER = 90
DEFAULT_RATE = 30


def remake(source: Path, target: Path, settings: VideoSettings) -> str:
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

        _write(_read(film, stream, settings), stream, target, settings)

    return CONTENT_TYPE


def _write(frames: Iterator[VideoFrame], stream: VideoStream, target: Path, settings: VideoSettings) -> None:
    first = next(frames, None)

    if first is None or stream.time_base is None:
        raise RefusedError(Refusal.UNREADABLE)

    width, height = settings.fit(first.width, first.height)
    options = {"preset": settings.preset, "crf": str(settings.quality)}

    with av.open(target, "w", format="mp4", options={"movflags": "+faststart", "fflags": "+bitexact"}) as film:
        output = cast(
            "VideoStream", film.add_stream(settings.codec, rate=stream.average_rate or DEFAULT_RATE, options=options)
        )
        output.width, output.height, output.pix_fmt = width, height, STORED_COLOURS
        output.time_base = output.codec_context.time_base = stream.time_base
        output.codec_context.gop_size = settings.key_frame_every
        output.codec_context.thread_count = settings.threads

        for frame in _chain(first, frames):
            film.mux(output.encode(frame.reformat(width, height, STORED_COLOURS)))

        film.mux(output.encode(None))


def _chain(first: VideoFrame, others: Iterator[VideoFrame]) -> Iterator[VideoFrame]:
    yield first
    yield from others


def _read(film: InputContainer, stream: VideoStream, settings: VideoSettings) -> Iterator[VideoFrame]:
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
        yield _turn(frame, moment)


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


def _turn(frame: VideoFrame, moment: int) -> VideoFrame:
    pixels = np.rot90(frame.to_ndarray(format=COLOURS), round(frame.rotation / QUARTER))
    clean = VideoFrame.from_ndarray(np.ascontiguousarray(pixels), format=COLOURS)
    clean.pts = moment
    clean.time_base = frame.time_base
    return clean
