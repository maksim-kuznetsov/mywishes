#!/usr/bin/env bash
# ВНИМАНИЕ: ВОССТАНОВЛЕНИЕ ПЕРЕЗАПИСЫВАЕТ ДАННЫЕ PRODUCTION.
# Восстанавливает БД (и, если передан, загруженные файлы) из бэкапа backup.sh.
# Подключается к _common.sh; параметры compose берутся из <корень>/.env.
# Использование: deploy/restore.sh <db.sql.gz> [uploads.tgz]
# Требует интерактивного подтверждения: введите 'yes'.
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/_common.sh"

if [[ $# -lt 1 || $# -gt 2 ]]; then
    echo "Использование: $0 <db.sql.gz> [uploads.tgz]" >&2
    exit 2
fi

db_file="$1"
uploads_file="${2:-}"

if [[ ! -f "$db_file" ]]; then
    echo "Не найден дамп БД: $db_file" >&2
    exit 2
fi
if [[ -n "$uploads_file" && ! -f "$uploads_file" ]]; then
    echo "Не найден архив загрузок: $uploads_file" >&2
    exit 2
fi

echo "ВНИМАНИЕ: будут перезаписаны данные production."
echo "  БД:       $db_file"
if [[ -n "$uploads_file" ]]; then
    echo "  Загрузки: $uploads_file"
else
    echo "  Загрузки: не восстанавливаются"
fi
read -r -p "Введите 'yes' для продолжения: " confirm
if [[ "$confirm" != "yes" ]]; then
    echo "Отменено." >&2
    exit 1
fi

echo "Остановка web и api"
compose stop web api

echo "Восстановление БД из $db_file"
gunzip -c "$db_file" | compose exec -T postgres psql -U "$POSTGRES_USER" -d "$POSTGRES_DB"

if [[ -n "$uploads_file" ]]; then
    echo "Запуск api для восстановления загрузок"
    compose up -d api

    echo "Восстановление загрузок из $uploads_file"
    compose exec -T api sh -c 'rm -rf /app/storage/uploads/*'
    gunzip -c "$uploads_file" | compose exec -T api tar -xzf - -C /app/storage/uploads
fi

echo "Запуск сервисов"
compose up -d
compose restart web

echo "Готово. Проверьте: curl -fsS http://127.0.0.1:${WEB_PORT:-8080}/health"
