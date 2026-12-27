@echo off
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -File "%~dp0FollowCodex.ps1" -Mode Enable
if errorlevel 1 pause
