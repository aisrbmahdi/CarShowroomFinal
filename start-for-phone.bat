@echo off
cd /d "%~dp0"
echo Starting CarShowroom for LAN / phone access...
echo On phone open: http://10.172.192.164:5000
echo Keep this window open.
echo.
set ASPNETCORE_ENVIRONMENT=Production
set ASPNETCORE_URLS=http://0.0.0.0:5000
if exist CarShowroom.exe (
  CarShowroom.exe
) else (
  echo CarShowroom.exe not found in this folder.
  pause
)
pause
