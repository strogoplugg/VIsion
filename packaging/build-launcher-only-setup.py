from pathlib import Path
from zipfile import ZipFile,ZIP_DEFLATED
import io,sys,os,tempfile,subprocess
paths=['VIsion.exe', 'assets/capsule.ps', 'assets/coast-pair.png', 'assets/fonts/Bubble.g.resources', 'assets/fonts/FlightRound-Bold.ttf', 'assets/fonts/FlightRound-Regular.ttf', 'assets/fonts/GTA-Russian.ttf', 'assets/fonts/Nunito-OFL.txt', 'assets/fonts/OFL.txt', 'assets/fonts/RubikBubbles-Regular.ttf', 'assets/glass/desert.jpg', 'assets/glass/hills.jpg', 'assets/glass/peaks.jpg', 'assets/glass/wave.jpg', 'assets/gta6.ico', 'assets/gta6_bg.jpg', 'assets/gta6_hero.jpg', 'assets/gta6_logo.jpg', 'assets/icons/account.svg', 'assets/icons/browser.svg', 'assets/icons/checklist.svg', 'assets/icons/connect.svg', 'assets/icons/console.svg', 'assets/icons/friend-add.svg', 'assets/icons/friends.svg', 'assets/icons/host.svg', 'assets/icons/inbox.svg', 'assets/icons/installed.svg', 'assets/icons/mods.svg', 'assets/icons/outgoing.svg', 'assets/icons/play.svg', 'assets/icons/radar.svg', 'assets/icons/recent.svg', 'assets/icons/settings.svg', 'assets/icons/split.svg', 'assets/liquid_glass.ps', 'assets/liquid_slider_capsule.ps', 'assets/liquid_slider_hd.ps', 'assets/revi-icon.png', 'assets/revi-icon.svg', 'assets/setup-icon.ico', 'assets/setup-icon.png', 'assets/setup-icon.svg', 'assets/tabs/mod_hollyplugg_bg.jpg', 'assets/tabs/tab_account.jpg', 'assets/tabs/tab_friends.jpg', 'assets/tabs/tab_host.jpg', 'assets/tabs/tab_mods.jpg', 'assets/tabs/tab_monitor.jpg', 'assets/tabs/tab_settings.jpg', 'assets/tabs/tab_split.jpg', 'assets/vice-sunset.jpg', 'assets/vision_core.dll', 'presets/locations.tsv', 'src/Build-Setup.ps1', 'src/Build.cmd', 'src/CoopTailscale.cs', 'src/Desktop211.cs', 'src/Features.cs', 'src/Game211.cs', 'src/GlassScene.cs', 'src/Hub211.cs', 'src/I18n.cs', 'src/Launcher.cs', 'src/LiquidGlass.cs', 'src/LiquidSliderV5.cs', 'src/Mods211.cs', 'src/MonitorServices.cs', 'src/MonitorUi.cs', 'src/NewYearTheme.cs', 'src/PingOverlay.cs', 'src/Publish-Release.ps1', 'src/RustCore.cs', 'src/Setup.cs', 'src/Shaders.cmd', 'src/SocialHub.cs', 'src/V310Services.cs', 'src/V310UiPanels.cs', 'src/capsule.hlsl', 'src/liquid_glass.hlsl', 'src/liquid_slider_capsule.hlsl']
def build(root,dst):
    from pathlib import Path
    src=Path(root).resolve(); dst=Path(dst).resolve()
    if dst.exists():raise SystemExit('Output exists; refusing to overwrite it')
    if not all((src/k).is_file() for k in paths):raise SystemExit('Missing required build inputs; run src/Build.cmd in your checkout first')
    if 'not bundled in this edition' not in (src/'src/Setup.cs').read_text('utf-8-sig'):raise SystemExit('Use the matching launcher-only Setup.cs from the repository overlay')
    fx=Path(os.environ['SystemRoot'])/'Microsoft.NET/Framework64/v4.0.30319'
    wpf=fx/'WPF'
    with tempfile.TemporaryDirectory(prefix='vision-clean-payload-') as t:
        pp=Path(t)/'payload.zip'
        with ZipFile(pp,'x',ZIP_DEFLATED,compresslevel=9) as z:
            for k in paths:z.write(src/k,k)
        c=[str(fx/'csc.exe'),'/nologo','/codepage:65001','/target:winexe','/platform:x64','/optimize+', '/win32icon:'+str(src/'assets/gta6.ico'),'/out:'+str(dst)]
        for name in ['PresentationCore','PresentationFramework','WindowsBase']:c.append('/r:'+str(wpf/(name+'.dll')))
        for name in ['System.Xaml','System.IO.Compression','System.IO.Compression.FileSystem','System.Windows.Forms','Microsoft.CSharp']:c.append('/r:'+name+'.dll')
        for f,n in [(pp,'payload.zip'),(src/'assets/fonts/Bubble.g.resources','VIsion-Setup.g.resources'),(src/'assets/coast-pair.png','coast-pair.png'),(src/'assets/revi-icon.png','revi-icon.png')]:
            c.append('/resource:'+str(f)+','+n)
        c.append(str(src/'src/Setup.cs'))
        subprocess.run(c,cwd=src,check=True)
if __name__=='__main__':
    if len(sys.argv)!=3:raise SystemExit('Usage: python build-launcher-only-setup.py <checkout> <new-absolute-path-to-setup.exe>')
    build(Path(sys.argv[1]),Path(sys.argv[2]))
