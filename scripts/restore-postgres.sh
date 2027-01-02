#!/bin/sh
# Replaces the databases of a Compose stack with a backup made by backup-postgres.sh:
#   sh scripts/restore-postgres.sh <backup directory> --yes
# The site is down while it runs. Nothing is replaced unless the whole backup can be read.
set -eu

backup="${1:-}"
databases="auth post media notification jobs"
if [ -z "${backup}" ] || [ "${2:-}" != "--yes" ]; then
    echo "Usage: sh scripts/restore-postgres.sh <backup directory> --yes" >&2
    echo "This replaces all current data of the site." >&2
    exit 1
fi
for database in ${databases}; do
    [ -s "${backup}/${database}.dump" ] || { echo "Missing ${backup}/${database}.dump" >&2; exit 1; }
done

sql() {
    docker compose exec -T -e PGOPTIONS=-cclient_min_messages=warning postgres psql -v ON_ERROR_STOP=1 -qAt -U postgres -d postgres -c "$1" </dev/null
}

docker compose up -d --wait postgres
echo "Reading the backup"
for database in ${databases}; do
    sql "DROP DATABASE IF EXISTS ${database}_restore WITH (FORCE)"
    sql "CREATE DATABASE ${database}_restore"
    docker compose exec -T postgres pg_restore -U postgres --exit-on-error -d "${database}_restore" <"${backup}/${database}.dump"
done

echo "Stopping the site"
for service in $(docker compose ps --services --status running); do
    [ "${service}" = postgres ] || docker compose stop "${service}"
done

echo "Replacing the databases"
for database in ${databases} reporting; do
    # A replication slot of the change capture keeps its database from being dropped.
    sql "SELECT pg_drop_replication_slot(slot_name) FROM pg_replication_slots WHERE database = '${database}'" >/dev/null
    sql "DROP DATABASE IF EXISTS ${database} WITH (FORCE)"
    [ "${database}" = reporting ] || sql "ALTER DATABASE ${database}_restore RENAME TO ${database}"
done
docker compose exec -T postgres sh /docker-entrypoint-initdb.d/02-init-reporting-db.sh </dev/null >/dev/null

# Search and reports are copies of the databases. With empty volumes they are filled again at the next start.
project="$(docker inspect --format '{{index .Config.Labels "com.docker.compose.project"}}' "$(docker compose ps -q postgres)")"
docker compose rm -sf cdc-init connect schema-registry kafka elasticsearch-init elasticsearch
for volume in kafkadata elasticsearchdata; do
    docker volume ls -q \
        --filter "label=com.docker.compose.project=${project}" \
        --filter "label=com.docker.compose.volume=${volume}" | xargs -r docker volume rm
done

echo "The databases are restored. Start the release again. Search and reports fill up within some minutes."
