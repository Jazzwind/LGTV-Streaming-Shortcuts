@echo off
setlocal
set "root=%ProgramFiles%"
if defined ProgramW6432 set "root=%ProgramW6432%"
set "app=%root%\LGTV Companion\LGTV Companion.exe"
if not exist "%app%" (
    echo LGTV Companion.exe was not found in the default installation folder.
    echo For a custom installation, see Create-Shortcuts.ps1 in the README.
    pause
    exit /b 1
)
start "" "%app%" -screenoff Device1
