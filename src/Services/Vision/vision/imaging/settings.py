from pydantic import BaseModel

from vision.imaging.decency import DecencySettings
from vision.imaging.faces import FaceSettings
from vision.imaging.hiding import HidingSettings
from vision.imaging.limits import CutSettings, LookingSettings, PictureSettings, VideoSettings
from vision.imaging.plates import PlateSettings


class ImagingSettings(BaseModel):
    picture: PictureSettings
    video: VideoSettings
    cut: CutSettings
    looking: LookingSettings
    faces: FaceSettings
    plates: PlateSettings
    decency: DecencySettings
    hiding: HidingSettings
