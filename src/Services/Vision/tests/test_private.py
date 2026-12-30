import subprocess
import sys

import pytest


@pytest.mark.parametrize("module", ["looking", "decency", "plates"])
def test_the_model_library_reports_nothing_to_its_maker(module: str) -> None:
    code = f"""
import onnxruntime
calls = []
onnxruntime.disable_telemetry_events = lambda: calls.append(1)
import vision.imaging.{module}
print(len(calls))
"""
    answer = subprocess.run([sys.executable, "-c", code], capture_output=True, text=True, check=True)
    assert answer.stdout.strip() == "1"
