import errno
import json
import resource
import sys
from pathlib import Path

from vision.domain.files import FileKind
from vision.imaging import pictures, videos
from vision.imaging.decency import DecencyJudge, DecencySettings, Guard, IndecentError
from vision.imaging.faces import FaceFinder
from vision.imaging.finding import MissingModelError
from vision.imaging.hiding import Hider
from vision.imaging.limits import RefusedError
from vision.imaging.plates import PlateFinder
from vision.imaging.settings import ImagingSettings
from vision.infrastructure.closing import close_network

SETUP_FAULT = 3
NO_ROOM = {errno.ENOSPC, errno.EDQUOT}


def limit(memory_bytes: int, file_bytes: int) -> None:
    close_network()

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


def create_guard(kind: FileKind, decency: DecencySettings) -> Guard:
    every = decency.video_every if kind == FileKind.VIDEO else 1
    return Guard(DecencyJudge(decency), decency.limit, every)


def remake(kind: FileKind, source: Path, target: Path, imaging: ImagingSettings) -> dict[str, str | float]:
    tools = create_guard(kind, imaging.decency), create_hider(kind, imaging)

    try:
        match kind:
            case FileKind.PICTURE:
                return {"contentType": pictures.remake(source, target, imaging.picture, *tools)}
            case FileKind.VIDEO:
                return {"contentType": videos.remake(source, target, imaging.video, *tools)}
    except RefusedError as error:
        return {"refusal": error.refusal.value}
    except IndecentError as error:
        return {"score": error.score}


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
