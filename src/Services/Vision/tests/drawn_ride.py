import io
import json
import sys
from collections.abc import Iterator
from hashlib import sha256
from math import cos, radians, sin, tan
from pathlib import Path
from typing import Any
from zipfile import ZipFile, ZipInfo

import numpy as np
from onnx import NodeProto, TensorProto, helper, numpy_helper
from PIL import Image, ImageDraw

from tests.samples import BLUE, GREY, RED, TICKS, film
from vision.imaging.pixels import Pixels

SIZE = (1280, 720)
RATE = 10
SECONDS = 8
SPEED = 5.0
HEIGHT = 1.1
TILT = radians(10)
LONG_SIDE = radians(66)
HOLE = (25.0, 0.0)
SHADOW = (18.0, 1.5)
WIDTH, LENGTH = 0.6, 0.5
SKY = (170, 180, 190)
SIDE = 640
TYPES = ("pothole", "shadow")
LEVEL = 0.6
MODELS = {"drawn-model.zip": 0.95, "drawn-model-next.zip": 0.96}
FILM = "drawn-ride.mp4"


def point(ahead: float, side: float) -> tuple[float, float]:
    zoom = SIZE[0] / 2 / tan(LONG_SIDE / 2)
    far = ahead * cos(TILT) + HEIGHT * sin(TILT)
    return SIZE[0] / 2 + zoom * side / far, SIZE[1] / 2 + zoom * (HEIGHT * cos(TILT) - ahead * sin(TILT)) / far


def scene(passed: float) -> Pixels:
    picture = Image.new("RGB", SIZE, GREY)
    pen = ImageDraw.Draw(picture)
    pen.rectangle((0, 0, SIZE[0], point(1000, 0)[1]), fill=SKY)

    for (along, side), colour in ((SHADOW, BLUE), (HOLE, RED)):
        if (ahead := along - passed) > LENGTH:
            near, far, left, right = ahead - LENGTH / 2, ahead + LENGTH / 2, side - WIDTH / 2, side + WIDTH / 2
            pen.polygon([point(near, left), point(near, right), point(far, right), point(far, left)], fill=colour)

    return np.asarray(picture)


def draw_ride(path: Path) -> bytes:
    moments = tuple(number * TICKS // RATE for number in range(RATE * SECONDS))
    return film(path, moments, SIZE, mark="", scenes=[scene(moment / TICKS * SPEED) for moment in moments])


def network(sure: float) -> bytes:
    steps = np.arange(SIDE, dtype=np.float32)
    constants: dict[str, Any] = {
        "bright": np.array(0.6, np.float32),
        "dark": np.array(0.35, np.float32),
        "sure": np.array(sure, np.float32),
        "half": np.array(0.5, np.float32),
        "side": np.array(SIDE, np.float32),
        "after": steps + 1,
        "before": SIDE - steps,
        "one": np.array([1], np.int64),
        "chosen": np.eye(len(TYPES), dtype=np.float32)[None],
        "red": np.array([0], np.int64),
        "blue": np.array([2], np.int64),
    }
    nodes = [
        node
        for number, (own, other) in enumerate((("red", "blue"), ("blue", "red")))
        for node in find_colour(number, own, other)
    ]
    count = range(len(TYPES))
    nodes += [
        helper.make_node("Concat", [f"box{number}" for number in count], ["boxes"], axis=1),
        helper.make_node("Concat", [f"seen{number}" for number in count], ["seen"], axis=1),
        helper.make_node("Mul", ["seen", "chosen"], ["named"]),
        helper.make_node("Mul", ["named", "sure"], ["certainties"]),
    ]
    graph = helper.make_graph(
        nodes,
        "drawn-ride",
        [helper.make_tensor_value_info("pictures", TensorProto.FLOAT, [1, 3, SIDE, SIDE])],
        [helper.make_tensor_value_info(name, TensorProto.FLOAT, None) for name in ("certainties", "boxes")],
        [numpy_helper.from_array(value, name) for name, value in constants.items()],
    )
    model = helper.make_model(graph, opset_imports=[helper.make_opsetid("", 13)], ir_version=8)
    content: bytes = model.SerializeToString()
    return content


def find_colour(number: int, own: str, other: str) -> Iterator[NodeProto]:
    def name(part: str) -> str:
        return f"{part}{number}"

    yield helper.make_node("Gather", ["pictures", own], [name("own")], axis=1)
    yield helper.make_node("Gather", ["pictures", other], [name("other")], axis=1)
    yield helper.make_node("Greater", [name("own"), "bright"], [name("is_own")])
    yield helper.make_node("Less", [name("other"), "dark"], [name("is_not_other")])
    yield helper.make_node("And", [name("is_own"), name("is_not_other")], [name("is_seen")])
    yield helper.make_node("Cast", [name("is_seen")], [name("mask")], to=TensorProto.FLOAT)
    yield helper.make_node("ReduceMax", [name("mask")], [name("any")], axes=[1, 2], keepdims=0)
    yield helper.make_node("ReduceMax", [name("any")], [name("one_seen")], axes=[1], keepdims=1)
    yield helper.make_node("Unsqueeze", [name("one_seen"), "one"], [name("seen")])

    for part, line in (("x", 2), ("y", 3)):
        yield helper.make_node("ReduceMax", [name("mask")], [name(f"{part}_line")], axes=[1, line], keepdims=0)
        yield helper.make_node("Mul", [name(f"{part}_line"), "after"], [name(f"{part}_afters")])
        yield helper.make_node("Mul", [name(f"{part}_line"), "before"], [name(f"{part}_befores")])
        yield helper.make_node("ReduceMax", [name(f"{part}_afters")], [name(f"{part}_end")], axes=[1], keepdims=1)
        yield helper.make_node("ReduceMax", [name(f"{part}_befores")], [name(f"{part}_from_end")], axes=[1], keepdims=1)
        yield helper.make_node("Sub", ["side", name(f"{part}_from_end")], [name(f"{part}_start")])
        yield helper.make_node("Add", [name(f"{part}_start"), name(f"{part}_end")], [name(f"{part}_both")])
        yield helper.make_node("Mul", [name(f"{part}_both"), "half"], [name(f"{part}_middle")])
        yield helper.make_node("Sub", [name(f"{part}_end"), name(f"{part}_start")], [name(f"{part}_length")])

    parts = [name(part) for part in ("x_middle", "y_middle", "x_length", "y_length")]
    yield helper.make_node("Concat", parts, [name("pixels")], axis=1)
    yield helper.make_node("Div", [name("pixels"), "side"], [name("shares")])
    yield helper.make_node("Unsqueeze", [name("shares"), "one"], [name("box")])


def share(value: float) -> dict[str, float]:
    return {"right": round(value * 100), "total": 100, "value": value, "lowest": value - 0.05, "highest": value + 0.02}


def package(sure: float) -> bytes:
    content = network(sure)
    score = {"pictures": 100, "found": share(sure), "right": share(sure), "enough": True}
    facts = {
        "name": "drawn",
        "madeAt": "2026-12-30T00:00:00+00:00",
        "network": {"file": "model.onnx", "sha256": sha256(content).hexdigest(), "bytes": len(content)},
        "licence": "Apache-2.0",
        "source": "https://team-sober.com/",
        "weights": "drawn",
        "input": {"side": SIDE, "mean": [0, 0, 0], "deviation": [1, 1, 1]},
        "dangers": TYPES[:1],
        "lookalikes": TYPES[1:],
        "set": {"number": 1, "sha256": "a" * 64, "missing": []},
        "seconds": 0.1,
        "scores": {
            "level": LEVEL,
            "total": {"value": sure, "lowest": sure - 0.05, "highest": sure + 0.02},
            "all": score,
            "types": [{"name": TYPES[0], **score}],
            "conditions": [],
            "mistaken": [],
        },
        "comparison": {"reason": "higher_score", "sure": True, "others": []},
    }
    output = io.BytesIO()

    with ZipFile(output, "w") as packed:
        packed.writestr(ZipInfo("model.json"), json.dumps(facts))
        packed.writestr(ZipInfo("model.onnx"), content)

    return output.getvalue()


def write(folder: Path) -> None:
    draw_ride(folder / FILM)

    for name, sure in MODELS.items():
        (folder / name).write_bytes(package(sure))


if __name__ == "__main__":
    write(Path(sys.argv[1]))
