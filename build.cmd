@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize /target:winexe /platform:x64 /out:GyroCalibrator.exe GyroCalibrator.cs SelfTest.cs
