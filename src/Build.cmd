@echo off
setlocal
set "SRC=%~dp0"
set "OUT=%~dp0..\VIsion.exe"
set "ASSETS=%~dp0..\assets"
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "WPF=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\WPF"

if not exist "%CSC%" (
    echo ERROR: csc.exe not found at %CSC%
    exit /b 1
)

"%CSC%" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ ^
    /win32icon:"%ASSETS%\gta6.ico" ^
    /out:"%OUT%" ^
    /r:"%WPF%\PresentationCore.dll" ^
    /r:"%WPF%\PresentationFramework.dll" ^
    /r:"%WPF%\WindowsBase.dll" ^
    /r:System.Xaml.dll ^
    /r:System.Web.Extensions.dll ^
    /r:System.Net.Http.dll ^
    /r:System.Windows.Forms.dll ^
    /r:System.Drawing.dll ^
    /r:System.IO.Compression.dll ^
    /r:System.IO.Compression.FileSystem.dll ^
    /resource:"%ASSETS%\capsule.ps",capsule.ps ^
    /resource:"%ASSETS%\liquid_glass.ps",liquid_glass.ps ^
    /resource:"%ASSETS%\liquid_slider_hd.ps",liquid_slider_hd.ps ^
    /resource:"%ASSETS%\liquid_slider_capsule.ps",liquid_slider_capsule.ps ^
    /resource:"%ASSETS%\vision_core.dll",vision_core.dll ^
    /resource:"%ASSETS%\fonts\Bubble.g.resources",VIsion.g.resources ^
    /resource:"%ASSETS%\coast-pair.png",coast-pair.png ^
    /resource:"%ASSETS%\vice-sunset.jpg",vice-sunset.jpg ^
    /resource:"%ASSETS%\gta6_hero.jpg",gta6_hero.jpg ^
    /resource:"%ASSETS%\brand\brand-0.ico",brand-0.ico ^
    /resource:"%ASSETS%\brand\brand-1.ico",brand-1.ico ^
    /resource:"%ASSETS%\brand\brand-2.ico",brand-2.ico ^
    /resource:"%ASSETS%\brand\brand-3.ico",brand-3.ico ^
    /resource:"%ASSETS%\brand\brand-4.ico",brand-4.ico ^
    /resource:"%ASSETS%\brand\brand-5.ico",brand-5.ico ^
    /resource:"%ASSETS%\brand\brand-6.ico",brand-6.ico ^
    /resource:"%ASSETS%\brand\brand-7.ico",brand-7.ico ^
    /resource:"%ASSETS%\brand\brand-8.ico",brand-8.ico ^
    /resource:"%ASSETS%\brand\brand-9.ico",brand-9.ico ^
    /resource:"%ASSETS%\revi-icon.png",revi-icon.png ^
    /resource:"%ASSETS%\gta6_bg.jpg",gta6_bg.jpg ^
    /resource:"%ASSETS%\tabs\tab_host.jpg",tab_host.jpg ^
    /resource:"%ASSETS%\tabs\tab_mods.jpg",tab_mods.jpg ^
    /resource:"%ASSETS%\tabs\tab_friends.jpg",tab_friends.jpg ^
    /resource:"%ASSETS%\tabs\tab_settings.jpg",tab_settings.jpg ^
    /resource:"%ASSETS%\tabs\tab_monitor.jpg",tab_monitor.jpg ^
    /resource:"%ASSETS%\tabs\tab_account.jpg",tab_account.jpg ^
    /resource:"%ASSETS%\tabs\mod_hollyplugg_bg.jpg",mod_hollyplugg_bg.jpg ^
    "%SRC%Game211.cs" "%SRC%Hub211.cs" "%SRC%Desktop211.cs" "%SRC%Mods211.cs" "%SRC%NewYearTheme.cs" "%SRC%CoopTailscale.cs" ^
    "%SRC%I18n.cs" "%SRC%SocialHub.cs" "%SRC%PingOverlay.cs" "%SRC%Features.cs" "%SRC%RustCore.cs" "%SRC%GlassScene.cs" "%SRC%LiquidGlass.cs" "%SRC%LiquidSliderV5.cs" "%SRC%V310Services.cs" "%SRC%V310UiPanels.cs" "%SRC%MonitorServices.cs" "%SRC%MonitorUi.cs" "%SRC%LaunchFeedback.cs" "%SRC%OnboardingTutorial.cs" "%SRC%Launcher.cs"

if errorlevel 1 (
    echo BUILD FAILED
    exit /b 1
)
echo BUILD OK: %OUT%
endlocal
