@echo off
setlocal
set "SERVICE=%~1"
if "%SERVICE%"=="" set "SERVICE=all"

if /I "%SERVICE%"=="all" (
  for %%S in (Auth Post Media Notification Jobs) do call "%~f0" %%S || exit /b 1
  exit /b 0
)

set "PROJECT=src\Services\%SERVICE%\%SERVICE%.Infrastructure"
set "STARTUP=src\Services\%SERVICE%\%SERVICE%.Grpc"
if not exist "scripts\sql" mkdir "scripts\sql"
dotnet ef migrations script --idempotent --project "%PROJECT%" --startup-project "%STARTUP%" --context "%SERVICE%DbContext" --output "scripts\sql\%SERVICE%.sql"
exit /b %errorlevel%
