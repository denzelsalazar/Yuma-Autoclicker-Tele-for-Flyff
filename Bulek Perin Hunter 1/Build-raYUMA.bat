@echo off
setlocal
cd /d "%~dp0"
title raYUMA v1.2 - Offline EXE Builder
cls
echo ================================================
echo       raYUMA v1.2 - CYCLE BILLPOSTER EDITION
echo ================================================
echo.
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo ERROR: Windows .NET Framework C# compiler was not found.
  echo This build uses the compiler included with Windows .NET Framework 4.x.
  echo No .NET 8 SDK is needed.
  echo.
  pause
  exit /b 1
)
if not exist "assets\billposter-background.png" (
  echo ERROR: assets\billposter-background.png is missing.
  pause
  exit /b 1
)
if not exist "publish" mkdir "publish"
if exist "publish\raYUMA.exe" del /q "publish\raYUMA.exe"
echo Compiling raYUMA.exe...
"%CSC%" /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ /out:"publish\raYUMA.exe" /reference:System.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Xml.dll /resource:"assets\billposter-background.png",RaYUMA.BillposterBackground.png Program.cs
if errorlevel 1 (
  echo.
  echo BUILD FAILED. No EXE was created.
  pause
  exit /b 1
)
if not exist "publish\raYUMA.exe" (
  echo BUILD FAILED: compiler returned without creating the EXE.
  pause
  exit /b 1
)
echo.
echo BUILD SUCCESSFUL!
echo EXE: %CD%\publish\raYUMA.exe
echo The Billposter background is embedded inside the EXE.
echo raYUMA runs offline and does not need the .NET 8 SDK or internet.
echo Settings are saved locally beside the EXE.
echo.
pause
