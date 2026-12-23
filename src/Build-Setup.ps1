param([switch]$UseExistingLauncher)
$ErrorActionPreference = "Stop"
$srcDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$rootDir = Split-Path -Parent $srcDir
$assetsDir = Join-Path $rootDir "assets"

# 1) Read AppVersion from SocialHub.cs and sync SetupVersion in Setup.cs
$hubText = [IO.File]::ReadAllText((Join-Path $srcDir "SocialHub.cs"), [Text.Encoding]::UTF8)
if ($hubText -match 'AppVersion\s*=\s*"([^"]+)"') { $ver = $Matches[1] } else { throw "AppVersion not found" }
$setupCs = Join-Path $srcDir "Setup.cs"
$setupText = [IO.File]::ReadAllText($setupCs, [Text.Encoding]::UTF8)
$setupText = [regex]::Replace($setupText, 'SetupVersion\s*=\s*"[^"]+"', "SetupVersion = `"$ver`"")
$setupText = [regex]::Replace($setupText, 'AssemblyVersion\("[^"]+"\)', "AssemblyVersion(`"$ver.0`")")
$setupText = [regex]::Replace($setupText, 'AssemblyFileVersion\("[^"]+"\)', "AssemblyFileVersion(`"$ver.0`")")
$setupText = [regex]::Replace($setupText, 'AssemblyInformationalVersion\("[^"]+"\)', "AssemblyInformationalVersion(`"$ver`")")
[IO.File]::WriteAllText($setupCs, $setupText, (New-Object Text.UTF8Encoding($true)))

foreach ($unit in @("Game211.cs","Hub211.cs","Desktop211.cs","Mods211.cs")) {
    if (!(Test-Path (Join-Path $srcDir $unit))) { throw "Missing $unit" }
}
# 2) Build VIsion.exe first
if (!$UseExistingLauncher) {
cmd /c "`"$srcDir\Build.cmd`""
if ($LASTEXITCODE -ne 0) { throw "Launcher build failed ($LASTEXITCODE)" }

}
# 3) Stage clean payload (VIsion.exe + assets + mods + presets + server + src)
$stage = Join-Path $rootDir (".stage-" + [Guid]::NewGuid().ToString("N"))
$zipPath = "$stage.zip"
New-Item -ItemType Directory -Force -Path $stage | Out-Null

Copy-Item -Force (Join-Path $rootDir "VIsion.exe") $stage
foreach ($sub in @("assets", "mods", "presets", "src")) {
    Copy-Item -Recurse -Force (Join-Path $rootDir $sub) (Join-Path $stage $sub) -Exclude "*.bak"
}
# Clean server folder (exe + plugins, no personal DB/config)
$srvDst = Join-Path $stage "server"
New-Item -ItemType Directory -Force -Path $srvDst | Out-Null
Copy-Item -Force (Join-Path $rootDir "server\revived-server.exe") $srvDst
if (Test-Path (Join-Path $rootDir "server\plugins")) {
    Copy-Item -Recurse -Force (Join-Path $rootDir "server\plugins") (Join-Path $srvDst "plugins")
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($stage, $zipPath, [IO.Compression.CompressionLevel]::Optimal, $false)
Write-Output "PAYLOAD ZIP OK: $zipPath ($((Get-Item $zipPath).Length) bytes)"

# 4) Compile VIsion-Setup.exe with embedded payload.zip + GTA VI artwork
$csc = "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$wpf = "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\WPF"
$outExe = Join-Path $rootDir "VIsion-Setup.exe"

& $csc /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ `
    "/win32icon:$assetsDir\gta6.ico" `
    "/out:$outExe" `
    "/r:$wpf\PresentationCore.dll" `
    "/r:$wpf\PresentationFramework.dll" `
    "/r:$wpf\WindowsBase.dll" `
    "/r:System.Xaml.dll" `
    "/r:System.IO.Compression.dll" `
    "/r:System.IO.Compression.FileSystem.dll" `
    "/r:System.Windows.Forms.dll" `
    "/r:Microsoft.CSharp.dll" `
    "/resource:$zipPath,payload.zip" `
    "/resource:$assetsDir\fonts\Bubble.g.resources,VIsion-Setup.g.resources" `
    "/resource:$assetsDir\coast-pair.png,coast-pair.png" `
    "/resource:$assetsDir\revi-icon.png,revi-icon.png" `
    "$setupCs"

if ($LASTEXITCODE -ne 0) { throw "Setup build failed ($LASTEXITCODE)" }
if ([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($stage)) -ne [IO.Path]::GetFullPath($rootDir) -or [IO.Path]::GetFileName($stage) -notmatch '^\.stage-[a-f0-9]{32}$') {throw "Unexpected staging path"}
Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath $zipPath -Force -ErrorAction SilentlyContinue
Write-Output "SETUP BUILD OK: $outExe ($((Get-Item $outExe).Length) bytes, v$ver)"
