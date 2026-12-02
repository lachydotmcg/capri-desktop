@echo off
rem Capri.exe, the native starter: MSVC, static runtime, /Brepro so the same source gives the same bytes.
rem Run only when starter.cpp, starter.rc or starter.manifest change; the build copies assets\starter\Capri.exe as it is,
rem so Capri.exe keeps one hash across her updates and antivirus and firewalls see the same program.
setlocal
set VCVARS=
for /f "usebackq delims=" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set VCVARS=%%i\VC\Auxiliary\Build\vcvars64.bat
if not exist "%VCVARS%" (echo Visual Studio's C++ build tools weren't found. & exit /b 1)
call "%VCVARS%" >nul || exit /b 1
set HERE=%~dp0
set OUT=%HERE%..\..\assets\starter
if not "%~1"=="" set OUT=%~1
set WORK=%TEMP%\capri-starter
if not exist "%WORK%" mkdir "%WORK%"
pushd "%HERE%"
rc /nologo /fo "%WORK%\starter.res" starter.rc || exit /b 1
cl /nologo /O1 /MT /W4 /EHsc /DUNICODE /D_UNICODE /Brepro /Fo"%WORK%\\" starter.cpp /link /Brepro /DEPENDENTLOADFLAG:0x800 /SUBSYSTEM:WINDOWS /MANIFEST:NO /OUT:"%OUT%\Capri.exe" "%WORK%\starter.res" user32.lib ole32.lib || exit /b 1
popd
