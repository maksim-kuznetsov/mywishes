#!/usr/bin/env bash
# Бэкап production: дамп PostgreSQL и архив загруженных файлов.
# Подключается к _common.sh; параметры compose берутся из <корень>/.env.
# Параметры: BACKUP_DIR (по умолчанию <корень>/backups),
#            BACKUP_KEEP_DAYS (по умолчанию 14) — сколько дней хранить копии.
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/_common.sh"

BACKUP_DIR="${BACKUP_DIR:-$ROOT_DIR/backups}"
BACKUP_KEEP_DAYS="${BACKUP_KEEP_DAYS:-14}"

mkdir -p "$BACKUP_DIR"

ts="$(date +%Y%m%d-%H%M%S)"
db_file="$BACKUP_DIR/db-$ts.sql.gz"
uploads_file="$BACKUP_DIR/uploads-$ts.tgz"

# Если дамп или архив прервётся, удаляем недописанный файл: иначе он выглядит как
# готовый бэкап, но при восстановлении окажется битым.
cleanup_partial() {
    if [[ -f "$db_file" ]]; then rm -f "$db_file"; fi
    if [[ -f "$uploads_file" ]]; then rm -f "$uploads_file"; fi
}
trap cleanup_partial EXIT

echo "Дамп БД → $db_file"
compose exec -T postgres sh -c 'pg_dump --clean --if-exists --no-owner -U "$POSTGRES_USER" -d "$POSTGRES_DB"' | gzip > "$db_file"

echo "Архив загрузок → $uploads_file"
compose exec -T api tar -czf - -C /app/storage/uploads . > "$uploads_file"

# Оба файла записаны успешно — снимаем очистку, чтобы не удалить их при дальнейших ошибках.
trap - EXIT

echo "Удаление копий старше $BACKUP_KEEP_DAYS дней из $BACKUP_DIR"
find "$BACKUP_DIR" -type f -name 'db-*.sql.gz' -mtime +"$BACKUP_KEEP_DAYS" -delete
find "$BACKUP_DIR" -type f -name 'uploads-*.tgz' -mtime +"$BACKUP_KEEP_DAYS" -delete

echo "Готово:"
echo "  $db_file"
echo "  $uploads_file"
