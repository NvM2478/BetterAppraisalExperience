# 更好的鉴定体验 / Better Appraisal Experience

Probably Stolen（AppID 4348910）的原生 ModLoader Mod。

- Steam 创意工坊：https://steamcommunity.com/sharedfiles/filedetails/?id=3836253953
- 当前版本：1.1.0

## 功能

拥有放大镜时，**双击可鉴定物品**即可直接打开鉴定页面，替代"点击放大镜进入鉴定模式 → 把放大镜拖到物品上"的重复操作。

- 复用游戏原版"放大镜对目标使用"的逻辑（`GameItem.Target`）
- **只对可鉴定物品生效**（带 `INSPECTABLE_TAG`）；其他物品的双击行为保持游戏原版，不会被覆盖
- 打开鉴定页面时自动打开对应指南，关闭鉴定页面时同步关闭：
  - 机械手 / 三明治 / 等离子匣 / 香烟 / 食品券 / 注射器 / 荧光莓（葡萄）
  - 荧光莓对应《荧光莓果酿发酵指南》
  - 指南开关调用游戏原版的指南方法，不复制、不修改指南内容
- **双向同步**：关闭指南时也会同步关闭对应鉴定页面
- **每种物品可单独开关**：上述 7 类指南各有一个开关，默认全部开启；关掉的物品鉴定时不再自动打开指南，其他物品不受影响（见下方[设置](#设置)）
- 不需要客人在场：直接复用原版"放大镜对目标使用"的动作，不进入商店放大镜/瞄准模式
- 兼容官方后续新增鉴定物品：官方只要在 `AppraisalItemType.guideItemId` 里填写绑定，本 Mod 会自动创建并执行该指南物品的官方激活回调，无需改代码
- 是否拥有放大镜、能否进入鉴定模式、物品能否被鉴定，全部调用游戏公开接口
- 不修改鉴定规则、数值、掉落或存档
- 原版拖拽放大镜的方式仍然可用

> 注意：如果游戏设置启用了"单击交互"，双击的第一下可能先打开检视窗口，第二下才进入鉴定。建议使用双击交互设置；本 Mod 只接管双击动作。

## 设置

主菜单 → **Mods** → 本 Mod 的**齿轮按钮**，分区「自动打开指南 / Auto-open Guides」：

- 7 个开关分别对应机械手、三明治、等离子匣、香烟、食品券、注射器、荧光莓，默认全部开启
- 开关名称直接取游戏自己的物品文本，跟随游戏语言
- 修改后点**应用**即保存，对所有存档共用；**恢复默认**可一键回到全部开启
- 该面板目前只能从主菜单进入（游戏原生限制），商店内无法修改
- 从 1.0.0 升级：没有保存过开关时按默认处理，行为与之前一致

## 需求

- Probably Stolen **0.46D**
- 游戏原生 ModLoader（无需 BepInEx / MelonLoader）

## 安装（本地）

1. 构建（需要 .NET SDK）：

```powershell
dotnet build .\BetterAppraisalExperience.csproj -c Release
```

2. 部署：

```powershell
.\scripts\deploy.ps1
```

如果 `dotnet` 不在 PATH（例如 Scoop 安装），用 `-Dotnet` 指定完整路径：

```powershell
.\scripts\deploy.ps1 -Dotnet "D:\app_code\scoop\apps\dotnet-sdk\current\dotnet.exe"
```

脚本会复制 `BetterAppraisalExperience.dll`、`manifest.xml` 与 `Localization\` 到：

```
<游戏目录>\Mods\BetterAppraisalExperience\
```

3. 启动游戏 → 标题画面 **Mods** → 找到「更好的鉴定体验」→ **Activate** → 重启游戏。

## 卸载

- 在游戏 Mods 菜单中 Deactivate 后重启；
- 或删除 `<游戏目录>\Mods\BetterAppraisalExperience` 文件夹。

## 开发说明

- 目标框架：`netstandard2.1`（与游戏 Mono 运行时一致）
- 补丁库：游戏自带 `0Harmony` 2.4.2，引用时 `Private=false`，发布包不携带游戏 DLL
- 挂接点：`ItemMouseDoubleClickHandler.DoubleClickAction`
- 设置：游戏原生模组配置（`ModHelper.GetConfig`）；开关名称取游戏自身物品文本，回退文本走 `Localization/*.csv`
- 详细调用链与官方接口见 [docs/game-logic.md](docs/game-logic.md)

## 兼容性

- 与工坊 Mod《鉴定优化》(`AppraisalOptimize`) 共存：本 Mod 只调用原版 `GameItem.Target`，最终进入其增强后的鉴定 UI。
- 本 Mod 自身不读写文件、不联网、不调用 Steam API、不修改存档；开关设置由游戏自带的模组配置系统保存（`ModConfigs/BetterAppraisalExperience.json`，与存档无关）。

## 创意工坊发布

- `scripts/package-workshop.ps1`：生成只含 `DLL + manifest.xml + preview.png + Localization\` 的上传内容目录
- `scripts/upload-workshop.ps1`：生成 Steam 官方 UGC 上传配置（`steamcmd + workshop_build_item`），默认检查模式
- 首次上传前需准备 `Content/preview.png`（建议 512×512 以上）

完整流程见 [docs/workshop-release.md](docs/workshop-release.md)。

## 许可

MIT，见本目录 [LICENSE](LICENSE)。
