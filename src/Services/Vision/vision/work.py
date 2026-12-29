import json
import resource
import shutil
import sys


def limit(memory_bytes: int, file_bytes: int) -> None:
    for kind, value in (
        (resource.RLIMIT_AS, memory_bytes),
        (resource.RLIMIT_FSIZE, file_bytes),
        (resource.RLIMIT_CORE, 0),
    ):
        resource.setrlimit(kind, (value, value))


def main() -> None:
    job = json.loads(sys.argv[1])
    limit(job["memory_bytes"], job["file_bytes"])
    shutil.copyfile(job["source"], job["target"])
    json.dump({"contentType": job["content_type"]}, sys.stdout)


if __name__ == "__main__":
    main()
