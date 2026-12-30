import json
from collections.abc import Callable, Mapping
from io import BytesIO
from pathlib import Path
from uuid import UUID
from zipfile import ZipFile

import numpy as np
from PIL import Image, ImageDraw

WIDTH, HEIGHT = 256, 144


def draw(
    chance: np.random.Generator, *, hole: bool = True, shadow: bool = False
) -> tuple[bytes, list[dict[str, object]]]:
    picture = Image.new("RGB", (WIDTH, HEIGHT), (120, 122, 126))
    brush = ImageDraw.Draw(picture)
    brush.rectangle((0, 0, WIDTH, HEIGHT // 3), fill=(150, 185, 220))
    boxes: list[dict[str, object]] = []

    for name, wanted, colour, middle in (("pothole", hole, (25, 22, 20), 0.27), ("shadow", shadow, (85, 87, 95), 0.75)):
        if not wanted:
            continue

        width, height = chance.uniform(0.18, 0.32), chance.uniform(0.16, 0.26)
        left, top = middle - width / 2 + chance.uniform(-0.08, 0.08), chance.uniform(0.42, 0.7)
        edges = (left * WIDTH, top * HEIGHT, (left + width) * WIDTH, (top + height) * HEIGHT)
        brush.ellipse(edges, fill=colour)
        boxes.append({"type": name, "left": left, "top": top, "width": width, "height": height})

    content = BytesIO()
    picture.save(content, "JPEG", quality=92)
    return content.getvalue(), boxes


def write_set(
    file: Path,
    sides: Mapping[str, int],
    change: Callable[[dict[str, object], dict[str, bytes]], None] | None = None,
) -> Path:
    chance = np.random.default_rng(5)
    pictures: list[dict[str, object]] = []
    contents: dict[str, bytes] = {}

    for side, count in sides.items():
        for number in range(count):
            content, boxes = draw(chance, hole=number % 4 != 3, shadow=number % 2 == 1)
            name = f"pictures/{UUID(int=len(contents) + 1)}"
            contents[name] = content
            pictures.append(
                {
                    "file": name,
                    "side": side,
                    "light": "night" if number % 5 == 4 else "day",
                    "weather": "dry",
                    "hindrances": ["glare"] if number % 6 == 5 else [],
                    "boxes": boxes,
                }
            )

    facts: dict[str, object] = {
        "number": 3,
        "madeAt": "2026-12-30T00:00:00Z",
        "names": {"dangers": ["pothole", "water"], "lookalikes": ["shadow"], "lights": ["day", "night"]},
        "pictures": pictures,
    }

    if change:
        change(facts, contents)

    with ZipFile(file, "w") as package:
        for name, content in contents.items():
            package.writestr(name, content)

        package.writestr("set.json", json.dumps(facts))

    return file
