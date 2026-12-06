param(
    [ValidateSet('patch', 'minor', 'major')]
    [string]$Part = 'patch'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectPath = Join-Path $root 'CloudmoreEMH.csproj'
$versionPath = Join-Path $root 'build-version.txt'

$text = [System.IO.File]::ReadAllText($projectPath, [System.Text.Encoding]::UTF8)
$match = [regex]::Match($text, '<Version>(\d+)\.(\d+)\.(\d+)</Version>')
if (-not $match.Success) { throw 'Cannot find <Version> in CloudmoreEMH.csproj.' }

$major = [int]$match.Groups[1].Value
$minor = [int]$match.Groups[2].Value
$patch = [int]$match.Groups[3].Value

switch ($Part) {
    'major' { $major++; $minor = 0; $patch = 0 }
    'minor' { $minor++; $patch = 0 }
    default { $patch++ }
}

$newVersion = "$major.$minor.$patch"
$newAssembly = "$newVersion.0"

$text = [regex]::Replace($text, '<Version>[^<]+</Version>', "<Version>$newVersion</Version>")
$text = [regex]::Replace($text, '<AssemblyVersion>[^<]+</AssemblyVersion>', "<AssemblyVersion>$newAssembly</AssemblyVersion>")
$text = [regex]::Replace($text, '<FileVersion>[^<]+</FileVersion>', "<FileVersion>$newAssembly</FileVersion>")
[System.IO.File]::WriteAllText($projectPath, $text, (New-Object System.Text.UTF8Encoding($false)))
[System.IO.File]::WriteAllText($versionPath, "$newVersion`r`n", (New-Object System.Text.UTF8Encoding($false)))

Write-Host "云墨研题 bumped to v$newVersion (Assembly $newAssembly)."
Write-Host 'Remember to add a matching entry in Services/AppInfo.cs -> UpdateLogs.'
