import json
import logging
import time
from collections.abc import Iterator
from contextlib import contextmanager
from datetime import UTC, datetime

from opentelemetry.exporter.otlp.proto.grpc.metric_exporter import OTLPMetricExporter
from opentelemetry.sdk.metrics import MeterProvider
from opentelemetry.sdk.metrics.export import MetricReader, PeriodicExportingMetricReader
from opentelemetry.sdk.resources import Resource

from vision.infrastructure.settings import TelemetrySettings


class JsonLines(logging.Formatter):
    def format(self, record: logging.LogRecord) -> str:
        return json.dumps(
            {
                "time": datetime.fromtimestamp(record.created, UTC).isoformat(),
                "level": record.levelname.capitalize(),
                "category": record.name,
                "message": record.getMessage(),
                "exception": self.formatException(record.exc_info) if record.exc_info else None,
            }
        )


def start_logs() -> None:
    handler = logging.StreamHandler()
    handler.setFormatter(JsonLines())
    logging.basicConfig(level=logging.INFO, handlers=[handler], force=True)


def create_reader(settings: TelemetrySettings) -> MetricReader | None:
    return (
        PeriodicExportingMetricReader(
            OTLPMetricExporter(endpoint=settings.endpoint, insecure=True), settings.every_seconds * 1000
        )
        if settings.endpoint
        else None
    )


class Meters:
    def __init__(self, service: str, version: str, reader: MetricReader | None) -> None:
        resource = Resource.create({"service.name": service, "service.version": version})
        self._provider = MeterProvider([reader] if reader else [], resource)
        meter = self._provider.get_meter("Platform.Vision")
        self._files = meter.create_counter("platform.files_checked")
        self._failures = meter.create_counter("platform.checks_failed")
        self._seconds = meter.create_histogram("platform.check_seconds")
        self._failures.add(0)

    def count(self, result: str) -> None:
        self._files.add(1, {"result": result})

    @contextmanager
    def measure(self) -> Iterator[None]:
        started = time.monotonic()

        try:
            yield
        except Exception:
            self._failures.add(1)
            raise
        else:
            self._seconds.record(time.monotonic() - started)

    def close(self) -> None:
        self._provider.shutdown()
