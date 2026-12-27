#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."

if [[ $# -ne 2 ]]; then
  echo "Usage: scripts/db_migration_next.sh <Auth|Post|Media|Notification|Jobs|Reporting> <MigrationName>" >&2
  exit 1
fi

service="$1"
migration="$2"
project="src/Services/$service/$service.Infrastructure"
startup="src/Services/$service/$service.Grpc"
dotnet ef migrations add "$migration" --project "$project" --startup-project "$startup" --context "${service}DbContext" --output-dir Migrations
