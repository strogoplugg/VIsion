@echo off
setlocal
pushd "%~dp0"
set "FX=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
for %%T in (LiquidSliderV5Tests HeaderTests GlassRun) do (
    "%FX%\csc.exe" /nologo /codepage:65001 /platform:x64 /r:"%FX%\WPF\PresentationCore.dll" /r:"%FX%\WPF\PresentationFramework.dll" /r:"%FX%\WPF\WindowsBase.dll" /r:System.Xaml.dll /r:System.Web.Extensions.dll /r:VIsion.exe /out:%%T.exe tests\%%T.cs
    if errorlevel 1 exit /b 1
    %%T.exe
    if errorlevel 1 exit /b 1
)
popd

