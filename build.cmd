@echo off
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if /I "%1"=="test" goto test
"%CSC%" /nologo /target:winexe /out:ApexLive.exe ApexLive.cs Telemetry.cs Findings.cs
exit /b %errorlevel%
:test
"%CSC%" /nologo /target:exe /out:TestApex.exe ApexLive.cs Telemetry.cs Findings.cs
if errorlevel 1 exit /b 1
TestApex.exe test
exit /b %errorlevel%


