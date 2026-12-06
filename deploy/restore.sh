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

# Сервисы поднимаем в любом случае: и после успешного восстановления, и если
# скрипт прервался на середине (set -e / Ctrl-C), иначе api остался бы лежать,
# а uploads — пустыми.
restore_services() {
    echo "Запуск сервисов" >&2
    compose up -d
    compose restart web
}
trap restore_services EXIT

echo "Остановка web и api"
compose stop web api

echo "Восстановление БД из $db_file"
# Переменные POSTGRES_* читаем внутри контейнера: в хостовой оболочке они не заданы.
gunzip -c "$db_file" | compose exec -T postgres sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB"'

if [[ -n "$uploads_file" ]]; then
    echo "Запуск api для восстановления загрузок"
    compose up -d api

    # Сначала распаковываем во временный каталог и только после успешной распаковки
    # заменяем содержимое uploads. Так обрыв на распаковке не оставит uploads пустыми.
    echo "Восстановление загрузок из $uploads_file"
    compose exec -T api sh -c 'rm -rf /tmp/uploads-restore && mkdir -p /tmp/uploads-restore'
    gunzip -c "$uploads_file" | compose exec -T api tar -xf - -C /tmp/uploads-restore
    # find -delete снимает и dot-файлы; cp -a переносит их из временного каталога.
    compose exec -T api sh -c 'find /app/storage/uploads -mindepth 1 -delete && cp -a /tmp/uploads-restore/. /app/storage/uploads/ && rm -rf /tmp/uploads-restore'
fi

echo "Готово. Проверьте: curl -fsS http://127.0.0.1:8080/health"
