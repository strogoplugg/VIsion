param(
    [string]$Repo = "strogoplugg/VIsion",
    [string]$Tag = "VIsion",
    [string]$ReleaseNotes = ""
)

$ErrorActionPreference = "Stop"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$srcDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$rootDir = Split-Path -Parent $srcDir
$setupExe = Join-Path $rootDir "VIsion-Setup.exe"
$hubCs = Join-Path $srcDir "SocialHub.cs"

# Always rebuild launcher + full setup installer before publishing
& (Join-Path $srcDir "Build-Setup.ps1")

if (-not (Test-Path $setupExe)) { throw "Setup exe not found: $setupExe" }

$hubText = Get-Content $hubCs -Raw
if ($hubText -match 'AppVersion\s*=\s*"([^"]+)"') { $version = $Matches[1] } else { throw "Could not parse AppVersion" }

$tokenFile = Join-Path $env:APPDATA "ReVIved-Radmin\.github-token"
$token = $env:GITHUB_TOKEN
if ([string]::IsNullOrWhiteSpace($token) -and (Test-Path $tokenFile)) {
    $token = (Get-Content $tokenFile -Raw).Trim()
}
if ([string]::IsNullOrWhiteSpace($token)) {
    throw "GitHub token not found in GITHUB_TOKEN or $tokenFile"
}

$headers = @{
    "Authorization"        = "Bearer $token"
    "Accept"               = "application/vnd.github+json"
    "X-GitHub-Api-Version" = "2022-11-28"
    "User-Agent"           = "VIsion-Launcher-Publisher"
}

$relUrl = "https://api.github.com/repos/$Repo/releases/tags/$Tag"
$rel = $null
try {
    $rel = Invoke-RestMethod -Uri $relUrl -Headers $headers -Method Get
} catch {
    $rel = $null
}

if ($null -eq $rel) {
    $createObj = @{
        tag_name   = $Tag
        name       = "VIsion v$version"
        body       = if ([string]::IsNullOrWhiteSpace($ReleaseNotes)) { "Актуальный релиз **VIsion (v$version)** — GTA VI Multiplayer / Co-op Launcher." } else { $ReleaseNotes }
        draft      = $false
        prerelease = $false
    }
    $createBody = $createObj | ConvertTo-Json -Compress
    $rel = Invoke-RestMethod -Uri "https://api.github.com/repos/$Repo/releases" -Headers $headers -Method Post -ContentType "application/json; charset=utf-8" -Body ([Text.Encoding]::UTF8.GetBytes($createBody))
} else {
    $relId = $rel.id
    $patchObj = @{ name = "VIsion v$version" }
    if (-not [string]::IsNullOrWhiteSpace($ReleaseNotes)) { $patchObj["body"] = $ReleaseNotes }
    $patchBody = $patchObj | ConvertTo-Json -Compress
    $rel = Invoke-RestMethod -Uri "https://api.github.com/repos/$Repo/releases/$relId" -Headers $headers -Method Patch -ContentType "application/json; charset=utf-8" -Body ([Text.Encoding]::UTF8.GetBytes($patchBody))
}

$relId = $rel.id

# Remove any old exe assets so the release cleanly offers VIsion-Setup.exe
foreach ($a in $rel.assets) {
    if ($a.name -eq "VIsion-Setup.exe" -or $a.name -eq "VIsion.exe" -or $a.name -eq "ReVIved-Radmin-Setup.exe" -or $a.name -eq "ReVIved-Radmin-Launcher.exe") {
        Write-Output "Removing old asset $($a.name) (id=$($a.id))..."
        Invoke-RestMethod -Uri "https://api.github.com/repos/$Repo/releases/assets/$($a.id)" -Headers $headers -Method Delete | Out-Null
    }
}

$assetName = "VIsion-Setup.exe"
$uploadUrl = "https://uploads.github.com/repos/$Repo/releases/$relId/assets?name=$([Uri]::EscapeDataString($assetName))"
$bytes = [IO.File]::ReadAllBytes($setupExe)
Write-Output "Uploading $assetName ($($bytes.Length) bytes) to release $Tag (v$version)..."
$uploaded = Invoke-RestMethod -Uri $uploadUrl -Headers $headers -Method Post -ContentType "application/octet-stream" -Body $bytes

Write-Output "PUBLISHED OK: v$version -> $($uploaded.browser_download_url) ($($uploaded.size) bytes)"
