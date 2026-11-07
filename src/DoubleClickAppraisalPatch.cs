using HarmonyLib;

namespace BetterAppraisalExperience;

/// <summary>
/// 接管游戏原生的双击物品动作。
/// 目标方法由 ItemMouseDoubleClickHandler.OnEventUpdate 在判定双击后调用：
///   private void DoubleClickAction(GameItem item, Vector2 mousePosition)
/// 使用 __args 取参数，避免依赖原方法参数名。
/// </summary>
[HarmonyPatch(typeof(ItemMouseDoubleClickHandler), "DoubleClickAction")]
internal static class DoubleClickAppraisalPatch
{
    private static bool Prefix(object[] __args)
    {
        try
        {
            if (__args == null || __args.Length == 0 || __args[0] is not GameItem item)
            {
                return true;
            }

            // true：继续原版双击动作（例如打开检视窗口）。
            // false：本次双击已由原版放大镜目标逻辑处理。
            return !AppraisalBridge.TryHandleDoubleClick(item);
        }
        catch (System.Exception ex)
        {
            ModLog.Error($"双击鉴定处理异常，回退原版双击：{ex}");
            return true;
        }
    }
}
