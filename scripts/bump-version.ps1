<#
.SYNOPSIS
  릴리즈 버전을 올린다. csproj <Version> 한 줄과 CHANGELOG.md 머리 항목을 함께 맞춘다.

.DESCRIPTION
  release.yml 은 태그·csproj <Version>·CHANGELOG "## [<버전>]" 이 셋 중 하나라도 어긋나면 멈춘다.
  손으로 고치다 하나를 빠뜨리는 일을 막으려고 이 스크립트 하나로 올린다.
  CHANGELOG 에 그 버전 항목이 없으면 빈 틀을 넣는다(내용은 직접 채운다).
  태그는 만들지 않는다. 변경을 main 에 머지한 뒤 출력된 명령으로 직접 민다.

.EXAMPLE
  ./scripts/bump-version.ps1 0.2.13
#>
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$csproj = Join-Path $root 'bms editer/bms editer.csproj'
$changelog = Join-Path $root 'CHANGELOG.md'
$utf8 = New-Object System.Text.UTF8Encoding($false)

$projectText = [IO.File]::ReadAllText($csproj)
$match = [regex]::Match($projectText, '<Version>([^<]+)</Version>')
if (-not $match.Success) { throw "csproj 에서 <Version> 을 찾지 못했습니다." }
$current = $match.Groups[1].Value
if ([version]$Version -le [version]$current) { throw "새 버전($Version)이 현재 버전($current)보다 커야 합니다." }

[IO.File]::WriteAllText($csproj, $projectText.Remove($match.Index, $match.Length).Insert($match.Index, "<Version>$Version</Version>"), $utf8)

$log = [IO.File]::ReadAllText($changelog)
$newline = if ($log.Contains("`r`n")) { "`r`n" } else { "`n" }

# 앞 버전 항목을 빈 틀 그대로 두고 다음 버전으로 넘어가면 그 릴리즈 노트가 빈 채로 남는다. 먼저 채우게 한다.
$top = [regex]::Match(($log -replace "`r`n", "`n"), '(?ms)^## \[([^\]]+)\][^\n]*\n(.*?)(?=^## \[|\z)')
if ($top.Success -and $top.Groups[1].Value -ne $Version -and $top.Groups[2].Value -match '(?m)^-\s*$') {
    throw "CHANGELOG.md 맨 위 [$($top.Groups[1].Value)] 항목에 채우지 않은 빈 줄머리표('- ')가 있습니다. 먼저 채우세요."
}
if ($log -notmatch "(?m)^## \[$([regex]::Escape($Version))\]") {
    $first = [regex]::Match($log, '(?m)^## \[')
    if (-not $first.Success) { throw "CHANGELOG.md 에서 첫 '## [' 항목을 찾지 못했습니다." }
    $today = Get-Date -Format 'yyyy-MM-dd'
    $entry = "## [$Version] - $today$newline$newline### 고침$newline- $newline$newline### 추가·개선$newline- $newline$newline"
    [IO.File]::WriteAllText($changelog, $log.Insert($first.Index, $entry), $utf8)
    Write-Host "CHANGELOG.md 에 [$Version] 빈 항목을 넣었습니다. 내용을 채우세요."
}

Write-Host "버전: $current -> $Version"
Write-Host "태그 전 확인: dotnet build -c Release -warnaserror / dotnet test -c Release (ReleaseConsistencyTests 포함)"
Write-Host "main 에 머지한 뒤:"
Write-Host "  git tag -a v$Version -m 'rhythm bms editer v$Version'"
Write-Host "  git push origin main v$Version"
