using System;
using System.Collections.Generic;
using UnityEngine;

namespace BetterAppraisalExperience;

/// <summary>
/// 鉴定页面与游戏内置指南的桥接。
///
/// 官方绑定：
///   · AppraisalItemType.guideItemId 是官方提供的"鉴定物品 → 指南物品 ID"绑定；
///   · 已知 ID 使用精确的官方开关方法；
///   · 未知新 ID 用 ItemSpawner.Spawn(guideItemId) 创建官方指南物品，
///     再执行该物品的 onActivateSlotItemFunc —— 即游戏里双击指南物品时执行的同一个官方回调。
///
/// 关闭：
///   · 已知指南使用 PaperUIManager / MultiPageUIManager 的精确官方关闭方法；
///   · 未知新指南通过打开前后的 UI 快照关闭新出现的 Paper 面板；若新指南使用
///     MultiPageUIManager，则调用其官方 CloseUI。
///
/// 不修改任何指南内容或鉴定规则。
/// </summary>
internal static class AppraisalGuideBridge
{
    // MultiPageUIManager.OpenUI 的书籍索引，取自 MiscItemDirectory 各指南物品的官方双击回调。
    private const int FuelGuideBookIndex = 0;
    private const int RibwichGuideBookIndex = 4;
    private const int HandGuideBookIndex = 6;
    private const int BerryGuideBookIndex = 7; // 荧光莓果酿发酵指南（WineGuide）

    // 已知官方 guideItemId → 指南类型，用于精确的官方开关。
    private static readonly Dictionary<string, AppraisalGuideKind> GuideIdKinds =
        new Dictionary<string, AppraisalGuideKind>(StringComparer.Ordinal)
        {
            ["hand_guide"] = AppraisalGuideKind.Hand,
            ["ribwich_guide"] = AppraisalGuideKind.Ribwich,
            ["fuel_guide"] = AppraisalGuideKind.Fuel,
            ["cigarette_guide"] = AppraisalGuideKind.Cigarette,
            ["stamp_guide"] = AppraisalGuideKind.Stamp,
            ["injector_guide"] = AppraisalGuideKind.Injector,
        };

    private static OpenedGuide? _autoOpened;

    internal static void SyncForItem(GameItem item)
    {
        var next = Resolve(item);
        CloseAutoGuide();

        if (next == null)
        {
            return;
        }

        // 玩家在模组配置里关掉了这类物品的指南自动打开：不开（上一个指南已在上面关闭）。
        // 官方后续新增的物品（Kind.None）没有单独开关，始终放行。
        if (!GuideSwitches.IsEnabled(next.Kind))
        {
            ModLog.Info($"已按设置跳过自动打开指南：{next.Kind}");
            return;
        }

        var opened = next.Kind != AppraisalGuideKind.None
            ? OpenKnown(next.Kind)
            : OpenDynamic(next.GuideItemId ?? string.Empty);

        if (opened != null)
        {
            _autoOpened = opened;
        }
    }

    internal static void CloseAutoGuide()
    {
        var opened = _autoOpened;
        if (opened == null)
        {
            return;
        }

        _autoOpened = null;
        Close(opened);
    }

    /// <summary>
    /// 由 GuidePanelWatcher.OnDisable 调用：指南面板被关闭时，反向关闭鉴定页面。
    /// 多个面板时，只有最后一个也关闭才触发。
    /// </summary>
    internal static void OnGuidePanelDeactivated()
    {
        var opened = _autoOpened;
        if (opened == null)
        {
            return;
        }

        if (opened.HasOpenPanel())
        {
            return;
        }

        _autoOpened = null;

        var ui = InspectionUIManager.Instance;
        if (ui == null || ui.panel == null || !ui.panel.activeSelf)
        {
            return;
        }

        ModLog.Info("指南被关闭，同步关闭鉴定页面");
        ui.CloseUI();
    }

    private static GuideTarget? Resolve(GameItem item)
    {
        if (item == null)
        {
            return null;
        }

        // 1) 官方绑定：AppraisalItemType.guideItemId。
        var type = AppraisalItemRegistry.Find(item);
        if (type != null && !string.IsNullOrEmpty(type.guideItemId))
        {
            if (GuideIdKinds.TryGetValue(type.guideItemId, out var kind))
            {
                return new GuideTarget(kind, type.guideItemId);
            }

            // 官方新增、尚未内置映射的新指南：动态执行指南物品自己的官方激活回调。
            return new GuideTarget(AppraisalGuideKind.None, type.guideItemId);
        }

        // 2) 未登记到 AppraisalItemType 的鉴定物品：用各自 Helper 的官方 tag 绑定。
        if (item.IsTag(InsCigaretteHelper.CIGARETTE_TAG))
        {
            return new GuideTarget(AppraisalGuideKind.Cigarette, null);
        }

        if (item.IsTag(InsStampHelper.FOOD_STAMP_TAG))
        {
            return new GuideTarget(AppraisalGuideKind.Stamp, null);
        }

        if (item.IsTag(InsInjectorHelper.INS_INJECTOR_TAG))
        {
            return new GuideTarget(AppraisalGuideKind.Injector, null);
        }

        // 荧光莓（葡萄）对应《荧光莓果酿发酵指南》。
        if (item.IsTag(WineHelper.BERRY_TAG))
        {
            return new GuideTarget(AppraisalGuideKind.Berry, null);
        }

        // 3) 兜底：registry 未返回时，用官方 tag 识别 3 类价值鉴定物品。
        if (item.IsTag(AppHandHelper.HAND_TAG))
        {
            return new GuideTarget(AppraisalGuideKind.Hand, null);
        }

        if (item.IsTag(PlasmaHelper.PLASMA_CELL_TAG))
        {
            return new GuideTarget(AppraisalGuideKind.Fuel, null);
        }

        if (item.IsTag(RibwichHelper.RIBWICH_TAG))
        {
            return new GuideTarget(AppraisalGuideKind.Ribwich, null);
        }

        // 未知鉴定物品：不打开指南；双击进入鉴定页面本身仍然自动生效。
        return null;
    }

    private static OpenedGuide? OpenKnown(AppraisalGuideKind kind)
    {
        if (!Open(kind))
        {
            return null;
        }

        var panels = new List<GameObject>();
        switch (kind)
        {
            case AppraisalGuideKind.Cigarette:
            {
                var paper = PaperUIManager.Instance;
                if (paper != null)
                {
                    AddPanel(panels, paper.cigaretteGuidePanel);
                }

                break;
            }
            case AppraisalGuideKind.Stamp:
            {
                var paper = PaperUIManager.Instance;
                if (paper != null)
                {
                    AddPanel(panels, paper.foodStampGuidePanel);
                }

                break;
            }
            case AppraisalGuideKind.Injector:
            {
                var paper = PaperUIManager.Instance;
                if (paper != null)
                {
                    AddPanel(panels, paper.injectorGuidePanel);
                }

                break;
            }
            case AppraisalGuideKind.Hand:
            case AppraisalGuideKind.Fuel:
            case AppraisalGuideKind.Ribwich:
            case AppraisalGuideKind.Berry:
            {
                var multiPage = MultiPageUIManager.Instance;
                if (multiPage != null)
                {
                    AddPanel(panels, multiPage.panel);
                }

                break;
            }
        }

        AttachWatchers(panels);
        if (panels.Count == 0)
        {
            ModLog.Warn($"没有找到可观察的指南面板，关闭指南不会同步关闭鉴定页面：{kind}");
        }

        return new OpenedGuide(kind) { TrackedPanels = panels };
    }

    /// <summary>
    /// 动态打开：用官方 ItemSpawner 创建 guideItemId 对应的指南物品，
    /// 再执行该物品的官方激活回调（与双击指南物品一致）。
    /// </summary>
    private static OpenedGuide? OpenDynamic(string guideItemId)
    {
        if (string.IsNullOrEmpty(guideItemId))
        {
            return null;
        }

        try
        {
            var guide = ItemSpawner.Spawn(guideItemId);
            if (guide == null)
            {
                ModLog.Warn($"无法创建指南物品：{guideItemId}");
                return null;
            }

            var activate = guide.onActivateSlotItemFunc;
            if (activate == null)
            {
                ModLog.Warn($"指南物品没有激活回调：{guideItemId}");
                return null;
            }

            var paper = PaperUIManager.Instance;
            var multiPage = MultiPageUIManager.Instance;
            var paperBefore = SnapshotPaper(paper);
            var multiPageWasOpen = IsMultiPageOpen(multiPage);

            activate(guide, null, null);

            var newPanels = DiffNewPanels(paper, paperBefore);
            var multiPageOpened = !multiPageWasOpen && IsMultiPageOpen(multiPage);

            var trackedPanels = new List<GameObject>();
            if (newPanels != null)
            {
                trackedPanels.AddRange(newPanels);
            }

            if (multiPageOpened && multiPage != null)
            {
                AddPanel(trackedPanels, multiPage.panel);
            }

            AttachWatchers(trackedPanels);
            if (trackedPanels.Count == 0)
            {
                ModLog.Warn($"新指南没有可观察面板，关闭指南不会同步关闭鉴定页面：{guideItemId}");
            }

            ModLog.Info($"已通过官方指南激活回调打开指南：{guideItemId}");
            return new OpenedGuide(AppraisalGuideKind.None)
            {
                GuideItemId = guideItemId,
                OpenedPanels = newPanels,
                OpenedMultiPage = multiPageOpened,
                TrackedPanels = trackedPanels,
            };
        }
        catch (Exception ex)
        {
            ModLog.Error($"动态打开指南失败（{guideItemId}）：{ex}");
            return null;
        }
    }

    private static void AddPanel(List<GameObject> panels, GameObject? panel)
    {
        if (panel != null)
        {
            panels.Add(panel);
        }
    }

    private static void AttachWatchers(List<GameObject> panels)
    {
        for (var i = 0; i < panels.Count; i++)
        {
            var panel = panels[i];
            if (panel != null && panel.GetComponent<GuidePanelWatcher>() == null)
            {
                panel.AddComponent<GuidePanelWatcher>();
            }
        }
    }

    private static void Close(OpenedGuide opened)
    {
        if (opened.Kind != AppraisalGuideKind.None)
        {
            CloseKnown(opened.Kind);
            return;
        }

        CloseDynamic(opened);
    }

    private static void CloseDynamic(OpenedGuide opened)
    {
        try
        {
            if (opened.OpenedMultiPage)
            {
                var multiPage = MultiPageUIManager.Instance;
                if (multiPage != null)
                {
                    multiPage.CloseUI();
                }
            }

            if (opened.OpenedPanels != null)
            {
                for (var i = 0; i < opened.OpenedPanels.Count; i++)
                {
                    var panel = opened.OpenedPanels[i];
                    if (panel != null)
                    {
                        panel.SetActive(false);
                    }
                }

                ModLog.Info($"已关闭自动打开的新指南：{opened.GuideItemId}");
                return;
            }

            if (!opened.OpenedMultiPage)
            {
                ModLog.Warn($"新指南 UI 不在 PaperUIManager/MultiPageUIManager 中，无法自动关闭：{opened.GuideItemId}");
            }
        }
        catch (Exception ex)
        {
            ModLog.Error($"动态关闭指南失败（{opened.GuideItemId}）：{ex}");
        }
    }

    private static Dictionary<GameObject, bool>? SnapshotPaper(PaperUIManager? paper)
    {
        if (paper == null || paper.paperUIGroup == null)
        {
            return null;
        }

        var snapshot = new Dictionary<GameObject, bool>();
        foreach (Transform child in paper.paperUIGroup.transform)
        {
            snapshot[child.gameObject] = child.gameObject.activeSelf;
        }

        return snapshot;
    }

    private static List<GameObject>? DiffNewPanels(PaperUIManager? paper, Dictionary<GameObject, bool>? before)
    {
        if (paper == null || paper.paperUIGroup == null)
        {
            return null;
        }

        var panels = new List<GameObject>();
        foreach (Transform child in paper.paperUIGroup.transform)
        {
            var panel = child.gameObject;
            var wasActive = before != null &&
                            before.TryGetValue(panel, out var state) &&
                            state;

            if (panel.activeSelf && !wasActive)
            {
                panels.Add(panel);
            }
        }

        return panels.Count > 0 ? panels : null;
    }

    private static bool IsMultiPageOpen(MultiPageUIManager? multiPage)
    {
        return multiPage != null && multiPage.panel != null && multiPage.panel.activeSelf;
    }

    private static bool Open(AppraisalGuideKind kind)
    {
        switch (kind)
        {
            case AppraisalGuideKind.Cigarette:
            {
                var ui = PaperUIManager.Instance;
                if (ui == null)
                {
                    return false;
                }

                ui.OpenCigaretteGuide();
                return true;
            }
            case AppraisalGuideKind.Stamp:
            {
                var ui = PaperUIManager.Instance;
                if (ui == null)
                {
                    return false;
                }

                ui.OpenStampGuide();
                return true;
            }
            case AppraisalGuideKind.Injector:
            {
                var ui = PaperUIManager.Instance;
                if (ui == null)
                {
                    return false;
                }

                ui.OpenInjectorGuide();
                return true;
            }
            case AppraisalGuideKind.Hand:
            {
                var ui = MultiPageUIManager.Instance;
                if (ui == null)
                {
                    return false;
                }

                ui.OpenUI(HandGuideBookIndex);
                return true;
            }
            case AppraisalGuideKind.Fuel:
            {
                var ui = MultiPageUIManager.Instance;
                if (ui == null)
                {
                    return false;
                }

                ui.OpenUI(FuelGuideBookIndex);
                return true;
            }
            case AppraisalGuideKind.Ribwich:
            {
                var ui = MultiPageUIManager.Instance;
                if (ui == null)
                {
                    return false;
                }

                ui.OpenUI(RibwichGuideBookIndex);
                return true;
            }
            case AppraisalGuideKind.Berry:
            {
                var ui = MultiPageUIManager.Instance;
                if (ui == null)
                {
                    return false;
                }

                ui.OpenUI(BerryGuideBookIndex);
                return true;
            }
            default:
                return false;
        }
    }

    private static void CloseKnown(AppraisalGuideKind kind)
    {
        switch (kind)
        {
            case AppraisalGuideKind.Cigarette:
            {
                var ui = PaperUIManager.Instance;
                if (ui != null)
                {
                    ui.CloseCigaretteGuide();
                }

                break;
            }
            case AppraisalGuideKind.Stamp:
            {
                var ui = PaperUIManager.Instance;
                if (ui != null)
                {
                    ui.CloseStampGuide();
                }

                break;
            }
            case AppraisalGuideKind.Injector:
            {
                var ui = PaperUIManager.Instance;
                if (ui != null)
                {
                    ui.CloseInjectorGuide();
                }

                break;
            }
            case AppraisalGuideKind.Hand:
            case AppraisalGuideKind.Fuel:
            case AppraisalGuideKind.Ribwich:
            case AppraisalGuideKind.Berry:
            {
                var ui = MultiPageUIManager.Instance;
                if (ui != null)
                {
                    ui.CloseUI();
                }

                break;
            }
        }
    }

    private sealed class OpenedGuide
    {
        internal OpenedGuide(AppraisalGuideKind kind)
        {
            Kind = kind;
        }

        internal AppraisalGuideKind Kind { get; }

        internal string? GuideItemId { get; init; }

        internal List<GameObject>? OpenedPanels { get; init; }

        internal bool OpenedMultiPage { get; init; }

        internal List<GameObject>? TrackedPanels { get; init; }

        internal bool HasOpenPanel()
        {
            if (TrackedPanels == null)
            {
                return false;
            }

            for (var i = 0; i < TrackedPanels.Count; i++)
            {
                var panel = TrackedPanels[i];
                if (panel != null && panel.activeSelf)
                {
                    return true;
                }
            }

            return false;
        }
    }

    private sealed class GuideTarget
    {
        internal GuideTarget(AppraisalGuideKind kind, string? guideItemId)
        {
            Kind = kind;
            GuideItemId = guideItemId;
        }

        internal AppraisalGuideKind Kind { get; }

        internal string? GuideItemId { get; }
    }
}

internal enum AppraisalGuideKind
{
    None,
    Cigarette,
    Stamp,
    Injector,
    Hand,
    Fuel,
    Ribwich,
    Berry,
}
