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

# Ask over TCP: on a new volume the server answers on its socket while it still creates the databases.
attempt=0
until compose exec -T postgres pg_isready -h 127.0.0.1 -U postgres >/dev/null 2>&1; do
    attempt=$((attempt + 1))
    if [ "${attempt}" -ge 120 ]; then
        echo "PostgreSQL did not become ready" >&2
        exit 1
    fi
    sleep 1
done

compose exec -T postgres sh /docker-entrypoint-initdb.d/02-init-reporting-db.sh

compose up -d --no-build --remove-orphans

container_states() {
    for service in ${app_services}; do
        container_id="$(compose ps -aq "${service}")"
        state="missing"
        if [ -n "${container_id}" ]; then
            state="$(docker inspect --format '{{.State.Status}} restarts={{.RestartCount}}' "${container_id}")"
        fi
        echo "${service} ${state}"
    done
}

# Website, Gateway, Post service and PostgreSQL in one request.
website_answers() {
    compose exec -T client node -e '
        const get = async url => {
            const response = await fetch(url, { signal: AbortSignal.timeout(10000) });
            if (!response.ok) throw new Error(`${url} answered ${response.status}`);
        };
        Promise.all(["/", "/api/posts?limit=1"].map(path => get(`http://127.0.0.1:3000${path}`)))
            .catch(error => { console.error(error.message); process.exit(1); });
    '
}

# A crashing container is "running" for a moment after each restart,
# so nothing may have restarted since the previous look.
echo "Waiting for release ${APP_VERSION} to become healthy"
attempt=0
previous=""
while true; do
    current="$(container_states)"
    if [ "${current}" = "${previous}" ] &&
        ! echo "${current}" | grep -qv ' running ' &&
        website_answers; then
        break
    fi
    attempt=$((attempt + 1))
    if [ "${attempt}" -ge 13 ]; then
        echo "Release ${APP_VERSION} is not healthy:" >&2
        echo "${current}" >&2
        echo "Read the errors on the VPS with: docker logs --tail 50 app-<service>-1" >&2
        exit 1
    fi
    previous="${current}"
    sleep 15
done

compose ps
echo "Release ${APP_VERSION} is healthy"
