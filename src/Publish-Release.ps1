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
$launcherExe = Join-Path $rootDir "VIsion.exe"
$manifestPath = Join-Path $rootDir "update-manifest.json"
$hubCs = Join-Path $srcDir "SocialHub.cs"

# Always rebuild launcher + full setup installer before publishing
& (Join-Path $srcDir "Build-Setup.ps1")

if (-not (Test-Path $setupExe)) { throw "Setup exe not found: $setupExe" }
if (-not (Test-Path $launcherExe)) { throw "Launcher exe not found: $launcherExe" }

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

# Generate incremental update-manifest.json (SHA-256 of every runtime file so updates download ONLY changed files)
$manifestFiles = @()
$exeHash = (Get-FileHash -Algorithm SHA256 -Path $launcherExe).Hash.ToLowerInvariant()
$manifestFiles += [ordered]@{
    path   = "VIsion.exe"
    sha256 = $exeHash
    size   = (Get-Item $launcherExe).Length
    url    = "https://github.com/$Repo/releases/download/$Tag/VIsion.exe"
}
foreach ($sub in @("assets", "mods", "presets")) {
    $subDir = Join-Path $rootDir $sub
    if (Test-Path $subDir) {
        Get-ChildItem -Path $subDir -Recurse -File | Where-Object { $_.Extension -ne ".bak" } | ForEach-Object {
            $rel = $_.FullName.Substring($rootDir.Length).TrimStart('\').Replace('\', '/')
            $encodedRel = (($rel -split '/') | ForEach-Object { [Uri]::EscapeDataString($_) }) -join '/'
            $manifestFiles += [ordered]@{
                path   = $rel
                sha256 = (Get-FileHash -Algorithm SHA256 -Path $_.FullName).Hash.ToLowerInvariant()
                size   = $_.Length
                url    = "https://raw.githubusercontent.com/$Repo/main/$encodedRel"
            }
        }
    }
}
$srvExe = Join-Path $rootDir "server\revived-server.exe"
if (Test-Path $srvExe) {
    $manifestFiles += [ordered]@{
        path   = "server/revived-server.exe"
        sha256 = (Get-FileHash -Algorithm SHA256 -Path $srvExe).Hash.ToLowerInvariant()
        size   = (Get-Item $srvExe).Length
        url    = "https://raw.githubusercontent.com/$Repo/main/server/revived-server.exe"
    }
}
$manifestObj = [ordered]@{
    version = $version
    files   = $manifestFiles
}
[IO.File]::WriteAllText($manifestPath, ($manifestObj | ConvertTo-Json -Depth 4), (New-Object Text.UTF8Encoding($false)))
Write-Output "MANIFEST OK: $manifestPath ($($manifestFiles.Count) files)"

# Remove any old assets before uploading fresh release files
$existingAssets = Invoke-RestMethod -Uri "https://api.github.com/repos/$Repo/releases/$relId/assets" -Headers $headers -Method Get
foreach ($a in $existingAssets) {
    if ($a.name -eq "VIsion-Setup.exe" -or $a.name -eq "VIsion.exe" -or $a.name -eq "update-manifest.json" -or $a.name -eq "ReVIved-Radmin-Setup.exe" -or $a.name -eq "ReVIved-Radmin-Launcher.exe") {
        Write-Output "Removing old asset $($a.name) (id=$($a.id))..."
        Invoke-RestMethod -Uri "https://api.github.com/repos/$Repo/releases/assets/$($a.id)" -Headers $headers -Method Delete | Out-Null
    }
}

$uploads = @(
    @{ Name = "VIsion-Setup.exe"; Path = $setupExe; Mime = "application/octet-stream" },
    @{ Name = "VIsion.exe"; Path = $launcherExe; Mime = "application/octet-stream" },
    @{ Name = "update-manifest.json"; Path = $manifestPath; Mime = "application/json" }
)
foreach ($u in $uploads) {
    $uploadUrl = "https://uploads.github.com/repos/$Repo/releases/$relId/assets?name=$([Uri]::EscapeDataString($u.Name))"
    $bytes = [IO.File]::ReadAllBytes($u.Path)
    Write-Output "Uploading $($u.Name) ($($bytes.Length) bytes) to release $Tag (v$version)..."
    $uploaded = Invoke-RestMethod -Uri $uploadUrl -Headers $headers -Method Post -ContentType $u.Mime -Body $bytes
    Write-Output "PUBLISHED OK: v$version -> $($uploaded.browser_download_url) ($($uploaded.size) bytes)"
}
