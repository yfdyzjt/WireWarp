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
 echo Ordinary worlds reuse macha.exe; JunctionGate exports are prepared and built if needed.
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
