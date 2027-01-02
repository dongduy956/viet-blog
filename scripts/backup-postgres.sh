#!/bin/sh
# Backs up the databases of a running Compose stack. Run it in the deployment directory:
#   sh scripts/backup-postgres.sh [target directory, default ./backups]
# BACKUP_KEEP_DAYS removes older backups after a successful one (default 14, 0 keeps all).
set -eu
umask 077

target="${1:-./backups}"
keep_days="${BACKUP_KEEP_DAYS:-14}"
case "${keep_days}" in *[!0-9]* | '') echo "BACKUP_KEEP_DAYS must be a number" >&2; exit 1 ;; esac

name="$(date -u +%Y%m%dT%H%M%SZ)"
partial="${target}/.partial-${name}"
mkdir -p "${partial}"
trap 'rm -rf "${partial}"' EXIT

# Reporting is not here: it is rebuilt from the other databases.
for database in auth post media notification jobs; do
    docker compose exec -T postgres pg_dump -U postgres -Fc "${database}" </dev/null >"${partial}/${database}.dump"
    # Reads the whole file back, so a cut-off dump is noticed today and not on the day it is needed.
    docker compose exec -T postgres pg_restore -f /dev/null <"${partial}/${database}.dump"
done

mv "${partial}" "${target}/${name}"
echo "Backup written to ${target}/${name}"

if [ "${keep_days}" -gt 0 ]; then
    find "${target}" -mindepth 1 -maxdepth 1 -type d \
        -name '[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]T[0-9][0-9][0-9][0-9][0-9][0-9]Z' \
        -mtime "+${keep_days}" -exec rm -rf {} +
fi
