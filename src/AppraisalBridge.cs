using System.Collections.Generic;

namespace BetterAppraisalExperience;

/// <summary>
/// 只调用游戏公开接口的桥接层，不包含自行实现的业务规则：
///   · 是否拥有放大镜：EmporiumEntry.GetAllOwnedItemsByTag(ToolDirectory.MAGNIFYING_GLASS)
///   · 目标是否可鉴定：GameItem.MayTarget / GameItem.CanTarget
///   · 执行鉴定：GameItem.Target（原版"拖拽放大镜到物品"的同一方法）
/// 不进入 StoreUIManager 的放大镜/瞄准模式，因此不需要当前有客人。
/// </summary>
internal static class AppraisalBridge
{
    // ToolDirectory.InitDirectory 注册的官方放大镜物品 ID。
    // MAGNIFYING_GLASS 标签被放大镜和打标签机共享，不能只靠标签区分。
    private const string MagnifierItemId = "magnifier";

    /// <summary>
    /// 先通过官方"玩家拥有物品"查询拿到候选工具，再按官方物品 ID 精确筛选出放大镜，
    /// 最后用游戏自己的 MayTarget/CanTarget 选出第一个能用于该目标的放大镜。
    /// 打标签机等其它工具即使共享 MAGNIFYING_GLASS 标签也不会被选中。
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

            // 精确只认放大镜 ID；labeler 等共享 MAGNIFYING_GLASS 标签的工具直接跳过。
            if (candidate.identifier != MagnifierItemId)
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

        // 原版"把放大镜拖到物品上"就是 GameItem.Target。
        // 不需要进入 StoreUIManager 的放大镜模式，也不要求当前有客人；
        // 不进入该模式也就不会切到 shootingCamera / 瞄准相关的相机与界面。
        ApplyTarget(magnifier, item);
        return true;
    }

    /// <summary>调用原版目标逻辑；最终由游戏自己触发 InspectionUIManager.OnInspectItem。</summary>
    internal static void ApplyTarget(GameItem magnifier, GameItem target)
    {
        magnifier.Target(target);
        ModLog.Info("已执行原版放大镜目标逻辑（打开鉴定页面）");
    }
}
