#Requires -Version 5.1
<#
.SYNOPSIS
    构建 BetterAppraisalExperience 并部署到游戏本地 Mods 目录。
.DESCRIPTION
    复制 manifest.xml、DLL 与 Localization 资源目录（存在才复制），不修改游戏原始文件。
    首次使用前需要安装 .NET SDK，并确保 GameDir 指向实际游戏目录。
#>
param(
    [string]$GameDir = "D:\app\Steam\steamapps\common\Probably Stolen",
    [string]$Configuration = "Release",
    [string]$Dotnet = "dotnet"
)

$ErrorActionPreference = "Stop"

$projectRoot = Split-Path -Parent $PSScriptRoot
$projectFile = Join-Path $projectRoot "BetterAppraisalExperience.csproj"
& $Dotnet build $projectFile -c $Configuration
if ($LASTEXITCODE -ne 0) {
    throw "构建失败，请先安装 .NET SDK，或用 -Dotnet 指定 dotnet.exe 完整路径。"
}

$builtDll = Join-Path $projectRoot "bin\$Configuration\BetterAppraisalExperience.dll"
if (-not (Test-Path -LiteralPath $builtDll)) {
    throw "缺少构建产物：$builtDll"
}

if (-not (Test-Path -LiteralPath $GameDir)) {
    throw "找不到游戏目录：$GameDir"
}

$modsDir = Join-Path $GameDir "Mods\BetterAppraisalExperience"
New-Item -ItemType Directory -Path $modsDir -Force | Out-Null

Copy-Item -LiteralPath $builtDll -Destination (Join-Path $modsDir "BetterAppraisalExperience.dll") -Force
Copy-Item -LiteralPath (Join-Path $projectRoot "manifest.xml") -Destination (Join-Path $modsDir "manifest.xml") -Force

# 资源目录 Localization（本地化 CSV）：游戏只识别与 manifest.xml 同级的这个目录，扫描不递归。
# 先清掉旧目录再复制，避免已删除的语言文件残留在部署目录里。
$localizationSource = Join-Path $projectRoot "Localization"
if (Test-Path -LiteralPath $localizationSource -PathType Container) {
    $localizationTarget = Join-Path $modsDir "Localization"
    if (Test-Path -LiteralPath $localizationTarget) {
        Remove-Item -LiteralPath $localizationTarget -Recurse -Force
    }
    Copy-Item -LiteralPath $localizationSource -Destination $localizationTarget -Recurse
}

Write-Host "已部署到：$modsDir"
Write-Host "启动游戏 → 标题画面 Mods → 启用 Better Appraisal Experience → 重启游戏。"
