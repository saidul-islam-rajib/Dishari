import json
import secrets
import socket
from pathlib import Path

from testcontainers.core.container import DockerContainer
from testcontainers.core.wait_strategies import ExecWaitStrategy

REPOSITORY = Path(__file__).parents[4]
IMAGES: dict[str, str] = json.loads((REPOSITORY / "config" / "images.json").read_text(encoding="utf-8"))
KAFKA_PORT = 9092
STORAGE_PORT = 8333


def find_free_port() -> int:
    with socket.socket() as listener:
        listener.bind(("127.0.0.1", 0))
        return int(listener.getsockname()[1])


class Kafka:
    def __init__(self, port: int | None = None) -> None:
        port = port or find_free_port()
        self.address = f"localhost:{port}"
        self.container = (
            DockerContainer(IMAGES["kafka"])
            .with_bind_ports(KAFKA_PORT, port)
            .with_envs(
                KAFKA_NODE_ID="1",
                KAFKA_PROCESS_ROLES="broker,controller",
                KAFKA_LISTENERS=f"PLAINTEXT://:{KAFKA_PORT},INSIDE://:9094,CONTROLLER://:9093",
                KAFKA_ADVERTISED_LISTENERS=f"PLAINTEXT://localhost:{port},INSIDE://localhost:9094",
                KAFKA_CONTROLLER_LISTENER_NAMES="CONTROLLER",
                KAFKA_INTER_BROKER_LISTENER_NAME="INSIDE",
                KAFKA_LISTENER_SECURITY_PROTOCOL_MAP="CONTROLLER:PLAINTEXT,PLAINTEXT:PLAINTEXT,INSIDE:PLAINTEXT",
                KAFKA_CONTROLLER_QUORUM_VOTERS="1@localhost:9093",
                KAFKA_OFFSETS_TOPIC_REPLICATION_FACTOR="1",
                KAFKA_TRANSACTION_STATE_LOG_REPLICATION_FACTOR="1",
                KAFKA_TRANSACTION_STATE_LOG_MIN_ISR="1",
                KAFKA_GROUP_INITIAL_REBALANCE_DELAY_MS="0",
            )
            .waiting_for(
                ExecWaitStrategy(
                    ["/opt/kafka/bin/kafka-broker-api-versions.sh", "--bootstrap-server", "localhost:9094"]
                )
            )
        )


class Storage:
    def __init__(self) -> None:
        self.vision_key = secrets.token_hex(16)
        self.evidence_key = secrets.token_hex(16)
        self.container = (
            DockerContainer(IMAGES["storage"], entrypoint="/opt/storage/start.sh")
            .with_volume_mapping(str(REPOSITORY / "deploy" / "storage"), "/opt/storage", "ro")
            .with_envs(VISION_STORAGE_KEY=self.vision_key, EVIDENCE_STORAGE_KEY=self.evidence_key)
            .with_exposed_ports(STORAGE_PORT)
            .waiting_for(ExecWaitStrategy(["test", "-f", "/tmp/ready"]))
        )

    @property
    def address(self) -> str:
        return f"http://localhost:{self.container.get_exposed_port(STORAGE_PORT)}"
