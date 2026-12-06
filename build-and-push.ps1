param(
    [string]$Part = 'patch',
    [switch]$SkipPush,
    [string]$Token = $env:GITHUB_TOKEN
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'bump-version.ps1') -Part $Part
$version = (Get-Content (Join-Path $root 'build-version.txt') -Raw).Trim()

$publish = Join-Path $root 'publish'
Remove-Item $publish -Recurse -Force -ErrorAction SilentlyContinue
dotnet publish (Join-Path $root 'CloudmoreEMH.csproj') -c Release -p:Platform=x64 -r win-x64 --self-contained true -o $publish
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }

powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'sign-release.ps1') -Target $publish
if ($LASTEXITCODE -ne 0) { throw 'sign-release failed.' }

$out = Join-Path $root "CloudmoreEMH-v$version-win-x64"
Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
Copy-Item $publish $out -Recurse

# Remove old fixed folders except the current one.
Get-ChildItem $root -Directory -Filter 'CloudmoreEMH-v*-win-x64' |
    Where-Object { $_.FullName -ne $out } |
    Remove-Item -Recurse -Force -ErrorAction SilentlyContinue

$target = Join-Path $out 'CloudmoreEMH.exe'
$ws = New-Object -ComObject WScript.Shell
$shortcut = $ws.CreateShortcut((Join-Path $root '云墨研题.lnk'))
$shortcut.TargetPath = $target
$shortcut.WorkingDirectory = $out
$shortcut.IconLocation = Join-Path $out 'Assets\AppIcon.ico'
$shortcut.Description = '云墨研题 CloudmoreEMH'
$shortcut.Save()

$desktop = [Environment]::GetFolderPath('Desktop')
$startMenu = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs'
foreach ($path in @((Join-Path $desktop '云墨研题.lnk'), (Join-Path $startMenu '云墨研题.lnk'))) {
    $lnk = $ws.CreateShortcut($path)
    $lnk.TargetPath = $target
    $lnk.WorkingDirectory = $out
    $lnk.IconLocation = Join-Path $out 'Assets\AppIcon.ico'
    $lnk.Description = '云墨研题 CloudmoreEMH'
    $lnk.Save()
}

git add -A
$changes = (git status --porcelain | Measure-Object).Count
if ($changes -gt 0) {
    git commit -m "release: v$version" | Out-Host
}

if (-not $SkipPush) {
    if ([string]::IsNullOrWhiteSpace($Token)) {
        Write-Host 'Built successfully. GitHub token not set; skipping push.'
        Write-Host 'Set GITHUB_TOKEN and run: .\push-to-github.ps1'
    }
    else {
        powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'push-to-github.ps1') -Token $Token -Message "release: v$version"
    }
}

Write-Host "Done: $out"
