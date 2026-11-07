using HarmonyLib;

namespace BetterAppraisalExperience;

/// <summary>
/// 游戏原生 ModLoader 入口（IMod）。
/// 只做三件事：挂载 Harmony 补丁、创建等待驱动器、禁用时撤销；不修改游戏原有规则。
/// </summary>
public sealed class BetterAppraisalExperienceMod : IMod
{
    internal const string HarmonyId = "com.brownsword.betterappraisalexperience";

    private Harmony? _harmony;

    public void Init(ModManifest manifest)
    {
        ModLog.Info($"初始化：清单 {manifest.ID} v{manifest.ModVersion}，目标游戏 0.46D");
    }

    public void OnEnable()
    {
        if (_harmony != null)
        {
            return;
        }

        _harmony = new Harmony(HarmonyId);
        _harmony.PatchAll(typeof(BetterAppraisalExperienceMod).Assembly);
        PendingAppraisalDriver.EnsureCreated();

        ModLog.Info("已启用：拥有放大镜时，双击可鉴定物品直接打开鉴定页面");
    }

    public void OnDisable()
    {
        AppraisalGuideBridge.CloseAutoGuide();
        PendingAppraisalDriver.DestroyDriver();
        _harmony?.UnpatchAll(HarmonyId);
        _harmony = null;

        ModLog.Info("已禁用：双击行为恢复原版");
    }
}
