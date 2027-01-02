$ErrorActionPreference = 'Stop'

$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$avroRoot = Join-Path $root 'src/Contracts/Avro'
$schemaRoot = Join-Path $avroRoot 'Schemas'
$generatedRoot = Join-Path $avroRoot 'Generated'

$schemas = @(
    @('Auth', 'role.avsc'),
    @('Auth', 'user_search.avsc'),
    @('Post', 'post_search.avsc'),
    @('Post', 'comment_search.avsc'),
    @('Post', 'post_view_search.avsc'),
    @('Post', 'category_search.avsc'),
    @('Post', 'tag_search.avsc'),
    @('Post', 'series_search.avsc'),
    @('Post', 'short_link_search.avsc'),
    @('Post', 'short_link_click.avsc'),
    @('Media', 'media_file_search.avsc'),
    @('Notification', 'newsletter_subscription.avsc'),
    @('Notification', 'telegram_subscription.avsc'),
    @('Jobs', 'broadcast_job.avsc')
)

if (Test-Path $generatedRoot) {
    Remove-Item $generatedRoot -Recurse -Force
}

foreach ($schema in $schemas) {
    $group, $file = $schema
    $schemaFile = Join-Path $schemaRoot "$group/$file"
    if (-not (Test-Path $schemaFile)) {
        throw "Missing Avro schema: $schemaFile"
    }

    $output = Join-Path $generatedRoot $group
    New-Item -ItemType Directory -Path $output -Force | Out-Null
    & avrogen -s $schemaFile $output --skip-directories
    if ($LASTEXITCODE -ne 0) {
        throw "Avro generation failed: $schemaFile"
    }
}

# Keep the namespace declared by each schema (for example
# Auth.Infrastructure.Sinks.Avro). Producers and Reporting reference the same
# generated CLR types from Contracts, and SpecificDatumReader keeps the same
# Avro full name on the wire.
