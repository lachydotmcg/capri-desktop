@echo off
rem Capri-Setup.exe, the native installer that fetches her two files: MSVC, static runtime, /Brepro so the same source gives the same bytes.
rem Run only when setup.cpp, setup.rc or setup.manifest change; the build copies assets\starter\Capri-Setup.exe as it is,
rem so the installer keeps one hash across her releases, as Capri.exe does.
setlocal
set VCVARS=C:\Program Files\Microsoft Visual Studio\18\Community\VC\Auxiliary\Build\vcvars64.bat
if not exist "%VCVARS%" set VCVARS=C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat
call "%VCVARS%" >nul || exit /b 1
set HERE=%~dp0
set OUT=%HERE%..\..\assets\starter
set WORK=%TEMP%\capri-setup
if not exist "%WORK%" mkdir "%WORK%"
pushd "%HERE%"
rc /nologo /fo "%WORK%\setup.res" setup.rc || exit /b 1
cl /nologo /O1 /MT /W4 /EHsc /DUNICODE /D_UNICODE /Brepro /Fo"%WORK%\\" setup.cpp /link /Brepro /SUBSYSTEM:WINDOWS /MANIFEST:NO /OUT:"%OUT%\Capri-Setup.exe" "%WORK%\setup.res" user32.lib winhttp.lib bcrypt.lib || exit /b 1
popd
