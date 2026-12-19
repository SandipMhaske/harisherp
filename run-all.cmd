@echo off
setlocal
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0deployment\scripts\run-all.ps1" %*
