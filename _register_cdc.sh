#!/bin/sh
set -eu

CONNECT_URL="${CONNECT_URL:-http://connect:8083}"
REGISTRY_URL="${REGISTRY_URL:-http://schema-registry:8080}"
CONNECTOR_NAME="${CONNECTOR_NAME:-auth-cdc}"
POSTGRES_PASSWORD="${POSTGRES_PASSWORD:?Set POSTGRES_PASSWORD}"

if [ -n "$(printf '%s' "${POSTGRES_PASSWORD}" | LC_ALL=C tr -d '\040-\176')" ]; then
    echo "POSTGRES_PASSWORD must not contain control characters" >&2
    exit 1
fi

POSTGRES_PASSWORD_JSON="$(printf '%s' "${POSTGRES_PASSWORD}" | sed 's/\\/\\\\/g; s/"/\\"/g')"

until curl --fail --silent "${CONNECT_URL}/connector-plugins" >/dev/null; do
    echo "Waiting for Kafka Connect at ${CONNECT_URL}..."
    sleep 3
done

# A connector that cannot reach the registry fails for good, and then search and reports stay empty.
until curl --fail --silent "${REGISTRY_URL}/apis/registry/v3/system/info" >/dev/null; do
    echo "Waiting for the schema registry at ${REGISTRY_URL}..."
    sleep 3
done

curl --fail --silent --show-error \
    -X PUT \
    -H 'Content-Type: application/json' \
    "${CONNECT_URL}/connectors/${CONNECTOR_NAME}/config" \
    --data @- <<JSON
{
  "connector.class": "io.debezium.connector.postgresql.PostgresConnector",
  "tasks.max": "1",
  "database.hostname": "postgres",
  "database.port": "5432",
  "database.user": "postgres",
  "database.password": "${POSTGRES_PASSWORD_JSON}",
  "database.dbname": "auth",
  "topic.prefix": "cdc.auth",
  "plugin.name": "pgoutput",
  "slot.name": "auth_cdc",
  "publication.name": "auth_cdc_publication",
  "publication.autocreate.mode": "filtered",
    "table.include.list": "public.users,public.user_roles,public.roles,public.user_follows",
  "snapshot.mode": "initial",
  "tombstones.on.delete": "false",
  "schema.history.internal.kafka.bootstrap.servers": "kafka:29092",
  "schema.history.internal.kafka.topic": "schema-history.auth"
}
JSON

echo
echo "CDC connector ${CONNECTOR_NAME} registered successfully."

curl --fail --silent --show-error -X PUT -H 'Content-Type: application/json' \
    "${CONNECT_URL}/connectors/post-cdc/config" --data @- <<JSON
{
  "connector.class": "io.debezium.connector.postgresql.PostgresConnector",
  "tasks.max": "1",
  "database.hostname": "postgres",
  "database.port": "5432",
  "database.user": "postgres",
  "database.password": "${POSTGRES_PASSWORD_JSON}",
  "database.dbname": "post",
  "topic.prefix": "cdc.post",
  "plugin.name": "pgoutput",
  "slot.name": "post_cdc",
  "publication.name": "post_cdc_publication",
  "publication.autocreate.mode": "filtered",
  "table.include.list": "public.posts,public.categories,public.tags,public.post_tags,public.series,public.post_series,public.saved_posts,public.post_views,public.comments,public.short_links,public.short_link_clicks",
  "column.exclude.list": "public.short_links.password_hash",
  "snapshot.mode": "initial",
  "tombstones.on.delete": "false",
  "schema.history.internal.kafka.bootstrap.servers": "kafka:29092",
  "schema.history.internal.kafka.topic": "schema-history.post"
}
JSON

echo "CDC connector post-cdc registered successfully."

curl --fail --silent --show-error -X PUT -H 'Content-Type: application/json' \
    "${CONNECT_URL}/connectors/media-cdc/config" --data @- <<JSON
{
  "connector.class": "io.debezium.connector.postgresql.PostgresConnector",
  "tasks.max": "1",
  "database.hostname": "postgres",
  "database.port": "5432",
  "database.user": "postgres",
  "database.password": "${POSTGRES_PASSWORD_JSON}",
  "database.dbname": "media",
  "topic.prefix": "cdc.media",
  "plugin.name": "pgoutput",
  "slot.name": "media_cdc",
  "publication.name": "media_cdc_publication",
  "publication.autocreate.mode": "filtered",
  "table.include.list": "public.media_files",
  "snapshot.mode": "initial",
  "tombstones.on.delete": "false",
  "schema.history.internal.kafka.bootstrap.servers": "kafka:29092",
  "schema.history.internal.kafka.topic": "schema-history.media"
}
JSON

echo "CDC connector media-cdc registered successfully."

curl --fail --silent --show-error -X PUT -H 'Content-Type: application/json' \
    "${CONNECT_URL}/connectors/notification-cdc/config" --data @- <<JSON
{
  "connector.class": "io.debezium.connector.postgresql.PostgresConnector",
  "tasks.max": "1",
  "database.hostname": "postgres",
  "database.port": "5432",
  "database.user": "postgres",
  "database.password": "${POSTGRES_PASSWORD_JSON}",
  "database.dbname": "notification",
  "topic.prefix": "cdc.notification",
  "plugin.name": "pgoutput",
  "slot.name": "notification_cdc",
  "publication.name": "notification_cdc_publication",
  "publication.autocreate.mode": "filtered",
  "table.include.list": "public.newsletter_subscriptions,public.telegram_subscriptions",
  "snapshot.mode": "initial",
  "tombstones.on.delete": "false",
  "schema.history.internal.kafka.bootstrap.servers": "kafka:29092",
  "schema.history.internal.kafka.topic": "schema-history.notification"
}
JSON

echo "CDC connector notification-cdc registered successfully."

curl --fail --silent --show-error -X PUT -H 'Content-Type: application/json' \
    "${CONNECT_URL}/connectors/jobs-cdc/config" --data @- <<JSON
{
  "connector.class": "io.debezium.connector.postgresql.PostgresConnector",
  "tasks.max": "1",
  "database.hostname": "postgres",
  "database.port": "5432",
  "database.user": "postgres",
  "database.password": "${POSTGRES_PASSWORD_JSON}",
  "database.dbname": "jobs",
  "topic.prefix": "cdc.jobs",
  "plugin.name": "pgoutput",
  "slot.name": "jobs_cdc",
  "publication.name": "jobs_cdc_publication",
  "publication.autocreate.mode": "filtered",
  "table.include.list": "public.jobs",
  "snapshot.mode": "initial",
  "tombstones.on.delete": "false",
  "schema.history.internal.kafka.bootstrap.servers": "kafka:29092",
  "schema.history.internal.kafka.topic": "schema-history.jobs"
}
JSON

echo "CDC connector jobs-cdc registered successfully."

# Reporting does not need a Debezium connector of its own. It mirrors the
# enriched Auth/Post/Media/Notification/Jobs topics produced from these CDC
# sources, so registering reporting-cdc would duplicate the data path.
