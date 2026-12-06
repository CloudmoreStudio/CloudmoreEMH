param(
    [string]$Token = $env:GITHUB_TOKEN,
    [string]$Org = 'CloudmoreStudio',
    [string]$Repository = 'CloudmoreEMH',
    [switch]$Public,
    [string]$Message = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

if ([string]::IsNullOrWhiteSpace($env:HTTPS_PROXY)) {
    $proxy = (Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings' -ErrorAction SilentlyContinue).ProxyServer
    if (-not [string]::IsNullOrWhiteSpace($proxy)) {
        if ($proxy -notmatch '^[a-zA-Z]+://') { $proxy = "http://$proxy" }
        $env:HTTPS_PROXY = $proxy
        $env:HTTP_PROXY = $proxy
    }
}

$ghPath = 'C:\Program Files\GitHub CLI\gh.exe'
$useGhCli = [string]::IsNullOrWhiteSpace($Token)
if ($useGhCli -and -not (Test-Path $ghPath)) {
    throw 'Need GitHub auth. Install GitHub CLI and run gh auth login, or set $env:GITHUB_TOKEN.'
}

if ($useGhCli) {
    $exists = $true
    & $ghPath repo view "$Org/$Repository" --json name *> $null
    if ($LASTEXITCODE -ne 0) { $exists = $false }
    if (-not $exists) {
        $visibility = if ($Public) { '--public' } else { '--private' }
        & $ghPath repo create "$Org/$Repository" $visibility --description 'CloudmoreEMH exam mistake helper'
        if ($LASTEXITCODE -ne 0) { throw 'gh repo create failed.' }
    }
    if (-not (Test-Path (Join-Path $root '.git'))) { git init -b main | Out-Null }
    git config user.name 'SangMoL'
    git config user.email 'sangmol@users.noreply.github.com'
    git add -A
    $changes = (git status --porcelain | Measure-Object).Count
    if ($changes -gt 0) {
        if ([string]::IsNullOrWhiteSpace($Message)) {
            $version = (Get-Content (Join-Path $root 'build-version.txt') -Raw).Trim()
            $Message = "release: v$version"
        }
        git commit -m $Message | Out-Host
    }
    git remote remove origin 2>$null
    git remote add origin "https://github.com/$Org/$Repository.git"
    git push origin HEAD:main
    Write-Host "Pushed to https://github.com/$Org/$Repository"
    return
}

$headers = @{
    Authorization          = "Bearer $Token"
    Accept                 = 'application/vnd.github+json'
    'X-GitHub-Api-Version' = '2022-11-28'
    'User-Agent'           = 'CloudmoreEMH-Release'
}

$repoApi = "https://api.github.com/repos/$Org/$Repository"
$exists = $true
try {
    Invoke-RestMethod -Uri $repoApi -Headers $headers -Method Get | Out-Null
}
catch {
    if ($_.Exception.Response.StatusCode.value__ -eq 404) {
        $exists = $false
    }
    else {
        throw
    }
}

if (-not $exists) {
    $bodyObject = @{
        name        = $Repository
        private     = (-not $Public)
        description = 'CloudmoreEMH exam mistake helper'
        has_issues  = $true
        has_wiki    = $false
    }
    $body = $bodyObject | ConvertTo-Json
    Invoke-RestMethod -Uri "https://api.github.com/orgs/$Org/repos" -Headers $headers -Method Post `
        -ContentType 'application/json' -Body $body | Out-Null
}

if (-not (Test-Path (Join-Path $root '.git'))) {
    git init -b main | Out-Null
}
git config user.name 'SangMoL'
git config user.email 'sangmol@users.noreply.github.com'
git add -A
$changes = (git status --porcelain | Measure-Object).Count
if ($changes -gt 0) {
    if ([string]::IsNullOrWhiteSpace($Message)) {
        $version = (Get-Content (Join-Path $root 'build-version.txt') -Raw).Trim()
        $Message = "release: v$version"
    }
    git commit -m $Message | Out-Host
}

git remote remove origin 2>$null
git remote add origin "https://github.com/$Org/$Repository.git"
$basic = [Convert]::ToBase64String([Text.Encoding]::ASCII.GetBytes("x-access-token:$Token"))
git -c "http.extraheader=Authorization: Basic $basic" push "https://github.com/$Org/$Repository.git" HEAD:main
Write-Host "Pushed to https://github.com/$Org/$Repository"
