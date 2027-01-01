#!/bin/sh
set -eu

: "${APP_IMAGE_PREFIX:?Set APP_IMAGE_PREFIX}"
: "${APP_VERSION:?Set APP_VERSION}"

compose() {
    docker compose \
        -f docker-compose.yml \
        -f docker-compose.production.yml \
        "$@"
}

app_services="auth-service post-service media-service notification-service jobs-service reporting-service assistant-service gateway client"

compose config --quiet
compose pull ${app_services}
compose up -d postgres

attempt=0
until compose exec -T postgres pg_isready -U postgres >/dev/null 2>&1; do
    attempt=$((attempt + 1))
    if [ "${attempt}" -ge 30 ]; then
        echo "PostgreSQL did not become ready" >&2
        exit 1
    fi
    sleep 1
done

compose exec -T postgres sh /docker-entrypoint-initdb.d/02-init-reporting-db.sh

compose up -d --no-build --remove-orphans
sleep 15

failed=0
for service in ${app_services}; do
    container_id="$(compose ps -q "${service}")"
    status=""
    if [ -n "${container_id}" ]; then
        status="$(docker inspect --format '{{.State.Status}}' "${container_id}" 2>/dev/null || true)"
    fi

    if [ "${status}" != "running" ]; then
        echo "Service ${service} is not running (status: ${status:-missing})" >&2
        failed=1
    fi
done

compose ps
exit "${failed}"

