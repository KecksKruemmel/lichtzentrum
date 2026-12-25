@echo off
setlocal enabledelayedexpansion
cd /d "%~dp0"
if not exist bin mkdir bin
set NET=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set WPF=-lib:%NET%\WPF -r:PresentationCore.dll -r:PresentationFramework.dll -r:WindowsBase.dll -r:System.Xaml.dll -r:System.Web.Extensions.dll
set ART=-resource:src\Licht.ps,Licht.ps -resource:src\sprachen.txt,sprachen.txt
for %%f in (src\bild\*.png) do set ART=!ART! -resource:%%f,%%~nxf
%NET%\csc.exe -nologo -codepage:65001 -warn:4 -optimize+ -target:winexe -platform:x64 -win32icon:src\symbol.ico -out:bin\Lichtzentrum.exe %WPF% %ART% src\*.cs || exit /b 1
echo gebaut
