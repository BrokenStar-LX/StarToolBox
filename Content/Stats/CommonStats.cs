using System;
using System.Collections.Generic;
using UnityEngine;
using static StarToolBox.ModuleComponents;

namespace StarToolBox
{
    /// <summary>
    /// 通用模组属性词条。属性 id 定义在 <see cref="TextFile"/> 的“通用模组属性文本”区；
    /// 这里只保留中文显示名、关键词/Status 定义和通用计算/累计逻辑。
    /// 具体武器、神器内容仍在各内容模组里，词条名称/描述由工具库 Localization 模块提供。
    /// </summary>
    public static class CommonStats
    {
        /// <summary>状态文本里使用的中文显示名（内容模组可自行覆盖）。</summary>
        public static readonly Dictionary<string, string> DisplayNames = new(StringComparer.Ordinal)
        {
            { TextFile.DirectWeaponDamage, "武器造成的直接伤害" },
            { TextFile.MeleeDamage, "近战伤害" },
            { TextFile.MagicCooldownReduction, "魔法书冷却减少" },
            { TextFile.GoldObtained, "总获取叶子数量" },
            { TextFile.DrinkPotionStack, "喝下高级药水数量" },
            { TextFile.HighestElemental, "最高元素伤害加成" },
        };

        private static bool DefaultsRegistered;

        /// <summary>
        /// 注册通用关键词/Status。由工具库入口在加载时调用，重复调用无副作用。
        /// 这些词条会进入 ToolBoxContent.Keywords，由工具库统一创建。
        /// </summary>
        public static void RegisterDefaults()
        {
            if (DefaultsRegistered) return;
            DefaultsRegistered = true;

            ToolBoxContent.Keywords.Add(
                new ModKeyWord("Stat_DirectWeaponDamage", false, Color.white)
                    .UseKeyWordSprite("PhysicalDamage")
                    .CreateStatus("DIRECT_WEAPON_DAMAGE", "%"));

            ToolBoxContent.Keywords.Add(
                new ModKeyWord("Stat_MeleeDamage", false, Color.white)
                    .UseKeyWordSprite("PhysicalDamage")
                    .CreateStatus("MELEE_DAMAGE", "%"));

            ToolBoxContent.Keywords.Add(
                new ModKeyWord("Stat_MagicCooldownReduction", true, EffectConstant.CooldownColor)
                    .UseKeyWordSprite("CooldownRecovery")
                    .CreateStatus("MAGIC_COOLDOWN_REDUCTION", "%"));

            ToolBoxContent.Keywords.Add(
                new ModKeyWord("Stat_GoldObtained", false, Color.white)
                    .CreateStatus(TextFile.GoldObtained));

            ToolBoxContent.Keywords.Add(
                new ModKeyWord("Stat_DrinkPotionStack", true, EffectConstant.ElementalColor)
                    .CreateStatus("DRINK_POTION_STACK"));

            ToolBoxContent.Keywords.Add(
                new ModKeyWord("Stat_HighestElemental", true, EffectConstant.ElementalColor)
                    .UseKeyWordSprite("HighestElementalDamage")
                    .CreateStatus(TextFile.HighestElemental, "%"));
        }

        /// <summary>把通用属性的中文显示名并入内容模组的显示名表。</summary>
        public static void AddDisplayNames(Dictionary<string, string> Target)
        {
            if (Target == null) return;
            foreach (KeyValuePair<string, string> Pair in DisplayNames)
            {
                Target[Pair.Key] = Pair.Value;
            }
        }

        // ===== 通用效果计算 =====

        public static int GetDirectWeaponDamage(this UnitAvatar? Avatar)
        {
            return Avatar == null ? 0 : Avatar.GetCustomStatUnsafe(TextFile.DirectWeaponDamage);
        }

        public static int GetMeleeDamage(this UnitAvatar? Avatar)
        {
            return Avatar == null ? 0 : Avatar.GetCustomStatUnsafe(TextFile.MeleeDamage);
        }

        /// <summary>直接武器伤害倍率：1 + 属性% 。</summary>
        public static float DirectWeaponDamageMultiplier(this UnitAvatar? Avatar)
        {
            return 1f + Avatar.GetDirectWeaponDamage() * 0.01f;
        }

        /// <summary>近战伤害倍率：1 + 属性% 。</summary>
        public static float MeleeDamageMultiplier(this UnitAvatar? Avatar)
        {
            return 1f + Avatar.GetMeleeDamage() * 0.01f;
        }

        /// <summary>魔法冷却倍率：1 - 魔法书冷却减少%。</summary>
        public static float MagicCooldownMultiplier(this UnitAvatar? Avatar)
        {
            if (Avatar == null) return 1f;
            return 1f - Avatar.GetCustomStatUnsafe(TextFile.MagicCooldownReduction) * 0.01f;
        }

        /// <summary>把直接武器伤害/近战伤害应用到一次攻击的伤害与挥砍倍率上。</summary>
        public static void ApplyWeaponDamageStats(this UnitAvatar? Avatar, ref float Damage, ref float SwingMultiplier, bool IncludeMelee = false)
        {
            if (Avatar == null) return;

            int Direct = Avatar.GetCustomStatUnsafe(TextFile.DirectWeaponDamage);
            if (Direct != 0)
            {
                float Mult = 1f + Direct * 0.01f;
                Damage *= Mult;
                SwingMultiplier *= Mult;
            }

            if (!IncludeMelee) return;
            int Melee = Avatar.GetCustomStatUnsafe(TextFile.MeleeDamage);
            if (Melee != 0)
            {
                float Mult = 1f + Melee * 0.01f;
                Damage *= Mult;
                SwingMultiplier *= Mult;
            }
        }

        // ===== 通用累计逻辑 =====

        /// <summary>
        /// 记录“总获取叶子数量”。第一次获取时用当前持有叶子初始化，之后累加增量。
        /// 由工具库的金钱变化事件（ToolBoxEvents.MoneyGained）自动调用。
        /// </summary>
        public static void AddGoldObtained(UnitAvatar Avatar, int Value)
        {
            if (Avatar is not PlayerAvatar Player) return;
            if (Player.GetCustomStatUnsafe(TextFile.GoldObtained) <= 0)
                Player.AddOrphanedStatusInstance(StatusDatabase.CreateStatusEntity(TextFile.GoldObtained, Player.Money));
            else
                Player.AddOrphanedStatusInstance(StatusDatabase.CreateStatusEntity(TextFile.GoldObtained, Value));
        }

        /// <summary>
        /// 记录喝下的药水能量：白/绿/蓝/金分别 +1/+2/+4/+6。
        /// 由 ToolBoxEvents 的 OnDrinkPotionServerside 补丁解析出玩家/物品后调用。
        /// </summary>
        public static void TrackDrinkPotion(UnitAvatar Avatar, NewItemOwnInstance Item)
        {
            if (Avatar == null || Item == null) return;

            int Gain = Item.Entity.rarity switch
            {
                EItemRarity.Common => 1,
                EItemRarity.Uncommon => 2,
                EItemRarity.Rare => 4,
                EItemRarity.Legend => 6,
                _ => 0,
            };
            if (Gain > 0)
                Avatar.AddOrphanedStatusInstance(StatusDatabase.CreateStatusEntity($"DRINK_POTION_STACK/{Gain}"));
        }
    }
}
