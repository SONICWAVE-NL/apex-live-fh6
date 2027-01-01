@echo off
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist Microsoft.Web.WebView2.Core.dll (
  nuget install Microsoft.Web.WebView2 -Version 1.0.2957.106 -OutputDirectory packages -ExcludeVersion -NonInteractive -Source https://api.nuget.org/v3/index.json
  if errorlevel 1 exit /b 1
  copy /y packages\Microsoft.Web.WebView2\lib\net462\Microsoft.Web.WebView2.Core.dll .
  copy /y packages\Microsoft.Web.WebView2\lib\net462\Microsoft.Web.WebView2.WinForms.dll .
  copy /y packages\Microsoft.Web.WebView2\build\native\x64\WebView2Loader.dll .
)
set "OPTIONS=/platform:x64 /r:System.Web.Extensions.dll /r:Microsoft.Web.WebView2.Core.dll /r:Microsoft.Web.WebView2.WinForms.dll /resource:Tune.html,Tune.html /resource:Cars.tsv,Cars.tsv /resource:FH6-Tuner.html,FH6-Tuner.html"
if /I "%1"=="test" goto test
"%CSC%" /nologo %OPTIONS% /target:winexe /out:ApexLive.exe ApexLive.cs Telemetry.cs Findings.cs Integration.cs AutoTune.cs Grip.cs Checklist.cs Evidence.cs Track.cs Logbook.cs
exit /b %errorlevel%
:test
"%CSC%" /nologo %OPTIONS% /target:exe /out:TestApex.exe ApexLive.cs Telemetry.cs Findings.cs Integration.cs AutoTune.cs Grip.cs Checklist.cs Evidence.cs Track.cs Logbook.cs
if errorlevel 1 exit /b 1
TestApex.exe test
exit /b %errorlevel%









