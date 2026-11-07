using System.Collections.Generic;
using UnityEngine;

namespace BetterAppraisalExperience;

/// <summary>
/// 只调用游戏公开接口的桥接层，不包含任何自行实现的业务规则：
///   · 是否拥有放大镜：EmporiumEntry.GetAllOwnedItemsByTag(ToolDirectory.MAGNIFYING_GLASS)
///   · 能否进入鉴定模式：StoreMagnifyingGlass.CanEnterMode / OnClick（内部自带判断）
///   · 目标是否可鉴定：GameItem.MayTarget / GameItem.CanTarget
///   · 执行鉴定：GameItem.Target（原版"拖拽放大镜到物品"的同一方法）
/// </summary>
internal static class AppraisalBridge
{
    /// <summary>
    /// 先通过官方"玩家拥有物品"查询拿到放大镜，再用游戏自己的 MayTarget/CanTarget
    /// 选出第一个能用于该目标的放大镜；没有任何可用项时返回 null。
    /// </summary>
    internal static GameItem? FindUsableMagnifier(GameItem item)
    {
        var emporium = EmporiumEntry.Instance;
        if (emporium == null)
        {
            return null;
        }

        List<GameItem>? owned = emporium.GetAllOwnedItemsByTag(ToolDirectory.MAGNIFYING_GLASS);
        if (owned == null)
        {
            return null;
        }

        for (var i = 0; i < owned.Count; i++)
        {
            var candidate = owned[i];
            if (candidate == null)
            {
                continue;
            }

            // 复用原版对"放大镜能否用于该目标"的全部判断。
            if (candidate.MayTarget(item) && candidate.CanTarget(item))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>
    /// 双击入口。返回 true 表示已交给原版放大镜目标逻辑处理，调用方应拦截原版双击。
    /// 返回 false 表示不满足条件，调用方应继续原版双击行为。
    /// </summary>
    internal static bool TryHandleDoubleClick(GameItem item)
    {
        if (item == null)
        {
            return false;
        }

        // 只接管可鉴定物品；其他物品的双击行为完全保持原版。
        // 该 tag 正是放大镜自身 may/canThisTargetItemFunc 使用的官方判定。
        if (!item.IsTag(InspectableHelper.INSPECTABLE_TAG))
        {
            return false;
        }

        var magnifier = FindUsableMagnifier(item);
        if (magnifier == null)
        {
            return false;
        }

        var storeUi = StoreUIManager.Instance;
        if (storeUi == null)
        {
            return false;
        }

        if (storeUi.isMagnifyingMode)
        {
            AppraisalBridge.ApplyTarget(magnifier, item);
            return true;
        }

        // 优先复用原版"点击放大镜"入口：CanEnterMode 与 EnterMagnifyingMode 的判断都在其内部。
        var glass = Object.FindObjectOfType<StoreMagnifyingGlass>();
        if (glass != null)
        {
            if (!glass.CanEnterMode())
            {
                return false;
            }

            PendingAppraisalDriver.Begin(magnifier, item);
            glass.OnClick();
            return true;
        }

        // 场景内暂时找不到放大镜对象时的兜底：调用游戏公开的 EnterMagnifyingMode，
        // 其内部同样包含 can-enter 检查；本 Mod 不自行判断客户、被捕或枪战状态。
        PendingAppraisalDriver.Begin(magnifier, item);
        storeUi.EnterMagnifyingMode();
        return true;
    }

    /// <summary>调用原版目标逻辑；最终由游戏自己触发 InspectionUIManager.OnInspectItem。</summary>
    internal static void ApplyTarget(GameItem magnifier, GameItem target)
    {
        magnifier.Target(target);
        ModLog.Info("已执行原版放大镜目标逻辑（打开鉴定页面）");
    }
}
