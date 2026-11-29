using System;
using System.Collections.Generic;
using System.Linq;
using static StarToolBox.ModuleComponents;
using HarmonyLib;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;
using StatusGroup = Charm_StatusInstance.StatusGroup;

namespace StarToolBox
{
    /// <summary>
    /// 通用内容注册表。内容模组（如 SPMod）把自己的 ModItem/ModWeapon/关键词等列表登记进来，
    /// 工具库在对应的数据库加载回调里统一创建/注册；工具库本身不持有任何具体内容。
    /// </summary>
    public static class ToolBoxContent
    {
        public static readonly List<ModItem> Items = [];
        public static readonly List<ModWeapon> Weapons = [];
        public static readonly List<ModMiracle> Miracles = [];
        public static readonly List<ModKeyWord> Keywords = [];
        public static readonly List<ModDamageKey> DamageKeys = [];
        public static readonly List<ItemCategoryEntity> ItemCategories = [];
        public static readonly List<HardModeShardEntity> HardModeShards = [];
        public static readonly List<ModEffectHUD> EffectHuds = [];
        public static readonly List<ModCharacterDebuff> Debuffs = [];

        /// <summary>
        /// 需要隐藏的原版物品 ID。物品数据库初始化时会把它们设为 Hidden，
        /// 玩家出生/换装后也会从解锁列表里移除；模组物品不需要登记。
        /// </summary>
        public static readonly HashSet<int> HiddenItems = [];

        /// <summary>原版/模组物品的稀有度覆盖；注册后由工具库在物品数据库初始化末尾统一应用。</summary>
        public static readonly Dictionary<int, EItemRarity> ItemRarityOverrides = [];

        /// <summary>原版/模组物品的 Charm_StatusInstance 成长数据覆盖。</summary>
        public static readonly Dictionary<int, List<StatusGroup>> ItemStatusOverrides = [];

        /// <summary>物品创建过滤器（旧全局写法）。新代码请把过滤器传给 <see cref="RegisterItems"/>；全局过滤器会影响其他模组的物品。</summary>
        public static Func<ModItem, bool>? ItemFilter;

        /// <summary>是否注册模组奇迹（旧全局写法）。新代码请把过滤器传给 <see cref="RegisterMiracles"/>。</summary>
        public static Func<bool>? MiracleFilter;

        /// <summary>是否注册模组物品分类（旧全局写法）。新代码请把过滤器传给 <see cref="RegisterItemCategories"/>。</summary>
        public static Func<bool>? ItemCategoryFilter;

        // 每个注册项独立保存过滤器，避免多个内容模组互相覆盖。
        private static readonly Dictionary<ModItem, Func<ModItem, bool>> ItemFilters = [];
        private static readonly Dictionary<ModWeapon, Func<ModWeapon, bool>> WeaponFilters = [];
        private static readonly Dictionary<ModMiracle, Func<bool>> MiracleFilters = [];
        private static readonly Dictionary<ItemCategoryEntity, Func<bool>> ItemCategoryFilters = [];

        /// <summary>物品完成 ID 分配并注册进 ItemDatabase 后触发；宿主可在这里补自己的逻辑（如双持列表）。</summary>
        public static event Action<ItemEntity>? ItemRegistered;

        /// <summary>本批武器全部创建/注册完成后触发；内容模组可在这里做创建后的二次修改。</summary>
        public static event Action? WeaponsCreated;

        public static void RegisterItems(IEnumerable<ModItem> Items, Func<ModItem, bool>? Filter = null)
        {
            foreach (ModItem Item in Items)
            {
                ToolBoxContent.Items.Add(Item);
                ItemFilters[Item] = Filter ?? (_ => true);
            }
        }

        public static void RegisterWeapons(IEnumerable<ModWeapon> Weapons, Func<ModWeapon, bool>? Filter = null)
        {
            foreach (ModWeapon Weapon in Weapons)
            {
                ToolBoxContent.Weapons.Add(Weapon);
                WeaponFilters[Weapon] = Filter ?? (_ => true);
            }
        }

        public static void RegisterMiracles(IEnumerable<ModMiracle> Miracles, Func<bool>? Filter = null)
        {
            foreach (ModMiracle Miracle in Miracles)
            {
                ToolBoxContent.Miracles.Add(Miracle);
                MiracleFilters[Miracle] = Filter ?? (() => true);
            }
        }

        public static void RegisterKeywords(IEnumerable<ModKeyWord> Keywords)
        {
            ToolBoxContent.Keywords.AddRange(Keywords);
        }

        public static void RegisterDamageKeys(IEnumerable<ModDamageKey> DamageKeys)
        {
            ToolBoxContent.DamageKeys.AddRange(DamageKeys);
        }

        public static void RegisterItemCategories(IEnumerable<ItemCategoryEntity> Categories, Func<bool>? Filter = null)
        {
            foreach (ItemCategoryEntity Category in Categories)
            {
                ItemCategories.Add(Category);
                ItemCategoryFilters[Category] = Filter ?? (() => true);
            }
        }

        public static bool ShouldRegisterItemCategory(ItemCategoryEntity Data)
        {
            return ItemCategoryFilters.TryGetValue(Data, out Func<bool>? Filter)
                ? Filter()
                : ItemCategoryFilter == null || ItemCategoryFilter();
        }

        public static void RegisterHardModeShards(IEnumerable<HardModeShardEntity> Shards)
        {
            HardModeShards.AddRange(Shards);
        }

        public static void RegisterEffectHuds(IEnumerable<ModEffectHUD> Huds)
        {
            EffectHuds.AddRange(Huds);
        }

        public static void RegisterDebuffs(IEnumerable<ModCharacterDebuff> Debuffs)
        {
            ToolBoxContent.Debuffs.AddRange(Debuffs);
        }

        /// <summary>登记需要隐藏的原版物品 ID；重复登记无副作用。</summary>
        public static void RegisterHiddenItems(IEnumerable<int> IDs)
        {
            foreach (int ID in IDs)
                HiddenItems.Add(ID);
        }

        /// <summary>批量登记物品稀有度覆盖（物品 ID → 稀有度）。</summary>
        public static void RegisterItemRarities(IEnumerable<KeyValuePair<int, EItemRarity>> Rarities)
        {
            if (Rarities == null) return;
            foreach (KeyValuePair<int, EItemRarity> Pair in Rarities)
                ItemRarityOverrides[Pair.Key] = Pair.Value;
        }

        /// <summary>批量登记物品 Charm_StatusInstance 成长数据覆盖（物品 ID → 等级数值组）。</summary>
        public static void RegisterItemStatuses(IEnumerable<KeyValuePair<int, List<StatusGroup>>> Statuses)
        {
            if (Statuses == null) return;
            foreach (KeyValuePair<int, List<StatusGroup>> Pair in Statuses)
                ItemStatusOverrides[Pair.Key] = Pair.Value;
        }

        public static bool IsHiddenItem(int ID) => HiddenItems.Contains(ID);

        /// <summary>把隐藏物品从玩家已解锁列表里移除。换装/重载后如果解锁列表被重建，可以再次调用。</summary>
        public static void RemoveHiddenUnlocks(PlayerSpawner Spawner)
        {
            if (Spawner == null || HiddenItems.Count == 0) return;

            foreach (int ID in HiddenItems)
            {
                Spawner.unlockedCharms.Remove(ID);
                Spawner.unlockedStoneTablets.Remove(ID);
                Spawner.unlockedPotions.Remove(ID);
            }
        }

        /// <summary>按玩家查找对应的 PlayerSpawner，并移除隐藏物品的解锁状态。</summary>
        public static void RemoveHiddenUnlocks(PlayerAvatar Player)
        {
            if (Player == null) return;

            foreach (PlayerSpawner Spawner in PlayerSpawner.MultiplayerList)
            {
                if (Spawner != null && Spawner.PlayerAvatar == Player)
                {
                    RemoveHiddenUnlocks(Spawner);
                    break;
                }
            }
        }

        /// <summary>按内容模组登记的条件检查并解锁 Locked 模组物品。可在任意阶段手动调用。</summary>
        public static void TryUnlockLockedItems(PlayerSpawner Spawner)
        {
            if (Spawner == null || Spawner.PlayerAvatar == null) return;
            TryUnlockLockedItems(Spawner.PlayerAvatar);
        }

        /// <summary>按内容模组登记的条件检查并解锁该玩家的 Locked 模组物品。</summary>
        public static void TryUnlockLockedItems(PlayerAvatar Player)
        {
            if (Player == null) return;

            PlayerSpawner? Spawner = null;
            foreach (PlayerSpawner Candidate in PlayerSpawner.MultiplayerList)
            {
                if (Candidate != null && Candidate.PlayerAvatar == Player)
                {
                    Spawner = Candidate;
                    break;
                }
            }
            if (Spawner == null) return;

            foreach (ModItem Data in Items)
            {
                if (!Data.Locked || Data.UnlockCondition == null) continue;
                if (!ShouldCreateItem(Data)) continue;

                ItemEntity? Item = Data.Item;
                if (Item == null) continue;

                bool CanUnlock;
                try
                {
                    CanUnlock = Data.UnlockCondition(Player);
                }
                catch (Exception Ex)
                {
                    ToolBoxRuntime.LogError($"[StarToolBox] 物品 {Data.Name} 解锁条件失败: {Ex}");
                    continue;
                }

                if (CanUnlock) UnlockItem(Spawner, Item);
            }
        }

        /// <summary>把物品加入玩家对应的已解锁列表；不会改变 activeType。</summary>
        public static void UnlockItem(PlayerSpawner Spawner, ItemEntity Item)
        {
            if (Spawner == null || Item == null) return;

            switch (Item.type)
            {
                case EItemType.Potion:
                    if (!Spawner.unlockedPotions.Contains(Item.id))
                        Spawner.unlockedPotions.Add(Item.id);
                    break;
                case EItemType.StoneTablet:
                    if (!Spawner.unlockedStoneTablets.Contains(Item.id))
                        Spawner.unlockedStoneTablets.Add(Item.id);
                    break;
                default:
                    if (!Spawner.unlockedCharms.Contains(Item.id))
                        Spawner.unlockedCharms.Add(Item.id);
                    break;
            }
        }

        /// <summary>
        /// 给玩家补上所有已注册模组物品的解锁，并撤销隐藏物品。
        /// 原版 OnStartServer 用 Resources.LoadAll 遍历物品，运行时创建的模组物品不会自动解锁。
        /// </summary>
        public static void ApplyUnlocks(PlayerSpawner Spawner)
        {
            if (Spawner == null) return;

            RemoveHiddenUnlocks(Spawner);

            foreach (ModItem Data in Items)
            {
                if (!ShouldCreateItem(Data)) continue;

                ItemEntity? Item = Data.Item;
                // Locked 物品要等 CmdUnlockNewItems；Hidden/Disabled 也不应自动解锁。
                if (Item == null || Item.activeType is EItemActiveType.Hidden or EItemActiveType.Locked or EItemActiveType.Disabled) continue;

                switch (Item.type)
                {
                    case EItemType.Potion:
                        if (!Spawner.unlockedPotions.Contains(Item.id))
                            Spawner.unlockedPotions.Add(Item.id);
                        break;
                    case EItemType.StoneTablet:
                        if (!Spawner.unlockedStoneTablets.Contains(Item.id))
                            Spawner.unlockedStoneTablets.Add(Item.id);
                        break;
                    default:
                        if (!Spawner.unlockedCharms.Contains(Item.id))
                            Spawner.unlockedCharms.Add(Item.id);
                        break;
                }
            }
        }

        /// <summary>在 OnLoadItemDatabase 阶段创建物品 prefab；已创建的 ModItem 会复用缓存。</summary>
        public static void CreateItems()
        {
            foreach (ModItem Data in Items)
            {
                if (!ShouldCreateItem(Data)) continue;
                Data.CreateItem();
                ToolBoxLog.Item($"创建物品：{Data.Name}");
            }
        }

        /// <summary>
        /// 创建武器并写入 WeaponDatabase。工具库会在原版 OnLoadWeaponDatabase 回调全部结束后自动调用，
        /// 保证内容模组已经改完原版模板；内容模组不需要再自己调用。
        /// </summary>
        public static void CreateWeapons()
        {
            foreach (ModWeapon Data in Weapons)
            {
                if (!ShouldCreateWeapon(Data)) continue;
                bool AlreadyCreated = Data.WeaponEntity != null;
                Data.CreateWeapon();
                if (!AlreadyCreated) ToolBoxLog.Weapon($"创建武器：{Data.Name} ID={Data.Id}");
            }
            WeaponsCreated?.Invoke();
        }

        /// <summary>在 OnLoadMiracleDatabase 阶段注册模组奇迹。</summary>
        public static void RegisterMiraclesToDatabase()
        {
            foreach (ModMiracle Data in Miracles)
            {
                if (!ShouldRegisterMiracle(Data)) continue;
                MiracleDatabase.Register(Data.ThisMiracle);
                ToolBoxLog.Miracle($"注册奇迹：{Data.ID}");
            }
        }

        public static bool ShouldRegisterMiracle(ModMiracle Data)
        {
            return MiracleFilters.TryGetValue(Data, out Func<bool>? Filter)
                ? Filter()
                : MiracleFilter == null || MiracleFilter();
        }

        /// <summary>在 OnLoadStatusDatabase 阶段注册关键词自带的 Status。</summary>
        public static void RegisterStatuses()
        {
            foreach (ModKeyWord Data in Keywords)
            {
                if (Data.Status != null)
                {
                    StatusDatabase.Register(Data.Status);
                    ToolBoxLog.Status($"注册状态：{Data.Status.id}");
                }
            }
        }

        /// <summary>在 OnLoadKeywordDatabase 阶段注册关键词/伤害 ID，并注入 TMP 图标。</summary>
        public static void RegisterKeywordDatabase()
        {
            foreach (ModKeyWord Data in Keywords)
            {
                KeywordEntity Entity = Data.EndCreate();
                if (Data.UseKeyWordSpriteName != "")
                {
                    KeywordEntity? Source = KeywordDatabase.GetEntity(Data.UseKeyWordSpriteName);
                    if (Source != null) Entity.keywordImage = Source.keywordImage;
                }
                KeywordDatabase.Register(Entity);
                ToolBoxLog.Status($"注册关键词：{Data.ID}");
            }
            Tools.InjectKeywordSpriteAssets();
            ModDamageKey.RegisterAll(DamageKeys);
        }

        /// <summary>在 OnLocalizationReady 阶段把弹幕/刀光 FX 重新登记进 SpriteFx.Pool（池子每次进存档会重建）。</summary>
        public static void RegisterPools()
        {
            ModBullet.RegisterAllToPool();
            ModFireData.RegisterAllFxToPool();
            ToolBoxLog.General("弹幕/刀光 FX 已重新登记进池子");
        }

        public static bool ShouldCreateItem(ModItem Data)
        {
            return ItemFilters.TryGetValue(Data, out Func<ModItem, bool>? Filter)
                ? Filter(Data)
                : ItemFilter == null || ItemFilter(Data);
        }

        public static bool ShouldCreateWeapon(ModWeapon Data)
        {
            return WeaponFilters.TryGetValue(Data, out Func<ModWeapon, bool>? Filter)
                ? Filter(Data)
                : true;
        }

        public static void NotifyItemRegistered(ItemEntity Entity)
        {
            ItemRegistered?.Invoke(Entity);
        }
    }

    /// <summary>
    /// 通用内容注册补丁：把 <see cref="ToolBoxContent"/> 里登记的物品分类、物品、困难模式碎片、
    /// EffectHUD、减益注册进对应数据库。内容模组不需要再自己写这些循环。
    /// </summary>
    public static class ContentPatches
    {
        /// <summary>
        /// 原版 OnLoadWeaponDatabase 回调全部结束后自动创建模组武器。
        /// 时机：内容模组已改完原版模板，但 WeaponDatabase 还没开始构建强化/派生表，
        /// 所以模组武器能正常参与强化关系。任何只依赖工具库的模组都能直接注册武器。
        /// </summary>
        [HarmonyPatch(typeof(HorayModAPI))]
        internal static class WeaponDatabaseCallback_Patch
        {
            [HarmonyPatch("LoadModWeaponDatabase")]
            [HarmonyPostfix]
            static void Postfix() => ToolBoxContent.CreateWeapons();
        }

        /// <summary>
        /// 物品分类 + 模组物品注册。ID 从现有最大 ID 往后按 1000 递增分配，
        /// 与 SPMod 旧实现保持一致，避免存档/网络 ID 变化。
        /// </summary>
        [HarmonyPatch(typeof(ItemDatabase))]
        public static class ItemDatabase_Patch
        {
            private static readonly FieldInfo? itemIDListField = AccessTools.Field(typeof(ItemDatabase), "itemIDList");
            private static readonly FieldInfo? itemDictionaryField = AccessTools.Field(typeof(ItemDatabase), "itemDictionary");
            private static readonly FieldInfo? itemCategoriesField = AccessTools.Field(typeof(ItemDatabase), "itemCategories");
            private static readonly FieldInfo? allWitchHatItemsField = AccessTools.Field(typeof(ItemDatabase), "allWitchHatItems");

            /// <summary>
            /// 尽早隐藏原版物品，让内容模组同方法里的后续逻辑（如双持列表）也能读到 Hidden 状态。
            /// </summary>
            [HarmonyPatch("Initialize")]
            [HarmonyPostfix]
            [HarmonyPriority(Priority.High)]
            public static void Initialize_Hide_Postfix()
            {
                if (itemDictionaryField == null) return;
                Dictionary<int, ItemEntity> itemDictionary = (Dictionary<int, ItemEntity>)itemDictionaryField.GetValue(null);
                HideItems(itemDictionary);
            }

            private static void HideItems(Dictionary<int, ItemEntity> ItemDictionary)
            {
                foreach (int ID in ToolBoxContent.HiddenItems)
                {
                    if (ItemDictionary.TryGetValue(ID, out ItemEntity? HiddenItem))
                        HiddenItem.activeType = EItemActiveType.Hidden;
                }
            }

            [HarmonyPatch("Initialize")]
            [HarmonyPostfix]
            [HarmonyPriority(Priority.Low)]
            public static void Initialize_Postfix()
            {
                if (itemIDListField == null || itemDictionaryField == null || itemCategoriesField == null || allWitchHatItemsField == null) return;

                List<ItemEntity> allWitchHatItems = (List<ItemEntity>)allWitchHatItemsField.GetValue(null);
                List<int> itemIDList = (List<int>)itemIDListField.GetValue(null);
                Dictionary<int, ItemEntity> itemDictionary = (Dictionary<int, ItemEntity>)itemDictionaryField.GetValue(null);
                Dictionary<string, ItemCategoryEntity> itemCategories = (Dictionary<string, ItemCategoryEntity>)itemCategoriesField.GetValue(null);

                // 1) 注册模组物品分类。音效沿用 DARKCLOUD（没有就用任意已有分类）。
                itemCategories.TryGetValue("DARKCLOUD", out ItemCategoryEntity? CategoryTemplate);
                CategoryTemplate ??= itemCategories.Values.FirstOrDefault();
                foreach (ItemCategoryEntity Data in ToolBoxContent.ItemCategories)
                {
                    if (!ToolBoxContent.ShouldRegisterItemCategory(Data)) continue;
                    if (CategoryTemplate != null) Data.enableSound = CategoryTemplate.enableSound;
                    itemCategories[Data.id] = Data;
                    ToolBoxLog.Item($"注册物品分类：{Data.id}");
                }

                // 2) 注册模组物品：分配 ID、补世界图标、登记名字、写进 ItemDatabase。
                int LastId = 0;
                foreach (ItemEntity AllItem in itemDictionary.Values)
                {
                    if (LastId < AllItem.id) LastId = AllItem.id;
                }

                foreach (ModItem Data in ToolBoxContent.Items)
                {
                    if (!ToolBoxContent.ShouldCreateItem(Data)) continue;
                    ItemEntity? ModItem = Data.Item;
                    if (ModItem == null) continue;

                    int NewId = LastId + 1000;
                    while (itemDictionary.ContainsKey(NewId)) NewId++;
                    LastId = NewId - 1000 + 1;

                    try
                    {
                        ModItem.id = NewId;
                        if (ModItem.type == EItemType.Potion && itemDictionary.TryGetValue(40, out ItemEntity PotionTemplate))
                            ModItem.iconInWorld = PotionTemplate.iconInWorld;
                        else if (itemDictionary.TryGetValue(1000, out ItemEntity WorldTemplate))
                            ModItem.iconInWorld = WorldTemplate.iconInWorld;

                        if (Data.IsWitchItem) allWitchHatItems.Add(ModItem);
                        Data.ItemEffect?.Invoke(ModItem);
                        ItemDatabase.Register(ModItem);
                        ToolBoxContent.NotifyItemRegistered(ModItem);
                        ToolBoxLog.Item($"注册物品：{ModItem.name} ID={NewId}");
                        if (ModItem.type == EItemType.Charm)
                            ToolBoxLog.Charm($"注册神器：{ModItem.name} ID={NewId}");
                    }
                    catch (Exception ex)
                    {
                        ToolBoxRuntime.LogError($"[StarToolBox]物品注册失败{ModItem.name}: {ex}");
                    }
                }

                // 3) 应用内容模组登记的物品稀有度/成长数据覆盖。
                foreach (KeyValuePair<int, EItemRarity> Pair in ToolBoxContent.ItemRarityOverrides)
                {
                    if (!itemDictionary.TryGetValue(Pair.Key, out ItemEntity? TargetItem)) continue;

                    TargetItem.rarity = Pair.Value;
                    switch (Pair.Value)
                    {
                        case EItemRarity.Common:
                            TargetItem.cost = EffectConstant.CommonCost;
                            break;
                        case EItemRarity.Uncommon:
                            TargetItem.cost = EffectConstant.UncommonCost;
                            break;
                        case EItemRarity.Rare:
                            TargetItem.cost = EffectConstant.RareCost;
                            break;
                        case EItemRarity.Legend:
                            TargetItem.cost = EffectConstant.LegendCost;
                            break;
                    }
                }

                foreach (KeyValuePair<int, List<StatusGroup>> Pair in ToolBoxContent.ItemStatusOverrides)
                {
                    if (!itemDictionary.TryGetValue(Pair.Key, out ItemEntity? TargetItem)) continue;
                    if (TargetItem.resourcePrefab == null) continue;
                    if (!TargetItem.resourcePrefab.TryGetComponent(out Charm_StatusInstance Status)) continue;

                    int MaxLv = 0;
                    foreach (StatusGroup Group in Pair.Value)
                    {
                        if (MaxLv < Group.valuesByLevel.Length) MaxLv = Group.valuesByLevel.Length - 1;
                    }
                    Status.maxLevel = MaxLv;
                    Status.stats = Pair.Value.ToArray();
                }

                // 4) 再隐藏一次，保证模组物品注册后状态仍然正确。
                HideItems(itemDictionary);

                itemCategoriesField.SetValue(null, itemCategories);
                itemIDListField.SetValue(null, itemIDList);
                itemDictionaryField.SetValue(null, itemDictionary);
                allWitchHatItemsField.SetValue(null, allWitchHatItems);
            }
        }

        /// <summary>
        /// 玩家出生时补解锁模组物品，并撤销隐藏物品的解锁。
        /// 原版只遍历 Resources 里的物品，运行时创建的模组物品不在其中。
        /// </summary>
        [HarmonyPatch(typeof(PlayerSpawner))]
        internal static class PlayerSpawner_Patch
        {
            [HarmonyPatch("OnStartServer")]
            [HarmonyPostfix]
            [HarmonyPriority(Priority.Low)]
            static void OnStartServer_Postfix(PlayerSpawner __instance)
            {
                ToolBoxContent.ApplyUnlocks(__instance);
                ToolBoxContent.TryUnlockLockedItems(__instance);
            }
        }

        /// <summary>困难模式碎片注册。</summary>
        [HarmonyPatch(typeof(HardModeDatebase))]
        public static class HardModeDatebase_Patch
        {
            [HarmonyPatch("Initialize")]
            [HarmonyPostfix]
            [HarmonyPriority(Priority.Low)]
            public static void Initialize_Postfix()
            {
                foreach (HardModeShardEntity Shard in ToolBoxContent.HardModeShards)
                {
                    HardModeDatebase.data[Shard.shardKey] = Shard;
                    ToolBoxLog.Dungeon($"注册困难模式碎片：{Shard.shardKey}");
                }
            }
        }

        /// <summary>EffectHUD 注册：克隆任意一个堆叠型 HUD 模板，再交给 ModEffectHUD 换贴图/文案。</summary>
        [HarmonyPatch(typeof(EffectHUDDatabase))]
        public static class EffectHUDDatabase_Patch
        {
            private static readonly FieldInfo? effectHUDDictionaryField = AccessTools.Field(typeof(EffectHUDDatabase), "effectHUDDictionary");

            [HarmonyPatch("Initialize")]
            [HarmonyPostfix]
            [HarmonyPriority(Priority.Low)]
            public static void Initialize_Postfix()
            {
                if (effectHUDDictionaryField == null) return;
                Dictionary<string, EffectHUDEntity> effectHUDDictionary = (Dictionary<string, EffectHUDEntity>)effectHUDDictionaryField.GetValue(null);

                GameObject? Orig = null;
                foreach (EffectHUDEntity Entity in effectHUDDictionary.Values)
                {
                    if (Entity.hudPrefab.TryGetComponent<UI_EffectHUD_Stack>(out var Target) && Target != null)
                    {
                        Orig = Entity.hudPrefab;
                        break;
                    }
                }
                if (Orig == null) return;

                foreach (ModEffectHUD Effect in ToolBoxContent.EffectHuds)
                {
                    GameObject NewHud = Object.Instantiate(Orig);
                    Effect.SetEffectHUD(NewHud);
                    effectHUDDictionary[Effect.Name.ToUpperInvariant()] = Effect.EndCreate(NewHud);
                    ToolBoxLog.Status($"注册 EffectHUD：{Effect.Name}");
                }
                effectHUDDictionaryField.SetValue(null, effectHUDDictionary);
            }
        }

        /// <summary>模组减益注册进 UnitDatabase 的 debuff 表。</summary>
        [HarmonyPatch(typeof(UnitDatabase))]
        public static class UnitDatabase_Patch
        {
            private static readonly FieldInfo? debuffEntitiesField = AccessTools.Field(typeof(UnitDatabase), "debuffEntities");

            [HarmonyPatch("Initialize")]
            [HarmonyPostfix]
            [HarmonyPriority(Priority.Low)]
            public static void Initialize_Postfix()
            {
                if (debuffEntitiesField == null) return;
                Dictionary<string, CharacterDebuff> DeBuffList = (Dictionary<string, CharacterDebuff>)debuffEntitiesField.GetValue(null);
                foreach (ModCharacterDebuff Entity in ToolBoxContent.Debuffs)
                {
                    CharacterDebuff? Target = Entity.Prefab;
                    if (Target != null)
                    {
                        DeBuffList[Target.ID] = Target;
                        ToolBoxLog.Status($"注册减益：{Target.ID}");
                    }
                }
                debuffEntitiesField.SetValue(null, DeBuffList);
            }
        }
    }
}
