import io
import tomllib
from collections.abc import Sequence
from fractions import Fraction
from pathlib import Path
from typing import TYPE_CHECKING, cast

import av
import numpy as np
from av.audio.frame import AudioFrame
from av.video.frame import VideoFrame
from PIL import Image, ImageDraw, ImageFilter, ImageFont

from vision.imaging.pixels import Pixels
from vision.imaging.settings import ImagingSettings
from vision.infrastructure.settings import ROOT

if TYPE_CHECKING:
    from av.video.stream import VideoStream

FONT = Path(__file__).parent / "fonts" / "NotoSansBengali.ttf"
PLATE = 260 / 800
MARK = "23.7001 invented place"
TICKS = 90_000
IMAGING = ImagingSettings.model_validate(tomllib.loads((ROOT / "settings.toml").read_text(encoding="utf-8"))["imaging"])
RED, GREEN, BLUE, GREY = (220, 30, 30), (30, 200, 40), (30, 40, 220), (120, 120, 120)


class CalmJudge:
    def score(self, pixels: Pixels) -> float:
        del pixels
        return 0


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


def detail(area: Pixels) -> int:
    return int(np.abs(np.diff(area.astype(int), axis=1)).max())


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
    scenes: Sequence[Pixels] = (),
    mark: str = MARK,
) -> bytes:
    with av.open(path, "w", format="mp4", options={"movflags": "+faststart+use_metadata_tags"}) as output:
        output.metadata.update({"location": mark, "comment": mark, "title": mark})
        stream = cast("VideoStream", output.add_stream(codec, rate=10, options={"crf": "18"}))
        stream.width, stream.height, stream.pix_fmt = *size, "yuv420p"
        stream.time_base = stream.codec_context.time_base = Fraction(1, TICKS)
        voice = output.add_stream("aac", rate=48_000) if sound else None

        for at, moment in enumerate(moments):
            frame = VideoFrame.from_ndarray(scenes[at] if scenes else draw(*size), format="rgb24")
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


def draw_face(size: int) -> Pixels:
    hair, skin, shade, dark = (35, 25, 22), (196, 150, 120), (180, 132, 104), (60, 35, 30)
    image = Image.new("RGB", (512, 512), (120, 140, 150))
    pen = ImageDraw.Draw(image)
    pen.ellipse((90, 20, 422, 430), fill=hair)
    pen.rectangle((200, 400, 312, 512), fill=shade)
    pen.ellipse((120, 70, 392, 470), fill=skin)
    pen.pieslice((110, 30, 402, 330), 180, 360, fill=hair)
    image = image.filter(ImageFilter.GaussianBlur(6))
    pen = ImageDraw.Draw(image)

    for x in (195, 317):
        pen.ellipse((x - 34, 225, x + 34, 262), fill=(240, 236, 230))
        pen.ellipse((x - 16, 226, x + 16, 260), fill=dark)
        pen.arc((x - 44, 190, x + 44, 250), 200, 340, fill=dark, width=9)
        pen.arc((x - 36, 220, x + 36, 268), 180, 360, fill=dark, width=5)

    pen.polygon([(256, 250), (236, 335), (276, 335)], fill=shade)
    pen.ellipse((206, 370, 306, 408), fill=(165, 75, 75))
    pen.line((208, 389, 304, 389), fill=(100, 40, 40), width=4)
    image = image.filter(ImageFilter.GaussianBlur(2.5))
    return np.array(image.resize((size, size), Image.Resampling.LANCZOS))


def draw_street(width: int = 960, height: int = 540) -> Pixels:
    rough = np.random.default_rng(1).integers(60, 170, (height // 12, width // 12, 3), dtype=np.uint8)
    return np.array(Image.fromarray(rough).resize((width, height), Image.Resampling.BICUBIC))


def place(scene: Pixels, thing: Pixels, left: int, top: int) -> Pixels:
    placed = scene.copy()
    height, width = placed.shape[:2]
    thing = thing[max(0, -top) : height - top, max(0, -left) : width - left]
    left, top = max(0, left), max(0, top)
    placed[top : top + thing.shape[0], left : left + thing.shape[1]] = thing
    return placed


def draw_plate(*, is_green: bool, slant: float, is_dirty: bool) -> Image.Image:
    back, ink = ((25, 110, 60, 255), "white") if is_green else ((240, 240, 235, 255), "black")
    plate = Image.new("RGBA", (260, 130), back)
    pen = ImageDraw.Draw(plate)
    pen.rounded_rectangle((3, 3, 256, 126), 8, outline=ink, width=4)
    pen.text((130, 36), "ঢাকা মেট্রো-গ", font=ImageFont.truetype(FONT, 44), fill=ink, anchor="mm")
    pen.text((130, 90), "১২-৩৪৫৬", font=ImageFont.truetype(FONT, 56), fill=ink, anchor="mm")

    if is_dirty:
        chance = np.random.default_rng(2)

        for left, top, size in chance.integers((0, 0, 3), (260, 130, 16), (60, 3)).tolist():
            pen.ellipse((left, top, left + size, top + size), fill=(110, 90, 70, 255))

    return plate.rotate(slant, expand=True, resample=Image.Resampling.BICUBIC)


def draw_car(width: int, *, is_green: bool = False, slant: float = 0, is_dirty: bool = False) -> Pixels:
    image = Image.new("RGB", (800, 560), (95, 30, 30))
    pen = ImageDraw.Draw(image)
    pen.rounded_rectangle((60, 20, 740, 230), 40, fill=(40, 50, 60))
    pen.rounded_rectangle((90, 40, 710, 210), 30, fill=(90, 110, 125))
    pen.rectangle((0, 250, 800, 470), fill=(120, 38, 38))
    pen.rectangle((0, 470, 800, 560), fill=(25, 25, 28))

    for left in (20, 680):
        pen.rounded_rectangle((left, 270, left + 100, 340), 10, fill=(200, 40, 30))

    plate = draw_plate(is_green=is_green, slant=slant, is_dirty=is_dirty)
    image.paste(plate, (400 - plate.width // 2, 370 - plate.height // 2), plate)
    smooth = image.filter(ImageFilter.GaussianBlur(1))
    return np.array(smooth.resize((width, width * 560 // 800), Image.Resampling.LANCZOS))
