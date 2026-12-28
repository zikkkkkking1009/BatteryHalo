@echo off
setlocal
cd /d "%~dp0"

set CI_MODE=0
if /I "%~1"=="ci" set CI_MODE=1

if not exist "output" mkdir "output"

set CSC="C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set WPF="C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
set NET="C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
set WM=C:\Windows\System32\WinMetadata
set FAC=C:\Windows\Microsoft.NET\assembly\GAC_MSIL\System.Runtime\v4.0_4.0.0.0__b03f5f7f11d50a3a\System.Runtime.dll

if not exist %CSC% (
    echo [ERROR] .NET Framework 4.x csc.exe not found: %CSC%
    if %CI_MODE%==0 pause
    exit /b 1
)
if not exist "%WM%\Windows.Foundation.winmd" (
    echo [ERROR] Windows WinMetadata not found: %WM%
    if %CI_MODE%==0 pause
    exit /b 1
)

set REFS=/r:%WPF%\PresentationCore.dll /r:%WPF%\PresentationFramework.dll /r:%WPF%\WindowsBase.dll ^
 /r:%NET%\System.Xaml.dll /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
 /r:%NET%\System.Runtime.WindowsRuntime.dll /r:%FAC% ^
 /r:%WM%\Windows.Foundation.winmd /r:%WM%\Windows.Devices.winmd /r:%WM%\Windows.Storage.winmd

echo [1/2] Compiling BatteryHalo...
%CSC% /nologo /target:winexe /optimize+ /warn:4 /platform:anycpu /win32icon:app.ico /out:"output\BatteryHalo.exe" ^
 %REFS% /recurse:src\*.cs

if %errorlevel% neq 0 (
    echo [ERROR] BatteryHalo build failed.
    if %CI_MODE%==0 pause
    exit /b %errorlevel%
)
echo [2/2] Success! Generated: output\BatteryHalo.exe

if not exist "tests\SelfTest.cs" goto done
echo [TEST] Compiling SelfTest...
%CSC% /nologo /target:exe /optimize+ /warn:4 /platform:anycpu /out:"output\SelfTest.exe" ^
 %REFS% ^
 src\Core\*.cs src\Scanning\*.cs src\Glass\GlassProcessor.cs src\Glass\ScreenBackdropCache.cs src\Services\TaskbarHelper.cs src\UI\PopupPlacement.cs tests\SelfTest.cs
if %errorlevel% neq 0 (
    echo [ERROR] SelfTest build failed.
    if %CI_MODE%==0 pause
    exit /b %errorlevel%
)
echo [TEST] Success! Generated: output\SelfTest.exe

:done
if %CI_MODE%==0 pause
exit /b 0
