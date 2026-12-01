@echo off
rem Capri.exe, the native starter: MSVC, static runtime, /Brepro so the same source gives the same bytes.
rem Run only when starter.cpp, starter.rc or starter.manifest change; the build copies assets\starter\Capri.exe as it is,
rem so Capri.exe keeps one hash across her updates and antivirus and firewalls see the same program.
setlocal
set VCVARS=C:\Program Files\Microsoft Visual Studio\18\Community\VC\Auxiliary\Build\vcvars64.bat
if not exist "%VCVARS%" set VCVARS=C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat
call "%VCVARS%" >nul || exit /b 1
set HERE=%~dp0
set OUT=%HERE%..\..\assets\starter
set WORK=%TEMP%\capri-starter
if not exist "%WORK%" mkdir "%WORK%"
pushd "%HERE%"
rc /nologo /fo "%WORK%\starter.res" starter.rc || exit /b 1
cl /nologo /O1 /MT /W4 /EHsc /DUNICODE /D_UNICODE /Brepro /Fo"%WORK%\\" starter.cpp /link /Brepro /SUBSYSTEM:WINDOWS /MANIFEST:NO /OUT:"%OUT%\Capri.exe" "%WORK%\starter.res" user32.lib ole32.lib || exit /b 1
popd
