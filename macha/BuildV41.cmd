@echo off
setlocal
call "%~dp0BuildV042.cmd" v4.1 %*
exit /b %errorlevel%
