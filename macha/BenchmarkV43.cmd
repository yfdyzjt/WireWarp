@echo off
rem SPDX-License-Identifier: GPL-3.0-only
setlocal EnableExtensions DisableDelayedExpansion
set "NOPAUSE="
set "RC=1"
if /i "%~1"=="/nopause" set "NOPAUSE=1"
if not "%~2"=="" goto usage
if not "%~1"=="" if not defined NOPAUSE goto usage
pushd "%~dp0" || goto finish
where python >nul 2>&1 || goto fail
python tools\benchmark_v43.py
set "RC=%errorlevel%"
popd
goto finish
:fail
echo ERROR: Python is required on PATH.
popd
goto finish
:usage
echo Usage: BenchmarkV43.cmd [/nopause]
set "RC=2"
:finish
if not defined NOPAUSE pause
exit /b %RC%
