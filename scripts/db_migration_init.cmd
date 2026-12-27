@echo off
if "%~1"=="" (
  pwsh -NoLogo -NoProfile -File "%~dp0db_migration_init.ps1"
) else (
  pwsh -NoLogo -NoProfile -File "%~dp0db_migration_init.ps1" -Service "%~1"
)
exit /b %errorlevel%
