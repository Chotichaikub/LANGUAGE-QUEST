@echo off
rem Language Quest - store an AI / speech provider API key in .NET User Secrets (development only).
rem The key stays on this computer, outside the repository. Never paste keys into appsettings, git or Unity.
title Language Quest - set AI key
cd /d "%~dp0..\server\LanguageQuest.Api"
echo Provider names are the ones the API knows (see docs\Architecture\phase-7-decisions.md).
set /p PROVIDER=Provider name (e.g. Anthropic): 
if "%PROVIDER%"=="" goto :eof
set /p APIKEY=API key (input is shown on screen; close other windows first): 
if "%APIKEY%"=="" goto :eof
dotnet user-secrets set "Ai:Providers:%PROVIDER%:ApiKey" "%APIKEY%"
set APIKEY=
echo.
echo Saved. To use it set Ai:ChatProvider (or SpeechToTextProvider / TextToSpeechProvider) to %PROVIDER%:
echo   dotnet user-secrets set "Ai:ChatProvider" "%PROVIDER%"
echo Then restart the API (scripts\start-api.cmd).
pause
