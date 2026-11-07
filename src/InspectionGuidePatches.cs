using HarmonyLib;

namespace BetterAppraisalExperience;

[HarmonyPatch(typeof(InspectionUIManager), "OnInspectItem")]
internal static class InspectionOpenGuidePatch
{
    private static void Postfix(object[] __args)
    {
        try
        {
            if (__args != null && __args.Length > 0 && __args[0] is GameItem item)
            {
                AppraisalGuideBridge.SyncForItem(item);
            }
        }
        catch (System.Exception ex)
        {
            ModLog.Error($"自动打开鉴定指南失败：{ex}");
        }
    }
}

[HarmonyPatch(typeof(InspectionUIManager), "CloseUI")]
internal static class InspectionCloseGuidePatch
{
    private static void Postfix()
    {
        try
        {
            AppraisalGuideBridge.CloseAutoGuide();
        }
        catch (System.Exception ex)
        {
            ModLog.Error($"自动关闭鉴定指南失败：{ex}");
        }
    }
}

[HarmonyPatch(typeof(StoreUIManager), "ExitMagnifyingMode")]
internal static class ExitMagnifyingModeGuidePatch
{
    private static void Postfix()
    {
        try
        {
            AppraisalGuideBridge.CloseAutoGuide();
        }
        catch (System.Exception ex)
        {
            ModLog.Error($"退出鉴定模式时关闭指南失败：{ex}");
        }
    }
}
