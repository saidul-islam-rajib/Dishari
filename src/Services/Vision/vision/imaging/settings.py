from pydantic import BaseModel

from vision.imaging.faces import FaceSettings
from vision.imaging.hiding import HidingSettings
from vision.imaging.limits import PictureSettings, VideoSettings
from vision.imaging.plates import PlateSettings


class ImagingSettings(BaseModel):
    picture: PictureSettings
    video: VideoSettings
    faces: FaceSettings
    plates: PlateSettings
    hiding: HidingSettings
