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

if ([string]::IsNullOrWhiteSpace($Token)) {
    throw 'Need a GitHub token. Set $env:GITHUB_TOKEN or pass -Token. The token needs Contents: write and permission to create repositories in the organization.'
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
    Write-Host "Creating repository $Org/$Repository ..."
    $body = @{
        name        = $Repository
        private     = (-not $Public)
        description = '云墨研题 CloudmoreEMH · 错题整理、费曼复习与快速组卷'
        has_issues  = $true
        has_wiki    = $false
    } | ConvertTo-Json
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
        $version = if (Test-Path (Join-Path $root 'build-version.txt')) {
            (Get-Content (Join-Path $root 'build-version.txt') -Raw).Trim()
        } else { 'update' }
        $Message = "release: v$version"
    }
    git commit -m $Message | Out-Host
}

git remote remove origin 2>$null
git remote add origin "https://github.com/$Org/$Repository.git"

$basic = [Convert]::ToBase64String([Text.Encoding]::ASCII.GetBytes("x-access-token:$Token"))
git -c "http.extraheader=Authorization: Basic $basic" push "https://github.com/$Org/$Repository.git" HEAD:main

Write-Host "Pushed to https://github.com/$Org/$Repository"
