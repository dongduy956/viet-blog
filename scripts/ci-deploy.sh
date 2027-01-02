#!/bin/sh
# Copies the release files to the VPS over SSH and starts the rollout there.
# Used by .gitlab-ci.yml and .github/workflows/release.yml.
set -eu

: "${APP_IMAGE_PREFIX:?Set APP_IMAGE_PREFIX}"
: "${APP_VERSION:?Set APP_VERSION}"
: "${REGISTRY:?Set REGISTRY}"
: "${REGISTRY_USER:?Set REGISTRY_USER}"
: "${REGISTRY_PASSWORD:?Set REGISTRY_PASSWORD}"
: "${PROD_VPS_HOST:?Configure PROD_VPS_HOST in the CI/CD variables}"
: "${PROD_VPS_USER:?Configure PROD_VPS_USER in the CI/CD variables}"
: "${PROD_SSH_PRIVATE_KEY:?Configure PROD_SSH_PRIVATE_KEY in the CI/CD variables}"
: "${PROD_SSH_KNOWN_HOSTS:?Configure PROD_SSH_KNOWN_HOSTS in the CI/CD variables}"
deploy_path="${PROD_DEPLOY_PATH:-/opt/blogs}"

work_dir="$(mktemp -d)"
trap 'rm -rf "$work_dir"' EXIT

# A GitLab file variable holds a path, a GitHub secret holds the value itself.
write_secret() {
    if [ -f "$1" ]; then
        tr -d '\r' < "$1" > "$2"
    else
        printf '%s\n' "$1" | tr -d '\r' > "$2"
    fi
    chmod 600 "$2"
}

write_secret "$PROD_SSH_PRIVATE_KEY" "$work_dir/id_deploy"
write_secret "$PROD_SSH_KNOWN_HOSTS" "$work_dir/known_hosts"
cat > "$work_dir/config" <<EOF
Host production
    HostName $PROD_VPS_HOST
    User $PROD_VPS_USER
    Port ${PROD_VPS_PORT:-22}
    IdentityFile $work_dir/id_deploy
    IdentitiesOnly yes
    UserKnownHostsFile $work_dir/known_hosts
    StrictHostKeyChecking yes
    BatchMode yes
    ConnectTimeout 20
    ServerAliveInterval 30
EOF

on_vps() {
    ssh -F "$work_dir/config" production "$1"
}

tar -czf "$work_dir/release.tar.gz" \
    docker-compose.yml \
    docker-compose.production.yml \
    docker-compose.observability.yml \
    .env.example \
    DEPLOYMENT.md \
    final_microservice.sql \
    _init_db.sh \
    _init_reporting_db.sh \
    _register_cdc.sh \
    _init_elasticsearch.sh \
    observability \
    scripts/deploy-production.sh \
    scripts/backup-postgres.sh \
    scripts/restore-postgres.sh

on_vps "mkdir -p '$deploy_path' && tar -xzf - -C '$deploy_path'" < "$work_dir/release.tar.gz"
printf '%s' "$REGISTRY_PASSWORD" |
    on_vps "docker login '$REGISTRY' --username '$REGISTRY_USER' --password-stdin"
on_vps "cd '$deploy_path' && APP_IMAGE_PREFIX='$APP_IMAGE_PREFIX' APP_VERSION='$APP_VERSION' sh scripts/deploy-production.sh"
