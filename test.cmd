@echo off
cd /d "%~dp0"
if not exist bin mkdir bin
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe -nologo -codepage:65001 -warn:4 -out:bin\Pruefung.exe -r:System.Web.Extensions.dll -lib:%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF -r:PresentationCore.dll -r:WindowsBase.dll src\Feder.cs src\Hid.cs src\Devices.cs src\Light.cs src\Quellen.cs src\Effekte.cs src\Tasten.cs src\Spiele.cs src\Werte.cs tests\Pruefung.cs || exit /b 1
bin\Pruefung.exe
