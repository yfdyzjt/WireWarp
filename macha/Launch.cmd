@echo off
rem SPDX-License-Identifier: GPL-3.0-only
setlocal EnableExtensions DisableDelayedExpansion
set "NOPAUSE="
set "RC=1"
if /i "%~1"=="/nopause" set "NOPAUSE=1"
if not "%~2"=="" goto usage
if not "%~1"=="" if not defined NOPAUSE goto usage
pushd "%~dp0" || goto finish
where python >nul 2>&1 || goto missing
 echo Connecting to Terraria. The world must be waiting for WireWarp.
 echo If backend execution is generic or the graph hashes differ, exit and run Setup.cmd again.
 echo If a previous build failed, rerun Setup instead of using the old executable.
python tools\quickstart.py --reuse
set "RC=%errorlevel%"
popd
goto finish
:missing
echo ERROR: Python is required on PATH.
popd
goto finish
:usage
echo Usage: Launch.cmd [/nopause]
set "RC=2"
:finish
if not defined NOPAUSE pause
exit /b %RC%
