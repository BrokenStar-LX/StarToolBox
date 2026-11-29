using HarmonyLib;

namespace StarToolBox
{
    /// <summary>
    /// 模组自定义属性计算阶段。四个阶段按顺序执行：
    /// Add 增加/减少数值 → Mult 乘/除数值 → MultAdd 获取量修正 → Finally 最终结算。
    /// </summary>
    public delegate void CustomStatModifier(UnitAvatar Player, string ID, ref int Result, string SkinKey);

    /// <summary>
    /// 通用模组属性计算管线：
    /// - 工具库统一处理队伍共享属性（PartyStatsGetter）、属性增幅和服装 key；
    /// - 内容模组通过四个阶段注册自己的规则，不需要再各自写 GetCustomStatUnsafe 补丁。
    /// </summary>
    public static class CustomStatPipeline
    {
        /// <summary>
        /// 第一段：增加/减少数值。基础属性已经带入 Result，规则通常直接 <c>Result +=</c> / <c>Result -=</c>。
        /// </summary>
        public static event CustomStatModifier? OnAdd;

        /// <summary>
        /// 第二段：乘/除数值。适合 <c>Result += Result.CustomStatMult(...)</c> 这类乘算加成/减少。
        /// </summary>
        public static event CustomStatModifier? OnMult;

        /// <summary>
        /// 第三段：获取量修正。对完整 Result 做任意变换，可以豁免基础值（例如 <c>20 + (Result - 20) * 0.8f</c>）。
        /// </summary>
        public static event CustomStatModifier? OnMultAdd;

        /// <summary>
        /// 第四段：最终结算。在属性增幅之后执行，适合上下限、覆盖值、以及“不再启用原版效果”等收尾规则。
        /// </summary>
        public static event CustomStatModifier? OnFinally;

        /// <summary>计算一次玩家自定义属性；非玩家或没有规则时原样返回。</summary>
        public static int Apply(UnitAvatar Player, string ID, int Result)
        {
            if (Player == null || string.IsNullOrEmpty(ID)) return Result;

            string ValueId = ID.ToUpperInvariant();
            int OrigValue = Result;
            string SkinKey = ToolBoxRuntime.CostumeSkinKeys.TryGetValue(Player.Name, out string Key) ? Key : "";

            // 队伍共享属性是通用机制，统一在 Add 阶段最前面应用。
            if (EffectConstant.PartyStatsGetter.TryGetValue(ValueId, out System.Func<AllPlayerStatus, int>? GetPartyStat))
                Result += GetPartyStat(PartyStatsRegistry.Current);

            OnAdd?.Invoke(Player, ValueId, ref Result, SkinKey);
            OnMult?.Invoke(Player, ValueId, ref Result, SkinKey);
            OnMultAdd?.Invoke(Player, ValueId, ref Result, SkinKey);

            int CustomStatAmp = Player.GetCustomStatAmp(ID);
            if (CustomStatAmp != 0)
            {
                int AddValue = Result - OrigValue;
                Result += AddValue.IntMult(CustomStatAmp * 0.01f);
            }

            OnFinally?.Invoke(Player, ValueId, ref Result, SkinKey);
            return Result;
        }

        [HarmonyPatch(typeof(UnitAvatar))]
        internal static class UnitAvatar_CustomStatPipelinePatch
        {
            [HarmonyPatch("GetCustomStatUnsafe")]
            [HarmonyPostfix]
            static void GetCustomStatUnsafe_Postfix(UnitAvatar __instance, string id, ref int __result)
            {
                if (__instance is not PlayerAvatar) return;
                __result = Apply(__instance, id, __result);
            }
        }
    }
}
