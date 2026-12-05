@echo off
setlocal
cd /d "%~dp0"
title FPS Boost Pro - Make release
echo ============================================
echo  Making the release: one exe, nothing else
echo ============================================
echo.

where dotnet >nul 2>nul
if errorlevel 1 goto nosdk

if exist _rel rmdir /s /q _rel
dotnet publish -c Release -o _rel
if errorlevel 1 goto failed
if not exist "_rel\FpsBoostPro.exe" goto failed

if exist release rmdir /s /q release
mkdir release
copy /y "_rel\FpsBoostPro.exe" "release\FpsBoostPro.exe" >nul
if errorlevel 1 goto failed
rmdir /s /q _rel
if exist bin rmdir /s /q bin
if exist obj rmdir /s /q obj

rem Optional: sign the exe. Set these two variables first if you own a code-signing certificate:
rem   set SIGN_PFX=C:\path\to\your-certificate.pfx
rem   set SIGN_PASS=your-password
rem Needs signtool.exe from the Windows SDK on your PATH.
if not defined SIGN_PFX goto hash
echo Signing the exe...
signtool sign /f "%SIGN_PFX%" /p "%SIGN_PASS%" /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 "release\FpsBoostPro.exe"
if errorlevel 1 goto signfailed

:hash
rem Hash is made AFTER signing so it matches the exact file you hand out.
certutil -hashfile "release\FpsBoostPro.exe" SHA256 > release-hash.txt
echo.
echo ============================================
echo  DONE.
echo  Give people ONLY the file in the "release" folder: FpsBoostPro.exe
echo  Send them the SHA-256 from release-hash.txt (it stays here, not in release).
echo  Keep this whole project folder private.
echo ============================================
echo.
type release-hash.txt
echo.
pause
exit /b 0

:nosdk
echo The .NET 8 SDK is not installed. Run build.bat once, it installs it.
pause
exit /b 1

:signfailed
echo.
echo Signing failed. Check SIGN_PFX, SIGN_PASS and that signtool.exe is installed.
pause
exit /b 1

:failed
echo.
echo BUILD FAILED. Copy the error lines above and send them back.
pause
exit /b 1
