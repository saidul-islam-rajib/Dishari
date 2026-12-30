import logging
from collections.abc import Callable
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass
from functools import partial
from threading import Event

from confluent_kafka import Consumer, KafkaError, KafkaException, Message, Producer, TopicPartition
from confluent_kafka.admin import AdminClient
from confluent_kafka.cimpl import NewTopic

from vision.application.check_file import CheckFile
from vision.application.cut_pictures import CutPictures
from vision.application.look_through import LookThrough
from vision.domain.cuts import WantedPictures
from vision.domain.files import CheckedCopy, Lock, ReceivedFile, Refusal
from vision.domain.looks import DamagedModelError, WantedLook
from vision.imaging.pixels import Pixels
from vision.infrastructure import envelopes
from vision.infrastructure.sandbox import StoppedError
from vision.infrastructure.settings import MessageSettings
from vision.infrastructure.telemetry import Meters

logger = logging.getLogger(__name__)
MISSING = "missing"
DAMAGED = "damaged"
OUTCOMES = {CheckedCopy: "checked", Lock: "locked", Refusal: "refused"}


@dataclass(frozen=True, slots=True)
class Work:
    check: CheckFile
    cut: CutPictures
    look: LookThrough[Pixels]


class NotSentError(Exception):
    pass


class MessageLoop:
    def __init__(
        self,
        settings: MessageSettings,
        work: Work,
        meters: Meters,
        beat: Callable[[], None],
        stop: Event,
    ) -> None:
        self._settings = settings
        self._work = work
        self._meters = meters
        self._beat = beat
        self._stop = stop
        self._busy = False
        address: dict[str, str | int | float | bool] = {
            "bootstrap.servers": settings.address,
            "reconnect.backoff.ms": settings.reconnect_ms,
            "reconnect.backoff.max.ms": settings.reconnect_ms,
        }
        self._admin = AdminClient(address)
        self._producer = Producer(address | {"enable.idempotence": True})
        self._consumer = Consumer(
            address | {"group.id": settings.service, "enable.auto.commit": False, "auto.offset.reset": "earliest"}
        )

    def run(self) -> None:
        with ThreadPoolExecutor(max_workers=1) as work:
            try:
                if self._repeat(self._create_topics):
                    self._consumer.subscribe([self._settings.listen_to], on_assign=self._hold_new)
                    self._listen(work)
            finally:
                self._consumer.close()

    def handle(self, message: Message) -> None:
        try:
            work = envelopes.read(message.headers(), message.value())
        except envelopes.UnreadableMessageError:
            logger.exception("A message could not be read and is skipped")
            return

        if work is None:
            return

        with self._meters.measure():
            answer, outcome = self._answer(work)

            if answer is not None:
                self._send(answer)

        self._meters.count(outcome)

    def _answer(self, work: envelopes.Asked) -> tuple[envelopes.Envelope | None, str]:
        match work:
            case ReceivedFile():
                return self._look_at(work)
            case WantedPictures():
                return self._cut_out(work)
            case WantedLook():
                return self._look_through(work)

    def _look_at(self, file: ReceivedFile) -> tuple[envelopes.Envelope | None, str]:
        result = self._work.check.run(file)

        if result is None:
            return None, MISSING

        return envelopes.write(result, self._settings.service), OUTCOMES[type(result.outcome)]

    def _cut_out(self, wanted: WantedPictures) -> tuple[envelopes.Envelope | None, str]:
        result = self._work.cut.run(wanted)
        return (None, MISSING) if result is None else (envelopes.write_cut(result, self._settings.service), "cut")

    def _look_through(self, wanted: WantedLook) -> tuple[envelopes.Envelope | None, str]:
        try:
            result = self._work.look.run(wanted)
        except DamagedModelError:
            logger.exception("The model %s can not be used, so the film stays without finds", wanted.model.number)
            return None, DAMAGED

        return (None, MISSING) if result is None else (envelopes.write_look(result, self._settings.service), "looked")

    def _listen(self, work: ThreadPoolExecutor) -> None:
        while not self._stop.is_set():
            message = self._consumer.poll(self._settings.poll_seconds)
            self._beat()

            if message is None:
                continue

            if error := message.error():
                logger.warning("Kafka answered with an error: %s", error)
                continue

            if self._repeat(partial(self._finish, work, message)):
                self._commit(message)

    def _finish(self, work: ThreadPoolExecutor, message: Message) -> None:
        task = work.submit(self.handle, message)
        self._busy = True
        self._consumer.pause(self._consumer.assignment())

        try:
            while not task.done():
                self._stay_known()
            task.result()
        finally:
            self._busy = False
            self._consumer.resume(self._consumer.assignment())

    def _repeat(self, attempt: Callable[[], None]) -> bool:
        waits = iter(self._settings.retry_seconds)
        wait = next(waits)

        while not self._stop.is_set():
            try:
                attempt()
            except StoppedError:
                return False
            except Exception:
                logger.exception("The work failed and is tried again in %s seconds", wait)
                self._stop.wait(wait)
                wait = next(waits, wait)
            else:
                return True

        return False

    def _stay_known(self) -> None:
        early = self._consumer.poll(self._settings.poll_seconds)
        self._beat()

        if early is None or early.error() is not None:
            return

        topic, partition, offset = early.topic(), early.partition(), early.offset()

        if topic is not None and partition is not None and offset is not None:
            self._consumer.seek(TopicPartition(topic, partition, offset))

    def _hold_new(self, consumer: Consumer, partitions: list[TopicPartition]) -> None:
        if self._busy:
            consumer.pause(partitions)

    def _commit(self, message: Message) -> None:
        try:
            self._consumer.commit(message=message, asynchronous=False)
        except KafkaException:
            logger.warning("A finished message will come again", exc_info=True)

    def _send(self, envelope: envelopes.Envelope) -> None:
        failures: list[KafkaError] = []

        def note(error: KafkaError | None, _: Message) -> None:
            if error is not None:
                failures.append(error)

        self._producer.produce(
            self._settings.send_to, envelope.body, envelope.key, headers=list(envelope.headers), on_delivery=note
        )

        if self._producer.flush(self._settings.send_seconds) > 0 or failures:
            self._producer.purge()
            raise NotSentError(failures)

    def _create_topics(self) -> None:
        topics = [
            NewTopic(topic, self._settings.partitions, self._settings.copies)
            for topic in (self._settings.listen_to, self._settings.send_to)
        ]

        for task in self._admin.create_topics(topics, request_timeout=self._settings.send_seconds).values():
            try:
                task.result()
            except KafkaException as error:
                if error.args[0].code() != KafkaError.TOPIC_ALREADY_EXISTS:
                    raise
