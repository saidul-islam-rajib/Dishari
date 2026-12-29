#!/bin/sh
set -eu
minimum=$(sed -n 's/.*"minimumLineCoverage": *\([0-9]*\).*/\1/p' "$(dirname "$0")/../config/test-limits.json")
cd "$(dirname "$0")/../src/Services/Vision"
uv run --locked python -m vision.fetch_models
uv run --locked ruff format --check .
uv run --locked ruff check .
uv run --locked mypy
uv run --locked pytest --cov --cov-report term-missing:skip-covered --cov-fail-under "$minimum" "$@"
