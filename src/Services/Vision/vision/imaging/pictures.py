from io import BytesIO
from pathlib import Path

import numpy as np
from PIL import Image, ImageCms, ImageOps
from pillow_heif import register_heif_opener

from vision.domain.files import Refusal
from vision.imaging.decency import Guard
from vision.imaging.hiding import Hider
from vision.imaging.limits import PictureSettings, RefusedError

CONTENT_TYPE = "image/jpeg"
FORMATS = ("JPEG", "PNG", "WEBP", "HEIF")
COLOURS = "RGB"
WITH_GAPS = "RGBA"
BACKGROUND = "white"


def remake(source: Path, target: Path, settings: PictureSettings, guard: Guard, hider: Hider) -> str:
    picture = _read(source, settings)
    size = settings.fit(*picture.size)

    if size != picture.size:
        picture = picture.resize(size, Image.Resampling.LANCZOS)

    pixels = np.array(picture)
    guard.check(pixels)
    hider.hide(pixels)
    Image.fromarray(pixels).save(target, "JPEG", quality=settings.quality)
    return CONTENT_TYPE


def _read(source: Path, settings: PictureSettings) -> Image.Image:
    register_heif_opener(thumbnails=False)
    Image.MAX_IMAGE_PIXELS = settings.most_pixels

    try:
        with Image.open(source, formats=FORMATS) as opened:
            settings.check(*opened.size)
            opened.load()
            return _flatten(_correct_colours(ImageOps.exif_transpose(opened)))
    except Image.DecompressionBombError as error:
        raise RefusedError(Refusal.WRONG_DIMENSIONS) from error
    except (OSError, SyntaxError, ValueError, EOFError) as error:
        raise RefusedError(Refusal.UNREADABLE) from error


def _correct_colours(picture: Image.Image) -> Image.Image:
    profile = picture.info.get("icc_profile")

    if not profile:
        return picture

    try:
        converted = ImageCms.profileToProfile(
            picture, ImageCms.ImageCmsProfile(BytesIO(profile)), ImageCms.createProfile("sRGB")
        )
    except (ImageCms.PyCMSError, OSError):
        return picture

    return converted or picture


def _flatten(picture: Image.Image) -> Image.Image:
    if not picture.has_transparency_data:
        return picture.convert(COLOURS)

    layered = picture.convert(WITH_GAPS)
    flat = Image.new(COLOURS, layered.size, BACKGROUND)
    flat.paste(layered, mask=layered.getchannel("A"))
    return flat
