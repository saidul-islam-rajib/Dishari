import errno
import json
import resource
import sys
from pathlib import Path

from vision.domain.files import FileKind
from vision.imaging import pictures, videos
from vision.imaging.faces import FaceFinder
from vision.imaging.finding import MissingModelError
from vision.imaging.hiding import Hider
from vision.imaging.limits import RefusedError
from vision.imaging.plates import PlateFinder
from vision.imaging.settings import ImagingSettings

SETUP_FAULT = 3
NO_ROOM = {errno.ENOSPC, errno.EDQUOT}


def limit(memory_bytes: int, file_bytes: int) -> None:
    for kind, value in (
        (resource.RLIMIT_AS, memory_bytes),
        (resource.RLIMIT_FSIZE, file_bytes),
        (resource.RLIMIT_CORE, 0),
    ):
        resource.setrlimit(kind, (value, value))


def create_hider(kind: FileKind, imaging: ImagingSettings) -> Hider:
    faces, plates = imaging.faces, imaging.plates

    match kind:
        case FileKind.PICTURE:
            finders = FaceFinder(faces, faces.picture_views), PlateFinder(plates, plates.picture_tiles)
        case FileKind.VIDEO:
            finders = (
                FaceFinder(faces, faces.video_views),
                PlateFinder(plates, plates.video_tiles, plates.video_every),
            )

    return Hider(finders, imaging.hiding)


def remake(kind: FileKind, source: Path, target: Path, imaging: ImagingSettings) -> dict[str, str]:
    try:
        match kind:
            case FileKind.PICTURE:
                return {"contentType": pictures.remake(source, target, imaging.picture, create_hider(kind, imaging))}
            case FileKind.VIDEO:
                return {"contentType": videos.remake(source, target, imaging.video, create_hider(kind, imaging))}
    except RefusedError as error:
        return {"refusal": error.refusal.value}


def main() -> None:
    job = json.loads(sys.argv[1])
    limit(job["memory_bytes"], job["file_bytes"])

    try:
        imaging = ImagingSettings.model_validate(job["imaging"])
        answer = remake(FileKind(job["kind"]), Path(job["source"]), Path(job["target"]), imaging)
    except MissingModelError as error:
        sys.stderr.write(str(error))
        sys.exit(SETUP_FAULT)
    except OSError as error:
        if error.errno in NO_ROOM:
            sys.stderr.write(str(error))
            sys.exit(SETUP_FAULT)
        raise

    json.dump(answer, sys.stdout)


if __name__ == "__main__":
    main()
