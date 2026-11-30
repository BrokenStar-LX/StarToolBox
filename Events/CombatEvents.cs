using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace StarToolBox
{
    /// <summary>
    /// 战斗受击/防御事件类型。0 为实际受伤；1-6 为防御、招架、闪避等事件。
    /// 内容模组的自定义类型请使用 >= <see cref="CustomStart"/> 的值。
    /// </summary>
    public static class CombatHitType
    {
        /// <summary>实际受到伤害（ApplyDamage 结果为 Success）。</summary>
        public const int Hit = 0;
        /// <summary>普通防御。</summary>
        public const int Guard = 1;
        /// <summary>完美防御。</summary>
        public const int PerfectGuard = 2;
        /// <summary>招架。</summary>
        public const int Parry = 3;
        /// <summary>收刀格挡（Counter）。</summary>
        public const int Counter = 4;
        /// <summary>闪避。</summary>
        public const int Evade = 5;
        /// <summary>冲刺无敌判定为闪避（DASHEVASION，例如拉德里戒指）。</summary>
        public const int DashEvade = 6;
        /// <summary>内容模组自定义类型的起始值。</summary>
        public const int CustomStart = 100;
    }

    /// <summary>
    /// 通用战斗事件。工具库统一订阅 UnitAvatar 的受伤/防御/招架/闪避事件，
    /// 内容模组只需要订阅 <see cref="OnHit"/>，不需要自己再写 OnStartServer 订阅补丁。
    /// 自定义类型通过 <see cref="RegisterCustomHitType(int, Func{DamageInstance, int, bool})"/> 注册，
    /// 匹配时替换基础类型后广播。
    /// </summary>
    public static class CombatEvents
    {
        /// <summary>受击事件回调：伤害、类型、攻击者、受击者。</summary>
        public delegate void HitHandler(DamageInstance damage, int type, UnitAvatar? attacker, UnitAvatar? victim);

        /// <summary>受击者为玩家时的回调：伤害、类型、攻击者、玩家受击者。</summary>
        public delegate void PlayerHitHandler(DamageInstance damage, int type, UnitAvatar? attacker, PlayerAvatar victim);

        /// <summary>受伤/防御/招架/闪避等事件；类型见 <see cref="CombatHitType"/>。</summary>
        public static event HitHandler? OnHit;

        /// <summary>
        /// 受击者是 <see cref="PlayerAvatar"/> 时的专用事件；受击者参数已保证非空。
        /// 同一事件会先触发 <see cref="OnPlayerHit"/>，再触发 <see cref="OnHit"/>。
        /// </summary>
        public static event PlayerHitHandler? OnPlayerHit;

        private static readonly List<(int Type, Func<DamageInstance, int, bool> Match)> CustomTypes = [];

        /// <summary>
        /// 注册自定义受击类型。Matcher 返回 true 时，本次事件使用该类型替换基础类型。
        /// 同类 type 重复注册会覆盖旧 Matcher；按注册顺序依次判定，第一个匹配的生效。
        /// </summary>
        public static void RegisterCustomHitType(int type, Func<DamageInstance, int, bool> match)
        {
            if (match == null)
            {
                ToolBoxRuntime.LogError("[CombatEvents] 自定义受击类型 Matcher 为空");
                return;
            }
            if (type < CombatHitType.CustomStart)
            {
                ToolBoxRuntime.LogError($"[CombatEvents] 自定义受击类型必须 >= {CombatHitType.CustomStart}，收到 {type}");
                return;
            }
            for (int i = 0; i < CustomTypes.Count; i++)
            {
                if (CustomTypes[i].Type != type) continue;
                CustomTypes[i] = (type, match);
                return;
            }
            CustomTypes.Add((type, match));
        }

        /// <summary>按 DamageInstance.flag 注册自定义类型；等价于 Matcher 只判断 flag。</summary>
        public static void RegisterCustomHitType(int type, string damageFlag)
        {
            if (string.IsNullOrEmpty(damageFlag))
            {
                ToolBoxRuntime.LogError("[CombatEvents] 自定义受击类型的 flag 为空");
                return;
            }
            RegisterCustomHitType(type, (damage, _) => damage.flag == damageFlag);
        }

        /// <summary>取消注册某个自定义受击类型。</summary>
        public static bool UnregisterCustomHitType(int type)
        {
            for (int i = 0; i < CustomTypes.Count; i++)
            {
                if (CustomTypes[i].Type != type) continue;
                CustomTypes.RemoveAt(i);
                return true;
            }
            return false;
        }

        internal static void RaiseHit(DamageInstance? damage, int baseType)
        {
            if (damage == null) return;
            int type = ResolveType(damage, baseType);
            UnitAvatar? attacker = damage.origin as UnitAvatar;
            UnitAvatar? victim = damage.victim as UnitAvatar;

            // 先触发玩家专用事件，再触发通用事件；同一订阅者两边都挂时，玩家逻辑先跑。
            if (victim is PlayerAvatar player)
            {
                PlayerHitHandler? PlayerHandler = OnPlayerHit;
                if (PlayerHandler != null)
                {
                    try
                    {
                        PlayerHandler(damage, type, attacker, player);
                    }
                    catch (Exception ex)
                    {
                        ToolBoxRuntime.LogError($"[CombatEvents] OnPlayerHit 回调失败: {ex}");
                    }
                }
            }

            HitHandler? Handler = OnHit;
            if (Handler == null) return;
            try
            {
                Handler(damage, type, attacker, victim);
            }
            catch (Exception ex)
            {
                ToolBoxRuntime.LogError($"[CombatEvents] OnHit 回调失败: {ex}");
            }
        }

        private static int ResolveType(DamageInstance damage, int baseType)
        {
            for (int i = 0; i < CustomTypes.Count; i++)
            {
                try
                {
                    if (CustomTypes[i].Match(damage, baseType))
                        return CustomTypes[i].Type;
                }
                catch (Exception ex)
                {
                    ToolBoxRuntime.LogError($"[CombatEvents] 自定义受击类型 {CustomTypes[i].Type} 判定失败: {ex}");
                }
            }
            return baseType;
        }

        [HarmonyPatch(typeof(UnitAvatar))]
        internal static class UnitAvatar_CombatEventPatch
        {
            private static readonly FieldInfo? IsDodgeInvincibleAppliedField = AccessTools.Field(typeof(UnitAvatar), "isDodgeInvincibleApplied");

            [HarmonyPatch("OnStartServer")]
            [HarmonyPostfix]
            static void OnStartServer_Postfix(UnitAvatar __instance)
            {
                __instance.OnEvade += HandleEvade;
                __instance.OnCounter += HandleCounter;
                __instance.OnParry += HandleParry;
                __instance.OnGuardSucceeded += HandleGuard;
            }

            [HarmonyPatch("OnStopServer")]
            [HarmonyPostfix]
            static void OnStopServer_Postfix(UnitAvatar __instance)
            {
                __instance.OnEvade -= HandleEvade;
                __instance.OnCounter -= HandleCounter;
                __instance.OnParry -= HandleParry;
                __instance.OnGuardSucceeded -= HandleGuard;
            }

            [HarmonyPatch("ApplyDamage")]
            [HarmonyPostfix]
            static void ApplyDamage_Postfix(DamageInstance damage, EApplyDamageResult __result)
            {
                if (__result != EApplyDamageResult.Success) return;
                RaiseHit(damage, CombatHitType.Hit);
            }

            private static void HandleGuard(DamageInstance damage, bool perfect)
                => RaiseHit(damage, perfect ? CombatHitType.PerfectGuard : CombatHitType.Guard);

            private static void HandleParry(DamageInstance damage)
                => RaiseHit(damage, CombatHitType.Parry);

            private static void HandleCounter(DamageInstance damage)
                => RaiseHit(damage, CombatHitType.Counter);

            private static void HandleEvade(DamageInstance damage)
            {
                int type = CombatHitType.Evade;
                if (IsDodgeInvincibleAppliedField != null && damage.victim is PlayerAvatar victim)
                {
                    object? value = IsDodgeInvincibleAppliedField.GetValue(victim);
                    if (value is NestedBoolean nested && nested.IsTrue())
                        type = CombatHitType.DashEvade;
                }
                RaiseHit(damage, type);
            }
        }
    }
}
