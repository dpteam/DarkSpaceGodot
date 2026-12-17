@echo off
setlocal enableextensions
rem ============================================================
rem  Dark Space - build-artifacts.cmd
rem  Local Windows x64 artifact build (client + servers) into artifacts\.
rem
rem  Usage:
rem    tools\build-artifacts.cmd
rem    tools\build-artifacts.cmd -SkipTests
rem    tools\build-artifacts.cmd -SkipClient
rem    tools\build-artifacts.cmd -DownloadTemplates
rem ============================================================
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0package-build.ps1" %*
exit /b %errorlevel%
