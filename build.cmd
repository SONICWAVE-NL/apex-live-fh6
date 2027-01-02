@echo off
rem build.cmd        compiles ApexLive.exe
rem build.cmd test   compiles and runs the self test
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

rem Release builds use the same number as the GitHub release tag.
set "VERSION=1.0.0.0"
if defined GITHUB_RUN_NUMBER set "VERSION=1.0.%GITHUB_RUN_NUMBER%.0"
>Version.cs echo [assembly: System.Reflection.AssemblyVersion("%VERSION%")]

set "REFERENCES=/r:System.Web.Extensions.dll /r:Microsoft.Web.WebView2.Core.dll /r:Microsoft.Web.WebView2.WinForms.dll"
set "RESOURCES=/resource:web\Tune.html,Tune.html /resource:web\FH6-Tuner.html,FH6-Tuner.html /resource:data\Cars.tsv,Cars.tsv"
set "SOURCES=Version.cs src\AssemblyInfo.cs src\Apex.cs /recurse:src\Telemetry\*.cs /recurse:src\Tuning\*.cs /recurse:src\Garage\*.cs /recurse:src\Dashboard\*.cs"
set "OPTIONS=/nologo /platform:x64 %REFERENCES% %RESOURCES%"

if /I "%1"=="test" goto test
"%CSC%" %OPTIONS% /target:winexe /out:ApexLive.exe src\Program.cs %SOURCES%
exit /b %errorlevel%

:test
"%CSC%" %OPTIONS% /target:exe /out:TestApex.exe tests\*.cs %SOURCES%
if errorlevel 1 exit /b 1
TestApex.exe
exit /b %errorlevel%
