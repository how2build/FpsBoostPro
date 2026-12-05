@echo off
setlocal
cd /d "%~dp0"
title FPS Boost Pro - Build
echo ============================================
echo  Building FPS Boost Pro - single file exe
echo ============================================
echo.

where dotnet >nul 2>nul
if errorlevel 1 goto nosdk

if exist dist rmdir /s /q dist
dotnet publish -c Release -o dist
if errorlevel 1 goto failed
if not exist "dist\FpsBoostPro.exe" goto failed

echo.
echo Cleaning up build files...
copy /y "dist\FpsBoostPro.exe" "%~dp0FpsBoostPro.exe" >nul
if errorlevel 1 goto copyfailed
if exist dist rmdir /s /q dist
if exist bin rmdir /s /q bin
if exist obj rmdir /s /q obj

echo.
echo ============================================
echo  DONE. Your app is: FpsBoostPro.exe
echo  It is in this same folder. Double-click it to open.
echo  Windows asks for administrator rights, click Yes.
echo ============================================
echo.
pause
exit /b 0

:nosdk
echo The .NET 8 SDK is not installed. Installing it now with winget. One time only, about 200 MB.
echo.
winget install --id Microsoft.DotNet.SDK.8 -e --accept-package-agreements --accept-source-agreements
echo.
echo If the install finished, CLOSE this window and double-click build.bat again.
echo If winget is missing, install the .NET 8 SDK from https://dotnet.microsoft.com/download/dotnet/8.0 then run this again.
pause
exit /b 1

:copyfailed
echo.
echo Could not copy the exe. Is FpsBoostPro.exe still open? Close it and run build.bat again.
echo The fresh build is still in the dist folder.
pause
exit /b 1

:failed
echo.
echo BUILD FAILED. Copy the error lines above and send them back.
pause
exit /b 1
