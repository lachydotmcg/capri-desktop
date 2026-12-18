@echo off
rem Capri.exe, the pure-managed .NET 4.8 starter: loads CapriCore.dll beside it with zero native CLRCreateInstance stub
rem and a BMP-layer icon so antivirus scanners do not flag loader/packer heuristics.
rem Run only when Starter.cs, starter.ico or starter.manifest change; the build copies assets\starter\Capri.exe as it is.
setlocal
set HERE=%~dp0
set OUT=%HERE%..\..\assets\starter
if not "%~1"=="" set OUT=%~1
if not exist "%OUT%" mkdir "%OUT%"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set DET=
for /f "usebackq delims=" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -property installationPath 2^>nul`) do (
    if exist "%%i\MSBuild\Current\Bin\Roslyn\csc.exe" (
        set "CSC=%%i\MSBuild\Current\Bin\Roslyn\csc.exe"
        set "DET=/deterministic /pathmap:%HERE%=."
    )
)
if not exist "%CSC%" (echo csc.exe wasn't found. & exit /b 1)
set REF=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
pushd "%HERE%"
"%CSC%" /nologo /nostdlib /target:winexe /platform:x64 /optimize+ /utf8output /warn:4 %DET% /win32manifest:starter.manifest /win32icon:starter.ico /r:"%REF%\mscorlib.dll" /r:"%REF%\System.dll" /r:"%REF%\System.Windows.Forms.dll" /out:"%OUT%\Capri.exe" Starter.cs || exit /b 1
popd
