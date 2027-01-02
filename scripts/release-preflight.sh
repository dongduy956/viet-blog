#!/bin/sh
# Checks the release settings before any image is built.
# Used by .gitlab-ci.yml and .github/workflows/release.yml.
# Prints deploy=true or deploy=false on stdout. Everything else goes to stderr.
set -eu

: "${APP_VERSION:?Set APP_VERSION to the Git tag}"
: "${PROD_JOBS_REALTIME_URL:?Configure PROD_JOBS_REALTIME_URL in the CI/CD variables}"

case "$APP_VERSION" in
    [.-]* | *[!A-Za-z0-9_.-]*)
        echo "Git tag must also be a valid Docker tag: $APP_VERSION" >&2
        exit 1
        ;;
esac
if [ "${#APP_VERSION}" -gt 128 ]; then
    echo "Git tag exceeds Docker's 128-character tag limit" >&2
    exit 1
fi

if [ -z "${PROD_VPS_HOST:-}" ]; then
    echo "PROD_VPS_HOST is not available to this pipeline: images are published, nothing is deployed." >&2
    echo "If it is configured as a protected variable, protect the tag as well." >&2
    echo "deploy=false"
    exit 0
fi

: "${PROD_VPS_USER:?Configure PROD_VPS_USER in the CI/CD variables}"
: "${PROD_SSH_PRIVATE_KEY:?Configure PROD_SSH_PRIVATE_KEY in the CI/CD variables}"
: "${PROD_SSH_KNOWN_HOSTS:?Configure PROD_SSH_KNOWN_HOSTS in the CI/CD variables}"
echo "deploy=true"
