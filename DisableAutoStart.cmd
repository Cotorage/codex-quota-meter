@echo off
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -File "%~dp0FollowCodex.ps1" -Mode Disable
if errorlevel 1 pause
