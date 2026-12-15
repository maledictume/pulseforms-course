@echo off
setlocal
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\start.ps1" -GrafanaOnly %*
if errorlevel 1 (
    echo.
    echo Grafana could not start. Read the error above.
    pause
    exit /b 1
)
exit /b 0
