from pydantic import BaseModel, Field, PositiveInt

from vision.domain.files import Refusal

EVEN = 2


class RefusedError(Exception):
    def __init__(self, refusal: Refusal) -> None:
        super().__init__(refusal.value)
        self.refusal = refusal


class SizeLimits(BaseModel):
    shortest_side: PositiveInt
    most_pixels: PositiveInt
    longest_side: PositiveInt

    def check(self, width: int, height: int) -> None:
        if min(width, height) < self.shortest_side or width * height > self.most_pixels:
            raise RefusedError(Refusal.WRONG_DIMENSIONS)

    def fit(self, width: int, height: int) -> tuple[int, int]:
        scale = min(1.0, self.longest_side / max(width, height))
        return _to_even(width * scale), _to_even(height * scale)


class PictureSettings(SizeLimits):
    quality: int = Field(ge=1, le=100)


class VideoSettings(SizeLimits):
    codec: str
    preset: str
    quality: int = Field(ge=0, le=51)
    key_frame_every: PositiveInt
    threads: PositiveInt


class LookingSettings(BaseModel):
    every_ms: PositiveInt
    most_finds: PositiveInt
    threads: PositiveInt


class CutSettings(BaseModel):
    quality: int = Field(ge=1, le=100)
    nearest_ms: PositiveInt


def _to_even(side: float) -> int:
    return max(EVEN, int(side) // EVEN * EVEN)
