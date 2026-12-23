@echo off
setlocal
pushd "%~dp0"
if not defined FXC set "FXC=fxc.exe"
"%FXC%" /T ps_2_0 /Fo ..\assets\capsule.ps capsule.hlsl || exit /b 1
"%FXC%" /T ps_3_0 /Fo ..\assets\liquid_glass.ps liquid_glass.hlsl || exit /b 1
"%FXC%" /T ps_3_0 /D HD=1 /Fo ..\assets\liquid_slider_hd.ps liquid_slider_capsule.hlsl || exit /b 1
"%FXC%" /T ps_2_0 /Fo ..\assets\liquid_slider_capsule.ps liquid_slider_capsule.hlsl || exit /b 1
popd
