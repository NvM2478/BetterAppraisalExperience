using System;
using System.Collections.Generic;

namespace BetterAppraisalExperience;

/// <summary>
/// 鉴定页面与游戏内置指南的桥接。
///
/// 官方绑定：
///   · AppraisalItemType.guideItemId 提供指南物品 ID（hand / ribwich / fuel 已登记）；
///   · cigarette / stamp / injector / berry 没有登记进 AppraisalItemType，使用各 Helper 的官方 tag 绑定；
///   · 荧光莓（葡萄）对应《荧光莓果酿发酵指南》（WineGuide）。
///
/// 打开/关闭全部复用游戏指南物品"双击激活"回调实际调用的官方方法：
///   · PaperUIManager.OpenCigaretteGuide / CloseCigaretteGuide
///   · PaperUIManager.OpenStampGuide / CloseStampGuide
///   · PaperUIManager.OpenInjectorGuide / CloseInjectorGuide
///   · MultiPageUIManager.OpenUI(index) / CloseUI()
/// 不修改任何指南内容或鉴定规则。
/// </summary>
internal static class AppraisalGuideBridge
{
    // MultiPageUIManager.OpenUI 的书籍索引，取自 MiscItemDirectory 各指南物品的官方双击回调。
    private const int FuelGuideBookIndex = 0;
    private const int RibwichGuideBookIndex = 4;
    private const int HandGuideBookIndex = 6;
    private const int BerryGuideBookIndex = 7; // 荧光莓果酿发酵指南（WineGuide）

    // 已知官方 guideItemId → 指南类型。新增官方鉴定物品若复用这些指南 ID，会自动生效。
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

    private static AppraisalGuideKind _autoOpened = AppraisalGuideKind.None;

    internal static void SyncForItem(GameItem item)
    {
        var next = Resolve(item);

        if (_autoOpened != AppraisalGuideKind.None)
        {
            Close(_autoOpened);
            _autoOpened = AppraisalGuideKind.None;
        }

        if (next == AppraisalGuideKind.None)
        {
            return;
        }

        if (Open(next))
        {
            _autoOpened = next;
            ModLog.Info($"已自动打开鉴定指南：{next}");
        }
    }

    internal static void CloseAutoGuide()
    {
        if (_autoOpened == AppraisalGuideKind.None)
        {
            return;
        }

        var kind = _autoOpened;
        _autoOpened = AppraisalGuideKind.None;
        Close(kind);
    }

    private static AppraisalGuideKind Resolve(GameItem item)
    {
        if (item == null)
        {
            return AppraisalGuideKind.None;
        }

        // 1) 官方绑定：AppraisalItemType.guideItemId。
        //    已登记的有 hand / ribwich / fuel；若官方以后新增鉴定物品并复用这些指南 ID，会自动命中。
        var type = AppraisalItemRegistry.Find(item);
        if (type != null && !string.IsNullOrEmpty(type.guideItemId) &&
            GuideIdKinds.TryGetValue(type.guideItemId, out var boundKind))
        {
            return boundKind;
        }

        // 2) 未登记到 AppraisalItemType 的鉴定物品：用各自 Helper 的官方 tag 绑定。
        if (item.IsTag(InsCigaretteHelper.CIGARETTE_TAG))
        {
            return AppraisalGuideKind.Cigarette;
        }

        if (item.IsTag(InsStampHelper.FOOD_STAMP_TAG))
        {
            return AppraisalGuideKind.Stamp;
        }

        if (item.IsTag(InsInjectorHelper.INS_INJECTOR_TAG))
        {
            return AppraisalGuideKind.Injector;
        }

        // 荧光莓（葡萄）对应《荧光莓果酿发酵指南》。
        if (item.IsTag(WineHelper.BERRY_TAG))
        {
            return AppraisalGuideKind.Berry;
        }

        // 3) 兜底：registry 未返回时，用官方 tag 识别 3 类价值鉴定物品。
        if (item.IsTag(AppHandHelper.HAND_TAG))
        {
            return AppraisalGuideKind.Hand;
        }

        if (item.IsTag(PlasmaHelper.PLASMA_CELL_TAG))
        {
            return AppraisalGuideKind.Fuel;
        }

        if (item.IsTag(RibwichHelper.RIBWICH_TAG))
        {
            return AppraisalGuideKind.Ribwich;
        }

        // 未知鉴定物品：不打开指南；双击进入鉴定页面本身仍然自动生效。
        return AppraisalGuideKind.None;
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

    private static void Close(AppraisalGuideKind kind)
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
