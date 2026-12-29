@echo off
if exist "%~dp0ready\install.ps1" (
  powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0ready\install.ps1"
  exit /b
)
rem only this file was downloaded: get the rest from GitHub
echo Downloading Angler Shop...
powershell -NoProfile -ExecutionPolicy Bypass -Command "$ErrorActionPreference='Stop'; [Net.ServicePointManager]::SecurityProtocol='Tls12'; $ProgressPreference='SilentlyContinue'; $d=Join-Path $env:TEMP 'AnglerShop-install'; New-Item -ItemType Directory -Force $d | Out-Null; foreach($f in 'install.ps1','version.txt','AnglerShop.tmod'){ Invoke-WebRequest -UseBasicParsing ('https://raw.githubusercontent.com/mykytacore16/AnglerShop/main/ready/'+$f) -OutFile (Join-Path $d $f) }; & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $d 'install.ps1')"
if errorlevel 1 pause
