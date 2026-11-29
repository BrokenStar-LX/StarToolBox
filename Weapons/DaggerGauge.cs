using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace StarToolBox
{
    /// <summary>
    /// 匕首系武器的怒气/蓄力槽通用工具。
    /// 原版 WeaponSimple_Dagger 的 AddFury / CreateFuryChargedParticle / TargetFuryChargedMessage_Evasion
    /// 不公开，这里用反射调用；具体哪些武器、在什么条件下充能仍由内容模组决定，
    /// 工具库只负责加怒、推进槽位和刷新玩家自己的匕首条。
    /// </summary>
    public static class DaggerGauge
    {
        private static readonly FieldInfo? DaggerBarField = AccessTools.Field(typeof(WeaponSimple_Dagger), "daggerBar");
        private static readonly MethodInfo? AddFuryMethod = AccessTools.Method(typeof(WeaponSimple_Dagger), "AddFury");
        private static readonly MethodInfo? CreateFuryChargedParticleMethod = AccessTools.Method(typeof(WeaponSimple_Dagger), "CreateFuryChargedParticle");
        private static readonly MethodInfo? TargetFuryChargedMessage_EvasionMethod = AccessTools.Method(typeof(WeaponSimple_Dagger), "TargetFuryChargedMessage_Evasion");

        /// <summary>
        /// 最后一次加怒的颜色，按武器实体 ID 记录。
        /// 内容模组给 CreateFuryChargedParticle 写前缀时读这张表即可改写粒子颜色。
        /// </summary>
        public static readonly Dictionary<int, Color> DaggerFuryColor = [];

        /// <summary>
        /// 给匕首加一层怒气并同步表现（HUD、蓄力粒子/消息）。
        /// Stack 参数保留原调用签名，当前实现与原版一致，固定调用 AddFury(1)。
        /// </summary>
        public static void ModAddFurey(WeaponSimple_Dagger Dagger, int Stack, Color color)
        {
            if (Dagger == null || Dagger.Networkowner == null || Dagger.Networkowner.unitAvatar == null) return;
            DaggerFuryColor[Dagger.entityId] = color;
            if (AddFuryMethod != null && CreateFuryChargedParticleMethod != null && TargetFuryChargedMessage_EvasionMethod != null)
            {
                AddFuryMethod.Invoke(Dagger, [1]);
                Dagger.furyDisableTimer.SetTimer(0f);
                Dagger.Networkowner.unitAvatar.CreateEffectHUD("IMMERSION", "DaggerImmersion");
                Dagger.NetworkevasionFuryCounting = false;
                if (Dagger.connectionToClient == null)
                {
                    CreateFuryChargedParticleMethod.Invoke(Dagger, [color]);
                }
                else
                {
                    TargetFuryChargedMessage_EvasionMethod.Invoke(Dagger, [Dagger.connectionToClient]);
                }
            }
        }

        /// <summary>
        /// 推进一个匕首充能槽：Effect 保存每个玩家当前的蓄力进度；
        /// 满了调用 OnFull 并把进度清零，否则按 GetSpeed 累加，最后刷新玩家自己的匕首条。
        /// </summary>
        public static void UpdateDaggerGauge(WeaponSimple_Dagger Instance, Dictionary<UnitAvatar, float> Effect,
            Func<UnitAvatar, float> GetMaxTime, Func<UnitAvatar, float> GetSpeed, Action<UnitAvatar>? OnFull = null)
        {
            if (!Instance.Networkowner) return;
            UnitAvatar Player = Instance.Networkowner.unitAvatar;
            if (Player == null) return;

            Effect.TryGetValue(Player, out float Progress);
            float MaxTime = Mathf.Max(0.01f, GetMaxTime(Player));
            if (Instance.currentFury > 0)
            {
                Progress = 0f;
            }
            else if (Progress < MaxTime)
            {
                Progress = Mathf.Min(MaxTime, Progress + Time.deltaTime * GetSpeed(Player));
            }
            else if (OnFull != null)
            {
                OnFull(Player);
                Progress = 0f;
            }
            Effect[Player] = Progress;
            UpdateOwnedDaggerBar(Instance, Progress, MaxTime);
        }

        /// <summary>只刷新本地玩家自己的匕首条，其他端/旁观者不处理。</summary>
        private static void UpdateOwnedDaggerBar(WeaponSimple_Dagger Instance, float Progress, float MaxTime)
        {
            if (!Instance.isClient || DaggerBarField == null) return;
            if (!Instance.Networkowner || !Instance.Networkowner.isOwned) return;

            UI_DaggerBar DaggerBar = (UI_DaggerBar)DaggerBarField.GetValue(Instance);
            if (!DaggerBar) return;
            DaggerBar.immersionRatio = Instance.currentFury > 0 ? 1f : Mathf.Clamp01(Progress / MaxTime);
            DaggerBar.transform.position = Instance.Networkowner.transform.position;
        }
    }
}
