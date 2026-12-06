#!/usr/bin/env bash
# Общая преамбула скриптов деплоя. Подключается через source.
# Переменные: COMPOSE_FILE (по умолчанию <корень>/docker-compose.prod.yml),
#             COMPOSE_DIR (по умолчанию <корень>).
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
COMPOSE_FILE="${COMPOSE_FILE:-$ROOT_DIR/docker-compose.prod.yml}"
COMPOSE_DIR="${COMPOSE_DIR:-$ROOT_DIR}"

if [[ ! -f "$COMPOSE_FILE" ]]; then
    echo "Не найден compose-файл: $COMPOSE_FILE" >&2
    exit 1
fi
if [[ ! -f "$ROOT_DIR/.env" ]]; then
    echo "Не найден $ROOT_DIR/.env: параметры берутся из окружения compose." >&2
    exit 1
fi

compose() {
    docker compose -f "$COMPOSE_FILE" --project-directory "$COMPOSE_DIR" "$@"
}
