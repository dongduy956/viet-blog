param(
    [ValidateSet('all', 'Auth', 'Post', 'Media', 'Notification', 'Jobs', 'Reporting')]
    [string]$Service = 'all'
)

$ErrorActionPreference = 'Stop'
$repoRoot = [System.IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
$rootPrefix = $repoRoot.TrimEnd([System.IO.Path]::DirectorySeparatorChar) + [System.IO.Path]::DirectorySeparatorChar

function Assert-WorkspacePath([string]$Path) {
    $absolute = [System.IO.Path]::GetFullPath($Path)
    if (!$absolute.StartsWith($rootPrefix, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Path is outside the repository: $absolute"
    }
    return $absolute
}

$services = if ($Service -eq 'all') { @('Auth', 'Post', 'Media', 'Notification', 'Jobs', 'Reporting') } else { @($Service) }
Push-Location $repoRoot
try {
    foreach ($name in $services) {
        $name = @('Auth', 'Post', 'Media', 'Notification', 'Jobs', 'Reporting') | Where-Object { $_ -eq $name } | Select-Object -First 1
        $project = Assert-WorkspacePath (Join-Path $repoRoot "src/Services/$name/$name.Infrastructure")
        $startup = Assert-WorkspacePath (Join-Path $repoRoot "src/Services/$name/$name.Grpc")
        $migrations = Assert-WorkspacePath (Join-Path $project 'Migrations')
        $initialId = $null
        if (Test-Path -LiteralPath $migrations) {
            $directory = Get-Item -LiteralPath $migrations
            if (($directory.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0 -or
                @(Get-ChildItem -LiteralPath $migrations -Recurse -Force |
                    Where-Object { ($_.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0 }).Count -gt 0) {
                throw "Refusing to remove migrations containing reparse points: $migrations"
            }
            $initial = @(Get-ChildItem -LiteralPath $migrations -Filter '*_InitialCreate.cs')
            if ($initial.Count -gt 1) { throw "Multiple initial migrations found for $name" }
            if ($initial.Count -eq 1) { $initialId = $initial[0].BaseName }
            Remove-Item -LiteralPath $migrations -Recurse -Force
        }

        dotnet build $startup --no-restore --disable-build-servers -m:1 -p:UseSharedCompilation=false --verbosity quiet
        if ($LASTEXITCODE -ne 0) { throw "Build failed for $name" }
        dotnet ef migrations add InitialCreate --project $project --startup-project $startup --context "${name}DbContext" --output-dir Migrations --no-build
        if ($LASTEXITCODE -ne 0) { throw "Initial migration generation failed for $name" }

        if ($initialId) {
            if ($initialId -notmatch '^\d{14}_InitialCreate$') { throw "Invalid initial migration ID: $initialId" }
            $generated = Get-ChildItem -LiteralPath $migrations -Filter '*_InitialCreate.cs' | Select-Object -First 1
            if ($generated.BaseName -ne $initialId) {
                $designer = Assert-WorkspacePath (Join-Path $migrations ($generated.BaseName + '.Designer.cs'))
                $contents = [System.IO.File]::ReadAllText($designer).Replace($generated.BaseName, $initialId)
                [System.IO.File]::WriteAllText($designer, $contents, [System.Text.UTF8Encoding]::new($false))
                Move-Item -LiteralPath $generated.FullName -Destination (Assert-WorkspacePath (Join-Path $migrations ($initialId + '.cs')))
                Move-Item -LiteralPath $designer -Destination (Assert-WorkspacePath (Join-Path $migrations ($initialId + '.Designer.cs')))
            }
        }
        Write-Host "Recreated $name InitialCreate without incremental migrations."
    }
}
finally {
    Pop-Location
}
