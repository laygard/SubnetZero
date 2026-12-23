@echo off
rem Starts the server with the settings from server.json. Creates this file the first time.
cd /d "%~dp0"
if not exist server.json subnetzero-server.exe --init server.json
subnetzero-server.exe --config server.json
rem Keeps the window open, so that messages can be read.
pause
