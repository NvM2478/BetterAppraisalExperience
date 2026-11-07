#Requires -Version 5.1
<#
.SYNOPSIS
    构建 Release 并生成 Steam 创意工坊上传内容目录。
.DESCRIPTION
    上传内容目录只包含：
      BetterAppraisalExperience.dll
      manifest.xml
      preview.png
    发布前请确认 manifest.xml 的 ModVersion 与程序集版本一致。
#>
param(
    [string]$Configuration = "Release",
    [string]$OutputDir = "",
    [string]$Dotnet = "dotnet"
)

$ErrorActionPreference = "Stop"

$projectRoot = Split-Path -Parent $PSScriptRoot
$projectFile = Join-Path $projectRoot "BetterAppraisalExperience.csproj"
$builtDll = Join-Path $projectRoot "bin\$Configuration\BetterAppraisalExperience.dll"
$preview = Join-Path $projectRoot "Content\preview.png"

if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path $projectRoot ".workshop\BetterAppraisalExperience"
}

& $Dotnet build $projectFile -c $Configuration
if ($LASTEXITCODE -ne 0) {
    throw "构建失败，请先安装 .NET SDK，或用 -Dotnet 指定 dotnet.exe 完整路径。"
}

if (-not (Test-Path -LiteralPath $builtDll)) {
    throw "缺少构建产物：$builtDll"
}
if (-not (Test-Path -LiteralPath $preview)) {
    throw "缺少工坊封面：$preview（请先放入 preview.png，建议 512x512 以上）。"
}

$staging = [System.IO.Path]::GetFullPath($OutputDir)
$rootFull = [System.IO.Path]::GetFullPath($projectRoot)
if (-not $staging.StartsWith($rootFull, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw "输出目录必须位于 Mod 工程目录内：$staging"
}

if (Test-Path -LiteralPath $staging) {
    Remove-Item -LiteralPath $staging -Recurse -Force
}
New-Item -ItemType Directory -Path $staging -Force | Out-Null

Copy-Item -LiteralPath $builtDll -Destination (Join-Path $staging "BetterAppraisalExperience.dll")
Copy-Item -LiteralPath (Join-Path $projectRoot "manifest.xml") -Destination (Join-Path $staging "manifest.xml")
Copy-Item -LiteralPath $preview -Destination (Join-Path $staging "preview.png")

Write-Host "工坊内容目录已准备：$staging"
Write-Host "下一步：运行 scripts\upload-workshop.ps1 生成上传配置（检查模式），核对后再发布。"
