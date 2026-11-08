#Requires -Version 5.1
<#
.SYNOPSIS
    通过 Steam 官方 UGC 流程（steamcmd + workshop_build_item）发布创意工坊物品。
.DESCRIPTION
    默认只生成 workshop_build.vdf 并打印命令，不执行上传（检查模式）。
    首次上传时不要传 -PublishedFileId，steamcmd 会创建新物品并输出物品 ID；
    把该 ID 回填到本 Mod 的发布记录，后续更新使用同一 ID。
    可见性：0 公开、1 好友、2 私有、3 不公开/unlisted。

    前置条件：
      · 已安装 SteamCMD（https://developer.valvesoftware.com/wiki/SteamCMD）
      · 内容目录已由 package-workshop.ps1 生成
      · 上传需要 Steam 账号登录，可能触发 Steam Guard；请在交互式终端运行
#>
param(
    [string]$ContentDir = "",
    [string]$SteamCmd = "steamcmd.exe",
    [string]$Login = "",
    [string]$PublishedFileId = "",
    [string]$ChangeNote = "",
    [ValidateRange(0, 3)]
    [int]$Visibility = 0,
    [switch]$Publish
)

$ErrorActionPreference = "Stop"

$projectRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($ContentDir)) {
    $ContentDir = Join-Path $projectRoot ".workshop\BetterAppraisalExperience"
}

$contentFull = [System.IO.Path]::GetFullPath($ContentDir)
$preview = Join-Path $contentFull "preview.png"
$manifest = Join-Path $contentFull "manifest.xml"
$dll = Join-Path $contentFull "BetterAppraisalExperience.dll"
$description = Join-Path $projectRoot "Content\workshop_description.txt"

foreach ($required in @($preview, $manifest, $dll, $description)) {
    if (-not (Test-Path -LiteralPath $required)) {
        throw "缺少上传所需文件：$required"
    }
}

$workshopDir = Join-Path $projectRoot ".workshop"
New-Item -ItemType Directory -Path $workshopDir -Force | Out-Null
$vdfPath = Join-Path $workshopDir "workshop_build.vdf"

# VDF 使用正斜杠，避免 Steam 解析路径时受反斜杠转义影响。
$contentVdf = $contentFull.Replace('\', '/')
$previewVdf = $preview.Replace('\', '/')

# 版本号直接取 manifest.xml，避免与程序集/说明不一致。
# PowerShell 5.1 对无 BOM UTF-8 的默认读取是 ANSI，这里显式按 UTF-8 读取。
[xml]$manifestXml = [System.IO.File]::ReadAllText($manifest, [System.Text.Encoding]::UTF8)
$modVersion = [string]$manifestXml.ModManifest.ModVersion
$note = if ([string]::IsNullOrWhiteSpace($ChangeNote)) { $modVersion } else { $ChangeNote -replace '[\r\n]+', ' ' }

# Valve 的 workshop_build_item 使用 "description" 内联文本；
# 多行描述折叠为单行，避免 VDF 解析问题；显式 UTF-8 读取防止中文乱码。
$descriptionRaw = [System.IO.File]::ReadAllText($description, [System.Text.Encoding]::UTF8)
$descriptionText = ($descriptionRaw -replace '\s+', ' ').Trim()

$lines = New-Object System.Collections.Generic.List[string]
$lines.Add('"workshopitem"')
$lines.Add('{')
$lines.Add('    "appid" "4348910"')
if (-not [string]::IsNullOrWhiteSpace($PublishedFileId)) {
    $lines.Add("    `"publishedfileid`" `"$PublishedFileId`"")
}
$lines.Add("    `"contentfolder`" `"$contentVdf`"")
$lines.Add("    `"previewfile`" `"$previewVdf`"")
$lines.Add('    "title" "更好的鉴定体验 / Better Appraisal Experience"')
$lines.Add("    `"description`" `"$descriptionText`"")
$lines.Add("    `"visibility`" `"$Visibility`"")
$lines.Add("    `"changenote`" `"$note`"")
$lines.Add('}')
# 无 BOM UTF-8，避免 Steam 解析 VDF 时把 BOM 当内容。
[System.IO.File]::WriteAllLines(
    $vdfPath,
    $lines,
    (New-Object System.Text.UTF8Encoding($false)))

Write-Host "上传配置：$vdfPath"
if ([string]::IsNullOrWhiteSpace($Login)) {
    $Login = "<你的Steam账号>"
}
$command = "`"$SteamCmd`" +login $Login +workshop_build_item `"$vdfPath`" +quit"

if (-not $Publish) {
    Write-Host "检查模式：未执行上传。核对版本/ID/封面/说明后，在交互式终端运行："
    Write-Host "  $command"
    Write-Host "首次上传请省略 -PublishedFileId；steamcmd 输出新物品 ID 后记录到发布说明。"
    return
}

if ($Login -eq "<你的Steam账号>") {
    throw "发布模式需要 -Login 指定 Steam 账号。"
}

Write-Host "开始上传：$command"
& $SteamCmd +login $Login +workshop_build_item $vdfPath +quit
if ($LASTEXITCODE -ne 0) {
    throw "steamcmd 退出码：$LASTEXITCODE"
}

Write-Host "上传命令已结束。请在 Steam 创意工坊核对条目 ID、版本与说明。"
