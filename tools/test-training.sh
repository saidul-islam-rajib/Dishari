#!/bin/sh
set -eu
minimum=$(sed -n 's/.*"minimumLineCoverage": *\([0-9]*\).*/\1/p' "$(dirname "$0")/../config/test-limits.json")
cd "$(dirname "$0")/../training"
uv run --locked ruff format --check .
uv run --locked ruff check .
uv run --locked mypy
OMP_NUM_THREADS=1 uv run --locked pytest --numprocesses auto --cov --cov-report term-missing:skip-covered --cov-fail-under "$minimum" "$@"
