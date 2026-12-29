import json
import logging
import os
import signal
import subprocess
import sys
import urllib.request
from io import BytesIO
from urllib.error import HTTPError, URLError

import numpy as np
import pytest
from opentelemetry.sdk.metrics.export import InMemoryMetricReader
from PIL import Image
from pydantic import ValidationError

from tests.containers import find_free_port
from tests.running import Evidence, eventually
from tests.samples import MARK, corners, picture
from vision.infrastructure.health import HealthServer, Pulse
from vision.infrastructure.settings import ROOT, HealthSettings, Settings, TelemetrySettings, read_version
from vision.infrastructure.telemetry import JsonLines, Meters, create_reader


def read(port: int, path: str) -> tuple[int, dict[str, str]]:
    try:
        with urllib.request.urlopen(f"http://localhost:{port}{path}") as answer:
            return answer.status, json.load(answer)
    except HTTPError as error:
        return error.code, json.load(error)
    except URLError:
        return 0, {}


def test_the_whole_service_checks_a_file_and_stops_when_asked(settings: Settings, evidence: Evidence) -> None:
    del settings
    port = find_free_port()
    environment = os.environ | {"HEALTH__PORT": str(port), "SOURCE": "tree"}

    with subprocess.Popen([sys.executable, "-m", "vision"], cwd=ROOT, env=environment) as service:
        assert eventually(lambda: read(port, "/health/ready")[0] == 200)
        assert read(port, "/version")[1]["source"] == "tree"
        upload = evidence.upload(picture())
        content = evidence.receive_content()
        service.send_signal(signal.SIGTERM)
        assert service.wait(30) == 0

    copy = evidence.read_checked(upload)
    assert MARK.encode() not in copy
    assert corners(np.asarray(Image.open(BytesIO(copy)))) == ["red", "green", "blue", "grey"]
    assert content["contentType"] == "image/jpeg"
    assert (content["uploadId"], content["checkedBy"]) == (str(upload), f"{service_name()} {read_version()}")


def service_name() -> str:
    return os.environ["MESSAGES__SERVICE"]


def test_ready_means_that_the_work_goes_on() -> None:
    pulse = Pulse(0.3)
    server = HealthServer(HealthSettings(port=0, beat_seconds=1), pulse, {"source": "tree"})
    server.start()

    try:
        assert read(server.port, "/health/live")[0] == 200
        assert read(server.port, "/health/ready")[0] == 503
        pulse.beat()
        assert read(server.port, "/health/ready")[0] == 200
        assert eventually(lambda: read(server.port, "/health/ready")[0] == 503, 5)
        assert read(server.port, "/other")[0] == 404
    finally:
        server.close()


@pytest.mark.parametrize("missing", ["STORAGE__KEY", "STORAGE__ADDRESS", "MESSAGES__ADDRESS"])
def test_a_missing_setting_stops_the_start(settings: Settings, missing: str, monkeypatch: pytest.MonkeyPatch) -> None:
    del settings
    monkeypatch.delenv(missing)
    with pytest.raises(ValidationError):
        Settings()


def test_results_are_counted() -> None:
    reader = InMemoryMetricReader()
    meters = Meters("vision", "1", reader)
    meters.count("checked")

    with meters.measure():
        pass
    with pytest.raises(RuntimeError), meters.measure():
        raise RuntimeError

    data = reader.get_metrics_data()
    assert data is not None
    names = {metric.name for metric in data.resource_metrics[0].scope_metrics[0].metrics}
    assert names == {"platform.files_checked", "platform.checks_failed", "platform.check_seconds"}
    meters.close()


def test_measures_are_sent_only_to_a_known_address() -> None:
    assert create_reader(TelemetrySettings(every_seconds=10)) is None
    reader = create_reader(TelemetrySettings(endpoint="http://localhost:1", every_seconds=1000))
    assert reader is not None


def test_a_log_line_is_one_json_object() -> None:
    try:
        int("wrong\nfile")
    except ValueError:
        record = logging.LogRecord("vision", logging.ERROR, "", 0, "The %s failed", ("work",), sys.exc_info())

    line = JsonLines().format(record)
    assert "\n" not in line
    assert json.loads(line)["message"] == "The work failed"
