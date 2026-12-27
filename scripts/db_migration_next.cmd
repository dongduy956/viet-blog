@echo off
setlocal
if "%~1"=="" goto usage
if "%~2"=="" goto usage
set "SERVICE=%~1"
set "MIGRATION=%~2"
set "PROJECT=src\Services\%SERVICE%\%SERVICE%.Infrastructure"
set "STARTUP=src\Services\%SERVICE%\%SERVICE%.Grpc"
dotnet ef migrations add "%MIGRATION%" --project "%PROJECT%" --startup-project "%STARTUP%" --context "%SERVICE%DbContext" --output-dir Migrations
exit /b %errorlevel%

:usage
echo Usage: scripts\db_migration_next.cmd ^<Auth^|Post^|Media^|Notification^|Jobs^> ^<MigrationName^>
exit /b 1
