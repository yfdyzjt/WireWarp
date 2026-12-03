@echo off
setlocal
cd /d "%~dp0"
set "pauseflag=1"
set "session="
if /i "%~1"=="/nopause" (set "pauseflag=0" & shift)
if not "%~1"=="" (set "session=%~1" & shift)
if /i "%~1"=="/nopause" set "pauseflag=0"
if not defined session set /p "session=Drag the benchmark SESSION FOLDER here: "
set "session=%session:"=%"
if not defined session (echo No session supplied. & set "rc=1" & goto done)
where python >nul 2>&1
if errorlevel 1 (echo Python not found on PATH. & set "rc=1" & goto done)
python tools\summarize.py "%session%"
set "rc=%errorlevel%"
:done
if "%pauseflag%"=="1" pause
exit /b %rc%
