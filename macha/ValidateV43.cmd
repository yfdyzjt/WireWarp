@echo off
rem SPDX-License-Identifier: GPL-3.0-only
setlocal EnableExtensions DisableDelayedExpansion
set "NOPAUSE="
set "RC=1"
if /i "%~1"=="/nopause" set "NOPAUSE=1"
if not "%~2"=="" goto usage
if not "%~1"=="" if not defined NOPAUSE goto usage
pushd "%~dp0" || goto finish
python tools\validate_targeted_v43.py
set "RC=%errorlevel%"
popd
goto finish
:usage
echo Usage: ValidateV43.cmd [/nopause]
echo Set WWORLD to a closed local .wld path, or enter it at the prompt.
set "RC=2"
:finish
if not defined NOPAUSE pause
exit /b %RC%
