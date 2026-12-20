# 游戏逻辑与接口调研记录

> 目标游戏：**Probably Stolen** 0.46D（AppID 4348910，Unity 2021.3.45f2 / Mono）
> 本文记录开发「更好的鉴定体验 / Better Appraisal Experience」时确认的官方接口与调用链，供后续维护和版本更新时对照。

## 1. 事实与环境

- 游戏安装目录：`D:\app\Steam\steamapps\common\Probably Stolen`
- 托管程序集目录：`Probably Stolen_Data\Managed`
- 游戏自带**原生 Mono ModLoader**，不是 BepInEx / MelonLoader：
  - Mod 接口：`IMod`（`Init(ModManifest)` / `OnEnable()` / `OnDisable()`）
  - 清单：`manifest.xml`（`ModManifest` 字段：`ID / Name / Author / ModVersion / Description / GameVersions / Prerequisites / Assemblies / Capabilities`）
  - 补丁库：游戏自带 `0Harmony.dll` 2.4.2
  - 日志：`%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen\Player.log`
- 模组配置（0.46D 实测）：游戏自带的配置系统，值由游戏保存在 `<persistentDataPath>/ModConfigs/<ModID>.json`，对所有存档共用；
  本 Mod 不读写该文件，只通过 `ModHelper.GetConfig` 定义条目、读 `ConfigEntry.Value`。
- 本地化（0.46D 实测）：`Localization/<语言代码>.csv`（`en`、`zh` 等 11 种，无表头，`#` 开头为注释）由游戏加载，`ModHelper.GetLocalized` 读取；
  资源在 `Init`/`OnEnable` **之后**才就绪，这两处不能直接取文本。
- Mod 加载位置：
  - 手动安装：`<游戏目录>\Mods\<ModFolder>\manifest.xml + *.dll`
  - 创意工坊：`steamapps\workshop\content\4348910\<publishedFileId>`
- 日志中的加载标志：
  - `[ModLoader] Found N mod folder(s) in ...\Mods`
  - `[ModLoader] Loading: BetterAppraisalExperience.dll`
  - `[ModLoader] Harmony: N method(s) patched`
  - `[ModLoader] Initialized: 更好的鉴定体验 ...`

## 2. 原版鉴定链路（只读反编译结论）

### 2.1 放大镜与"拥有"判断

- 放大镜是工具类 `GameItem`，由 `ToolDirectory.CreateMagnifier()` 创建。
- 它启用了以下 tag：
  - `MAGNIFYING_GLASS`（`ToolDirectory.MAGNIFYING_GLASS`）
  - `IMPORTANT_TAG`
  - `CAN_USE_ON_NON_OWNED_TAG`
- `MAGNIFYING_GLASS` 标签也被打标签机（labeler）使用，因此不能只靠标签判断"这是放大镜"。
- 官方"玩家拥有物品"查询：
  - `EmporiumEntry.Instance.GetAllOwnedItemsByTag(string tag)`（public）
  - 内部走 `GetAllOwnedItems(false, true)`，覆盖主库存、后台库存与 afterhour。
  - 本 Mod 用它拿到候选工具，再按官方物品 ID `identifier == "magnifier"` 精确筛选，不自行扫描背包。

### 2.2 原版商店放大镜/瞄准模式（本 Mod 不使用）

- 场景对象 `StoreMagnifyingGlass : TooltipInterface` 的 `OnClick()`（public）会进入
  `StoreUIManager.EnterMagnifyingMode()`：
  - `CanEnterMode()` 要求 `PlayerStore.Instance.currentClientInstance != null`
    （当前必须有客人），且不在被捕/枪战状态；
  - 该模式会播放黑屏序列、切到 `shootingCamera`、调用 `DialogUIManager.SetShootingMode()`，
    并关闭常规库存 UI。
- 这条路径是商店的"放大镜/瞄准"模式，**不等于**原版"把放大镜拖到物品上"的鉴定动作；
  它会带出客户限制和瞄准相关相机效果。
- 本 Mod **不调用** `CanEnterMode` / `OnClick` / `EnterMagnifyingMode`，避免客户限制和瞄准效果。

### 2.3 "把放大镜拖到物品上"实际做了什么

- 拖拽系统 `ItemMouseDragHandler.EndDrag` 中：
  - `currentItem.MayTarget(lastItem)`
  - `currentItem.CanTarget(lastItem)`
  - `ItemBehaviourManager.current.Target(currentItem, lastItem)`
  - `currentItem.Target(lastItem)`
- 以放大镜为拖拽物时，`currentItem` = 放大镜，`lastItem` = 目标物品。
- `GameItem.Target(GameItem)`（public）执行 `GameItemFunc` 的回调链，其中放大镜在 `ToolDirectory.CreateMagnifier()` 注册的
  `onThisTargetItemFunc` 会调用：
  - `InspectionUIManager.Instance.OnInspectItem(target)`
- 放大镜的 `mayThisTargetItemFunc` / `canThisTargetItemFunc` 只检查目标物品是否带 `INSPECTABLE_TAG`；
  此外 `GameItem.MayTarget/CanTarget` 本身还会检查拥有关系、`CAN_USE_ON_NON_OWNED_TAG`、战斗中禁用等原版规则。
- 结论：**调用 `magnifier.Target(item)` 等价于原版"把放大镜拖到物品上"的最终动作**；
  本 Mod 还先调用 `MayTarget/CanTarget`，让原版决定这次使用是否合法。

### 2.4 鉴定页面

- `InspectionUIManager.OnInspectItem(GameItem)`（public）：
  - 清空高亮、`ResetUI()`、`OpenUI()`（激活 `panel`、重置放大镜/托盘位置）
  - 按目标 tag 分派到香烟、等离子匣、食品券、注射器、三明治、机械手、葡萄等专属鉴定 UI
  - 若目标带 `APPRAISAL_ITEM`，打开 `appraisalPanel`
- 现有工坊 Mod《鉴定优化》`AppraisalOptimize` patch 的正是 `InspectionUIManager.OpenUI / OnInspectItem / Update`，
  因此本 Mod 走原版 `GameItem.Target` 调用后，会自然经过它的 UI 增强，兼容性较好。

### 2.5 工具选择陷阱：放大镜 vs 打标签机

- `ToolDirectory.CreateLabeler` **也启用 `MAGNIFYING_GLASS` 标签**，并由
  `LabelerHelper.InitLabelerItem` 加上 `LABELER_TAG`。
- 香烟是可贴标签物品，打标签机也能通过 `GameItem.MayTarget/CanTarget`；
  如果只按 `MAGNIFYING_GLASS` 标签取第一个候选，可能选中打标签机，
  从而调用 `LabelerHelper.OnTargetItem` → `LabelerUIManager.OpenUI`，打开打标签界面。
- 精确识别放大镜的方式：
  - `ToolDirectory.InitDirectory` 注册的官方物品 ID 是 `"magnifier"`；
  - `Directory<T>.Create(id)` 会把该 ID 写入 `GameItem.identifier`；
  - 玩家身上的放大镜都通过这个注册表创建。
- 因此 `FindUsableMagnifier` 先按 `identifier == "magnifier"` 精确筛选，再调用
  原版 `MayTarget/CanTarget`；打标签机和未来新增的其它工具都不会被误选。

## 3. 原版双击链路

- `ItemMouseDoubleClickHandler`（`EmptyActionHandler` 子类）：
  - `OnEventPress`：记录点击物品、时间、位置；两次点击同一物品且在阈值内再次按下时设置 `isDoubleClick = true`
  - `OnEventUpdate`：当 `isDoubleClick && lastClickedItem != null` 时调用
    `DoubleClickAction(lastClickedItem, Input.mousePosition)`，随后 `OnEventReset()`
  - `DoubleClickAction`（private）：根据游戏选项 `SingleClickInteract` / `SingleClickActivate` 计算参数，进入 `ClickAction`
  - `ClickAction`：决定打开内容窗口 `OpenContentAction` 或检视窗口 `OpenExamineAction`
- 关键点：双击动作的真正分发点是 **`ItemMouseDoubleClickHandler.DoubleClickAction(GameItem, Vector2)`**，
  它拿到的是被双击的 `GameItem`，适合作为本 Mod 的 Harmony Prefix 挂接点。
- 如果未来版本不再调用该方法，退化为 patch `OnEventUpdate` 中的同一双击分支即可（见「风险与备选」）。

## 4. 本 Mod 的挂接方式

### 4.1 挂接点

```csharp
[HarmonyPatch(typeof(ItemMouseDoubleClickHandler), "DoubleClickAction")]
internal static class DoubleClickAppraisalPatch
{
    private static bool Prefix(object[] __args)
    {
        // item = __args[0]
        // AppraisalBridge.TryHandleDoubleClick(item) 返回 true 时拦截原版双击
    }
}
```

### 4.2 执行时序

```
玩家双击可鉴定物品
  └─ ItemMouseDoubleClickHandler.DoubleClickAction(item, pos)
      └─ DoubleClickAppraisalPatch.Prefix
          └─ AppraisalBridge.TryHandleDoubleClick(item)
              ├─ 0. 只接管可鉴定物品：
              │     item.IsTag(InspectableHelper.INSPECTABLE_TAG)
              │     否则直接返回 false，其他物品的双击完全走原版
              ├─ 1. 官方查询玩家拥有的候选工具
              │     EmporiumEntry.Instance.GetAllOwnedItemsByTag(
              │         ToolDirectory.MAGNIFYING_GLASS)
              ├─ 1.5 按官方物品 ID 精确筛选放大镜
              │     candidate.identifier == "magnifier"
              │     （打标签机也带 MAGNIFYING_GLASS 标签，不能只靠标签）
              ├─ 2. 官方判断目标是否可用
              │     magnifier.MayTarget(item) && magnifier.CanTarget(item)
              └─ 3. 直接执行原版目标动作
                    magnifier.Target(item)
                      └─ ToolDirectory.CreateMagnifier 注册的 onThisTargetItemFunc
                          └─ InspectionUIManager.OnInspectItem(item)
                              └─ Postfix: AppraisalGuideBridge.SyncForItem(item)
                                  ├─ 官方 AppraisalItemType.guideItemId / 官方 tag 解析指南
                                  ├─ 查该物品的指南开关（GuideSwitches.IsEnabled），关着则不打开
                                  ├─ 调用 PaperUIManager / MultiPageUIManager 的官方开/关方法
                                  └─ 给指南面板挂 GuidePanelWatcher（仅事件，无 Update）
```

关键：**不进入** `StoreUIManager` 的放大镜/瞄准模式，因此不需要客人，也不会切到 `shootingCamera`。

### 4.3 官方接口清单

| 判断/动作 | 使用的官方接口 | 可见性 |
|---|---|---|
| 目标是否为可鉴定物品 | `GameItem.IsTag(InspectableHelper.INSPECTABLE_TAG)`（与放大镜自身 `mayThisTargetItemFunc` 的判定相同） | public |
| 玩家是否拥有放大镜 | `EmporiumEntry.Instance.GetAllOwnedItemsByTag` + `GameItem.identifier == "magnifier"` | public |
| 放大镜 tag | `ToolDirectory.MAGNIFYING_GLASS` | public static |
| 目标是否可鉴定/可用 | `GameItem.MayTarget` / `GameItem.CanTarget` | public |
| 执行鉴定 | `GameItem.Target` | public |
| 双击动作入口 | `ItemMouseDoubleClickHandler.DoubleClickAction` | private（Harmony 挂接） |
| 官方指南绑定 | `AppraisalItemType.guideItemId`（hand / ribwich / fuel） | public |
| 指南开关 | `PaperUIManager.Open/Close*Guide`；`MultiPageUIManager.OpenUI/CloseUI` | public |
| 指南关闭观察 | `GuidePanelWatcher.OnDisable` 挂到 `PaperUIManager`/`MultiPageUIManager` 的公开面板 | public 面板 |

### 4.4 本 Mod 没有重写的逻辑

- **只对可鉴定物品生效**：用游戏官方 tag 常量 `InspectableHelper.INSPECTABLE_TAG` 与 `GameItem.IsTag` 判断；
  其他物品完全不接管，双击行为保持原版。这个判定与放大镜自身的 `mayThisTargetItemFunc` 相同，不是新增规则。
- 不扫描背包、不判断物品归属（由 `GetAllOwnedItemsByTag` 判断）。
- 不进入商店放大镜/瞄准模式，因此不涉及客户、被捕、枪战或 `shootingCamera` 切换。
- 不自行计算双击间隔、点击位置、命中对象（由游戏原生 `ItemMouseDoubleClickHandler` 判断）。
- 指南内容不复制、不改写；只调用游戏指南物品"双击激活"回调实际调用的官方开关方法。
- 不修改鉴定规则、价格、品质、赝品判定、掉落或存档。

代码中只保留必要防御：空引用、Unity 对象失效、异常回退原版双击、事件触发的状态判空。

### 4.5 鉴定页面 ↔ 内置指南联动

官方绑定情况：

- `AppraisalItemType.guideItemId` 是官方提供的"鉴定物品 → 指南物品 ID"绑定，已登记 **hand / ribwich / fuel**；
- **cigarette / stamp / injector / berry** 的指南物品存在，但没有登记进 `AppraisalItemType`，按各 Helper 的官方 tag 绑定；
- **荧光莓（葡萄）对应《荧光莓果酿发酵指南》**（`WineGuide`，`MultiPageUIManager` 书籍索引 7）。

指南打开方式：

- 已知 ID：使用 `PaperUIManager` / `MultiPageUIManager` 的精确官方方法；
- 官方新增、尚未内置映射的 `guideItemId`：调用公开的
  `ItemSpawner.Spawn(guideItemId)` 创建官方指南物品，再执行该物品的
  `onActivateSlotItemFunc` —— 这与游戏里双击指南物品执行的是同一个官方回调，不需要预先知道新指南的 UI。

指南打开/关闭方法取自 `MiscItemDirectory` 各指南物品的 `onActivateSlotItemFunc`：

| 鉴定物品 | 官方识别方式 | 指南打开 | 指南关闭 |
|---|---|---|---|
| 机械手 hand | `AppraisalItemType.guideItemId = "hand_guide"` | `MultiPageUIManager.OpenUI(6)` | `MultiPageUIManager.CloseUI()` |
| 三明治 ribwich | `AppraisalItemType.guideItemId = "ribwich_guide"` | `MultiPageUIManager.OpenUI(4)` | `MultiPageUIManager.CloseUI()` |
| 等离子匣 fuel | `AppraisalItemType.guideItemId = "fuel_guide"` | `MultiPageUIManager.OpenUI(0)` | `MultiPageUIManager.CloseUI()` |
| 香烟 cigarette | `InsCigaretteHelper.CIGARETTE_TAG` | `PaperUIManager.OpenCigaretteGuide()` | `PaperUIManager.CloseCigaretteGuide()` |
| 食品券 stamp | `InsStampHelper.FOOD_STAMP_TAG` | `PaperUIManager.OpenStampGuide()` | `PaperUIManager.CloseStampGuide()` |
| 注射器 injector | `InsInjectorHelper.INS_INJECTOR_TAG` | `PaperUIManager.OpenInjectorGuide()` | `PaperUIManager.CloseInjectorGuide()` |
| 荧光莓（葡萄） berry | `WineHelper.BERRY_TAG` | `MultiPageUIManager.OpenUI(7)` | `MultiPageUIManager.CloseUI()` |

后续兼容：

- 双击进入鉴定页面：任何带 `INSPECTABLE_TAG` 的新鉴定物品都会自动生效，不需要改代码；
- 指南自动打开：官方新增鉴定物品只要填写 `guideItemId`，就会通过
  `ItemSpawner.Spawn` + 指南物品官方 `onActivateSlotItemFunc` 自动打开，不需要改代码；
- 指南关闭：
  - 已知 7 类使用精确官方关闭方法；
  - 未知新指南在打开前后对 `PaperUIManager.paperUIGroup` 做 UI 快照，关闭新出现的 Paper 面板；
    若新指南使用 `MultiPageUIManager`，调用其官方 `CloseUI()`；
  - 若新指南使用完全独立的 UI 管理器、既不进 Paper 组也不进 MultiPage，则无法自动关闭，会写日志提示。
- 如果官方新增物品既没有 `guideItemId`、也没有已知 tag，双击鉴定仍然生效，只是不自动打开指南。

挂接点：

- `InspectionUIManager.OnInspectItem` **Postfix**：按当前鉴定物品打开对应指南；
- `InspectionUIManager.CloseUI` **Postfix**：关闭本 Mod 自动打开的指南；
- `GuidePanelWatcher.OnDisable`：指南面板关闭时反向关闭鉴定页；
- `StoreUIManager.ExitMagnifyingMode` **Postfix**：原始放大镜模式的兜底关闭；
- Mod 禁用时关闭本 Mod 自动打开的指南。

只关闭"本 Mod 自动打开"的那一个指南，不主动关闭玩家自己打开的其他指南。

### 4.6 双向同步：关闭指南 → 关闭鉴定页

不逐帧轮询，改用 Unity 的事件：

1. 打开指南后，把对应面板登记到 `OpenedGuide.TrackedPanels`：
   - 香烟/食品券/注射器：各自的 `PaperUIManager` 指南面板；
   - 机械手/三明治/等离子匣/荧光莓：`MultiPageUIManager.panel`；
   - 动态新指南：打开前后 `paperUIGroup` 快照中新增的 Paper 面板，以及被打开的 MultiPage 面板。
2. 给每个面板挂 `GuidePanelWatcher`（若还没有）。
3. 面板被关闭/父级禁用/销毁时，Unity 调用 `GuidePanelWatcher.OnDisable()`。
4. `AppraisalGuideBridge.OnGuidePanelDeactivated()`：
   - `_autoOpened == null` → 忽略（本 Mod 自己关闭指南时，状态已先清空）；
   - 还有任一受观察面板 active → 继续等待；
   - 全部关闭 → 清空 `_autoOpened`，若 `InspectionUIManager.panel.activeSelf` 则调用官方 `InspectionUIManager.CloseUI()`。

防递归：

- `CloseAutoGuide()` / `SyncForItem()` 在主动关闭旧指南前先置空 `_autoOpened`；
- 外部关闭时先置空再 `CloseUI()`，`CloseUI` Postfix 的 `CloseAutoGuide()` 变成 no-op；
- 切换物品时旧面板的 `OnDisable` 不会误关新鉴定页。

没有 `Update`，事件只在面板真正关闭时触发，性能开销可忽略。

### 4.7 分项开关：每种物品的指南自动打开（1.1.0）

**入口：游戏原生的模组配置面板。** 官方指南把"模组自身的设置"指定放在这里（`ModHelper.GetConfig` + `Define`）：
游戏负责在"模组"菜单本 Mod 的齿轮按钮后生成面板、保存到 `ModConfigs/<ModID>.json`、下次启动恢复，并绘制"恢复默认 / 应用"。
本 Mod 不写 UI、不读写文件。该面板目前只能从主菜单进入（游戏原生限制）。

行为：

- 7 类已知指南（`AppraisalGuideKind` 的 Hand / Ribwich / Fuel / Cigarette / Stamp / Injector / Berry）各一个 `bool` 条目，默认 `true`；
- `SyncForItem` 在解析出指南种类后、打开之前调用 `GuideSwitches.IsEnabled(kind)`，关着就不打开（上一个指南仍先关闭）；
- `AppraisalGuideKind.None`（官方后续新增、走动态指南路径的物品）没有开关，保持自动打开；
- 条目未定义或配置系统异常时 `IsEnabled` 返回 `true`，与 1.0.0 行为一致；
- 从 1.0.0 升级：配置文件里没有这些键 → 取默认值 → 行为不变。

0.46D 签名核对（游戏自带 Mono.Cecil，2026-12-20）：

| 成员 | 0.46D 实际签名 | 备注 |
|---|---|---|
| `ModHelper.GetConfig` | `public static ModConfig GetConfig(String modId)` | |
| `ModConfig.Define`（bool） | `public ConfigEntry<bool> Define(String key, Boolean defaultValue, String section, Func<String> label, Func<String> tooltip = null, Boolean requiresRestart = false)` | `section` 是**固定字符串**，不是函数 |
| `ConfigEntry<T>` | `T Value { get; }`、`T Default { get; }`、`void Set(T)`、`void Reset()`、`event Action<T> OnChanged` | `Value` 始终是当前已保存的值 |
| `ModConfig` | `Save()`、`ResetToDefaults()`、`Entries`、`Sections`、`HasEntries` | 均由游戏调用 |
| `ModHelper.GetLocalized` | `public static String GetLocalized(String modId, String key, params Object[] args)` | 当前语言 → `en` → 键本身（一次性警告） |
| `ModHook.OnModConfigApplied` | `event Action<String>`（modId） | 未使用：开关在每次打开指南时读 `Value` |
| `LocHelper.GetLocalizedOrDefault` | `public static String GetLocalizedOrDefault(String table, String key, String englishFallback, Object[] arguments)` | 先 `HasEntry(table, key)`：有则取游戏文本，无则返回 `englishFallback`（并 `Debug.Log` 一次） |
| `LocHelper.GetLocalizedItem` | `public static String GetLocalizedItem(String key, Object[] arguments)`，即 `Get("Item", key, arguments)` | 物品工厂方法用它给 `GameItem.name` 赋值 |

**开关名称取游戏原文本。** 条目的 `label` 是函数，游戏在构建面板时才求值（此时本地化资源已就绪，
所以在 lambda 里调用 `GetLocalized` 是安全的；`Init`/`OnEnable` 中直接调用则不安全）。
求值链：`LocHelper.GetLocalizedOrDefault("Item", <物品名键>, <本 Mod 回退文本>)`
→ 游戏有该条目就返回游戏自己的物品名（跟随游戏语言，11 种语言全覆盖），否则返回本 Mod `Localization/<语言>.csv` 的回退文本。

物品名键取自各物品的官方工厂方法 IL（`MiscItemDirectory.Hand` / `Ribwich` / `PlasmaFuel` / `FoodStamp`、
`AmenitiesItemDirectory.PacketCigaretteRed`、`MedsItemDirectory.ImmunivaxInjector`、`WineDirectory.WineBerry`）；
中英文原文用 UnityPy 从游戏语言包 `localization-string-tables-*.bundle` 的 `Item_en` / `Item_zh` 表读出（条目布局：`m_Id:int64` + 字符串）：

| 开关（`AppraisalGuideKind`） | 物品 ID | `Item` 表名称键 | 游戏英文 | 游戏简中 | 本 Mod 回退键 |
|---|---|---|---|---|---|
| Hand 机械手 | `hand` | `item_hand` | Cybernetic Hand | 仿生机械手 | `item_hand` |
| Ribwich 三明治 | `ribwich` | `item_ribwich_name` | Packaged Rib Sandwich | 袋装肋排三明治 | `item_ribwich` |
| Fuel 等离子匣 | `plasma_fuel_cell` | `item_plasma_fuel_name` | Plasma Cartridge | 等离子燃料匣 | `item_fuel` |
| Cigarette 香烟 | `cig_red` | `item_packet_red_cigarette_name` | Pack of Hemingway Cigarettes | 一包海明威香烟 | `item_cigarette` |
| Stamp 食品券 | `food_stamp` | `item_food_stamp_name` | Food Stamp | 食品券 | `item_stamp` |
| Injector 注射器 | `injector_purple_large` | `item_large_purple_injector_name` | Immunivax Injector | 免疫宁注射器 | `item_injector` |
| Berry 荧光莓 | `wine_berry` | `item_wine_berry_name` | BloomBerry | 荧光莓 | `item_berry` |

没有采用的取法（及原因）：

| 候选 | 不采用的原因 |
|---|---|
| `GeneralHelper.GetDisplayNameFromID(itemID)` | 依赖 `PlayerStore.Instance`（主菜单阶段存档未载入，可能为空），且会调用 `DirectoryMaster.Item` **实际生成一个物品**并写入 `itemDisplayNameCache` |
| `AppraisalItemType.GetDisplayName()` / `displayName` | 只覆盖登记过的 hand / ribwich / fuel；没有 `displayName` 时同样落到 `GetDisplayNameFromID` |
| `ItemSpawner.Spawn(id).name` | 只为取名字而生成物品，有副作用 |
| `LocHelper.GetLocalizedItem` / `LocHelper.GetLocalized`（无回退版本） | 底层 `LocHelper.Get` 在缺条目时返回 Unity Localization 的提示文本或键名，无法可靠判断"是否取到" |

分区标题：`Define` 的 `section` 在 0.46D 是 `string`，无法本地化，使用固定双语 `"自动打开指南 / Auto-open Guides"`
（与本 Mod 名称写法一致）。本地化只提供 `en.csv`、`zh.csv`（各 7 条回退文本，照抄游戏原文）；
其他 9 种语言的游戏文本由 `LocHelper` 直接提供，回退文本缺失时按游戏规则回退英文。

## 5. 工程结构

```
BetterAppraisalExperience/
├─ BetterAppraisalExperience.csproj   # netstandard2.1，引用游戏 Managed 程序集
├─ manifest.xml                       # 游戏原生清单
├─ src/
│  ├─ BetterAppraisalExperienceMod.cs # IMod 入口：挂载/撤销补丁
│  ├─ DoubleClickAppraisalPatch.cs    # Harmony Prefix：官方双击动作
│  ├─ AppraisalBridge.cs              # 只调用官方接口的桥接
│  ├─ AppraisalGuideBridge.cs         # 鉴定页 ↔ 官方指南开关
│  ├─ GuideSwitches.cs                # 指南自动打开的分项开关（游戏原生模组配置）
│  ├─ InspectionGuidePatches.cs       # OnInspectItem / CloseUI / ExitMagnifyingMode 挂接
│  ├─ GuidePanelWatcher.cs            # 面板 OnDisable → 关闭鉴定页（事件驱动）
│  ├─ ModLog.cs                       # 统一日志前缀
│  └─ AssemblyInfo.cs
├─ Localization/                      # en.csv / zh.csv：开关名称的回退文本（游戏直接加载）
├─ Content/workshop_description.txt   # 工坊说明草稿
├─ scripts/                           # 部署 / 打包 / 上传
└─ docs/game-logic.md                 # 本文
```

## 6. 本地验证清单（SDK 就绪后执行）

1. `dotnet build BetterAppraisalExperience.csproj -c Release` 成功。
2. `scripts\deploy.ps1` 复制到 `<游戏>\Mods\BetterAppraisalExperience`。
3. 启动游戏 → 标题画面 Mods → 启用 → 重启。
4. `Player.log` 出现：
   - `[ModLoader] Loading: BetterAppraisalExperience.dll`
   - `[ModLoader] Harmony: 1 method(s) patched`（或 ≥1）
   - `[ModLoader] Initialized: 更好的鉴定体验 ...`
   - 无 Exception / MissingMethodException。
5. 无需客人、拥有放大镜：双击可鉴定物品 → 直接打开鉴定页面（不进入放大镜/瞄准模式）。
6. 7 类有指南的物品（机械手/三明治/等离子匣/香烟/食品券/注射器/荧光莓）：鉴定页面打开时自动打开对应指南。
7. 在鉴定页面内切换物品：上一份指南关闭，对应新物品的指南打开。
8. 关闭鉴定页面（关闭按钮/ESC）→ 自动打开的指南同步关闭。
9. 关闭指南（关闭按钮/ESC）→ 对应鉴定页面同步关闭。
10. 荧光莓：打开鉴定页面时自动打开《荧光莓果酿发酵指南》。
11. 玩家手动打开其他指南：关闭它不应被本 Mod 误关鉴定页。
12. 普通物品双击 → 原版检视窗口不变。
13. 未拥有放大镜 → 不触发。
14. 与《鉴定优化》(`AppraisalOptimize`) 同时启用 → 鉴定 UI 与指南正常，无报错。
15. 禁用本 Mod → 原版拖拽鉴定恢复，指南保持原版行为。
16. 香烟回归：双击香烟打开鉴定页，不出现打标签界面；打标签机自身功能不受影响。
17. （1.1.0）`Mods\BetterAppraisalExperience\` 下存在 `Localization\en.csv`、`zh.csv`。
18. （1.1.0）主菜单 → Mods → 本 Mod 齿轮：出现「自动打开指南 / Auto-open Guides」分区，7 个开关全部默认开启，名称为当前语言的游戏物品名。
19. （1.1.0）关掉某一类（如香烟）→ 应用 → 进存档鉴定该物品：鉴定页正常打开但不自动打开指南，其他 6 类仍正常；日志出现 `已按设置跳过自动打开指南：Cigarette`。
20. （1.1.0）点「恢复默认」→ 应用：7 个重新全开。
21. （1.1.0）切换游戏语言后重新打开面板：开关名称跟随变化。
22. （1.1.0）`Player.log` 出现 `已注册指南自动打开开关 7 项，默认全部开启`，且没有 `Localization key ... not found` 警告。

## 7. 风险与备选

| 风险 | 应对 |
|---|---|
| 未来版本 `DoubleClickAction` 不再被调用 | 改用 patch `ItemMouseDoubleClickHandler.OnEventUpdate` 中 `isDoubleClick && lastClickedItem` 的同一分支；两者都是游戏原生双击路径 |
| 玩家有多个放大镜/工具 | `FindUsableMagnifier` 先按官方 ID `identifier == "magnifier"` 精确筛选，再用 `MayTarget/CanTarget` 选出可用项；打标签机等共享标签的工具不会入选 |
| 游戏设置为单击交互时，双击第一下可能先打开检视窗口 | 本 Mod 只接管双击动作；实测确认后在 README 提示，建议使用双击交互设置 |
| 游戏更新导致类/方法改名 | Harmony 按名称解析，失败时补丁不生效并写日志，不崩溃；更新目标版本号后重新验证 |
| 与其它鉴定类 Mod 冲突 | 本 Mod 只调用原版 `Target` 链路，不修改 `InspectionUIManager` 实现；进行共存测试 |
| 指南窗口被鉴定 UI 遮挡或层级不对 | 实测确认；如果不可见，调整打开时机或改用指南物品自身的官方激活回调 |
| 官方新增指南的激活回调依赖 `GameInventory/SlotMarker` 参数 | 动态打开时传入 `null`；回调异常会记录日志并回退，不影响鉴定主流程 |
| 新指南 UI 完全独立于 `PaperUIManager/MultiPageUIManager` | 打开可自动；反方向无法观察关闭，写日志提示 |
| 动态关闭使用 Paper 面板快照 + `SetActive(false)` | 仅用于未知新指南；已知 7 类仍走官方关闭方法 |
| MultiPage 指南书籍索引随版本变化 | 索引 0/4/6/7 来自 `MiscItemDirectory` 指南物品的官方激活回调；版本更新后重新核对 |
| 玩家在鉴定前已打开同一指南 | 仍登记面板；之后关闭它会按"关闭指南"处理 |
| `OnDisable` 由场景切换/父级禁用触发 | 先清空状态再判断 `InspectionUIManager.panel`；空引用保护 |
| 指南开关方法改名 | 调用处全部用公开方法；补丁异常会写日志并回退，不影响鉴定主流程 |
| 游戏更新后改名或删除 `Item` 表的物品名条目 | `GetLocalizedOrDefault` 回退到本 Mod `Localization` 的中英文回退文本（照抄当时的游戏原文）；版本更新后重新核对 4.7 的名称键 |
| `LocHelper` / `ModHelper.GetConfig` 签名变化 | 强类型调用，编译期即暴露；`Define` 抛异常时清空条目并全部按开启处理，行为退回 1.0.0 |
| 主菜单打开面板时 `Item` 字符串表尚未加载 | `HasEntry` 取不到表即走回退文本；异常被 `Label` 捕获，不会冒泡到游戏的配置面板 |
| 配置面板没有游戏内入口 | 游戏原生限制（官方指南"模组配置"一节）；README「设置」已说明 |

## 8. 反编译与日志方法

- 游戏目录自带 `Mono.Cecil`（`Unity.Burst.Cecil.dll` / `DseCecil.dll`），可用 PowerShell 读取 `Assembly-CSharp.dll`：
  - 读取类型：`[Mono.Cecil.AssemblyDefinition]::ReadAssembly(路径).MainModule.Types`
  - 查看方法体 IL：`MethodDefinition.Body.Instructions`
- 日志位置：`C:\Users\<用户名>\AppData\LocalLow\Questing Goose Studio\Probably Stolen\Player.log`
- 本 Mod 日志前缀：`[BetterAppraisalExperience]`
- 关键日志：
  - 启用：`已启用：拥有放大镜时，双击可鉴定物品直接打开鉴定页面`
  - 配置（1.1.0）：`已注册指南自动打开开关 7 项，默认全部开启`；跳过时 `已按设置跳过自动打开指南：<Kind>`
  - 成功：`已执行原版放大镜目标逻辑（打开鉴定页面）`
  - 指南打开：`已通过官方指南激活回调打开指南：<id>` / 已知指南无额外日志
  - 反向关闭：`指南被关闭，同步关闭鉴定页面`
  - 异常：`动态打开指南失败` / `动态关闭指南失败`

## 9. 编译前静态核对（2026-11-07，游戏 0.46D）

使用游戏自带 Mono.Cecil 对 `Assembly-CSharp.dll` 与 `0Harmony.dll` 做了签名核对，全部匹配：

| 类型/成员 | 核对结果 |
|---|---|
| `HarmonyLib.Harmony` | `ctor(string)`、`PatchAll(Assembly)`、`UnpatchAll(string)` 均存在 |
| `HarmonyLib.HarmonyPatch` | `ctor(Type, string)` 存在 |
| `ItemMouseDoubleClickHandler` | public；`DoubleClickAction(GameItem newItem, Vector2 mousePosition)` private（因此代码用 `__args`，不依赖参数名） |
| `EmporiumEntry.Instance` | public static；`GetAllOwnedItemsByTag(string)` public，返回 `List<GameItem>` |
| `GameItem` | public；`MayTarget(GameItem)`、`CanTarget(GameItem)`、`Target(GameItem)` 均 public |
| `GameItem.identifier` | public 属性；放大镜物品 ID 为 `"magnifier"` |
| `ToolDirectory.MAGNIFYING_GLASS` | public static；放大镜和打标签机共享，不能单独区分 |
| `InspectionUIManager` | public；`OnInspectItem(GameItem)`、`CloseUI()`、`panel` 均 public |
| `PaperUIManager` | public；`cigaretteGuidePanel`、`foodStampGuidePanel`、`injectorGuidePanel`、`paperUIGroup` 均 public |
| `MultiPageUIManager` | public；`panel` public |
| `IMod` | `Init(ModManifest)`、`OnEnable()`、`OnDisable()` |
| `ModManifest` | `ID / Name / Author / ModVersion / Description / GameVersions / Prerequisites / Assemblies / Capabilities` |
| `AppraisalItemRegistry.Find(GameItem)` | public static |
| `AppraisalItemType.guideItemId` | public 字段 |
| `ItemSpawner.Spawn(string itemID)` | public static；按物品 ID 创建官方物品 |
| `GameItem.onActivateSlotItemFunc` | public（继承自 `GameItemFunc`）；双击指南物品执行的官方回调 |
| `PaperUIManager` | public；`Open/CloseCigaretteGuide`、`Open/CloseStampGuide`、`Open/CloseInjectorGuide` public；`paperUIGroup` public |
| `MultiPageUIManager` | public；`OpenUI(int)`、`CloseUI()` public；`panel` public |
| 指南 tag | `InsCigaretteHelper.CIGARETTE_TAG`、`InsStampHelper.FOOD_STAMP_TAG`、`InsInjectorHelper.INS_INJECTOR_TAG`、`RibwichHelper.RIBWICH_TAG`、`PlasmaHelper.PLASMA_CELL_TAG`、`AppHandHelper.HAND_TAG`、`WineHelper.BERRY_TAG` 均 public static |

补充说明：

- `StoreMagnifyingGlass` 是商店的放大镜/瞄准模式入口，要求有客人并会切 `shootingCamera`；本 Mod 不使用它，只调用原版工具目标动作 `GameItem.Target`。
- 指南关闭观察使用挂在指南面板上的 `GuidePanelWatcher.OnDisable`，没有 `Update`/轮询；`OnDisable` 只在面板关闭/父级禁用/销毁时触发。
- `DoubleClickAction` 的体积很小，理论上存在被 Mono JIT 内联的可能；若实测补丁未触发，按第 7 节备选方案改 patch `OnEventUpdate` 的同一双击分支。

### 9.1 追加核对（2026-12-20，1.1.0，游戏 0.46D）

用游戏自带 `Unity.Burst.Cecil.dll` 核对了模组配置、本地化与游戏物品文本接口，全部与 1.1.0 的代码匹配，构建 0 警告 0 错误。
签名、物品名键、中英文原文以及没有采用的候选取法见 4.7。

说明：PowerShell 逐条解释 IL 做全程序集扫描非常慢（5 分钟未完成）；改为在 PowerShell 里 `Add-Type` 内嵌一段 C#
（引用 `Unity.Burst.Cecil.dll`，需 `using Mono.Collections.Generic;`）后几秒完成，后续核对沿用这个办法。

