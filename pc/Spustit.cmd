@echo off
chcp 65001 >nul
title 3D sken
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0instalace.ps1"
if errorlevel 1 goto konec
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0skenuj.ps1" %*
:konec
pause
