#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."

service="${1:-all}"
if [[ "${service,,}" == "all" ]]; then
  for item in Auth Post Media Notification Jobs Reporting; do "$0" "$item"; done
  exit 0
fi

case "${service,,}" in
  auth) service=Auth ;;
  post) service=Post ;;
  media) service=Media ;;
  notification) service=Notification ;;
  jobs) service=Jobs ;;
  reporting) service=Reporting ;;
  *) echo "Unknown service: $service. Use Auth, Post, Media, Notification, Jobs, Reporting, or all." >&2; exit 1 ;;
esac

project="src/Services/$service/$service.Infrastructure"
startup="src/Services/$service/$service.Grpc"
initial_id=""
if [[ -d "$project/Migrations" ]]; then
  initial_file="$(find "$project/Migrations" -maxdepth 1 -name '*_InitialCreate.cs' -print -quit)"
  if [[ -n "$initial_file" ]]; then initial_id="$(basename "$initial_file" .cs)"; fi
fi
rm -rf "$project/Migrations"
dotnet ef migrations add InitialCreate --project "$project" --startup-project "$startup" --context "${service}DbContext" --output-dir Migrations
if [[ -n "$initial_id" ]]; then
  generated="$(find "$project/Migrations" -maxdepth 1 -name '*_InitialCreate.cs' -print -quit)"
  generated_id="$(basename "$generated" .cs)"
  if [[ "$generated_id" != "$initial_id" ]]; then
    sed -i "s/$generated_id/$initial_id/g" "$project/Migrations/$generated_id.Designer.cs"
    mv "$generated" "$project/Migrations/$initial_id.cs"
    mv "$project/Migrations/$generated_id.Designer.cs" "$project/Migrations/$initial_id.Designer.cs"
  fi
fi
