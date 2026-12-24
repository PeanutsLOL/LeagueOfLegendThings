# 从 D:\Git\LeagueOfLegendThings 构建并打包 mod，随后清掉最小化 tML 目录里的 bin/obj。
# 用法：
#   pwsh -NoProfile -File .\tools\build_tml.ps1
#   pwsh -NoProfile -File .\tools\build_tml.ps1 -KeepBuildOutput   # 保留 tML 目录 bin/obj 供排查
# 说明：tModLoader 的 csproj 通过 ..\tModLoader.targets 导入构建目标，所以必须从
# ModSources\LeagueOfLegendThings 路径调用 dotnet build（该目录只含 8 个指向本仓库的精简链接）。
param(
    [string]$TmlModPath = '',
    [switch]$KeepBuildOutput
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
if (-not $TmlModPath) {
    $TmlModPath = Join-Path $env:USERPROFILE 'Documents\My Games\Terraria\tModLoader\ModSources\LeagueOfLegendThings'
}
if (-not (Test-Path (Join-Path $TmlModPath 'LeagueOfLegendThings.csproj'))) {
    throw "tML minimal folder not found at: $TmlModPath"
}
if (-not (Test-Path (Join-Path $repo 'LeagueOfLegendThings.csproj'))) {
    throw "Repo root not found from script location: $repo"
}

Write-Host "[build_tml] repo : $repo"
Write-Host "[build_tml] tML  : $TmlModPath"
& dotnet build (Join-Path $TmlModPath 'LeagueOfLegendThings.csproj') -c Debug
$code = $LASTEXITCODE

if (-not $KeepBuildOutput) {
    foreach ($rel in 'bin', 'obj') {
        $p = Join-Path $TmlModPath $rel
        if (Test-Path -LiteralPath $p) {
            Remove-Item -LiteralPath $p -Recurse -Force
            Write-Host "[build_tml] cleaned generated $rel from tML minimal folder"
        }
    }
    $entries = Get-ChildItem -LiteralPath $TmlModPath -Force
    Write-Host ("[build_tml] tML minimal folder entries: " + $entries.Count + " -> " + (($entries | ForEach-Object Name) -join ', '))
}

if ($code -ne 0) {
    throw "dotnet build failed with exit code $code"
}
Write-Host '[build_tml] OK: .tmod packaged into tModLoader\Mods and tML folder kept minimal.'
