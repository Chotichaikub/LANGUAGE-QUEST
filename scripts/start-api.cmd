@echo off
rem Language Quest - start the backend API for local development (double-click in File Explorer).
rem In Development the API applies pending database migrations by itself (Database:MigrateOnStartup).
rem Close this window (or press Ctrl+C) to stop the API. Running it again restarts the API.
title Language Quest API
cd /d "%~dp0..\server"
rem Stop an API that is still running (e.g. started earlier from Git Bash) so this works as a restart.
taskkill /IM LanguageQuest.Api.exe /F >nul 2>&1
sqllocaldb start MSSQLLocalDB >nul 2>&1
dotnet run --project LanguageQuest.Api --launch-profile https
echo.
echo The API stopped. Press any key to close this window.
pause >nul
