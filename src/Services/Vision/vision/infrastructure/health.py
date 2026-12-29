import json
import time
from http import HTTPStatus
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from threading import Thread

from vision.infrastructure.settings import HealthSettings


class Pulse:
    def __init__(self, within_seconds: float) -> None:
        self._within = within_seconds
        self._last: float | None = None

    def beat(self) -> None:
        self._last = time.monotonic()

    @property
    def is_alive(self) -> bool:
        return self._last is not None and time.monotonic() - self._last < self._within


class HealthServer:
    def __init__(self, settings: HealthSettings, pulse: Pulse, version: dict[str, str]) -> None:
        class Handler(BaseHTTPRequestHandler):
            def do_GET(self) -> None:
                match self.path:
                    case "/health/live":
                        self._answer(HTTPStatus.OK, {"status": "Healthy"})
                    case "/health/ready" if pulse.is_alive:
                        self._answer(HTTPStatus.OK, {"status": "Healthy"})
                    case "/health/ready":
                        self._answer(HTTPStatus.SERVICE_UNAVAILABLE, {"status": "Unhealthy"})
                    case "/version":
                        self._answer(HTTPStatus.OK, version)
                    case _:
                        self._answer(HTTPStatus.NOT_FOUND, {})

            def log_message(self, *_: object) -> None:
                return

            def _answer(self, status: HTTPStatus, content: dict[str, str]) -> None:
                body = json.dumps(content).encode()
                self.send_response(status)
                self.send_header("Content-Type", "application/json")
                self.send_header("Content-Length", str(len(body)))
                self.end_headers()
                self.wfile.write(body)

        self._server = ThreadingHTTPServer(("", settings.port), Handler)
        self._thread = Thread(target=self._server.serve_forever, daemon=True)

    @property
    def port(self) -> int:
        return self._server.server_port

    def start(self) -> None:
        self._thread.start()

    def close(self) -> None:
        self._server.shutdown()
        self._server.server_close()
