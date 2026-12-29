from pydantic import BaseModel

from vision.imaging.finding import FaceSettings
from vision.imaging.hiding import HidingSettings
from vision.imaging.limits import PictureSettings, VideoSettings


class ImagingSettings(BaseModel):
    picture: PictureSettings
    video: VideoSettings
    faces: FaceSettings
    hiding: HidingSettings
