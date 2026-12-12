using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarToolBox
{
    /// <summary>
    /// 一个“组合元素”的注册信息。原版只有写死的火冰/火雷/冰雷（FireAndIce 等），
    /// 模组可以给自定义伪元素（例如风+火）注册同样的语义：
    /// 伤害颜色，以及 IsSameElementalType 按任一组成元素匹配。
    /// </summary>
    public sealed class ElementCombination
    {
        /// <summary>组合元素的伪枚举值。</summary>
        public EDamageElementalType Type { get; }

        /// <summary>组成元素；组合伤害在元素判定时视作其中任意一个。</summary>
        public EDamageElementalType[] Components { get; }

        /// <summary>伤害数字/元素栏使用的颜色。</summary>
        public Color Color { get; }

        /// <summary>可选的元素关键词 id（用于 tooltip 里的 &lt;tag&gt;）。</summary>
        public string? KeywordId { get; }

        internal ElementCombination(EDamageElementalType type, Color color, string? keywordId, EDamageElementalType[] components)
        {
            Type = type;
            Color = color;
            KeywordId = keywordId;
            Components = components;
        }
    }

    /// <summary>
    /// 组合元素注册表。与 <see cref="ElementRegistry"/> 分开：组合元素没有独立属性，
    /// 不参与最高元素判定/属性面板元素栏，只提供颜色和元素匹配语义。
    /// </summary>
    public static class ElementCombinationRegistry
    {
        public static readonly List<ElementCombination> Combinations = [];

        private static readonly Dictionary<EDamageElementalType, ElementCombination> ByType = [];

        /// <summary>
        /// 注册一个组合元素。重复注册同一个伪枚举值会覆盖旧定义。
        /// 必须在 CombatManager.Start 前调用，颜色才会自动写入 elementalColors。
        /// </summary>
        public static ElementCombination Register(EDamageElementalType type, Color color, string? keywordId, params EDamageElementalType[] components)
        {
            if (components == null || components.Length < 2)
                throw new ArgumentException("组合元素至少需要两个组成元素", nameof(components));

            ElementCombination Definition = new(type, color, keywordId, components);
            if (ByType.TryGetValue(type, out ElementCombination? Existing))
                Combinations[Combinations.IndexOf(Existing)] = Definition;
            else
                Combinations.Add(Definition);
            ByType[type] = Definition;
            return Definition;
        }

        public static bool TryGet(EDamageElementalType type, out ElementCombination combination)
        {
            return ByType.TryGetValue(type, out combination!);
        }

        /// <summary>
        /// 组合元素与原版 IsSameElementalType 一致的匹配规则：
        /// 组合与其任一组成元素互相匹配；两个组合之间不因共享组成元素而匹配。
        /// </summary>
        internal static bool Matches(EDamageElementalType a, EDamageElementalType b)
        {
            if (ByType.TryGetValue(a, out ElementCombination? A) && Array.IndexOf(A.Components, b) >= 0) return true;
            if (ByType.TryGetValue(b, out ElementCombination? B) && Array.IndexOf(B.Components, a) >= 0) return true;
            return false;
        }
    }
}
