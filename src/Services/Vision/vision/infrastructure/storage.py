from http import HTTPStatus
from pathlib import Path
from typing import TYPE_CHECKING

import boto3
from botocore.config import Config
from botocore.exceptions import ClientError

from vision.domain.files import CheckedCopy
from vision.infrastructure.settings import StorageSettings

if TYPE_CHECKING:
    from types_boto3_s3 import S3Client

CHECKED_BY = "checked-by"


class S3FileStore:
    def __init__(self, settings: StorageSettings) -> None:
        self._settings = settings
        self._client: S3Client = boto3.client(
            "s3",
            endpoint_url=settings.address,
            region_name=settings.region,
            aws_access_key_id=settings.name,
            aws_secret_access_key=settings.key.get_secret_value(),
            config=Config(
                connect_timeout=settings.answer_seconds,
                read_timeout=settings.answer_seconds,
                retries={"total_max_attempts": settings.retries + 1},
                s3={"addressing_style": "path"},
                request_checksum_calculation="when_required",
                response_checksum_validation="when_required",
            ),
        )

    def fetch(self, key: str, target: Path) -> bool:
        return self._download(self._settings.incoming, key, target)

    def fetch_checked(self, key: str, target: Path) -> bool:
        return self._download(self._settings.checked, key, target)

    def fetch_model(self, key: str, target: Path) -> bool:
        return self._download(self._settings.models, key, target)

    def _download(self, bucket: str, key: str, target: Path) -> bool:
        try:
            self._client.download_file(bucket, key, str(target))
        except ClientError as error:
            if _is_missing(error):
                return False
            raise
        return True

    def find_checked(self, key: str, checked_by: str) -> CheckedCopy | None:
        try:
            found = self._client.head_object(Bucket=self._settings.checked, Key=key)
        except ClientError as error:
            if _is_missing(error):
                return None
            raise
        return (
            CheckedCopy(found["ContentType"], found["ContentLength"])
            if found["Metadata"].get(CHECKED_BY) == checked_by
            else None
        )

    def keep_checked(self, key: str, source: Path, content_type: str, checked_by: str) -> CheckedCopy:
        self._client.upload_file(
            str(source),
            self._settings.checked,
            key,
            ExtraArgs={"ContentType": content_type, "Metadata": {CHECKED_BY: checked_by}},
        )
        return CheckedCopy(content_type, source.stat().st_size)


def _is_missing(error: ClientError) -> bool:
    return error.response["ResponseMetadata"]["HTTPStatusCode"] == HTTPStatus.NOT_FOUND
