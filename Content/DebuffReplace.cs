using System;
using System.Collections.Generic;
using HarmonyLib;

namespace StarToolBox
{
    /// <summary>
    /// 一条“施加减益时替换”规则：
    /// 当 Caster 满足 Condition，且准备施加的减益类型在 OriginalTypes 中时，
    /// 把减益替换成 NewDebuff。
    /// </summary>
    public sealed class DebuffReplaceRule
    {
        /// <summary>命中的原减益类型（可以是多个）。</summary>
        public Type[] OriginalTypes { get; }

        /// <summary>替换后的新减益；延迟获取，避免注册时 CombatManager 还没就绪。</summary>
        public Func<CharacterDebuff?> NewDebuff { get; }

        /// <summary>施加者条件；null 表示无条件匹配。</summary>
        public Func<UnitAvatar, bool>? Condition { get; }

        public DebuffReplaceRule(Type[] OriginalTypes, Func<CharacterDebuff?> NewDebuff, Func<UnitAvatar, bool>? Condition = null)
        {
            this.OriginalTypes = OriginalTypes ?? [];
            this.NewDebuff = NewDebuff;
            this.Condition = Condition;
        }
    }

    /// <summary>
    /// 自定义“减益类型匹配”规则：在工具库内置的燃烧/触电/冰冻/等离子判定之后额外尝试。
    /// 内容模组有自己的元素转化/特殊减益时注册一条规则即可，工具库不需要知道对应属性 id。
    /// </summary>
    public delegate bool DebuffMatchRule(CharacterDebuff Debuff, UnitAvatar Player, Type BaseType);

    /// <summary>
    /// 减益匹配规则注册表。可用于把“冻伤视为燃烧/触电”这类内容专属逻辑挂进
    /// <see cref="Tools.GetMatchDebuffType"/>，避免工具库写死模组属性。
    /// </summary>
    public static class DebuffMatchRegistry
    {
        private static readonly List<DebuffMatchRule> Rules = [];

        public static IReadOnlyList<DebuffMatchRule> All => Rules;

        public static void Register(DebuffMatchRule Rule)
        {
            if (Rule != null) Rules.Add(Rule);
        }

        public static void Clear()
        {
            Rules.Clear();
        }

        /// <summary>按注册顺序尝试自定义匹配；单条规则异常只记录，不影响其他规则。</summary>
        internal static bool IsMatch(CharacterDebuff Debuff, UnitAvatar Player, Type BaseType)
        {
            foreach (DebuffMatchRule Rule in Rules)
            {
                try
                {
                    if (Rule(Debuff, Player, BaseType)) return true;
                }
                catch (Exception Ex)
                {
                    ToolBoxRuntime.LogError($"[DebuffMatch] 规则 {Rule.Method.Name} 失败: {Ex}");
                }
            }
            return false;
        }
    }

    /// <summary>
    /// 通用减益替换注册表。工具库在 UnitAvatar.ApplyDebuff 前缀里统一应用规则，
    /// 内容模组只需要注册“原减益[] + 新减益 + 条件/描述”。
    /// 规则按注册顺序匹配，先注册的优先。
    /// </summary>
    public static class DebuffReplaceRegistry
    {
        private static readonly List<DebuffReplaceRule> Rules = [];

        public static IReadOnlyList<DebuffReplaceRule> All => Rules;

        public static void Register(DebuffReplaceRule Rule)
        {
            if (Rule == null || Rule.NewDebuff == null) return;
            Rules.Add(Rule);
        }

        public static void Clear()
        {
            Rules.Clear();
        }

        /// <summary>
        /// 按注册顺序尝试替换。匹配成功返回 true，并把 Debuff 换成新预制体。
        /// </summary>
        public static bool TryReplace(UnitAvatar Caster, ref CharacterDebuff Debuff)
        {
            if (Caster == null || Debuff == null) return false;

            foreach (DebuffReplaceRule Rule in Rules)
            {
                if (Rule.Condition != null && !Rule.Condition(Caster)) continue;

                bool Matched = false;
                foreach (Type Original in Rule.OriginalTypes)
                {
                    if (Original != null && Original.IsInstanceOfType(Debuff))
                    {
                        Matched = true;
                        break;
                    }
                }
                if (!Matched) continue;

                CharacterDebuff? Replacement = Rule.NewDebuff();
                if (Replacement == null) continue;

                Debuff = Replacement;
                return true;
            }
            return false;
        }

        [HarmonyPatch(typeof(UnitAvatar))]
        internal static class UnitAvatar_ApplyDebuffPatch
        {
            [HarmonyPatch("ApplyDebuff")]
            [HarmonyPrefix]
            static void Prefix(UnitAvatar __instance, ref CharacterDebuff debuffPrefab, UnitAvatar caster)
            {
                if (caster == null) return;
                TryReplace(caster, ref debuffPrefab);
            }
        }
    }
}
