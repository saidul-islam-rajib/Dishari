import io
from collections.abc import Sequence
from fractions import Fraction
from pathlib import Path
from typing import TYPE_CHECKING, cast

import av
import numpy as np
from av.audio.frame import AudioFrame
from av.video.frame import VideoFrame
from numpy.typing import NDArray
from PIL import Image

if TYPE_CHECKING:
    from av.video.stream import VideoStream

MARK = "23.7001 invented place"
TICKS = 90_000
RED, GREEN, BLUE, GREY = (220, 30, 30), (30, 200, 40), (30, 40, 220), (120, 120, 120)

type Pixels = NDArray[np.uint8]


def draw(width: int = 320, height: int = 240) -> Pixels:
    pixels = np.empty((height, width, 3), np.uint8)
    pixels[:] = GREY
    pixels[: height // 2, : width // 2] = RED
    pixels[: height // 2, width // 2 :] = GREEN
    pixels[height // 2 :, : width // 2] = BLUE
    return pixels


def corners(pixels: Pixels) -> list[str]:
    height, width = pixels.shape[:2]
    named = {"red": RED, "green": GREEN, "blue": BLUE, "grey": GREY}
    places = [(height // 4, width // 4), (height // 4, width * 3 // 4), (height * 3 // 4, width // 4)]
    found = [pixels[place].astype(int) for place in [*places, (height * 3 // 4, width * 3 // 4)]]
    return [min(named, key=lambda name: int(np.abs(colour - named[name]).sum())) for colour in found]


def picture(form: str = "JPEG", size: tuple[int, int] = (320, 240), turn: int = 1) -> bytes:
    image = Image.fromarray(draw(*size))
    exif = Image.Exif()
    exif[0x0112] = turn
    exif[0x010E] = MARK
    exif.get_ifd(0x8825)[29] = MARK
    output = io.BytesIO()
    image.save(output, form, exif=exif.tobytes())
    return output.getvalue() + MARK.encode()


def film(
    path: Path,
    moments: Sequence[int] = tuple(range(0, TICKS, TICKS // 10)),
    size: tuple[int, int] = (320, 240),
    *,
    sound: bool = False,
    codec: str = "libx264",
) -> bytes:
    with av.open(path, "w", format="mp4", options={"movflags": "+faststart+use_metadata_tags"}) as output:
        output.metadata.update({"location": MARK, "comment": MARK, "title": MARK})
        stream = cast("VideoStream", output.add_stream(codec, rate=10, options={"crf": "18"}))
        stream.width, stream.height, stream.pix_fmt = *size, "yuv420p"
        stream.time_base = stream.codec_context.time_base = Fraction(1, TICKS)
        voice = output.add_stream("aac", rate=48_000) if sound else None

        for moment in moments:
            frame = VideoFrame.from_ndarray(draw(*size), format="rgb24")
            frame.pts, frame.time_base = moment, Fraction(1, TICKS)
            output.mux(stream.encode(frame))

        output.mux(stream.encode(None))

        if voice is not None:
            output.mux(voice.encode(silence()))
            output.mux(voice.encode(None))

    return path.read_bytes()


def silence() -> AudioFrame:
    frame = AudioFrame.from_ndarray(np.zeros((2, 1024), np.float32), format="fltp", layout="stereo")
    frame.sample_rate, frame.pts = 48_000, 0
    return frame


def turn_film(content: bytes) -> bytes:
    changed = bytearray(content)
    start = content.index(b"tkhd") + 4 + 40
    quarter = (0, 0x10000, 0, -0x10000 & 0xFFFFFFFF, 0, 0, 0, 0, 0x40000000)
    changed[start : start + 36] = b"".join(value.to_bytes(4) for value in quarter)
    return bytes(changed)


def read_film(path: Path) -> list[tuple[Fraction, Pixels]]:
    with av.open(path) as opened:
        return [
            ((frame.pts or 0) * (frame.time_base or Fraction(1)), frame.to_ndarray(format="rgb24").astype(np.uint8))
            for frame in opened.decode(video=0)
        ]
