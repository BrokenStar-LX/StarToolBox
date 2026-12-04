using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace StarToolBox
{
    /// <summary>
    /// 通用游戏触发器。工具库用 Harmony 补丁检测游戏事件，内容模组只订阅事件，
    /// 不需要自己再写一份 DungeonManager/游戏流程补丁。
    /// 目前提供：从城镇进入地牢（LoadStageAndMove 且进入前不在副本内）。
    /// </summary>
    public static class GameTriggers
    {
        /// <summary>从城镇进入地牢时触发（服务端）。无参数版本，供内容逻辑订阅。</summary>
        public static event Action? OnEnterDungeonFromTown;

        /// <summary>同上，但带传送目标 stageName，供日志/按层判断使用。</summary>
        public static event Action<string>? OnEnterDungeonFromTownDetailed;

        /// <summary>由 Harmony 补丁调用；异常只记录，不影响游戏流程。</summary>
        internal static void RaiseEnterDungeonFromTown(string StageName)
        {
            ToolBoxRuntime.SafeInvoke(OnEnterDungeonFromTown, nameof(OnEnterDungeonFromTown));
            ToolBoxRuntime.SafeInvoke(OnEnterDungeonFromTownDetailed, StageName, nameof(OnEnterDungeonFromTownDetailed));
        }

        [HarmonyPatch(typeof(DungeonManager))]
        internal static class DungeonManager_Patch
        {
            /// <summary>
            /// 前缀时 IsInDungeon 仍是进入前的值：副本内读档恢复为 1，城镇进入为 0。
            /// 因此只在“进入前不在副本内”时触发，避免读档/楼层切换重复触发。
            /// </summary>
            [HarmonyPatch("LoadStageAndMove")]
            [HarmonyPrefix]
            static void LoadStageAndMove_Prefix(DungeonManager __instance, string stageName)
            {
                if (__instance.isServer && __instance.dungeonEnvironment.GetValueOrDefault("IsInDungeon", 0) <= 0)
                    RaiseEnterDungeonFromTown(stageName);
            }
        }
    }

    /// <summary>
    /// 工具库通用游戏事件：
    /// - 金钱变化拆成“花费/获得”两个 Action，内容模组按需订阅；
    /// - 喝药事件由工具库自己挂到 ItemController，解析出玩家和物品后广播。
    /// 工具库只负责检测与解析，具体内容效果由订阅者实现。
    /// </summary>
    public static class ToolBoxEvents
    {
        /// <summary>
        /// 金钱变化的完整事件：参数为玩家、旧值、新值。
        /// 原版 <c>OnMoneyChanged</c> 只有新值且没有玩家，无法判断方向；这里补全。
        /// </summary>
        public static event Action<UnitAvatar, int, int>? OnMoneyChanged;

        /// <summary>玩家花费叶子时触发：参数为玩家、减少数量。</summary>
        public static event Action<UnitAvatar, int>? OnMoneySpent;

        /// <summary>玩家获得叶子时触发：参数为玩家、增加数量。GoldObtained 已由工具库自动累计。</summary>
        public static event Action<UnitAvatar, int>? OnMoneyGained;

        /// <summary>玩家喝下药水时触发：参数为玩家、被喝的物品。</summary>
        public static event Action<UnitAvatar, NewItemOwnInstance>? OnDrinkPotion;

        /// <summary>
        /// 太阳剑增加剑数时触发：参数为持有者、AddSwordServer 的 amount。
        /// 原版 <c>OnUniversalBattleCallback("ADDFLAMESWORD", amount)</c> 不带玩家，这里补上。
        /// </summary>
        public static event Action<UnitAvatar, int>? OnFlameSwordAddSword;

        /// <summary>
        /// 技能创建完成时触发：参数为 SkillController 和 ActiveSkill。
        /// 原版 <c>OnCreateMagicServerside</c> 只带 ActiveSkill，拿不到 controller/玩家。
        /// </summary>
        public static event Action<SkillController, ActiveSkill>? OnSkillCreatedServerside;

        /// <summary>
        /// 电 / 等离子减益结算伤害时触发：参数为减益实例、目标、层数、伤害比例、是否等离子。
        /// 原版 <c>CharacterDebuff_Electric.Attack</c> 和 <c>CharacterDebuff_Plasma.Attack</c>
        /// 都触发这里，订阅方用最后一个 bool 区分类型。
        /// </summary>
        public static event Action<CharacterDebuff, UnitAvatar, int, float, bool>? OnElectricDebuffAttack;

        /// <summary>
        /// BOSS 被击败时触发：参数为 BossSpawner、BOSS 单位、去掉 "(Clone)" 后的名称。
        /// 挂在原版 <c>BossSpawner.ServerEndBossDramaticDie</c> 上，和 BossRush 楼层判定使用同一时机，
        /// 只在服务端且 BOSS 实体仍存在时广播。
        /// </summary>
        public static event Action<BossSpawner, UnitAvatar, string>? OnBossDefeated;

        /// <summary>
        /// BOSS 战开始时触发（服务端）：参数为 BossSpawner、BOSS 单位（可能尚未生成）、去掉 "(Clone)" 后的名称。
        /// 挂在原版 <c>BossSpawner.StartBattle</c> 后置；仅在服务端且战斗阶段进入 BeginBattle 时广播。
        /// </summary>
        public static event Action<BossSpawner, UnitAvatar?, string>? OnBossBattleStart;

        /// <summary>
        /// 生成物品列表时触发：参数为 Sephirite 和玩家，可追加/修改 appearedItems。
        /// 工具库会在 GenerateItems 结束后自动把 appearedItems 裁剪到 appearLimit。
        /// </summary>
        public static event Action<Sephirite, UnitAvatar>? OnGenerateItemsList;

        /// <summary>
        /// 工具库自己触发 OnGenerateItemsList。Low 优先级保证在其他内容模组的 GenerateItems
        /// 前缀改完 appearLimit/appearedItems 之后再广播；不依赖任何内容模组。
        /// </summary>
        [HarmonyPatch(typeof(Sephirite))]
        internal static class Sephirite_GenerateItemsPatch
        {
            [HarmonyPatch("GenerateItems")]
            [HarmonyPrefix]
            [HarmonyPriority(Priority.Low)]
            static void GenerateItems_Prefix(Sephirite __instance, GameObject actor)
            {
                if (!__instance.isServer) return;
                if (actor != null && actor.TryGetComponent(out UnitAvatar Player))
                    ToolBoxRuntime.SafeInvoke(OnGenerateItemsList, __instance, Player, nameof(OnGenerateItemsList));
            }

            [HarmonyPatch("GenerateItems")]
            [HarmonyPostfix]
            [HarmonyPriority(Priority.Low)]
            static void GenerateItems_Postfix(Sephirite __instance)
            {
                __instance.TrimAppearedItems();
            }
        }

        [HarmonyPatch(typeof(CharacterDebuff_Electric))]
        internal static class CharacterDebuff_Electric_AttackPatch
        {
            [HarmonyPatch("Attack")]
            [HarmonyPostfix]
            static void Attack_Postfix(CharacterDebuff_Electric __instance, UnitAvatar target, int stack, float damageRatio)
            {
                if (__instance == null) return;
                ToolBoxRuntime.SafeInvoke(OnElectricDebuffAttack, __instance, target, stack, damageRatio, false, nameof(OnElectricDebuffAttack));
            }
        }

        [HarmonyPatch(typeof(CharacterDebuff_Plasma))]
        internal static class CharacterDebuff_Plasma_AttackPatch
        {
            [HarmonyPatch("Attack")]
            [HarmonyPostfix]
            static void Attack_Postfix(CharacterDebuff_Plasma __instance, UnitAvatar target, int stack, float damageRatio)
            {
                if (__instance == null) return;
                ToolBoxRuntime.SafeInvoke(OnElectricDebuffAttack, __instance, target, stack, damageRatio, true, nameof(OnElectricDebuffAttack));
            }
        }

        [HarmonyPatch(typeof(ComboEffect_FlameSword))]
        internal static class ComboEffect_FlameSword_AddSwordPatch
        {
            [HarmonyPatch("AddSwordServer")]
            [HarmonyPostfix]
            static void AddSwordServer_Postfix(ComboEffect_FlameSword __instance, int amount)
            {
                if (__instance == null || __instance.Networkavatar == null) return;
                ToolBoxRuntime.SafeInvoke(OnFlameSwordAddSword, __instance.Networkavatar, amount, nameof(OnFlameSwordAddSword));
            }
        }

        [HarmonyPatch(typeof(SkillController))]
        internal static class SkillController_SkillCreatedPatch
        {
            [HarmonyPatch("OnSkillCreated")]
            [HarmonyPostfix]
            static void OnSkillCreated_Postfix(SkillController __instance, ActiveSkill skill)
            {
                if (__instance == null || skill == null) return;
                ToolBoxRuntime.SafeInvoke(OnSkillCreatedServerside, __instance, skill, nameof(OnSkillCreatedServerside));
            }
        }

        [HarmonyPatch(typeof(BossSpawner))]
        internal static class BossSpawner_BossBattleStartPatch
        {
            [HarmonyPatch("StartBattle")]
            [HarmonyPostfix]
            static void StartBattle_Postfix(BossSpawner __instance)
            {
                if (__instance == null || !__instance.isServer) return;
                if (!__instance.IsBossBattleInProgress) return;

                UnitAvatar? Boss = __instance.NetworkbossObject;
                string BossName = Boss != null ? Boss.name.Replace("(Clone)", "") : "";
                ToolBoxRuntime.SafeInvoke(OnBossBattleStart, __instance, Boss, BossName, nameof(OnBossBattleStart));
            }
        }

        [HarmonyPatch(typeof(BossSpawner))]
        internal static class BossSpawner_BossDefeatedPatch
        {
            [HarmonyPatch("ServerEndBossDramaticDie")]
            [HarmonyPostfix]
            static void ServerEndBossDramaticDie_Postfix(BossSpawner __instance)
            {
                if (__instance == null || !__instance.isServer) return;

                UnitAvatar? Boss = __instance.NetworkbossObject;
                if (Boss == null) return;

                string BossName = Boss.name.Replace("(Clone)", "");
                ToolBoxRuntime.SafeInvoke(OnBossDefeated, __instance, Boss, BossName, nameof(OnBossDefeated));
            }
        }

        [HarmonyPatch(typeof(UnitAvatar))]
        internal static class UnitAvatar_MoneyPatch
        {
            /// <summary>原版金钱变化回调；oldMoney&lt;=0 时忽略（与原实现一致）。</summary>
            [HarmonyPatch("HandleMoneyChanged")]
            [HarmonyPostfix]
            static void Postfix(UnitAvatar __instance, int oldMoney, int newMoney)
            {
                // 原实现忽略 oldMoney<=0 的初始化变化，这里保持一致。
                if (oldMoney <= 0) return;

                ToolBoxRuntime.SafeInvoke(OnMoneyChanged, __instance, oldMoney, newMoney, nameof(OnMoneyChanged));

                if (oldMoney > newMoney)
                {
                    ToolBoxRuntime.SafeInvoke(OnMoneySpent, __instance, oldMoney - newMoney, nameof(OnMoneySpent));
                }
                else if (newMoney > oldMoney)
                {
                    int Add = newMoney - oldMoney;
                    CommonStats.AddGoldObtained(__instance, Add);
                    ToolBoxRuntime.SafeInvoke(OnMoneyGained, __instance, Add, nameof(OnMoneyGained));
                }
            }
        }

        [HarmonyPatch(typeof(UnitAvatar))]
        internal static class UnitAvatar_DrinkPotionPatch
        {
            [HarmonyPatch("OnStartServer")]
            [HarmonyPostfix]
            static void OnStartServer_Postfix(UnitAvatar __instance)
            {
                if (!__instance.TryGetComponent(out ItemController Controller)) return;
                Controller.OnDrinkPotionServerside -= HandleDrinkPotion;
                Controller.OnDrinkPotionServerside += HandleDrinkPotion;
            }

            [HarmonyPatch("OnStopServer")]
            [HarmonyPostfix]
            static void OnStopServer_Postfix(UnitAvatar __instance)
            {
                if (__instance.TryGetComponent(out ItemController Controller))
                    Controller.OnDrinkPotionServerside -= HandleDrinkPotion;
            }

            private static void HandleDrinkPotion(WieldingPotion Potion)
            {
                if (Potion == null) return;

                ItemController Controller = Potion.Controller;
                if (Controller == null || Controller.Avatar == null) return;

                if (Controller.NetworkcurrentWieldingItem is not WieldingPotion) return;

                ItemPosition Position = Controller.Avatar.Inventory.IdxToPos(Controller.quickSlotTable[Controller.SelectedQuickSlotIdx].idx);
                NewItemOwnInstance? Item = Controller.Avatar.Inventory.FindItem(Position);
                if (Item == null) return;
                if (Item.EntityID != Controller.NetworkcurrentWieldingItem.entityID) return;

                // 觉醒药水在战斗中不喝
                if (Item.EntityID == 38 && Controller.Avatar.IsInBattle) return;

                CommonStats.TrackDrinkPotion(Controller.Avatar, Item);
                ToolBoxRuntime.SafeInvoke(OnDrinkPotion, Controller.Avatar, Item, nameof(OnDrinkPotion));
            }
        }
    }
}
