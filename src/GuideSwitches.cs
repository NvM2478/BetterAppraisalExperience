using System;
using System.Collections.Generic;

namespace BetterAppraisalExperience;

/// <summary>
/// 鉴定页"自动打开指南"的分项开关：7 类已知指南各一个，默认全部开启。
///
/// 设置由游戏官方的模组配置系统承载（ModHelper.GetConfig + Define）：
/// 游戏负责生成"模组"菜单里的配置面板、保存与恢复，这里只定义条目，
/// 并在打开指南前读取当前值。值由游戏保存在 ModConfigs/&lt;ModID&gt;.json，
/// 对所有存档共用；本 Mod 自己不读写文件。
///
/// 开关标签直接取游戏自己的物品名（LocHelper + 游戏 "Item" 字符串表），
/// 跟随游戏语言；游戏文本取不到时回退到本 Mod 的 Localization 文本。
/// 官方后续新增的鉴定物品走动态指南路径，不受这些开关影响。
/// </summary>
internal static class GuideSwitches
{
    // 分区标题是固定字符串（0.46D 的 Define 只接受 string，不是函数），无法本地化，
    // 沿用本 Mod 名称的"中文 / English"双语写法。
    private const string ConfigSection = "自动打开指南 / Auto-open Guides";

    // 物品工厂方法都用 LocHelper.GetLocalizedItem(...) 给物品命名，对应游戏的 "Item" 字符串表。
    private const string GameItemTable = "Item";

    // 顺序即配置面板中的显示顺序。
    private static readonly SwitchDef[] Defs =
    {
        new SwitchDef(AppraisalGuideKind.Hand, "guide_hand", "item_hand", "item_hand"),
        new SwitchDef(AppraisalGuideKind.Ribwich, "guide_ribwich", "item_ribwich_name", "item_ribwich"),
        new SwitchDef(AppraisalGuideKind.Fuel, "guide_fuel", "item_plasma_fuel_name", "item_fuel"),
        new SwitchDef(AppraisalGuideKind.Cigarette, "guide_cigarette", "item_packet_red_cigarette_name", "item_cigarette"),
        new SwitchDef(AppraisalGuideKind.Stamp, "guide_stamp", "item_food_stamp_name", "item_stamp"),
        new SwitchDef(AppraisalGuideKind.Injector, "guide_injector", "item_large_purple_injector_name", "item_injector"),
        new SwitchDef(AppraisalGuideKind.Berry, "guide_berry", "item_wine_berry_name", "item_berry"),
    };

    private static readonly Dictionary<AppraisalGuideKind, ConfigEntry<bool>> Entries =
        new Dictionary<AppraisalGuideKind, ConfigEntry<bool>>();

    private static string _modId = "BetterAppraisalExperience";

    /// <summary>
    /// 在 IMod.Init 中调用：定义配置条目。游戏保证 Define 返回时已保存的值已经生效。
    /// 标签函数由游戏在构建面板时才求值（此时本地化资源已就绪），这里不直接取文本。
    /// </summary>
    internal static void Define(string modId)
    {
        _modId = modId;
        try
        {
            var config = ModHelper.GetConfig(modId);
            if (config == null)
            {
                ModLog.Warn("未取得模组配置，指南自动打开开关不可用，全部按默认（开启）处理");
                return;
            }

            foreach (var def in Defs)
            {
                Entries[def.Kind] = config.Define(def.ConfigKey, true, ConfigSection, () => Label(def));
            }

            ModLog.Info($"已注册指南自动打开开关 {Entries.Count} 项，默认全部开启");
        }
        catch (Exception ex)
        {
            // 配置系统异常时保持 1.0.0 的行为：所有指南照常自动打开。
            Entries.Clear();
            ModLog.Error($"注册指南自动打开开关失败，全部按默认（开启）处理：{ex}");
        }
    }

    /// <summary>
    /// 该类指南是否允许自动打开。
    /// 没有对应条目时按默认（开启）处理，行为与 1.0.0 一致。
    /// </summary>
    internal static bool IsEnabled(AppraisalGuideKind kind)
    {
        if (kind == AppraisalGuideKind.None)
        {
            // 官方后续新增的物品走动态指南路径，没有单独开关，保持自动打开。
            return true;
        }

        return !Entries.TryGetValue(kind, out var entry) || entry.Value;
    }

    /// <summary>
    /// 配置面板的开关标签：优先游戏自己的物品名（跟随游戏语言），
    /// 取不到时用本 Mod 的本地化回退文本。任何异常都不能冒泡到游戏的配置面板。
    /// </summary>
    private static string Label(SwitchDef def)
    {
        try
        {
            var fallback = ModHelper.GetLocalized(_modId, def.LocalKey);

            // 官方的"缺条目即回退"接口：Item 表有该键就返回游戏文本，否则返回 fallback。
            var name = LocHelper.GetLocalizedOrDefault(GameItemTable, def.GameNameKey, fallback, null);
            return string.IsNullOrWhiteSpace(name) ? fallback : name;
        }
        catch (Exception ex)
        {
            ModLog.Warn($"读取游戏物品名失败（{def.GameNameKey}），改用回退文本：{ex.Message}");
            return def.LocalKey;
        }
    }

    private sealed class SwitchDef
    {
        internal SwitchDef(AppraisalGuideKind kind, string configKey, string gameNameKey, string localKey)
        {
            Kind = kind;
            ConfigKey = configKey;
            GameNameKey = gameNameKey;
            LocalKey = localKey;
        }

        /// <summary>对应的指南种类，与 AppraisalGuideBridge.Resolve 的结果一一对应。</summary>
        internal AppraisalGuideKind Kind { get; }

        /// <summary>模组配置文件中的键。</summary>
        internal string ConfigKey { get; }

        /// <summary>游戏 "Item" 字符串表里的物品名条目键，取自各物品的官方工厂方法。</summary>
        internal string GameNameKey { get; }

        /// <summary>本 Mod Localization 中的回退文本键。</summary>
        internal string LocalKey { get; }
    }
}
