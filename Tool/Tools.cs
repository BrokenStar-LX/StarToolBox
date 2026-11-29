using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mirror;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
using static AvatarStatsHooker;
using static Miracle_StatusInstance;
using static StarToolBox.ModuleComponents;
using StatusGroup = Charm_StatusInstance.StatusGroup;

namespace StarToolBox
{
    /// <summary>
    /// 工具库通用扩展方法。这里只放与具体模组无关、能直接用原版类型完成的方法；
    /// 依赖宿主状态（武器追踪、模组属性、投影物表等）的入口统一通过 <see cref="ToolBoxRuntime"/> 获取，
    /// 因此工具库不需要引用任何内容模组。
    /// </summary>
    public static class Tools
    {
        /// <summary>从玩家背包里找已激活的神器组件。</summary>
        public static T? FindPlayerCharm<T>(this UnitAvatar? Avatar) where T : Charm_Basic
        {
            if (Avatar is not PlayerAvatar Player || Player.Inventory == null) return null;
            foreach (Charm_Basic Charm in Player.Inventory.charms.Values)
            {
                if (Charm is T Target && Target.IsEffectEnabled)
                    return Target;
            }
            return null;
        }

        /// <summary>把原版药水的饮用/音效/提示文案复制到模组药水上。</summary>
        public static void CopyPotionFX(this ItemEntity Entity, int VanillaId)
        {
            ItemEntity? Vanilla = ItemDatabase.FindItemById(VanillaId);
            if (Vanilla == null || Vanilla.resourcePrefab == null || Entity.resourcePrefab == null) return;

            WieldingPotion? SourcePotion = Vanilla.resourcePrefab.GetComponent<WieldingPotion>();
            PotionEffect? SourceEffect = Vanilla.resourcePrefab.GetComponent<PotionEffect>();
            WieldingPotion? TargetPotion = Entity.resourcePrefab.GetComponent<WieldingPotion>();
            PotionEffect? TargetEffect = Entity.resourcePrefab.GetComponent<PotionEffect>();

            if (TargetPotion != null && SourcePotion != null)
            {
                TargetPotion.drinkFxPrefab = SourcePotion.drinkFxPrefab;
                TargetPotion.potionDrinkingTime = SourcePotion.potionDrinkingTime;
            }
            if (TargetEffect != null && SourceEffect != null)
            {
                TargetEffect.gulpSoundEvent = SourceEffect.gulpSoundEvent;
                TargetEffect.drinkSoundEvent = SourceEffect.drinkSoundEvent;
                TargetEffect.canUseInBattle = SourceEffect.canUseInBattle;
            }
            if (TargetEffect is PotionEffect_StatusInstance TargetStatus && SourceEffect is PotionEffect_StatusInstance SourceStatus)
            {
                TargetStatus.effectFxPrefab = SourceStatus.effectFxPrefab;
                TargetStatus.effectSoundEvent = SourceStatus.effectSoundEvent;
                TargetStatus.statLogString = SourceStatus.statLogString;
                TargetStatus.statLogEndString = SourceStatus.statLogEndString;
                TargetStatus.changeString_Up = SourceStatus.changeString_Up;
                TargetStatus.changeString_Down = SourceStatus.changeString_Down;
            }
        }

        /// <summary>把字符串数组直接包成物品分类 List，方便写 ItemDatabase.Modify。</summary>
        public static List<string> SetCategories(params string[] categories)
        {
            return categories.ToList();
        }

        /// <summary>把 "STAT/值=Positive" 形式解析成奇迹/神器的 StatInfo 列表。</summary>
        public static List<StatInfo> SetStatInfo(params string[] stat)
        {
            List<StatInfo> infos = [];
            foreach (string statName in stat)
            {
                string[] parts = statName.Split('=');
                string left = parts[0];
                string right = parts[1];
                StatInfo statInfo = new() { status = left };
                if (right == "None")
                    statInfo.type = EEffectType.None;
                if (right == "Positive")
                    statInfo.type = EEffectType.Positive;
                if (right == "Negative")
                    statInfo.type = EEffectType.Negative;
                infos.Add(statInfo);
            }
            return infos;
        }

        /// <summary>按字典方式驱动一个“每个玩家独立计时”的模组效果。</summary>
        public static void UpdateModEffectTime(this UnitAvatar __instance, ref Dictionary<UnitAvatar, Timer> Target, Action<UnitAvatar>? Effect = null, Action<UnitAvatar>? End = null)
        {
            if (Target.TryGetValue(__instance, out Timer tim))
            {
                Effect?.Invoke(__instance);
                if (tim.Update(Time.deltaTime))
                {
                    Target.SafeRemove(__instance);
                    End?.Invoke(__instance);
                }
            }
        }

        /// <summary>单个计时器版本的模组效果更新。</summary>
        public static void UpdateModEffectTime(this UnitAvatar __instance, ref Timer Target, Action<UnitAvatar>? Effect = null, Action<UnitAvatar>? End = null)
        {
            Effect?.Invoke(__instance);
            if (Target.Update(Time.deltaTime))
            {
                End?.Invoke(__instance);
            }
        }

        /// <summary>构造神器的 StatusGroup（按等级给数值）。</summary>
        public static StatusGroup SetStatusGroup(string statName, params int[] values)
        {
            return new StatusGroup
            {
                statusID = statName,
                valuesByLevel = values
            };
        }

        /// <summary>神器的武器值（AttackWeightPerSwing）。WeaponController 只在服务端 Connect 赋值，客机用 avatar 兜底。</summary>
        public static float GetWeaponWeight(this Charm_Basic Charm, UnitAvatar? Avatar = null)
        {
            WeaponControllerSimple? Controller = Charm.WeaponController;
            if (Controller == null && Avatar != null && Avatar.TryGetComponent(out WeaponControllerSimple AvatarController))
                Controller = AvatarController;
            if (Controller != null && Controller.currentWeapon != null)
                return Mathf.Max(0f, Controller.currentWeapon.AttackWeightPerSwing);
            return 0f;
        }

        /// <summary>直接操作武器 prefab 上的 addon 数组。</summary>
        public static WeaponEntity SetAddons(this WeaponEntity Weapon, Action<WeaponAddon[]> action)
        {
            if (Weapon.mainWeaponPrefab == null)
                return Weapon;
            if (Weapon.mainWeaponPrefab.TryGetComponent(out WeaponSimple Target))
            {
                action.Invoke(Target.addons);
            }
            return Weapon;
        }

        /// <summary>构造 WeaponAddonCommon_Status 的单条属性（枚举 id 版）。</summary>
        public static WeaponAddonCommon_Status.Stat SetAddonStatus(ECustomStat statName, int V)
        {
            return new WeaponAddonCommon_Status.Stat
            {
                statId = statName,
                value = V
            };
        }

        /// <summary>替换武器上所有 WeaponAddonCommon_Status 的属性表。</summary>
        public static WeaponEntity SetStatus(this WeaponEntity Weapon, params WeaponAddonCommon_Status.Stat[] Stats)
        {
            if (Weapon.mainWeaponPrefab == null)
                return Weapon;
            if (Weapon.mainWeaponPrefab.TryGetComponent(out WeaponSimple Target))
            {
                foreach (var Addon in Target.addons)
                {
                    if (Addon is WeaponAddonCommon_Status V)
                    {
                        V.status = Stats;
                    }
                }
            }
            return Weapon;
        }

        /// <summary>构造 WeaponAddonCommon_StatusUnsafe 的单条属性（字符串 id 版）。</summary>
        public static WeaponAddonCommon_StatusUnsafe.Stat SetAddonStatusUnsafe(string statName, int V, string Symbol = "")
        {
            return new WeaponAddonCommon_StatusUnsafe.Stat
            {
                statId = statName,
                value = V,
                displaySymbol = Symbol
            };
        }

        /// <summary>替换武器上所有 WeaponAddonCommon_StatusUnsafe 的属性表。</summary>
        public static WeaponEntity SetStatusUnsafe(this WeaponEntity Weapon, params WeaponAddonCommon_StatusUnsafe.Stat[] Stats)
        {
            if (Weapon.mainWeaponPrefab == null)
                return Weapon;
            if (Weapon.mainWeaponPrefab.TryGetComponent(out WeaponSimple Target))
            {
                foreach (var Addon in Target.addons)
                {
                    if (Addon is WeaponAddonCommon_StatusUnsafe V)
                    {
                        V.status = Stats;
                    }
                }
            }
            return Weapon;
        }

        /// <summary>
        /// 按 stat id 设置武器 addon 属性：存在则改值，不存在则追加。
        /// 支持枚举版与字符串版两种 addon；找不到时写日志而不是抛异常。
        /// </summary>
        public static WeaponEntity SetAddonStat(this WeaponEntity Weapon, string StatId, int Value)
        {
            if (Weapon.mainWeaponPrefab == null)
                return Weapon;
            if (!Weapon.mainWeaponPrefab.TryGetComponent(out WeaponSimple Target))
                return Weapon;

            bool Found = false;
            foreach (WeaponAddon Addon in Target.addons)
            {
                if (Addon is WeaponAddonCommon_Status Status)
                {
                    foreach (WeaponAddonCommon_Status.Stat S in Status.status)
                    {
                        if (string.Equals(S.statId.ToString(), StatId, StringComparison.OrdinalIgnoreCase))
                        {
                            S.value = Value;
                            Found = true;
                            break;
                        }
                    }
                }
                if (Found) break;
                if (Addon is WeaponAddonCommon_StatusUnsafe Unsafe)
                {
                    foreach (WeaponAddonCommon_StatusUnsafe.Stat S in Unsafe.status)
                    {
                        if (string.Equals(S.statId, StatId, StringComparison.OrdinalIgnoreCase))
                        {
                            S.value = Value;
                            Found = true;
                            break;
                        }
                    }
                }
                if (Found) break;
            }

            if (!Found)
            {
                if (Value == 0)
                    return Weapon;

                foreach (WeaponAddon Addon in Target.addons)
                {
                    if (Addon is WeaponAddonCommon_Status Status && Enum.TryParse(StatId, true, out ECustomStat EnumStat))
                    {
                        Status.status = Status.status.Append(new WeaponAddonCommon_Status.Stat
                        {
                            statId = EnumStat,
                            value = Value
                        }).ToArray();
                        Found = true;
                        break;
                    }
                    if (Addon is WeaponAddonCommon_StatusUnsafe Unsafe)
                    {
                        Unsafe.status = Unsafe.status.Append(new WeaponAddonCommon_StatusUnsafe.Stat
                        {
                            statId = StatId,
                            value = Value
                        }).ToArray();
                        Found = true;
                        break;
                    }
                }
            }

            if (!Found)
                ToolBoxRuntime.LogError($"[SetAddonStat]{Weapon.id} 的 addon 中没有 {StatId}，{Value} 未应用");
            return Weapon;
        }

        /// <summary>对武器 prefab 上的 WeaponSimple 执行一段自定义初始化。</summary>
        public static WeaponEntity SetSimple(this WeaponEntity Weapon, Action<WeaponSimple> Action)
        {
            if (Weapon.mainWeaponPrefab == null)
                return Weapon;
            if (Weapon.mainWeaponPrefab.TryGetComponent(out WeaponSimple Target))
                Action(Target);
            return Weapon;
        }

        /// <summary>找到指定类型的武器 addon 并修改；找不到时写日志。</summary>
        public static WeaponEntity ChangeAddon<T>(this WeaponEntity Weapon, Action<T> Action) where T : WeaponAddon
        {
            if (Weapon.mainWeaponPrefab == null)
                return Weapon;
            if (!Weapon.mainWeaponPrefab.TryGetComponent(out WeaponSimple Target))
                return Weapon;

            foreach (WeaponAddon Addon in Target.addons)
            {
                if (Addon is T Typed)
                {
                    Action(Typed);
                    return Weapon;
                }
            }
            ToolBoxRuntime.LogError($"[ChangeAddon]{Weapon.id} 的 addon 中没有 {typeof(T).Name}");
            return Weapon;
        }

        /// <summary>
        /// 设置弩的基础参数。Mult=true 时用宿主记录的原始射击间隔按倍率换算（供攻速词条使用）。
        /// </summary>
        public static WeaponEntity SetCrossBowValue(this WeaponEntity Weapon, bool Mult, float FireSpeed, float RoldSpeed = -1f, int MagazineCount = -1, int MagazineCapacity = -1)
        {
            if (Weapon.mainWeaponPrefab.TryGetComponent(out WeaponSimple_Crossbow Target))
            {
                if (Mult)
                {
                    if (ToolBoxRuntime.CrossbowFireTimes.TryGetValue(Weapon.id, out float Value))
                        Target.fireIntervalTimer.time = Value / FireSpeed;
                }
                else Target.fireIntervalTimer.time = FireSpeed;
                if (RoldSpeed > 0) Target.reloadTime = RoldSpeed;
                if (MagazineCount > 0) Target.defaultMagazineCount = MagazineCount;
                if (MagazineCapacity > 0) Target.defaultMagazineCapacity = MagazineCapacity;
            }
            return Weapon;
        }

        /// <summary>取当前语言的文本；语言表未初始化时原样返回 key。</summary>
        public static string GetLocalization(string key)
        {
            if (LocalizationManager.Instance == null) return key;
            return LocalizationManager.Instance.GetText(LocalizationManager.Instance.CurrentLanguage, key);
        }

        /// <summary>手动掷暴击；Execution=true 时再掷一次决定是否处决。</summary>
        public static void ManualCritChance(this DamageInstance Damage, float Chance, bool Execution = false)
        {
            if (UnityEngine.Random.Range(0, 100f) < Chance)
            {
                Damage.isCriticalAttack = true;
                if (Execution)
                {
                    if (UnityEngine.Random.Range(0, 100f) < Chance)
                    {
                        Damage.isExecutionAttack = true;
                    }
                }
            }
        }

        public static bool EqualsAny(this string str, string values)
        {
            if (string.IsNullOrEmpty(str)) return false;
            if (values == str) return true;
            return false;
        }

        public static bool EqualsAny(this string str, params string[] values)
        {
            if (string.IsNullOrEmpty(str)) return false;
            if (values.Contains(str)) return true;
            return false;
        }

        /// <summary>取玩家最高的基础元素属性及对应元素类型；平局随机。</summary>
        public static EDamageElementalType GetHighestDamageElemental(UnitAvatar avatar, out string BaseName)
        {
            return GetHighestDamageElemental(avatar, out BaseName, out _);
        }

        public static EDamageElementalType GetHighestDamageElemental(UnitAvatar avatar, out string BaseName, out int MaxValue)
        {
            MaxValue = int.MinValue;
            BaseName = TextFile.PhysicalDamage;
            int Count = 0;
            foreach (string Base in EffectConstant.BaseStatsName)
            {
                int Value = avatar.GetCustomStatUnsafe(Base);
                if (Value > MaxValue)
                {
                    MaxValue = Value;
                    Count = 1;
                    BaseName = Base;
                }
                else if (Value == MaxValue)
                {
                    Count++;
                    if (UnityEngine.Random.Range(0, Count) == 0)
                        BaseName = Base;
                }
            }
            if (EffectConstant.BaseStatusToElemental.TryGetValue(BaseName, out var Target))
                return Target;
            BaseName = TextFile.PhysicalDamage;
            return EDamageElementalType.Physical;
        }

        /// <summary>所有基础元素属性中的最大值。</summary>
        public static int BaseStatToMax(UnitAvatar Player)
        {
            int Max = int.MinValue;
            foreach (string BaseStat in EffectConstant.BaseStatsName)
            {
                int Value = Player.GetCustomStatUnsafe(BaseStat);
                if (Value > Max) Max = Value;
            }
            return Max;
        }

        /// <summary>所有基础元素属性的平均值。</summary>
        public static int BaseStatToAverage(UnitAvatar Player)
        {
            int Sum = 0;
            foreach (string BaseStat in EffectConstant.BaseStatsName)
            {
                Sum += Player.GetCustomStatUnsafe(BaseStat);
            }
            return Sum / EffectConstant.BaseStatsName.Count;
        }

        /// <summary>所有基础元素属性中的最小值。</summary>
        public static int BaseStatToMin(UnitAvatar Player)
        {
            int Min = int.MaxValue;
            foreach (string BaseStat in EffectConstant.BaseStatsName)
            {
                int Value = Player.GetCustomStatUnsafe(BaseStat);
                if (Value < Min) Min = Value;
            }
            return Min;
        }

        /// <summary>不含临时加成的（原始 customStats）基础元素最大值。</summary>
        public static int BaseOrigStatToMax(UnitAvatar Player)
        {
            List<int> Stat = [];
            foreach (string BaseStat in EffectConstant.BaseStatsName)
            {
                Stat.Add(Player.customStats.GetValueOrDefault(BaseStat, 0));
            }
            return Stat.Max();
        }

        /// <summary>最大生命 = 基础生命 + 基础生命 × 最终生命百分比。</summary>
        public static float GetMaxLife(UnitAvatar __instance)
        {
            float baseHp = __instance.maxHp;
            float finalHp = __instance.finalMaxHp;
            return baseHp + (baseHp * finalHp / 100f);
        }

        /// <summary>额外 MP（用于显示/计算），以 50 为基准。</summary>
        public static float GetExMP(UnitAvatar __instance)
        {
            float baseHp = __instance.MaxMp;
            return baseHp - 50;
        }

        /// <summary>
        /// 把 Sephirite 的 appearedItems 裁剪到 appearLimit 以内。
        /// 内容模组通过 OnGenerateItemsList 追加物品后可以调用；默认最多移除 10 个防止异常数据卡死。
        /// </summary>
        public static void TrimAppearedItems(this Sephirite Entity, int MaxRemovals = 10)
        {
            if (Entity == null) return;

            int Removed = 0;
            while (Entity.appearedItems.Count > Entity.appearLimit && Removed < MaxRemovals)
            {
                Entity.appearedItems.Dequeue();
                Removed++;
            }
        }

        /// <summary>清空玩家的被动属性实例和 5/10/20 级被动对象。</summary>
        public static void ResetPassiveStat(this PlayerAvatar? Player)
        {
            if (Player == null) return;

            foreach (KeyValuePair<ulong, List<StatusInstance>> Pair in Player.passiveStatInstances)
            {
                foreach (StatusInstance Status in Pair.Value)
                {
                    Status.RemoveStatus();
                    Status.ClearTarget();
                }
            }

            ResetPassiveObjects(Player.passiveLV5Perk);
            ResetPassiveObjects(Player.passiveLV10Perk);
            ResetPassiveObjects(Player.passiveLV20Perk);

            Player.passiveStats.Clear();
            Player.passiveStatInstances.Clear();
            Player.passiveLV5Perk.Clear();
            Player.passiveLV10Perk.Clear();
            Player.passiveLV20Perk.Clear();
        }

        private static void ResetPassiveObjects(Dictionary<ulong, List<PassiveObject>> Perks)
        {
            foreach (KeyValuePair<ulong, List<PassiveObject>> Pair in Perks)
            {
                if (Pair.Value == null) continue;
                foreach (PassiveObject Passive in Pair.Value)
                {
                    if (Passive == null) continue;
                    Passive.Disable();
                    NetworkServer.Destroy(Passive.gameObject);
                }
            }
        }

        /// <summary>
        /// 判断玩家当前是否使用指定服装皮肤。Net=true 时只在服务端判断联机状态；
        /// Enabled=false 时直接返回 false，内容模组把自己的配置项传到第四个参数即可。
        /// </summary>
        public static bool CostumeSkinUse(string playerName, string skinKey, bool Net = true, bool Enabled = true)
        {
            if (!Enabled || (!NetworkServer.active && Net)) return false;

            return ToolBoxRuntime.CostumeSkinKeys.TryGetValue(playerName, out string useKey) && useKey == skinKey;
        }

        /// <summary>
        /// 不区分 _1/_2/_3 版本的服装判定：传 "Turtle" 可匹配 "Turtle_1"/"Turtle_2"/"Turtle_3"。
        /// Net/Enabled 语义与 <see cref="CostumeSkinUse"/> 相同。
        /// </summary>
        public static bool CostumeSkinUseIgnoreVariant(string playerName, string skinKey, bool Net = true, bool Enabled = true)
        {
            if (!Enabled || (!NetworkServer.active && Net)) return false;
            if (!ToolBoxRuntime.CostumeSkinKeys.TryGetValue(playerName, out string useKey)) return false;

            return StripCostumeVariant(useKey) == StripCostumeVariant(skinKey);
        }

        /// <summary>只去掉结尾的 _1/_2/_3 版本号；基础名里的下划线保留。</summary>
        private static string StripCostumeVariant(string Key)
        {
            if (string.IsNullOrEmpty(Key) || Key.Length < 3) return Key ?? "";
            char Last = Key[^1];
            if (Key[^2] == '_' && (Last == '1' || Last == '2' || Last == '3'))
                return Key[..^2];
            return Key;
        }

        /// <summary>把目标点绕玩家旋转指定角度（技能扇形/环绕判定用）。</summary>
        public static Vector2 RotateTarget(Vector3 playerPos, Vector2 targetPos, float angleDegrees)
        {
            Vector2 player2D = new(playerPos.x, playerPos.y);
            Vector2 dir = targetPos - player2D;

            float angle = Mathf.Atan2(dir.y, dir.x) + angleDegrees * Mathf.Deg2Rad;
            float length = dir.magnitude;

            return player2D + new Vector2(Mathf.Cos(angle) * length, Mathf.Sin(angle) * length);
        }

        public static int CustomStatMult(this int result, float Multiplier, float BaseVale = 100)
        {
            return (int)((BaseVale + result) * Multiplier);
        }

        /// <summary>燃烧倍率：余烬10 ×28/18 × 燃烧伤害；可选再乘减益伤害。</summary>
        public static float GetBurnMultiplier(this UnitAvatar? Avatar, bool IncludeDebuff = false)
        {
            if (Avatar == null) return 1f;
            float Mult = (Avatar.GetCustomStatUnsafe(TextFile.BurnEvo) > 0 ? 28f / 18f : 1f)
                       * (1f + Avatar.GetCustomStatUnsafe(TextFile.BurnDamage) * 0.01f);
            if (IncludeDebuff) Mult *= Avatar.GetDebuffMultiplier();
            return Mult;
        }

        /// <summary>
        /// 判断减益是否属于指定基础类型。内置处理燃烧/触电/冰冻/等离子；
        /// 内容模组的额外元素转化通过 <see cref="DebuffMatchRegistry"/> 注册规则。
        /// </summary>
        public static bool GetMatchDebuffType(this CharacterDebuff DeBuff, UnitAvatar Player, Type Base)
        {
            if (DeBuff.NetworkAttacker != Player) return false;

            bool Plasma = Player.GetCustomStatUnsafe(TextFile.PlasmaActive) > 0;
            if (Base == typeof(CharacterDebuff_Burn))
            {
                if (DeBuff is CharacterDebuff_Burn || DeBuff is CharacterDebuff_Plasma)
                {
                    return true;
                }
            }
            if (Base == typeof(CharacterDebuff_Electric))
            {
                if (DeBuff is CharacterDebuff_Electric || DeBuff is CharacterDebuff_Plasma)
                {
                    return true;
                }
            }
            if (Base == typeof(CharacterDebuff_Freeze))
            {
                if (DeBuff is CharacterDebuff_Freeze || DeBuff is CharacterDebuff_Frostbite)
                {
                    return true;
                }
            }
            if (DebuffMatchRegistry.IsMatch(DeBuff, Player, Base)) return true;

            return DeBuff.GetType() == Base;
        }

        /// <summary>减益伤害倍率：减益伤害 × 毒减益伤害。</summary>
        public static float GetDebuffMultiplier(this UnitAvatar? Avatar)
        {
            if (Avatar == null) return 1f;
            return Avatar.GetStatMultiplier(TextFile.DebuffDamage)
                 * Avatar.GetStatMultiplier(TextFile.PoisonDebuffDamageBonus);
        }

        /// <summary>通用属性加成倍率：1 + stat%；可选再乘减益伤害。</summary>
        public static float GetStatMultiplier(this UnitAvatar? Avatar, string Stat, bool IncludeDebuff = false)
        {
            if (Avatar == null) return 1f;
            float Mult = 1f + Avatar.GetCustomStatUnsafe(Stat) * 0.01f;
            if (IncludeDebuff) Mult *= Avatar.GetDebuffMultiplier();
            return Mult;
        }

        /// <summary>ECustomStat 版本；枚举名按原版规则转成大写属性 id 后读取。</summary>
        public static float GetStatMultiplier(this UnitAvatar? Avatar, ECustomStat Stat, bool IncludeDebuff = false)
        {
            return Avatar.GetStatMultiplier(Stat.ToString().ToUpperInvariant(), IncludeDebuff);
        }

        /// <summary>通用属性百分比值：stat / 100（不含 1f 基础值）。</summary>
        public static float GetStatPercent(this UnitAvatar? Avatar, string Stat)
        {
            if (Avatar == null) return 0f;
            return Avatar.GetCustomStatUnsafe(Stat) * 0.01f;
        }

        /// <summary>ECustomStat 版本的属性百分比值。</summary>
        public static float GetStatPercent(this UnitAvatar? Avatar, ECustomStat Stat)
        {
            return Avatar.GetStatPercent(Stat.ToString().ToUpperInvariant());
        }

        private static float GetAttackMultiplier(this UnitAvatar? Avatar, string AttackTypeStat, bool IncludeWeaponDamage, bool IncludeDirectWeaponDamage, bool IncludeMeleeDamage)
        {
            if (Avatar == null) return 1f;
            float Mult = Avatar.GetStatMultiplier(AttackTypeStat);
            if (IncludeWeaponDamage) Mult *= Avatar.GetStatMultiplier(TextFile.FinalWeaponDamage);
            if (IncludeDirectWeaponDamage)
                Mult *= Avatar.GetStatMultiplier(TextFile.DirectWeaponDamage);
            if (IncludeMeleeDamage)
                Mult *= Avatar.GetStatMultiplier(TextFile.MeleeDamage);
            return Mult;
        }

        /// <summary>普通攻击伤害加成；可选武器伤害 / 武器直接伤害 / 近战伤害。</summary>
        public static float GetBasicAttackMultiplier(this UnitAvatar? Avatar, bool IncludeWeaponDamage = false, bool IncludeDirectWeaponDamage = false, bool IncludeMeleeDamage = false)
        {
            return Avatar.GetAttackMultiplier(TextFile.BasicAttackDamageBonus, IncludeWeaponDamage, IncludeDirectWeaponDamage, IncludeMeleeDamage);
        }

        /// <summary>特殊攻击伤害加成；可选武器伤害 / 武器直接伤害 / 近战伤害。</summary>
        public static float GetSpecialAttackMultiplier(this UnitAvatar? Avatar, bool IncludeWeaponDamage = false, bool IncludeDirectWeaponDamage = false, bool IncludeMeleeDamage = false)
        {
            return Avatar.GetAttackMultiplier(TextFile.SpecialAttackDamageBonus, IncludeWeaponDamage, IncludeDirectWeaponDamage, IncludeMeleeDamage);
        }

        /// <summary>冲刺攻击伤害加成；可选武器伤害 / 武器直接伤害 / 近战伤害。</summary>
        public static float GetDashAttackMultiplier(this UnitAvatar? Avatar, bool IncludeWeaponDamage = false, bool IncludeDirectWeaponDamage = false, bool IncludeMeleeDamage = false)
        {
            return Avatar.GetAttackMultiplier(TextFile.DashAttackDamageBonus, IncludeWeaponDamage, IncludeDirectWeaponDamage, IncludeMeleeDamage);
        }

        /// <summary>乌云伤害加成：乌云伤害 × 乌云概率强化（概率强化最多 +100%）。</summary>
        public static float GetDarkCloudMultiplier(this UnitAvatar? Avatar)
        {
            if (Avatar == null) return 1f;
            return Avatar.GetStatMultiplier(TextFile.DarkCloudDamage) * (1f + Math.Min(1f, Avatar.GetCustomStatUnsafe(TextFile.DarkCloudLuck) * 0.01f));
        }

        /// <summary>乌云冰雷基础伤害（DARKCLOUDICE）：较高者 ×1.1 + 较低者 ×0.15，再除以 1.1。</summary>
        public static float GetDarkCloudIceDamage(this UnitAvatar? Avatar)
        {
            if (Avatar == null) return 0f;
            int Ice = Avatar.GetCustomStatUnsafe(TextFile.IceDamage);
            int Lightning = Avatar.GetCustomStatUnsafe(TextFile.LightningDamage);
            return (Math.Max(Ice, Lightning) * 1.1f + Math.Min(Ice, Lightning) * 0.15f) / 1.1f;
        }

        /// <summary>
        /// 太阳剑伤害倍率。默认乘太阳剑伤害和概率强化；可按需加入额外触发加成（×33%/次）。
        /// 同时输出暴击率、暴击伤害、无视防御三项加成。
        /// </summary>
        public static float GetFlameSwordDamageMultiplier(this UnitAvatar? Avatar,
            out float CriticalChance, out int CriticalDamageRate, out int IgnoreDefense,
            bool IncludeDamage = true, bool IncludeLuck = true, bool IncludeAdditionalAttack = false)
        {
            CriticalChance = 0f;
            CriticalDamageRate = 0;
            IgnoreDefense = 0;
            if (Avatar == null) return 1f;

            CriticalChance = Avatar.GetCustomStatUnsafe(TextFile.FlameSwordCritical) * 0.01f;
            CriticalDamageRate = Avatar.GetCustomStatUnsafe(TextFile.FlameSwordCriticalDamageRate);
            IgnoreDefense = Avatar.GetCustomStatUnsafe(TextFile.FlameSwordIgnoreDefense);

            float Mult = 1f;
            if (IncludeDamage) Mult *= Avatar.GetStatMultiplier(TextFile.FlameSwordDamage);
            if (IncludeLuck)
            {
                float Luck = Mathf.Clamp(Avatar.GetCustomStatUnsafe(TextFile.FlameSwordLuck), 0f, 100f);
                Mult *= 1f + Luck * 0.33f * 0.01f;
            }
            if (IncludeAdditionalAttack)
                Mult *= 1f + Avatar.GetCustomStatUnsafe(TextFile.FlameSwordAdditionalAttack) * 0.33f;
            return Mult;
        }

        /// <summary>读连击数量（最高 5 层）。连击不存在或未启用时返回 0。</summary>
        public static int GetComboCount(this UnitAvatar avatar, string ComboName)
        {
            if (avatar != null && avatar.Inventory != null)
            {
                ComboEffectBase comboEffect = avatar.Inventory.FindComboEffect(ComboName);
                if (comboEffect != null && comboEffect.isEnabled)
                {
                    return Mathf.Min(comboEffect.NetworkcomboCount / 2, 5);
                }
            }
            return 0;
        }

        /// <summary>当前是否按住 WASD 任一移动键。</summary>
        public static bool IsMove()
        {
            bool hasMoveInput = Keyboard.current != null && (
                                Keyboard.current.aKey.isPressed ||
                                Keyboard.current.wKey.isPressed ||
                                Keyboard.current.sKey.isPressed ||
                                Keyboard.current.dKey.isPressed);
            return hasMoveInput;
        }

        public static int IntMult(this int Base, float Mult)
        {
            return (int)(Base * Mult);
        }

        /// <summary>按“原值→目标值”的比例换算伤害（武器倍率替换用）。</summary>
        public static float WeaponDamageMult(this float result, float Orig, float Target)
        {
            return result / Orig * Target;
        }

        /// <summary>判断玩家当前武器是否等于指定 ID（数据来自宿主挂接的武器追踪表）。</summary>
        public static bool GetWeaponType(this UnitAvatar Player, int TargetType)
        {
            if (ToolBoxRuntime.PlayerWeaponIds.TryGetValue(Player.Name, out int WeaponType) && WeaponType == TargetType)
                return true;
            return false;
        }

        public static float NegligenceAttackMult(float Attack, float Mult)
        {
            return (1f - 1f / (1f + Attack * 0.01f)) * Mult;
        }

        public static bool SafeRemove<TKey, TValue>(this Dictionary<TKey, TValue> dictionary, TKey key)
        {
            if (dictionary.ContainsKey(key))
            {
                dictionary.Remove(key);
                return true;
            }
            return false;
        }

        public static float StackDamageMult(int Stack, float Mult)
        {
            float AddDamageMult = 1f - Mult;
            return (Stack - AddDamageMult * (Stack - 1)) / Stack;
        }

        /// <summary>按名字缓存并取宿主注册的弹幕预制件。</summary>
        public static Dictionary<string, GameObject> CachePro = [];
        public static bool GetPro(string Name, out GameObject? Pro)
        {
            if (!NetworkServer.active)
            {
                Pro = null;
                return false;
            }
            if (CachePro.TryGetValue(Name, out GameObject CacheTargetPro))
            {
                Pro = CacheTargetPro;
                return true;
            }
            if (ToolBoxRuntime.Projectiles.TryGetValue(Name, out GameObject TargetPro))
            {
                Pro = TargetPro;
                CachePro[Name] = TargetPro;
                return true;
            }
            Pro = null;
            ToolBoxRuntime.LogError($"没有弹幕预制件：{Name}");
            return false;
        }

        /// <summary>把模组本地化 key 转成带图标/颜色的富文本；具体格式由宿主注入，未注入时退回纯文本。</summary>
        public static LocalizedString GetModTooltip(string Name)
        {
            if (ToolBoxRuntime.ModTooltipProvider != null)
                return ToolBoxRuntime.ModTooltipProvider(Name);
            return new LocalizedString(GetLocalization(Name));
        }

        /// <summary>关键词名 → Status id；表由工具库在数据库就绪时统一构建。</summary>
        public static bool GetKeyWordToStatus(string KeyWordName, out string StatusName)
        {
            if (ToolBoxRuntime.KeyWordToStatusNames.TryGetValue(KeyWordName, out string Value))
            {
                StatusName = Value;
                return true;
            }
            ToolBoxRuntime.LogError($"不存在[{KeyWordName}]对应的Status");
            StatusName = "";
            return false;
        }

        // ===== 嵌入资源加载 =====
        // 工具库不假设资源属于哪个程序集；宿主用 ToolBoxRuntime.RegisterSpriteSource(assembly, prefix) 登记。
        public static Dictionary<string, Sprite> ModSpriteList = [];

        public static Sprite? LoadModSprite(string Name)
        {
            return LoadModSpriteInternal("", Name);
        }

        public static Sprite? LoadModSpriteForPath(string Path, string Name)
        {
            return LoadModSpriteInternal(Path, Name);
        }

        private static Sprite? LoadModSpriteInternal(string Path, string Name)
        {
            string Key = string.IsNullOrEmpty(Path) ? Name : $"{Path}.{Name}";
            if (ModSpriteList.TryGetValue(Key, out Sprite Value))
            {
                return Value;
            }
            try
            {
                // 资源名 = 前缀 + [路径.]名字.png；遍历所有宿主/工具库登记的来源。
                foreach (ToolBoxRuntime.SpriteSource Source in ToolBoxRuntime.SpriteSources)
                {
                    string Resource = string.IsNullOrEmpty(Path)
                        ? $"{Source.Prefix}{Name}.png"
                        : $"{Source.Prefix}{Path}.{Name}.png";
                    using Stream stream = Source.Assembly.GetManifestResourceStream(Resource);
                    if (stream == null) continue;

                    byte[] imageData = new byte[stream.Length];
                    stream.Read(imageData, 0, imageData.Length);
                    Texture2D texture = new(2, 2, TextureFormat.RGBA32, false);
                    texture.LoadImage(imageData);
                    texture.name = Name;
                    Sprite a = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 16f);
                    a.name = Name;
                    a.texture.filterMode = FilterMode.Point;
                    ModSpriteList[Key] = a;
                    return a;
                }

                ToolBoxRuntime.LogError($"找不到嵌入资源：{Name}（已登记来源 {ToolBoxRuntime.SpriteSources.Count} 个），请检查命名和生成操作");
                return null;
            }
            catch (Exception ex)
            {
                ToolBoxRuntime.LogError($"加载嵌入图标失败：{ex.Message}");
                return null;
            }
        }

        public static List<TMP_SpriteAsset> InjectedKeywordSpriteAssets = [];

        /// <summary>
        /// 扫描所有已登记来源里以 KeywordIcon_ 开头的 png，合成 TMP 图集并注入默认 SpriteAsset 回退链。
        /// 宿主必须在加载关键词图标之前调用；重复调用只生效一次。
        /// </summary>
        public static void InjectKeywordSpriteAssets()
        {
            if (InjectedKeywordSpriteAssets.Count > 0) return;
            try
            {
                const string IconPrefix = "KeywordIcon_";
                List<Sprite> Icons = [];
                foreach (ToolBoxRuntime.SpriteSource Source in ToolBoxRuntime.SpriteSources)
                {
                    foreach (string Resource in Source.Assembly.GetManifestResourceNames())
                    {
                        if (!Resource.StartsWith(Source.Prefix + IconPrefix) || !Resource.EndsWith(".png")) continue;
                        string Name = Resource.Substring(Source.Prefix.Length, Resource.Length - Source.Prefix.Length - 4);
                        Sprite? Icon = LoadModSprite(Name);
                        if (Icon != null) Icons.Add(Icon);
                    }
                }
                if (Icons.Count == 0)
                {
                    ToolBoxLog.Status("TMP 图标注入：没有找到 KeywordIcon_ 开头的嵌入图标");
                    return;
                }

                TMP_SpriteAsset Asset = CreateKeywordSpriteAsset(Icons);
                InjectedKeywordSpriteAssets.Add(Asset);

                TMP_SpriteAsset? Default = TMP_Settings.defaultSpriteAsset;
                if (Default != null) AddSpriteAssetFallback(Default, Asset);
                else TMP_Settings.defaultSpriteAsset = Asset;

                foreach (TMP_SpriteAsset Existing in Resources.FindObjectsOfTypeAll<TMP_SpriteAsset>())
                {
                    if (Existing != null && Existing.name == "Keyword") AddSpriteAssetFallback(Existing, Asset);
                }
                ToolBoxLog.Status($"TMP 图标注入：已注册 {string.Join(", ", Icons.Select(Icon => Icon.name))}");
            }
            catch (Exception ex)
            {
                ToolBoxRuntime.LogError($"TMP 图标注入失败：{ex}");
            }
        }

        private static void AddSpriteAssetFallback(TMP_SpriteAsset Target, TMP_SpriteAsset Fallback)
        {
            if (Target == Fallback || Target.fallbackSpriteAssets == null) return;
            if (!Target.fallbackSpriteAssets.Contains(Fallback)) Target.fallbackSpriteAssets.Add(Fallback);
        }

        private static TMP_SpriteAsset CreateKeywordSpriteAsset(List<Sprite> Icons)
        {
            const int Padding = 2;
            int TotalWidth = Icons.Sum(Icon => Icon.texture.width) + Padding * (Icons.Count - 1);
            int TotalHeight = Icons.Max(Icon => Icon.texture.height);
            Texture2D Sheet = new(TotalWidth, TotalHeight, TextureFormat.RGBA32, false)
            {
                name = "ModKeyword",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            Sheet.SetPixels(new Color[TotalWidth * TotalHeight]);

            TMP_SpriteAsset Asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
            Asset.name = "Keyword";
            Asset.spriteSheet = Sheet;
            Asset.material = new Material(Shader.Find("TextMeshPro/Sprite"))
            {
                mainTexture = Sheet
            };
            Asset.spriteInfoList = [];

            int Offset = 0;
            foreach (Sprite Icon in Icons)
            {
                Texture2D Source = Icon.texture;
                Sheet.SetPixels(Offset, 0, Source.width, Source.height, Source.GetPixels());
                Asset.spriteInfoList.Add(new TMP_Sprite
                {
                    name = Icon.name,
                    sprite = Icon,
                    x = Offset,
                    y = 0,
                    width = Source.width,
                    height = Source.height,
                });
                Offset += Source.width + Padding;
            }
            Sheet.Apply(false);

            for (int i = 0; i < Asset.spriteInfoList.Count; i++)
            {
                TMP_Sprite Entry = Asset.spriteInfoList[i];
                Entry.id = i;
                Entry.scale = 1f;
                Entry.xAdvance = Entry.width;
                Entry.yOffset = Entry.height * 0.9f;
                Entry.unicode = 0xE000 + i;
                Entry.hashCode = TMP_TextUtilities.GetSimpleHashCode(Entry.name);
            }
            Asset.UpdateLookupTables();

            if (Asset.spriteCharacterTable != null && Asset.spriteGlyphTable != null)
            {
                for (int i = 0; i < Asset.spriteCharacterTable.Count && i < Asset.spriteGlyphTable.Count; i++)
                    Asset.spriteCharacterTable[i].glyph = Asset.spriteGlyphTable[i];
            }
            return Asset;
        }

        /// <summary>按“值相对默认值的正负”给出 UI 颜色标记。</summary>
        public static EStatValueSign GetStandardSign(float value, float defaultValue = 0f)
        {
            if (Mathf.Abs(value - defaultValue) <= float.Epsilon)
            {
                return EStatValueSign.Neutral;
            }

            if (value < defaultValue)
            {
                return EStatValueSign.Negative;
            }

            return EStatValueSign.Positive;
        }

        /// <summary>搜索范围内所有敌对单位。</summary>
        /// <param name="owner">攻击者，用于排除自身和判断阵营</param>
        /// <param name="center">范围中心</param>
        /// <param name="radius">范围半径</param>
        /// <param name="attackingLayer">0=只打地面, 1=无视高度</param>
        /// <param name="includeBodySize">是否把目标身体体积补偿进范围</param>
        public static List<UnitAvatar> SearchEnemiesInRange(UnitAvatar owner, Vector3 center, float radius, int attackingLayer = 0, bool includeBodySize = false)
        {
            List<UnitAvatar> Target = [];
            foreach (UnitAvatar target in CombatManager.Instance.AllCreatures)
            {
                if (target == null || target == owner) continue;
                if (target.IsDead || target.hp <= 0f) continue;
                if (target.IsInvulnerable) continue;
                if (target.canBeTarget.IsFalse()) continue;
                if (!target.gameObject.activeSelf) continue;
                if (attackingLayer != -1 && target.TopdownActor != null && target.TopdownActor.HitboxLayer != attackingLayer) continue;
                if (!CombatManager.ContainsAttackableFaction(target.GetHostileFactionLayers(EDamageFromType.None), owner.faction)) continue;
                float checkRadius = radius;
                if (includeBodySize && target.TopdownActor != null)
                {
                    Vector2 size = target.TopdownActor.size;
                    checkRadius += Mathf.Max(size.x, size.y) * 0.5f;
                }
                Vector2 targetPos = target.transform.position;
                if ((targetPos - (Vector2)center).sqrMagnitude > checkRadius * checkRadius) continue;
                Target.Add(target);
            }
            return Target;
        }

        /// <summary>
        /// 当前生效的内容模组数量（加载失败的不计），返回平方值供难度加成使用。
        /// 工具库自身不计入，避免加前置后难度凭空变高；再减 1 是排除调用方自己。
        /// </summary>
        public static int GetLoadedModCount()
        {
            try
            {
                int Count = WorkshopModRuntime.Active.Values.Count(A =>
                    A != null && A.SatisfiesDependents
                    && A.Planned?.Definition != null
                    && A.Planned.Definition.ModId != ToolBoxRuntime.ModId);
                int a = Math.Max(1, Count) - 1;
                return a * a;
            }
            catch
            {
                return 1;
            }
        }

        public static void SaveList(string prefix, List<string> dict, bool falg)
        {
            foreach (var kvp in dict)
            {
                SaveManager.CurrentRun.SetBool(prefix + $"_{kvp}", falg);
            }
        }

        public static Dictionary<string, bool> LoadList(string prefix, List<string> dict)
        {
            Dictionary<string, bool> result = [];
            foreach (var kvp in dict)
            {
                if (SaveManager.CurrentRun.GetBool(prefix + $"_{kvp}", false))
                    result.Add(kvp, true);
                else
                    result.Add(kvp, false);
            }
            return result;
        }

        public static bool TryGetComponentInParent<T>(this Component Source, out T? Result, bool IncludeInactive = false) where T : Component
        {
            Result = null;
            if (!Source) return false;
            Result = Source.GetComponentInParent<T>(IncludeInactive);
            return Result != null;
        }

        public static bool TryGetComponentInParent<T>(this GameObject Source, out T? Result, bool IncludeInactive = false) where T : Component
        {
            Result = null;
            if (!Source) return false;
            Result = Source.GetComponentInParent<T>(IncludeInactive);
            return Result != null;
        }

        /// <summary>
        /// 乌云（OverhangingStormCloud）匕首的充能速度：
        /// 暗云速度 + 攻速 × 暗云攻速加成。
        /// </summary>
        public static float GetStormCloudSpeed(UnitAvatar Player)
        {
            float Mult = 1f + Player.GetCustomStatUnsafe(TextFile.DarkCloudSpeed) * 0.01f;
            float AtkMult = Player.GetCustomStatUnsafe(TextFile.DarkCloudAtkSpeedBonus) * 0.01f;
            return Mult + Player.GetCustomStatUnsafe(TextFile.AttackSpeed) * 0.01f * AtkMult;
        }

        /// <summary>
        /// 取玩家当前生效的组合效果；玩家/背包不存在或该分类未生效时返回 null。
        /// 分类 id 使用 <see cref="TextFile.Combo_FlameSword"/> 等常量。
        /// </summary>
        public static ComboEffectBase? GetComboEffect(this UnitAvatar? Avatar, string CategoryName)
        {
            if (Avatar == null || Avatar.Inventory == null) return null;
            return Avatar.Inventory.FindComboEffect(CategoryName);
        }

        /// <summary>
        /// 取玩家当前生效的组合效果并转换为指定类型；没有该分类或类型不匹配时返回 null。
        /// 例：<c>Player.GetComboEffect&lt;ComboEffect_FlameSword&gt;(TextFile.Combo_FlameSword)</c>。
        /// </summary>
        public static T? GetComboEffect<T>(this UnitAvatar? Avatar, string CategoryName) where T : ComboEffectBase
        {
            return Avatar.GetComboEffect(CategoryName) as T;
        }
    }
}
