# Steam 创意工坊发布流程

适用于使用 `steamcmd + workshop_build_item` 的 Mod 工程。把 `<...>` 替换为实际值。

## 必要准备

- SteamCMD 可用，且 Steam 账号能完成登录/Steam Guard。
- `Content/preview.png`：建议 512×512 或更大。
- `Content/workshop_description.txt`：Steam 使用 BBCode；链接写成 `[url=https://...]文字[/url]`。
- 版本三处一致：
  - `manifest.xml` 的 `ModVersion`
  - csproj 的 `<Version>`
  - `AssemblyInfo.cs` 的版本
- `scripts/upload-workshop.ps1` 中的 appid、标题、内容目录已改成本 Mod。
- 本地 Mod 与工坊 Mod 同 ID 时，不要同时启用。

## 首次发布

1. 打包：

```powershell
.\scripts\package-workshop.ps1
```

输出目录只应包含：`<ModName>.dll`、`manifest.xml`、`preview.png`。

2. 生成并检查上传配置，不上传：

```powershell
.\scripts\upload-workshop.ps1 -Visibility 3
```

核对生成的 VDF：appid、内容目录、封面、标题、说明、可见性。

3. 首次上传：不要带 `-PublishedFileId`。

```powershell
.\scripts\upload-workshop.ps1 -Login "<Steam账号>" -Visibility 3 -Publish
```

4. 从 SteamCMD 输出记录新的 `publishedFileId`。不要重复上传，避免创建重复条目。

5. 验证：

- 打开工坊条目，检查标题、说明、封面。
- 订阅并等待 Steam 下载。
- 把本地 `Mods\<ModName>` 移出 `Mods`。
- 启动游戏，启用工坊 Mod，确认 `Player.log` 中 `source=Workshop`。
- 验证完成后恢复本地开发目录。

6. 需要公开时，用同一个 ID 再上传：

```powershell
.\scripts\upload-workshop.ps1 -Login "<Steam账号>" -PublishedFileId "<publishedFileId>" -Visibility 0 -Publish
```

也可以在 Steam 工坊页面直接修改可见性。

可见性：`0` 公开、`1` 好友、`2` 私有、`3` unlisted。

## 更新

1. 修改版本号，保持三处一致。
2. 重新打包并检查：

```powershell
.\scripts\package-workshop.ps1
.\scripts\upload-workshop.ps1 -PublishedFileId "<publishedFileId>" -Visibility 3
```

3. 带同一个 ID 上传：

```powershell
.\scripts\upload-workshop.ps1 -Login "<Steam账号>" -PublishedFileId "<publishedFileId>" -Visibility 0 -Publish
```

4. 在工坊页面和游戏内确认新版本已生效。

首次上传不带 ID；后续更新必须带 ID，否则会尝试创建新条目。
