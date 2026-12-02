@echo off
rem Capri-Setup.exe, the native installer that fetches her two files: MSVC, static runtime, /Brepro so the same source gives the same bytes.
rem Run only when setup.cpp, setup.rc or setup.manifest change; the build copies assets\starter\Capri-Setup.exe as it is,
rem so the installer keeps one hash across her releases, as Capri.exe does.
setlocal
set VCVARS=
for /f "usebackq delims=" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set VCVARS=%%i\VC\Auxiliary\Build\vcvars64.bat
if not exist "%VCVARS%" (echo Visual Studio's C++ build tools weren't found. & exit /b 1)
call "%VCVARS%" >nul || exit /b 1
set HERE=%~dp0
set OUT=%HERE%..\..\assets\starter
if not "%~1"=="" set OUT=%~1
set WORK=%TEMP%\capri-setup
if not exist "%WORK%" mkdir "%WORK%"
pushd "%HERE%"
rc /nologo /fo "%WORK%\setup.res" setup.rc || exit /b 1
cl /nologo /O1 /MT /W4 /EHsc /DUNICODE /D_UNICODE /Brepro /Fo"%WORK%\\" setup.cpp /link /Brepro /DEPENDENTLOADFLAG:0x800 /SUBSYSTEM:WINDOWS /MANIFEST:NO /OUT:"%OUT%\Capri-Setup.exe" "%WORK%\setup.res" user32.lib winhttp.lib bcrypt.lib || exit /b 1
popd
