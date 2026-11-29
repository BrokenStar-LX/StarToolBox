using HarmonyLib;
using Mirror;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;
using static ComboEffectBase;
using static Miracle;
using static Unity.VisualScripting.Member;
using static UnityEngine.GraphicsBuffer;
using static WeaponSkillSubAction;
using Object = UnityEngine.Object;
using StatusGroup = Charm_StatusInstance.StatusGroup;
using static StarToolBox.ModuleComponents;

namespace StarToolBox
{
    public static partial class ModuleComponents
    {
        /// <summary>模组关键词/属性词条构造器：定义 ID、颜色、图标、提示文本，并可选生成 Status。</summary>
        public class ModKeyWord
        {
            /// <summary>关键词 ID，同时用于本地化 key（ModKeyword_{ID}）。</summary>
            public string ID = "";
            /// <summary>是否在提示框展示详细说明。</summary>
            public bool DisplayDetails = false;
            /// <summary>关键词文字颜色。</summary>
            public Color TextColor;
            /// <summary>要复用的原版关键词贴图名；在 KeywordDatabase 注册阶段复制其图标。</summary>
            public string UseKeyWordSpriteName = "";
            /// <summary>直接使用的贴图；为空时尝试使用模组资源 KeywordIcon_{Name}。</summary>
            public Sprite? Image = null;
            /// <summary>详细说明的本地化 key（可选）。</summary>
            public string Detailed = "";
            /// <summary>CreateStatus/CreateStatusAmp 生成的状态实体。</summary>
            public StatusEntity? Status = null;
            public ModKeyWord(string id, bool displayDetails, Color color)
            {
                ID = id;
                DisplayDetails = displayDetails;
                TextColor = color;
            }
            /// <summary>创建关键词实体；文本/详细说明按 ModKeyword_{ID} 规则取本地化，由工具库统一注册。</summary>
            public KeywordEntity EndCreate()
            {
                KeywordEntity ModKeyword = ScriptableObject.CreateInstance<KeywordEntity>();
                ModKeyword.keyword = ID;
                ModKeyword.visualText = new LocalizedString($"ModKeyword_{ID}");
                ModKeyword.textColor = TextColor;
                ModKeyword.keywordImage = Image;
                ModKeyword.displayDetails = DisplayDetails;
                if (Detailed != "")
                {
                    ModKeyword.detailedValue = new LocalizedString(Detailed);
                }
                return ModKeyword;
            }
            /// <summary>设置 detailedValue 的本地化 key。</summary>
            public ModKeyWord SetDetailed(string Name)
            {
                Detailed = Name;
                return this;
            }
            /// <summary>加载模组资源 KeywordIcon_{Name} 作为关键词图标。</summary>
            public ModKeyWord StringToSprite(string Name)
            {
                Image = Tools.LoadModSprite($"KeywordIcon_{Name}");
                return this;
            }
            /// <summary>复用原版关键词的图标（按原版关键词名查找）。</summary>
            public ModKeyWord UseKeyWordSprite(string Name)
            {
                UseKeyWordSpriteName = Name;
                return this;
            }
            /// <summary>创建普通 Status：把该关键词对应的属性以数值形式加到玩家身上。</summary>
            public ModKeyWord CreateStatus(string StatusID, string Symbol = "", bool useLocalized = false)
            {
                StatusEntity ModStatusEntity = ScriptableObject.CreateInstance<StatusEntity>();
                ModStatusEntity.className = $"StatusInstance_Custom/{ID}";
                ModStatusEntity.statKeyword = ID;
                ModStatusEntity.id = StatusID;
                if(useLocalized)
                {
                    ModStatusEntity.useLocalizedSymbol = useLocalized;
                    ModStatusEntity.localizedSymbol = new LocalizedString($"ModKeyword_{ID}_Symbol");
                }
                else ModStatusEntity.symbol = Symbol;
                Status = ModStatusEntity;
                return this;
            }
            /// <summary>创建增幅 Status：按百分比放大目标属性（对应原版 StatusInstance_CustomAmp）。</summary>
            public ModKeyWord CreateStatusAmp(string StatusID, string TargetStatusID, string Symbol = "", bool useLocalized = false)
            {
                StatusEntity ModStatusEntity = ScriptableObject.CreateInstance<StatusEntity>();
                ModStatusEntity.className = $"StatusInstance_CustomAmp/{TargetStatusID}";
                ModStatusEntity.statKeyword = ID;
                ModStatusEntity.id = StatusID;
                if (useLocalized)
                {
                    ModStatusEntity.useLocalizedSymbol = useLocalized;
                    ModStatusEntity.localizedSymbol = new LocalizedString($"ModKeyword_{ID}_Symbol");
                }
                else ModStatusEntity.symbol = Symbol;
                Status = ModStatusEntity;
                return this;
            }
        }

        /// <summary>模组伤害统计条目：定义伤害 ID、统计分类和图标，注册后进入伤害排行。</summary>
        public class ModDamageKey
        {
            /// <summary>内容模组的默认伤害 ID 前缀；需在创建自己的 ModDamageKey 之前设置。</summary>
            public static string DefaultPrefix = "";
            private static readonly Dictionary<DamageIdEntity.ECategory, Sprite?> VanillaIcons = [];
            private static Sprite? DefaultWeaponIcon;
            private static bool DefaultWeaponIconLoaded;
            /// <summary>伤害 ID（不带前缀）。</summary>
            public string ID;
            /// <summary>本条目创建时捕获的伤害 ID 前缀。</summary>
            public string Prefix { get; }
            /// <summary>伤害统计里括号显示的分类（武器/神器/技能等）。</summary>
            public DamageIdEntity.ECategory Category;
            /// <summary>自定义图标；为空时按分类或来源武器取默认图标。</summary>
            public Sprite? Icon = null;
            /// <summary>来源武器 ID；非负时优先使用该武器图标。</summary>
            public int SourceWeaponId = -1;
            public ModDamageKey(string id, DamageIdEntity.ECategory category, string icon = "", string? prefix = null)
            {
                ID = id;
                Category = category;
                Prefix = prefix ?? DefaultPrefix;
                if (!string.IsNullOrEmpty(icon)) Icon = Tools.LoadModSprite(icon);
            }
            /// <summary>带内容模组前缀的完整伤害 ID。</summary>
            public string DamageId => Prefix + ID;
            /// <summary>加载模组资源作为该伤害条目的图标。</summary>
            public ModDamageKey SetIcon(string icon)
            {
                Icon = Tools.LoadModSprite(icon);
                return this;
            }
            /// <summary>设置来源武器，图标优先取该武器图标。</summary>
            public ModDamageKey SetSourceWeapon(int weaponId)
            {
                SourceWeaponId = weaponId;
                return this;
            }
            /// <summary>创建 DamageIdEntity，自动选择图标并生成本地化 key。</summary>
            public DamageIdEntity EndCreate()
            {
                DamageIdEntity Entity = ScriptableObject.CreateInstance<DamageIdEntity>();
                Entity.name = $"ModDamageKey_{ID}";
                Entity.id = DamageId;
                Entity.aName = new LocalizedString($"ModDamageKey_{ID}");
                Entity.category = Category;
                Entity.icon = Icon != null ? Icon : GetDefaultIcon();
                return Entity;
            }
            private Sprite? GetDefaultIcon()
            {
                if (SourceWeaponId >= 0)
                {
                    Sprite? WeaponIcon = WeaponDatabase.FindWeaponById(SourceWeaponId)?.icon;
                    if (WeaponIcon != null) return WeaponIcon;
                }
                if (Category == DamageIdEntity.ECategory.Weapon)
                {
                    if (!DefaultWeaponIconLoaded)
                    {
                        DefaultWeaponIcon = Tools.LoadModSprite("DamageKey_Weapon");
                        DefaultWeaponIconLoaded = true;
                    }
                    if (DefaultWeaponIcon != null) return DefaultWeaponIcon;
                }
                return GetVanillaIcon(Category);
            }
            private static Sprite? GetVanillaIcon(DamageIdEntity.ECategory category)
            {
                if (VanillaIcons.TryGetValue(category, out Sprite? Cached)) return Cached;
                Sprite? Result = null;
                DamageIdEntity[] Entities = Resources.LoadAll<DamageIdEntity>("DamageId");
                for (int i = Entities.Length - 1; i >= 0; i--)
                {
                    DamageIdEntity Entity = Entities[i];
                    if (Entity.category != category || Entity.icon == null) continue;

                    Result = Entity.icon;
                    break;
                }
                VanillaIcons[category] = Result;
                return Result;
            }
            /// <summary>把列表注册进 KeywordDatabase，伤害统计/结算排行就能显示名字和类型。</summary>
            public static void RegisterAll(IEnumerable<ModDamageKey> Keys)
            {
                FieldInfo? Field = typeof(KeywordDatabase).GetField("damageIdDictionary", BindingFlags.NonPublic | BindingFlags.Static);
                if (Field?.GetValue(null) is not Dictionary<string, DamageIdEntity> Table)
                {
                    ToolBoxRuntime.LogError("[ModDamageKey]注册失败：KeywordDatabase.damageIdDictionary 不可用");
                    return;
                }
                foreach (ModDamageKey Key in Keys)
                {
                    DamageIdEntity Entity = Key.EndCreate();
                    Table[Entity.id] = Entity;
                }
            }
        }

        /// <summary>模组物品构造器：登记名称/稀有度/类型后，由工具库在物品数据库初始化时创建。</summary>
        public class ModItem
        {
            /// <summary>物品名，同时用于本地化 key（ModItemEntity_{Name}）。</summary>
            public string Name;
            /// <summary>是否使用 ModItemEntity_{Name}_Flavor 作为风味文本 key。</summary>
            public bool FlavorText;
            /// <summary>自定义价格；小于 0 时按稀有度使用默认价格。</summary>
            public int CustomCost = -1;
            /// <summary>许愿池/蓝宝石价格档位。</summary>
            public int SapphirePrice = 3;
            /// <summary>物品稀有度。</summary>
            public EItemRarity Rarity;
            /// <summary>是否为双持物品；双持会自动使用 Rare 稀有度。</summary>
            public bool IsDual;
            /// <summary>丢弃时是否销毁物品。</summary>
            public bool IsDestroyedOnDiscard;
            /// <summary>是否加入女巫帽子商店池。</summary>
            public bool IsWitchItem = false;
            /// <summary>图鉴显示，但不会进入随机奖励池（Sephirite/奇迹/商店等）。</summary>
            public bool CannotBeReward;
            /// <summary>图鉴显示，但初始不解锁；之后可通过 PlayerSpawner.CmdUnlockNewItems 解锁。</summary>
            public bool Locked;
            /// <summary>自定义解锁条件；返回 true 时由工具库把物品加入玩家已解锁列表。</summary>
            public Func<PlayerAvatar, bool>? UnlockCondition;
            /// <summary>是否已通过 CreateCharm/CustomCreateCharm 标记为神器。</summary>
            public bool IsCharm { get; private set; }
            /// <summary>创建后的 ItemEntity；CreateItem 之前为 null。</summary>
            public ItemEntity? Item { get; private set; }
            /// <summary>物品注册时额外执行的修改回调。</summary>
            public Action<ItemEntity>? ItemEffect;
            private readonly List<Action<ItemEntity>> Builders = [];
            private GameObject? _prefab;
            public ModItem(string name, EItemRarity rarity = EItemRarity.Common, bool flavor = false)
            {
                Name = name;
                Rarity = rarity;
                FlavorText = flavor;
            }
            /// <summary>物品资源 prefab；首次访问时创建并登记网络资产 ID。</summary>
            public GameObject Prefab => _prefab ??= CreatePrefab();
            private GameObject CreatePrefab()
            {
                GameObject ModPrefab = new($"ModItemEntity_{Name}");
                uint AssetId = ToolBoxRuntime.NewAssetId();
                ModAssetId Asset = ModPrefab.AddComponent<ModAssetId>();
                Asset.AssetId = AssetId;
                ToolBoxRuntime.RegisterModPrefab(Asset.AssetId, ModPrefab);
                Object.DontDestroyOnLoad(ModPrefab);
                return ModPrefab;
            }
            /// <summary>对构造器自身执行自定义修改。</summary>
            public ModItem CustomSet(Action<ModItem> Set)
            {
                Set.Invoke(this);
                return this;
            }
            /// <summary>设置固定价格和许愿池价格档位。</summary>
            public ModItem SetCost(int cost, int sapphirePrice = 3)
            {
                CustomCost = cost;
                SapphirePrice = sapphirePrice;
                return this;
            }
            /// <summary>标记为双持物品；双持物品默认 Rarity 会被强设为 Rare。</summary>
            public ModItem SetDual(bool dual = true)
            {
                IsDual = dual;
                return this;
            }
            /// <summary>图鉴显示，但永远不会进入随机奖励池。</summary>
            public ModItem SetCannotBeReward(bool value = true)
            {
                CannotBeReward = value;
                return this;
            }
            /// <summary>图鉴显示，但初始不解锁；之后可手动调用 CmdUnlockNewItems。</summary>
            public ModItem SetLocked(bool value = true)
            {
                Locked = value;
                if (!value) UnlockCondition = null;
                return this;
            }
            /// <summary>设置自定义解锁条件；同时把物品标记为 Locked。</summary>
            public ModItem SetLocked(Func<PlayerAvatar, bool> Condition)
            {
                Locked = true;
                UnlockCondition = Condition;
                return this;
            }
            /// <summary>只设置解锁条件，不改变 Locked 状态。</summary>
            public ModItem SetUnlockCondition(Func<PlayerAvatar, bool> Condition)
            {
                UnlockCondition = Condition;
                return this;
            }
            /// <summary>创建普通属性神器：自动挂 Charm_StatusInstance 并按 StatusGroup 设置等级数值。</summary>
            public ModItem CreateCharm(List<string> Categories, List<StatusGroup> Status, bool Unique = true)
            {
                IsCharm = true;
                Builders.Add(Entity =>
                {
                    Entity.categories = Categories;
                    Entity.type = EItemType.Charm;
                    Charm_StatusInstance Effect = Entity.resourcePrefab.AddComponent<Charm_StatusInstance>();
                    Effect.isWeaponRelatedCharm = false;
                    Effect.effectsString = [];
                    Effect.stats = Status.ToArray();
                    int MaxLv = 0;
                    foreach (StatusGroup Group in Status)
                    {
                        if (MaxLv < Group.valuesByLevel.Length) MaxLv = Group.valuesByLevel.Length - 1;
                    }
                    Effect.maxLevel = MaxLv;
                    Effect.isUniqueEffect = Unique;
                    Effect.enabled = false;
                });
                return this;
            }
            /// <summary>创建自定义神器：调用方在回调里自己挂神器组件/效果。</summary>
            public ModItem CustomCreateCharm(List<string> Categories, Action<ItemEntity> Action)
            {
                IsCharm = true;
                Builders.Add(Entity =>
                {
                    Entity.categories = Categories;
                    Entity.type = EItemType.Charm;
                    Action(Entity);
                });
                return this;
            }
            /// <summary>创建药水：自动挂 PotionEffect_StatusInstance 和 WieldingPotion。</summary>
            public ModItem CreatePotion(List<string> Categories, string StatusId, int Value)
            {
                Builders.Add(Entity =>
                {
                    Entity.categories = Categories;
                    Entity.type = EItemType.Potion;

                    PotionEffect_StatusInstance Effect = Entity.resourcePrefab.AddComponent<PotionEffect_StatusInstance>();
                    Effect.effectString = new LocalizedString("");
                    Effect.stats =
                    [
                        new() { statusID = StatusId, value = Value }
                    ];
                    Effect.canUseInBattle = true;

                    WieldingPotion Potion = Entity.resourcePrefab.AddComponent<WieldingPotion>();
                    Potion.effect = Effect;
                    Effect.connect = Potion;
                    Potion.visual = Entity.icon;
                    Potion.potionDrinkingTime = 1f;
                });
                return this;
            }
            /// <summary>设置物品注册时执行的最终修改回调。</summary>
            public ModItem SetCustomItemEffect(Action<ItemEntity> Action)
            {
                ItemEffect = Action;
                return this;
            }
            /// <summary>创建并缓存 ItemEntity，依次执行所有 builder 和最终 ItemEffect。</summary>
            public ItemEntity CreateItem()
            {
                if (Item != null) return Item;
                Item = CreateItemCore();
                foreach (Action<ItemEntity> Build in Builders) Build(Item);
                return Item;
            }
            private ItemEntity CreateItemCore()
            {
                ItemEntity ModItem = ScriptableObject.CreateInstance<ItemEntity>();
                ModItem.name = "ModItemEntity_" + Name;
                if (IsDual)
                {
                    ModItem.rarity = EItemRarity.Rare;
                    ModItem.isDual = true;
                }
                else ModItem.rarity = Rarity;
                ModItem.activeType = Locked ? EItemActiveType.Locked : EItemActiveType.Default;
                ModItem.cannotBeReward = CannotBeReward;
                ModItem.aName = new LocalizedString("ModItemEntity_" + Name);
                string Flavor = "";
                if (FlavorText) Flavor = "ModItemEntity_" + Name + "_Flavor";
                ModItem.aFlavorText = new LocalizedString(Flavor);
                ModItem.resourcePrefab = Prefab;
                ModItem.icon = Tools.LoadModSprite($"Item_{Name}");
                ModItem.isDestroyedOnDiscard = IsDestroyedOnDiscard;
                ModItem.sapphirePrice = SapphirePrice;
                if (CustomCost >= 0) ModItem.cost = CustomCost;
                else
                {
                    switch(ModItem.rarity)
                    {
                        case EItemRarity.Common:
                            ModItem.cost = EffectConstant.CommonCost;
                            break;
                        case EItemRarity.Uncommon:
                            ModItem.cost = EffectConstant.UncommonCost;
                            break;
                        case EItemRarity.Rare:
                            ModItem.cost = EffectConstant.RareCost;
                            break;
                        case EItemRarity.Legend:
                        case EItemRarity.Eternal:
                            ModItem.cost = EffectConstant.LegendCost;
                            break;
                    }
                }
                return ModItem;
            }
        }

        /// <summary>模组主动技能构造器：创建 ActiveSkill prefab + ActiveSkillEntity，并可绑定给神器。</summary>
        public class ModActiveSkill
        {
            private static int NextSkillId = 10000;
            /// <summary>技能名称，同时用于默认本地化 key（ModSkill_{Name}）。</summary>
            public string Name;
            /// <summary>ActiveSkill 子类类型；创建 prefab 时挂到 GameObject 上。</summary>
            public Type SkillType;
            /// <summary>绑定神器时是否标记为唯一效果。</summary>
            public bool UniqueEffect = true;
            public GameObject? Prefab { get; private set; }
            public ActiveSkill? Skill { get; private set; }
            public ActiveSkillEntity? Entity { get; private set; }
            private readonly List<Action<ActiveSkill>> SkillBuilders = [];
            private readonly List<Action<ActiveSkillEntity>> EntityBuilders = [];
            private readonly List<Action<GameObject>> PrefabBuilders = [];
            private int? SkillId;
            private string? NameKey;
            private string? FlavorKey;
            private Sprite? Icon;

            public ModActiveSkill(string name, Type skillType)
            {
                if (!typeof(ActiveSkill).IsAssignableFrom(skillType))
                    throw new ArgumentException($"{skillType.FullName} 不是 ActiveSkill 的子类", nameof(skillType));
                Name = name;
                SkillType = skillType;
            }
            public ModActiveSkill(string name) : this(name, typeof(ActiveSkill_Arrow)) { }

            /// <summary>指定技能 ID；不设置时从 10000 开始自增。</summary>
            public ModActiveSkill SetId(int id)
            {
                SkillId = id;
                return this;
            }
            /// <summary>指定技能名称的本地化 key。</summary>
            public ModActiveSkill SetNameKey(string key)
            {
                NameKey = key;
                return this;
            }
            /// <summary>指定技能风味文本的本地化 key。</summary>
            public ModActiveSkill SetFlavorKey(string key)
            {
                FlavorKey = key;
                return this;
            }
            /// <summary>直接指定技能图标。</summary>
            public ModActiveSkill SetIcon(Sprite icon)
            {
                Icon = icon;
                return this;
            }
            /// <summary>按模组资源名加载技能图标。</summary>
            public ModActiveSkill SetIcon(string spriteName)
            {
                Icon = Tools.LoadModSprite(spriteName);
                return this;
            }
            /// <summary>设置绑定神器时的唯一效果标记。</summary>
            public ModActiveSkill SetUniqueEffect(bool unique)
            {
                UniqueEffect = unique;
                return this;
            }
            /// <summary>添加对技能 prefab 的自定义修改回调。</summary>
            public ModActiveSkill SetPrefab(Action<GameObject> set)
            {
                PrefabBuilders.Add(set);
                return this;
            }
            /// <summary>添加对具体 ActiveSkill 子类的属性修改回调。</summary>
            public ModActiveSkill SetSkill<T>(Action<T> set) where T : ActiveSkill
            {
                if (!typeof(T).IsAssignableFrom(SkillType))
                    throw new ArgumentException($"{typeof(T).FullName} 与 {SkillType.FullName} 不匹配");
                SkillBuilders.Add(Skill => { if (Skill is T Target) set(Target); });
                return this;
            }
            /// <summary>添加对 ActiveSkillEntity（名称/图标/预览等）的修改回调。</summary>
            public ModActiveSkill SetEntity(Action<ActiveSkillEntity> set)
            {
                EntityBuilders.Add(set);
                return this;
            }

            /// <summary>创建并缓存技能 prefab/组件/实体；重复调用返回同一实体。</summary>
            public ActiveSkillEntity Create()
            {
                if (Entity != null) return Entity;
                GameObject NewPrefab = new($"ModActiveSkill_{Name}");
                NewPrefab.SetActive(false);
                NewPrefab.AddComponent<ModSpawnTemplate>();
                uint AssetId = ToolBoxRuntime.NewAssetId();
                ModAssetId Asset = NewPrefab.AddComponent<ModAssetId>();
                Asset.AssetId = AssetId;
                ToolBoxRuntime.RegisterModPrefab(AssetId, NewPrefab);
                Object.DontDestroyOnLoad(NewPrefab);

                ActiveSkill NewSkill = (ActiveSkill)NewPrefab.AddComponent(SkillType);
                foreach (Action<ActiveSkill> Build in SkillBuilders) Build(NewSkill);
                foreach (Action<GameObject> Build in PrefabBuilders) Build(NewPrefab);

                ActiveSkillEntity NewEntity = ScriptableObject.CreateInstance<ActiveSkillEntity>();
                NewEntity.name = $"ModActiveSkill_{Name}";
                NewEntity.id = SkillId ?? NextSkillId++;
                NewEntity.aName = new LocalizedString(NameKey ?? $"ModSkill_{Name}");
                NewEntity.aFlavorText = new LocalizedString(FlavorKey ?? $"ModSkill_{Name}_Flavor");
                NewEntity.icon = Icon ?? Tools.LoadModSprite($"Skill_{Name}");
                NewEntity.magicPrefab = NewPrefab;
                NewEntity.enabled = true;
                foreach (Action<ActiveSkillEntity> Build in EntityBuilders) Build(NewEntity);

                Prefab = NewPrefab;
                Skill = NewSkill;
                Entity = NewEntity;
                ToolBoxLog.Skill($"创建主动技能：{Name} ID={NewEntity.id}");
                return NewEntity;
            }

            /// <summary>把技能绑定到神器的 Charm_Magic 上，设置最大等级和效果文本 key。</summary>
            public void BindCharm(ItemEntity Item, int MaxLevel, params string[] EffectsString)
            {
                ActiveSkillEntity NewEntity = Create();
                Charm_Magic Charm = Item.resourcePrefab.GetComponent<Charm_Magic>();
                if (Charm == null) Charm = Item.resourcePrefab.AddComponent<Charm_Magic>();
                Charm.skill = NewEntity;
                Charm.maxLevel = MaxLevel;
                Charm.isWeaponRelatedCharm = false;
                Charm.isUniqueEffect = UniqueEffect;
                if (EffectsString.Length > 0)
                    Charm.effectsString = EffectsString.Select(Key => new LocalizedString(Key)).ToArray();
                Charm.enabled = false;
            }
        }
    }
}
