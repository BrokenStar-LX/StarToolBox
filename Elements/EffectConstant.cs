using System;
using System.Collections.Generic;
using UnityEngine;
using static StarToolBox.ModuleComponents;

namespace StarToolBox
{
    /// <summary>
    /// 工具库公共常量与元素基础表。
    /// 原版四元素在这里初始化；模组新增元素（例如 SPMod 的风）通过 <see cref="ElementRegistry.Register"/> 追加，
    /// 追加后 <see cref="BaseStatsName"/> / <see cref="BaseStatusToElemental"/> 会自动刷新。
    /// 具体元素常量（如风属性枚举值、风颜色）属于内容模组，不放在工具库。
    /// </summary>
    public static class EffectConstant
    {
        // 神器通用价格档位
        public const int CommonCost = 400;
        public const int UncommonCost = 600;
        public const int RareCost = 800;
        public const int LegendCost = 1100;

        // 通用颜色（原版属性面板、飘字复用）
        public static Color WeaponColor = new(0.9725f, 0.9176f, 0.847f);
        public static Color WeaponColor2 = new(0.8745f, 0.4431f, 0.1490f);
        public static Color AttackSpeedColor = new(0.9843138f, 1f, 0.7176471f);
        public static Color DashColor = new(0.2784314f, 0.8745099f, 0.9843138f);
        public static Color IceColor = new(0.8392157f, 0.9137255f, 0.9529412f);
        public static Color FireColor = new(1f, 0.7882353f, 0f);
        public static Color LightningColor = new(0.5294118f, 1f, 1f);
        public static Color CritColor = new(0.9056604f, 0.8040091f, 0.2862228f);
        public static Color PoisonColor = new(0.5986261f, 0.136659f, 0.7830189f);
        public static Color MagicColor = new(0.2784314f, 0.5529412f, 0.9803922f);
        public static Color CooldownColor = new(0.9843138f, 1f, 0.7176471f);
        public static Color WoundColor = new(0.764151f, 0.06127627f, 0.1185653f);
        public static Color ElementalColor = new(0.9986485f, 0.8537736f, 1f);
        public static Color DefenseColor = new(0.6596209f, 0.764151f, 0.7577543f);
        public static Color ChaosColor = new(0.7735849f, 0.1569064f, 0.7081023f);
        public static Color PlasmaCrystalColor = new(
            (FireColor.r + IceColor.r + LightningColor.r) / 3f,
            (FireColor.g + IceColor.g + LightningColor.g) / 3f,
            (FireColor.b + IceColor.b + LightningColor.b) / 3f);

        /// <summary>参与“最高元素”“元素伤害加成”计算的基础属性 id 列表，顺序即元素栏顺序。</summary>
        public static readonly List<string> BaseStatsName = [];

        /// <summary>基础属性 id → 伤害元素类型。模组注册新元素后自动补齐。</summary>
        public static readonly Dictionary<string, EDamageElementalType> BaseStatusToElemental = new(StringComparer.Ordinal);

        /// <summary>
        /// 队伍共享属性的目标读取器：目标属性 id → 从 AllPlayerStatus 取值。
        /// 由 <see cref="PartyStatsRegistry"/> 在注册 PartyStatDefinition 时自动填充，
        /// 初始为空；内容模组不再需要手写这张表。
        /// </summary>
        public static readonly Dictionary<string, Func<AllPlayerStatus, int>> PartyStatsGetter = [];

        /// <summary>模组主动技能列表（由内容模组填充，工具库只提供容器）。</summary>
        public static readonly List<string> ActiveSkillList = [];

        static EffectConstant()
        {
            // 静态字段初始化完成后立刻补齐原版四元素，避免 BaseStatsName 为空。
            ElementRegistry.EnsureDefaults();
        }

        /// <summary>由 <see cref="ElementRegistry"/> 在元素注册/变更后调用，重建两张基础表。</summary>
        public static void RefreshBaseStats()
        {
            BaseStatsName.Clear();
            BaseStatusToElemental.Clear();
            foreach (ElementDefinition Element in ElementRegistry.Elements)
            {
                BaseStatsName.Add(Element.StatName);
                BaseStatusToElemental[Element.StatName] = Element.ElementalType;
            }
        }
    }
}
