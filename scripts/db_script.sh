#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."

service="${1:-all}"
if [[ "${service,,}" == "all" ]]; then
  for item in Auth Post Media Notification Jobs Reporting; do "$0" "$item"; done
  exit 0
fi

project="src/Services/$service/$service.Infrastructure"
startup="src/Services/$service/$service.Grpc"
mkdir -p scripts/sql
dotnet ef migrations script --idempotent --project "$project" --startup-project "$startup" --context "${service}DbContext" --output "scripts/sql/$service.sql"
