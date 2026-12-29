ARG BASE=python:3.13-slim

FROM ${BASE} AS packages
ARG UV=0.11.32
WORKDIR /app
COPY pyproject.toml uv.lock ./
RUN --mount=type=secret,id=certificates,target=/certificates.pem \
    set -e; \
    if [ -s /certificates.pem ]; then export PIP_CERT=/certificates.pem SSL_CERT_FILE=/certificates.pem; fi; \
    pip install --no-cache-dir --root-user-action=ignore "uv==${UV}"; \
    uv sync --frozen --no-dev --compile-bytecode --link-mode=copy --no-managed-python
COPY models.toml ./
COPY vision/fetch_models.py vision/
RUN --mount=type=secret,id=certificates,target=/certificates.pem \
    if [ -s /certificates.pem ]; then export SSL_CERT_FILE=/certificates.pem; fi; \
    python vision/fetch_models.py

FROM ${BASE}
ARG SOURCE=unknown
ENV SOURCE=${SOURCE} PATH=/app/.venv/bin:${PATH} PYTHONUNBUFFERED=1 PYTHONDONTWRITEBYTECODE=1
WORKDIR /app
COPY --from=packages /app/.venv .venv
COPY pyproject.toml settings.toml ./
COPY vision vision
COPY --from=packages /app/vision/models vision/models
USER 10001
EXPOSE 8080
ENTRYPOINT ["python", "-m", "vision"]
