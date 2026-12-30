from hashlib import sha256
from typing import TYPE_CHECKING, Any

import numpy as np
from onnx import TensorProto, helper, numpy_helper

from vision.domain.looks import LookingModel

if TYPE_CHECKING:
    from numpy.typing import NDArray

SIDE = 64
CELLS = 8
TYPES = ("pothole", "water", "shadow")
SURE = 0.95


def network(types: int = len(TYPES), corners: int = 4) -> bytes:
    cell = SIDE // CELLS
    middles = [((x + 0.5) / CELLS, (y + 0.5) / CELLS, 1 / CELLS, 1 / CELLS) for y in range(CELLS) for x in range(CELLS)]
    constants: dict[str, NDArray[Any]] = {
        "places": np.array(middles, np.float32)[None, :, :corners],
        "flat": np.array([1, 3, -1], np.int64),
        "dark": np.array(0.1, np.float32),
        "bright": np.array(0.9, np.float32),
        "sure": np.array(SURE, np.float32),
        "chosen": np.eye(3, max(types, 3), dtype=np.float32)[:, :types],
    }
    nodes = [
        helper.make_node("AveragePool", ["pictures"], ["cells"], kernel_shape=[cell, cell], strides=[cell, cell]),
        helper.make_node("Reshape", ["cells", "flat"], ["colours"]),
        helper.make_node("ReduceMax", ["colours"], ["most"], axes=[1], keepdims=1),
        helper.make_node("Greater", ["colours", "bright"], ["is_bright"]),
        helper.make_node("Greater", ["most", "bright"], ["is_any_bright"]),
        helper.make_node("ReduceMin", ["colours"], ["least"], axes=[1], keepdims=1),
        helper.make_node("Less", ["least", "dark"], ["is_coloured"]),
        helper.make_node("And", ["is_any_bright", "is_coloured"], ["is_thing"]),
        helper.make_node("And", ["is_bright", "is_thing"], ["is_seen"]),
        helper.make_node("Cast", ["is_seen"], ["seen"], to=TensorProto.FLOAT),
        helper.make_node("Transpose", ["seen"], ["by_place"], perm=[0, 2, 1]),
        helper.make_node("MatMul", ["by_place", "chosen"], ["named"]),
        helper.make_node("Mul", ["named", "sure"], ["certainties"]),
        helper.make_node("Identity", ["places"], ["boxes"]),
    ]
    graph = helper.make_graph(
        nodes,
        "drawn",
        [helper.make_tensor_value_info("pictures", TensorProto.FLOAT, [1, 3, SIDE, SIDE])],
        [helper.make_tensor_value_info(name, TensorProto.FLOAT, None) for name in ("certainties", "boxes")],
        [numpy_helper.from_array(value, name) for name, value in constants.items()],
    )
    model = helper.make_model(graph, opset_imports=[helper.make_opsetid("", 13)], ir_version=8)
    content: bytes = model.SerializeToString()
    return content


def facts(content: bytes, number: int = 1, level: float = 0.5) -> LookingModel:
    return LookingModel(
        number=number,
        file_key=f"model-{number}",
        sha256=sha256(content).hexdigest(),
        side=SIDE,
        mean=(0, 0, 0),
        deviation=(1, 1, 1),
        dangers=TYPES[:2],
        lookalikes=TYPES[2:],
        level=level,
    )
