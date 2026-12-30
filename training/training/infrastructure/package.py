import json
from collections.abc import Mapping
from dataclasses import asdict, dataclass
from datetime import datetime
from hashlib import file_digest
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

from pydantic.alias_generators import to_camel

from training.domain.comparison import Candidate, Verdict
from training.domain.lessons import LessonSet
from training.domain.scores import Report
from training.domain.shares import Share
from training.infrastructure.settings import ModelSettings


@dataclass(frozen=True)
class Against:
    sha256: str
    report: Report


@dataclass(frozen=True)
class Result:
    model: ModelSettings
    network: Path
    lessons: LessonSet
    verdict: Verdict
    candidates: Mapping[str, Candidate]
    against: Against | None = None


@dataclass(frozen=True)
class Packed:
    file: Path
    table: Path


def write_package(folder: Path, result: Result, facts_name: str, now: datetime) -> Packed:
    model, lessons, verdict, network = result.model, result.lessons, result.verdict, result.network

    with network.open("rb") as stream:
        fingerprint = file_digest(stream, "sha256").hexdigest()

    facts: dict[str, object] = {
        "name": model.name,
        "made_at": now.isoformat(),
        "network": {"file": network.name, "sha256": fingerprint, "bytes": network.stat().st_size},
        "licence": model.licence,
        "source": model.source,
        "weights": f"{model.weights}@{model.revision}",
        "input": {"side": model.side, "mean": model.mean, "deviation": model.deviation},
        "dangers": lessons.dangers,
        "lookalikes": lessons.lookalikes,
        "set": {"number": lessons.number, "sha256": lessons.fingerprint, "missing": lessons.missing},
        "seconds": verdict.winner.seconds,
        "scores": _scores(verdict.winner.report),
        "comparison": {
            "reason": verdict.reason,
            "sure": verdict.sure,
            "others": [_brief(other) for name, other in result.candidates.items() if name != model.name],
        },
    }

    if result.against:
        facts["against"] = {"sha256": result.against.sha256, "scores": _scores(result.against.report)}

    file = folder / f"{model.name}-{lessons.number}-{now:%Y%m%d%H%M}.zip"

    with ZipFile(file, "w", ZIP_DEFLATED) as package:
        package.write(network, network.name)
        package.writestr(facts_name, json.dumps(_named(facts), indent=2))

    table = file.with_suffix(".md")
    table.write_text(to_table(verdict, result.candidates))
    return Packed(file, table)


def to_table(verdict: Verdict, candidates: Mapping[str, Candidate]) -> str:
    conditions = verdict.winner.report.conditions
    head = ["model", "total", "lowest", "highest", "found", "right", *conditions, "seconds", "chosen for"]
    rows = [
        [
            name,
            *_numbers(candidate),
            *(_percent(candidate.report.conditions[condition].found) for condition in conditions),
            f"{candidate.seconds:.3f}",
            verdict.reason if candidate is verdict.winner else "",
        ]
        for name, candidate in candidates.items()
    ]
    return "\n".join(f"| {' | '.join(row)} |" for row in [head, ["---"] * len(head), *rows]) + "\n"


def _numbers(candidate: Candidate) -> list[str]:
    total, score = candidate.report.total, candidate.report.all
    parts = [f"{number:.3f}" for number in (total.value, total.lowest, total.highest)] if total else [""] * 3
    return [*parts, _percent(score.found), _percent(score.right)]


def _percent(share: Share | None) -> str:
    return f"{share.value:.1%}" if share else ""


def _brief(candidate: Candidate) -> dict[str, object]:
    report = candidate.report
    return {
        "name": candidate.name,
        "seconds": candidate.seconds,
        "total": asdict(report.total) if report.total else None,
        "found": asdict(report.all.found) if report.all.found else None,
        "right": asdict(report.all.right) if report.all.right else None,
    }


def _scores(report: Report) -> dict[str, object]:
    return {
        "level": report.level,
        "total": asdict(report.total) if report.total else None,
        "all": asdict(report.all),
        "types": [{"name": name, **asdict(score)} for name, score in report.types.items()],
        "conditions": [{"name": name, **asdict(score)} for name, score in report.conditions.items()],
        "mistaken": [{"name": name, "times": times} for name, times in report.mistaken.items()],
    }


def _named(value: object) -> object:
    match value:
        case dict():
            return {to_camel(name): _named(part) for name, part in value.items()}
        case list() | tuple():
            return [_named(part) for part in value]
        case _:
            return value
