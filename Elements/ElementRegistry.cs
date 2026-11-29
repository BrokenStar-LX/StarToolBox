using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarToolBox
{
    /// <summary>
    /// 一个“基础元素”的注册信息。工具库只内置原版四元素（物理/火/冰/雷），
    /// 其他模组（例如 SPMod 的风）通过 <see cref="ElementRegistry.Register"/> 追加。
    /// </summary>
    public sealed class ElementDefinition
    {
        /// <summary>属性/状态 id，例如 TextFile.PhysicalDamage 或模组的 STAT_WINDDAMAGE。</summary>
        public string StatName { get; }

        /// <summary>伤害元素类型；伪元素可用自定义枚举值（如 SPMod 风 = (EDamageElementalType)100）。</summary>
        public EDamageElementalType ElementalType { get; }

        /// <summary>UI 与飘字使用的颜色。</summary>
        public Color Color { get; }

        /// <summary>元素栏 UI 克隆时使用的原版模板行（UI 里的 statHookID，如 "LIGHTNING_DAMAGE"）。</summary>
        public string TemplateStatName { get; }

        /// <summary>属性面板行使用的 statHookID。原版是带下划线的 UI id（LIGHTNING_DAMAGE），
        /// 模组自定义属性通常直接等于 StatName（如 WINDDAMAGE）。</summary>
        public string StatsPanelHookId { get; }

        /// <summary>属性面板 tooltip/图标使用的关键词 id；为空时不做 UI 注入。</summary>
        public string? KeywordId { get; }

        /// <summary>是否在属性面板元素栏里追加一行（模组扩展元素设为 true）。</summary>
        public bool ShowInStatsPanel { get; }

        /// <summary>是否接管 AvatarStatsHooker 的 HasStat/HookStat（原版四元素为 false，避免覆盖游戏原生逻辑）。</summary>
        public bool EnableStatHook { get; }

        /// <summary>玩家出生时给该元素补的默认属性值；原版四元素为 null（游戏自己处理）。</summary>
        public Func<int>? DefaultPlayerValue { get; }

        public ElementDefinition(string StatName, EDamageElementalType ElementalType, Color Color, string TemplateStatName,
            string? StatsPanelHookId = null, string? KeywordId = null, bool ShowInStatsPanel = false, bool EnableStatHook = false,
            Func<int>? DefaultPlayerValue = null)
        {
            this.StatName = StatName;
            this.ElementalType = ElementalType;
            this.Color = Color;
            this.TemplateStatName = TemplateStatName;
            this.StatsPanelHookId = StatsPanelHookId ?? StatName;
            this.KeywordId = KeywordId;
            this.ShowInStatsPanel = ShowInStatsPanel;
            this.EnableStatHook = EnableStatHook;
            this.DefaultPlayerValue = DefaultPlayerValue;
        }
    }

    /// <summary>
    /// 基础元素注册表。工具库的通用逻辑（最高元素判定、BaseStatTo*、元素栏 UI、药水/方尖碑注入）
    /// 都遍历这里，因此模组新增元素不需要改工具库源码。
    /// </summary>
    public static class ElementRegistry
    {
        public static readonly List<ElementDefinition> Elements = [];

        private static readonly Dictionary<string, ElementDefinition> ByStat = new(System.StringComparer.Ordinal);
        private static readonly Dictionary<string, ElementDefinition> ByStatsPanelHook = new(System.StringComparer.Ordinal);
        private static readonly Dictionary<EDamageElementalType, ElementDefinition> ByType = [];
        private static readonly Dictionary<string, (ElementDefinition Definition, string Suffix)> StatHooks = new(System.StringComparer.Ordinal);
        private static bool DefaultsRegistered;

        /// <summary>
        /// 注册原版四元素。由 <see cref="EffectConstant"/> 的静态构造调用，
        /// 保证任何一方先被访问时基础表都已就绪。
        /// </summary>
        public static void EnsureDefaults()
        {
            if (DefaultsRegistered) return;
            DefaultsRegistered = true;
            // 原版四元素：StatName 用于属性计算，StatsPanelHookId 是 UI 里的带下划线 id。
            Register(TextFile.PhysicalDamage, EDamageElementalType.Physical, EffectConstant.ElementalColor,
                "PHYSICAL_DAMAGE", StatsPanelHookId: "PHYSICAL_DAMAGE");
            Register(TextFile.FireDamage, EDamageElementalType.Fire, EffectConstant.FireColor,
                "FIRE_DAMAGE", StatsPanelHookId: "FIRE_DAMAGE");
            Register(TextFile.IceDamage, EDamageElementalType.Ice, EffectConstant.IceColor,
                "ICE_DAMAGE", StatsPanelHookId: "ICE_DAMAGE");
            Register(TextFile.LightningDamage, EDamageElementalType.Lightning, EffectConstant.LightningColor,
                "LIGHTNING_DAMAGE", StatsPanelHookId: "LIGHTNING_DAMAGE");
        }

        /// <summary>
        /// 注册一个基础元素。重复 statName 会覆盖旧定义（方便热重载），但不会重复加入列表。
        /// </summary>
        public static ElementDefinition Register(string StatName, EDamageElementalType ElementalType, Color Color,
            string? TemplateStatName = null, string? StatsPanelHookId = null, string? KeywordId = null,
            bool ShowInStatsPanel = false, bool EnableStatHook = false, Func<int>? DefaultPlayerValue = null)
        {
            // 先保证原版四元素就位，否则模组第一个注册的元素会排到原版前面。
            EnsureDefaults();

            if (ByStat.TryGetValue(StatName, out ElementDefinition Existing))
            {
                int Index = Elements.IndexOf(Existing);
                ElementDefinition Replaced = new(StatName, ElementalType, Color, TemplateStatName ?? Existing.TemplateStatName,
                    StatsPanelHookId ?? Existing.StatsPanelHookId,
                    KeywordId ?? Existing.KeywordId,
                    ShowInStatsPanel || Existing.ShowInStatsPanel,
                    EnableStatHook || Existing.EnableStatHook,
                    DefaultPlayerValue ?? Existing.DefaultPlayerValue);
                Elements[Index] = Replaced;
                ByStat[StatName] = Replaced;
                RebuildLookups();
                EffectConstant.RefreshBaseStats();
                return Replaced;
            }

            ElementDefinition Definition = new(StatName, ElementalType, Color, TemplateStatName ?? "LIGHTNING_DAMAGE",
                StatsPanelHookId, KeywordId, ShowInStatsPanel, EnableStatHook, DefaultPlayerValue);
            Elements.Add(Definition);
            ByStat[StatName] = Definition;
            RebuildLookups();
            EffectConstant.RefreshBaseStats();
            return Definition;
        }

        /// <summary>玩家出生时补上各扩展元素的默认属性值；原版四元素不在这里处理。</summary>
        public static void ApplyPlayerDefaults(PlayerAvatar Player)
        {
            if (Player == null) return;

            foreach (ElementDefinition Element in Elements)
            {
                if (Element.DefaultPlayerValue == null) continue;
                try
                {
                    Player.AddCustomStatUnsafe(Element.StatName, Element.DefaultPlayerValue());
                }
                catch (Exception Ex)
                {
                    ToolBoxRuntime.LogError($"[ElementRegistry] 元素 {Element.StatName} 默认值失败: {Ex}");
                }
            }
        }

        /// <summary>该 id 是否是已注册元素（属性 id 或属性面板 statHookID 均可）。</summary>
        public static bool IsElementStat(string StatName)
        {
            if (string.IsNullOrEmpty(StatName)) return false;
            return ByStat.ContainsKey(StatName) || ByStatsPanelHook.ContainsKey(StatName);
        }

        /// <summary>该 id 是否是某个元素在属性面板里的 statHookID（用于行分组/均分）。</summary>
        public static bool IsStatsPanelHook(string HookId)
        {
            return !string.IsNullOrEmpty(HookId) && ByStatsPanelHook.ContainsKey(HookId);
        }

        /// <summary>
        /// 解析 HasStat/HookStat 传入的 id：基础属性、_BASE（原始值）、_AMP（增幅）。
        /// 只匹配 EnableStatHook=true 的扩展元素，避免覆盖原版四元素。
        /// </summary>
        public static bool TryGetStatHook(string Id, out ElementDefinition Definition, out string Suffix)
        {
            if (!string.IsNullOrEmpty(Id) && StatHooks.TryGetValue(Id, out (ElementDefinition Definition, string Suffix) Entry))
            {
                Definition = Entry.Definition;
                Suffix = Entry.Suffix;
                return true;
            }
            Definition = null!;
            Suffix = "";
            return false;
        }

        /// <summary>元素注册/替换后重建所有查找表，保证 UI/属性读取不用每次线性遍历。</summary>
        private static void RebuildLookups()
        {
            ByStatsPanelHook.Clear();
            ByType.Clear();
            StatHooks.Clear();
            foreach (ElementDefinition Element in Elements)
            {
                if (!ByStatsPanelHook.ContainsKey(Element.StatsPanelHookId))
                    ByStatsPanelHook.Add(Element.StatsPanelHookId, Element);
                if (!ByType.ContainsKey(Element.ElementalType))
                    ByType.Add(Element.ElementalType, Element);

                if (!Element.EnableStatHook) continue;
                StatHooks[Element.StatName] = (Element, "");
                StatHooks[Element.StatName + "_BASE"] = (Element, "_BASE");
                StatHooks[Element.StatName + "_AMP"] = (Element, "_AMP");
            }
        }

        public static bool TryGet(string StatName, out ElementDefinition Definition)
        {
            return ByStat.TryGetValue(StatName, out Definition);
        }

        /// <summary>该属性 id 是否是工具库/内容模组追加的扩展元素（不含原版四元素）。</summary>
        public static bool IsExtendedElementStat(string StatName)
        {
            if (!TryGet(StatName, out ElementDefinition Definition)) return false;
            return Definition.ElementalType is not (EDamageElementalType.Physical
                or EDamageElementalType.Fire
                or EDamageElementalType.Ice
                or EDamageElementalType.Lightning);
        }

        public static bool TryGetByType(EDamageElementalType ElementalType, out ElementDefinition? Definition)
        {
            return ByType.TryGetValue(ElementalType, out Definition);
        }

        /// <summary>元素栏/伤害统计里使用的元素属性 id 顺序。</summary>
        public static List<string> GetStatNames()
        {
            List<string> Names = new(Elements.Count);
            foreach (ElementDefinition Element in Elements) Names.Add(Element.StatName);
            return Names;
        }
    }
}
