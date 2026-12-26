@echo off
setlocal
if not exist "%~dp0GardenJournalChecks.exe" (
    echo Extract the offline checks package first.
    exit /b 2
)
echo Garden Journal 2026.12.27.1 - synthetic saves only
"%~dp0GardenJournalChecks.exe"
set "result=%errorlevel%"
if /i not "%~1"=="--batch" pause
exit /b %result%
