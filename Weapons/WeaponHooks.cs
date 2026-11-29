using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace StarToolBox
{
    /// <summary>
    /// 一次武器攻击的快照：武器 ID、攻击类型（Basic/Special/Dash）和下标。
    /// NewWeaponFireData 本身不带这些信息，由工具库在 WeaponSimple.Get*Attack 后缀里记录。
    /// </summary>
    public readonly struct WeaponAttackInfo
    {
        public int WeaponId { get; }
        public string AttackType { get; }
        public int AttackIndex { get; }

        public bool HasWeapon => WeaponId >= 0;
        public bool HasAttack => WeaponId >= 0 && AttackType != "Nothing";

        public static readonly WeaponAttackInfo None = new(-1, "Nothing", -1);

        public WeaponAttackInfo(int WeaponId, string AttackType, int AttackIndex)
        {
            this.WeaponId = WeaponId;
            this.AttackType = AttackType ?? "Nothing";
            this.AttackIndex = AttackIndex;
        }

        public override string ToString() => $"{WeaponId}:{AttackType}[{AttackIndex}]";
    }

    /// <summary>
    /// 按玩家记录“当前武器最近一次 Get*Attack 的类型和下标”。
    /// 记录带 WeaponId，换武器后旧记录自动失效；玩家 OnStopServer 时清理，避免字典泄漏。
    /// 修改器派发使用 GetInfo 快照，不消费记录，因此同一次攻击的多个弹体都能读到。
    /// </summary>
    public static class WeaponAttackTracker
    {
        private struct AttackRecord
        {
            public int WeaponId;
            public string AttackType;
            public int AttackIndex;
        }

        private static readonly Dictionary<UnitAvatar, AttackRecord> Records = [];

        /// <summary>读取当前攻击快照，不消费记录。找不到武器时返回 <see cref="WeaponAttackInfo.None"/>。</summary>
        public static WeaponAttackInfo GetInfo(UnitAvatar Player)
        {
            if (Player == null) return WeaponAttackInfo.None;
            if (!ToolBoxRuntime.PlayerWeaponIds.TryGetValue(Player.Name, out int WeaponId)) return WeaponAttackInfo.None;

            if (Records.TryGetValue(Player, out AttackRecord Record) && Record.WeaponId == WeaponId)
                return new WeaponAttackInfo(WeaponId, Record.AttackType, Record.AttackIndex);

            return new WeaponAttackInfo(WeaponId, "Nothing", -1);
        }

        /// <summary>
        /// 兼容原 SPMod 的读取语义：读取后把记录重置为 Nothing，避免下一次误用。
        /// 新代码请优先使用 <see cref="GetInfo"/> 快照。
        /// </summary>
        public static bool GetWeaponTypeAndData(this UnitAvatar Player, out int Weapon, out (string AttackType, int Index) Data)
        {
            Weapon = -1;
            Data = ("Nothing", -1);
            if (Player == null) return false;

            if (!ToolBoxRuntime.PlayerWeaponIds.TryGetValue(Player.Name, out int WeaponId)) return false;
            Weapon = WeaponId;

            if (Records.TryGetValue(Player, out AttackRecord Record) && Record.WeaponId == WeaponId)
            {
                Data = (Record.AttackType, Record.AttackIndex);
                Records.Remove(Player);
            }
            return true;
        }

        public static void Remove(UnitAvatar Player)
        {
            if (Player != null) Records.Remove(Player);
        }

        public static void Clear()
        {
            Records.Clear();
        }

        [HarmonyPatch(typeof(WeaponSimple))]
        internal static class WeaponSimple_AttackPatch
        {
            [HarmonyPatch("GetBasicAttack")]
            [HarmonyPostfix]
            static void GetBasicAttack_Postfix(WeaponSimple __instance, int idx) => Record(__instance, "Basic", idx);

            [HarmonyPatch("GetSpecialAttack")]
            [HarmonyPostfix]
            static void GetSpecialAttack_Postfix(WeaponSimple __instance, int idx) => Record(__instance, "Special", idx);

            [HarmonyPatch("GetDashAttack")]
            [HarmonyPostfix]
            static void GetDashAttack_Postfix(WeaponSimple __instance, int idx) => Record(__instance, "Dash", idx);

            private static void Record(WeaponSimple Instance, string AttackType, int Index)
            {
                if (Instance == null || Instance.Networkowner == null || Instance.Networkowner.unitAvatar == null) return;
                Records[Instance.Networkowner.unitAvatar] = new AttackRecord
                {
                    WeaponId = Instance.entityId,
                    AttackType = AttackType,
                    AttackIndex = Index,
                };
            }
        }

        [HarmonyPatch(typeof(UnitAvatar))]
        internal static class UnitAvatar_CleanupPatch
        {
            [HarmonyPatch("OnStopServer")]
            [HarmonyPostfix]
            static void OnStopServer_Postfix(UnitAvatar __instance) => Remove(__instance);
        }
    }

    /// <summary>普通子弹（NewWeaponFireData_Bullet）的模组修改器。</summary>
    public interface IBulletFireModifier
    {
        bool InstantiateProjectile_Prefix(NewWeaponFireData_Bullet __instance, EDamageFromType damageFromType,
            ref float damage, string damageId, bool canBeTransparentOnMultiplayer, UnitAvatar owner,
            Vector2 motionFrom, Vector2 motionTo, float height, List<CombatBehaviour> sharedTarget,
            Action<CombatBehaviour, DamageInstance, ProjectileBase> onAttack, float rangeBonus,
            ref EDamageElementalType elementalType, ref Action<int, ProjectileBase> onCreateAttack,
            float swingMultiplier, float finalDamageMultiplier, WeaponAttackInfo AttackInfo);
    }

    /// <summary>连发子弹（NewWeaponFireData_BulletBurst）的模组修改器。</summary>
    public interface IBulletBurstFireModifier
    {
        bool AAA_Prefix(NewWeaponFireData_BulletBurst __instance, ref int burstRound, ref int burstIntervalMiliseconds,
            ref float damage, string damageId, bool canBeTransparentOnMultiplayer, UnitAvatar owner, float height,
            List<CombatBehaviour> sharedTarget, Action<CombatBehaviour, DamageInstance, ProjectileBase> onAttack,
            ref EDamageElementalType elementalType, ref Action<int, ProjectileBase> onCreateAttack,
            float swingMultiplier, string swingID, float finalDamageMultiplier, WeaponAttackInfo AttackInfo);
    }

    /// <summary>近战攻击（NewWeaponFireData_MeleeAttack）的模组修改器。</summary>
    public interface IMeleeFireModifier
    {
        bool InstantiateProjectile_Prefix(NewWeaponFireData_MeleeAttack __instance, ref float damage,
            ref float swingMultiplier, UnitAvatar owner, Vector2 motionFrom, Vector2 motionTo,
            ref Action<CombatBehaviour, DamageInstance, ProjectileBase> onAttack, ref float rangeBonus,
            ref EDamageElementalType elementalType, ref Action<int, ProjectileBase> onCreateAttack,
            float finalDamageMultiplier, WeaponAttackInfo AttackInfo);
    }

    /// <summary>特殊弹体（NewWeaponFireData_SpecialProjectile）的模组修改器。</summary>
    public interface ISpecialProjectileFireModifier
    {
        bool InstantiateProjectile(NewWeaponFireData_SpecialProjectile __instance, ref float damage,
            ref float swingMultiplier, string damageId, ref UnitAvatar owner, ref Vector2 motionFrom,
            ref Vector2 motionTo, ref Action<int, ProjectileBase> onCreateAttack, WeaponAttackInfo AttackInfo);
    }

    /// <summary>
    /// 武器攻击修改器注册表。工具库统一挂四个 InstantiateProjectile/AAA 前缀，
    /// 按注册顺序调用内容模组的修改器；某个修改器返回 false 时截断原方法。
    /// 通用的直接/近战伤害加成由工具库在调用完修改器后统一应用。
    /// </summary>
    public static class WeaponFireModifierRegistry
    {
        private static readonly List<IBulletFireModifier> BulletModifiers = [];
        private static readonly List<IBulletBurstFireModifier> BulletBurstModifiers = [];
        private static readonly List<IMeleeFireModifier> MeleeModifiers = [];
        private static readonly List<ISpecialProjectileFireModifier> SpecialProjectileModifiers = [];

        public static void Register(IBulletFireModifier Modifier) { if (Modifier != null) BulletModifiers.Add(Modifier); }
        public static void Register(IBulletBurstFireModifier Modifier) { if (Modifier != null) BulletBurstModifiers.Add(Modifier); }
        public static void Register(IMeleeFireModifier Modifier) { if (Modifier != null) MeleeModifiers.Add(Modifier); }
        public static void Register(ISpecialProjectileFireModifier Modifier) { if (Modifier != null) SpecialProjectileModifiers.Add(Modifier); }

        public static void Clear()
        {
            BulletModifiers.Clear();
            BulletBurstModifiers.Clear();
            MeleeModifiers.Clear();
            SpecialProjectileModifiers.Clear();
        }

        [HarmonyPatch(typeof(NewWeaponFireData_Bullet))]
        internal static class Bullet_Patch
        {
            [HarmonyPatch("InstantiateProjectile")]
            [HarmonyPrefix]
            static bool Prefix(NewWeaponFireData_Bullet __instance, EDamageFromType damageFromType, ref float damage,
                string damageId, bool canBeTransparentOnMultiplayer, UnitAvatar owner, Vector2 motionFrom,
                Vector2 motionTo, float height, List<CombatBehaviour> sharedTarget,
                Action<CombatBehaviour, DamageInstance, ProjectileBase> onAttack, float rangeBonus,
                ref EDamageElementalType elementalType, ref Action<int, ProjectileBase> onCreateAttack,
                float swingMultiplier, float finalDamageMultiplier)
            {
                if (owner == null) return true;
                WeaponAttackInfo AttackInfo = WeaponAttackTracker.GetInfo(owner);

                foreach (IBulletFireModifier Modifier in BulletModifiers)
                {
                    try
                    {
                        if (!Modifier.InstantiateProjectile_Prefix(__instance, damageFromType, ref damage, damageId,
                            canBeTransparentOnMultiplayer, owner, motionFrom, motionTo, height, sharedTarget,
                            onAttack, rangeBonus, ref elementalType, ref onCreateAttack, swingMultiplier, finalDamageMultiplier, AttackInfo))
                            return false;
                    }
                    catch (Exception ex)
                    {
                        ToolBoxRuntime.LogError($"[WeaponFire] Bullet modifier {Modifier.GetType().Name} 失败: {ex}");
                    }
                }

                owner.ApplyWeaponDamageStats(ref damage, ref swingMultiplier);
                return true;
            }
        }

        [HarmonyPatch(typeof(NewWeaponFireData_BulletBurst))]
        internal static class BulletBurst_Patch
        {
            [HarmonyPatch("AAA")]
            [HarmonyPrefix]
            static bool Prefix(NewWeaponFireData_BulletBurst __instance, ref int burstRound,
                ref int burstIntervalMiliseconds, ref float damage, string damageId,
                bool canBeTransparentOnMultiplayer, UnitAvatar owner, float height,
                List<CombatBehaviour> sharedTarget, Action<CombatBehaviour, DamageInstance, ProjectileBase> onAttack,
                ref EDamageElementalType elementalType, ref Action<int, ProjectileBase> onCreateAttack,
                float swingMultiplier, string swingID, float finalDamageMultiplier)
            {
                if (owner == null) return true;
                WeaponAttackInfo AttackInfo = WeaponAttackTracker.GetInfo(owner);

                foreach (IBulletBurstFireModifier Modifier in BulletBurstModifiers)
                {
                    try
                    {
                        if (!Modifier.AAA_Prefix(__instance, ref burstRound, ref burstIntervalMiliseconds, ref damage,
                            damageId, canBeTransparentOnMultiplayer, owner, height, sharedTarget, onAttack,
                            ref elementalType, ref onCreateAttack, swingMultiplier, swingID, finalDamageMultiplier, AttackInfo))
                            return false;
                    }
                    catch (Exception ex)
                    {
                        ToolBoxRuntime.LogError($"[WeaponFire] BulletBurst modifier {Modifier.GetType().Name} 失败: {ex}");
                    }
                }

                owner.ApplyWeaponDamageStats(ref damage, ref swingMultiplier);
                return true;
            }
        }

        [HarmonyPatch(typeof(NewWeaponFireData_MeleeAttack))]
        internal static class Melee_Patch
        {
            [HarmonyPatch("InstantiateProjectile")]
            [HarmonyPrefix]
            static bool Prefix(NewWeaponFireData_MeleeAttack __instance, ref float damage, ref float swingMultiplier,
                UnitAvatar owner, Vector2 motionFrom, Vector2 motionTo,
                ref Action<CombatBehaviour, DamageInstance, ProjectileBase> onAttack, ref float rangeBonus,
                ref EDamageElementalType elementalType, ref Action<int, ProjectileBase> onCreateAttack,
                float finalDamageMultiplier)
            {
                if (owner == null) return true;
                WeaponAttackInfo AttackInfo = WeaponAttackTracker.GetInfo(owner);

                foreach (IMeleeFireModifier Modifier in MeleeModifiers)
                {
                    try
                    {
                        if (!Modifier.InstantiateProjectile_Prefix(__instance, ref damage, ref swingMultiplier, owner,
                            motionFrom, motionTo, ref onAttack, ref rangeBonus, ref elementalType,
                            ref onCreateAttack, finalDamageMultiplier, AttackInfo))
                            return false;
                    }
                    catch (Exception ex)
                    {
                        ToolBoxRuntime.LogError($"[WeaponFire] Melee modifier {Modifier.GetType().Name} 失败: {ex}");
                    }
                }

                owner.ApplyWeaponDamageStats(ref damage, ref swingMultiplier, IncludeMelee: true);
                return true;
            }
        }

        [HarmonyPatch(typeof(NewWeaponFireData_SpecialProjectile))]
        internal static class SpecialProjectile_Patch
        {
            [HarmonyPatch("InstantiateProjectile")]
            [HarmonyPrefix]
            static bool Prefix(NewWeaponFireData_SpecialProjectile __instance, ref float damage,
                ref float swingMultiplier, string damageId, ref UnitAvatar owner, ref Vector2 motionFrom,
                ref Vector2 motionTo, ref Action<int, ProjectileBase> onCreateAttack)
            {
                if (owner == null) return true;
                WeaponAttackInfo AttackInfo = WeaponAttackTracker.GetInfo(owner);

                foreach (ISpecialProjectileFireModifier Modifier in SpecialProjectileModifiers)
                {
                    try
                    {
                        if (!Modifier.InstantiateProjectile(__instance, ref damage, ref swingMultiplier, damageId,
                            ref owner, ref motionFrom, ref motionTo, ref onCreateAttack, AttackInfo))
                            return false;
                    }
                    catch (Exception ex)
                    {
                        ToolBoxRuntime.LogError($"[WeaponFire] SpecialProjectile modifier {Modifier.GetType().Name} 失败: {ex}");
                    }
                }

                owner.ApplyWeaponDamageStats(ref damage, ref swingMultiplier);
                return true;
            }
        }
    }
}
