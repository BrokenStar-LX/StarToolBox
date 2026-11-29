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
    /// <summary>
    /// 工具库的通用内容构造器集合。各 partial 文件分别负责顶层组件、物品/关键词、武器、
    /// 弹幕、攻击数据、特效和基础数据类型。
    /// </summary>
    public static partial class ModuleComponents
    {
        /// <summary>一条贴图替换规则：满足 UseReplace 的玩家把指定 sprite 换成 GetModSprite 返回的图。</summary>
        public class SpriteReplaceData
        {
            /// <summary>判断某个玩家是否启用这套替换。</summary>
            public Func<UnitAvatar, bool> UseReplace;
            /// <summary>原版 sprite 名 → 模组 sprite。</summary>
            public Dictionary<string, Sprite> Sprites = [];
            public SpriteReplaceData(Func<UnitAvatar, bool> Condition, List<string> SpriteName, string Path = "")
            {
                UseReplace = Condition;
                bool falg = Path == "";
                foreach (string TargetName in SpriteName)
                {
                    Sprite? Value;
                    if (falg)
                    {
                        Value = Tools.LoadModSprite(TargetName);
                    }
                    else
                    {
                        Value = Tools.LoadModSpriteForPath(Path, TargetName);
                    }
                    if (Value != null)
                        Sprites[TargetName] = Value;
                }
            }
            /// <summary>按玩家判定和原版 sprite 名取替换图；没有匹配时返回 false。</summary>
            public bool GetModSprite(UnitAvatar owner, string Name, out Sprite? Value)
            {
                if (UseReplace(owner))
                {
                    if (Sprites.TryGetValue(Name, out var TrueSprite))
                    {
                        Value = TrueSprite;
                        return true;
                    }
                }
                Value = null;
                return false;
            }
        }

        /// <summary>带冷却计时器的计数工具：到达 MaxCount 后可触发“Take”，计时器到点负责重置。</summary>
        public class Counter(int count, float T)
        {
            /// <summary>当前计数。</summary>
            public int Count = 0;
            /// <summary>触发上限。</summary>
            public int MaxCount = count;
            /// <summary>冷却/重置计时器。</summary>
            public Timer UseTimer = new Timer(T, true, true);
            /// <summary>推进计时器；Take 表示当前是否已达到上限。</summary>
            public bool Update(float Speed, out bool Take)
            {
                Take = false;
                if (Count > MaxCount) Take = true;
                if (UseTimer.Update(Speed)) return true;
                return false;
            }
        }

        /// <summary>倒计时次数工具：计时器每到点消耗一次 Count，Count 为 0 时失效。</summary>
        public class CountingTimer(int count, float T)
        {
            /// <summary>剩余可用次数。</summary>
            public int Count = count;
            /// <summary>每次消耗的间隔计时器。</summary>
            public Timer UseTimer = new(T);
            /// <summary>推进计时器；到点且还有次数时消耗一次并返回 true。</summary>
            public bool Update(float Speed)
            {
                if (UseTimer.Update(Speed))
                {
                    if (Count > 0)
                    {
                        Count -= 1;
                        return true;
                    }
                }
                return false;
            }
            /// <summary>是否还有剩余次数。</summary>
            public bool Active()
            {
                return Count > 0;
            }
        }

        /// <summary>模组困难模式碎片定义；EndCreate 后交给 HardModeDatebase 注册。</summary>
        public class ModHardModeShardEntity
        {
            /// <summary>名称本地化 key（自动加 ModHardModeShard_ 前缀）。</summary>
            public string Name;
            /// <summary>描述本地化 key。</summary>
            public string Description;
            /// <summary>碎片在困难模式表里的唯一 key。</summary>
            public string ShardKey;
            /// <summary>碎片作用范围（世界/角色等）。</summary>
            public EHardModeShardType ShardType;
            /// <summary>最大等级。</summary>
            public int ShardMaxLevel;
            /// <summary>每级效果值。</summary>
            public int[] EffectPerLevel;
            /// <summary>每级额外递增步长。</summary>
            public int[] StepIncreasePerLevel;
            public ModHardModeShardEntity(string name, string shardKey, EHardModeShardType shardType, int shardMaxLevel, int[] effectPerLevel, int[] stepIncreasePerLevel)
            {
                Name = "ModHardModeShard_" + name + "_Name";
                Description = "ModHardModeShard_" + name + "_Description";
                ShardKey = shardKey;
                ShardType = shardType;
                ShardMaxLevel = shardMaxLevel;
                EffectPerLevel = effectPerLevel;
                StepIncreasePerLevel = stepIncreasePerLevel;
            }
            /// <summary>创建并填充原版 HardModeShardEntity，供工具库注册到困难模式数据库。</summary>
            public HardModeShardEntity EndCreate()
            {
                HardModeShardEntity a = ScriptableObject.CreateInstance<HardModeShardEntity>();
                a.aName = new LocalizedString(Name);
                a.aDescription = new LocalizedString(Description);
                a.shardKey = ShardKey;
                a.shardType = ShardType;
                a.shardMaxLevel = ShardMaxLevel;
                a.effectPerLevel = EffectPerLevel;
                a.stepIncreasePerLevel = StepIncreasePerLevel;
                return a;
            }
        }

        /// <summary>模组奇迹构造器：设置 ID/分类/属性后由 EndCreate 创建并登记 prefab。</summary>
        public class ModMiracle
        {
            /// <summary>奇迹 ID，同时用于本地化 key（Miracle_{ID}）。</summary>
            public string ID;
            /// <summary>奇迹所属连击分类。</summary>
            public string Categories;
            /// <summary>创建后的奇迹 GameObject。</summary>
            public GameObject? ThisMiracle = null;
            /// <summary>创建后的 Miracle_StatusInstance 组件。</summary>
            public Object? Prefab = null;
            /// <summary>奇迹提供的属性列表。</summary>
            public List<Miracle_StatusInstance.StatInfo> statList = [];
            public ModMiracle(string id, string categories = "")
            {
                ID = id;
                Categories = categories;
            }
            /// <summary>用 "STAT/值" 形式的字符串批量设置奇迹属性。</summary>
            public ModMiracle SetStat(params string[] Stat)
            {
                statList = Tools.SetStatInfo(Stat);
                return this;
            }
            /// <summary>创建奇迹 prefab、自动加载图标并登记到工具库资产表。</summary>
            public ModMiracle EndCreate()
            {
                GameObject ModPrefab = new($"Miracle_{ID}");
                Object.DontDestroyOnLoad(ModPrefab);
                Miracle_StatusInstance NewMiracle = ModPrefab.AddComponent<Miracle_StatusInstance>();
                ModAssetId NetId = NewMiracle.AddComponent<ModAssetId>();
                NetId.AssetId = ToolBoxRuntime.NewAssetId();
                NewMiracle.isEnabled = true;
                NewMiracle.id = ID;
                NewMiracle.autoGenerateEffectString = true;
                NewMiracle.aName = new LocalizedString($"Miracle_{ID}");
                Sprite? Icon = Tools.LoadModSprite($"Miracle_{ID}");
                if (Icon != null)
                    NewMiracle.miracleImage = Icon;
                NewMiracle.statInfo = statList.ToArray();
                NewMiracle.effects = Array.Empty<Effect>();
                if (Categories != "") NewMiracle.categories = [Categories];
                ThisMiracle = ModPrefab;
                Prefab = NewMiracle;
                ToolBoxRuntime.RegisterModPrefab(NetId.AssetId, ModPrefab);
                return this;
            }
        }

        /// <summary>模组物品分类（连击）构造器：定义 ID、名称、水果图标和连击属性。</summary>
        public class ModItemCategory
        {
            /// <summary>分类/连击 ID，例如 ELEMENTAL。</summary>
            public string ID;
            /// <summary>分类名，本地化 key 为 ModItemCategory_{Name}。</summary>
            public string Name;
            /// <summary>水果图标前缀，例如 Lime。</summary>
            public string FruitIco;
            /// <summary>自定义连击效果；为空时自动创建 ComboEffectBase。</summary>
            public Action<GameObject>? SetComboEffect = null;
            /// <summary>按连击层数提供的属性。</summary>
            public List<ComboStat> Stat = [];
            public ModItemCategory(string id, string name, string fruitIco)
            {
                ID = id;
                Name = name;
                FruitIco = fruitIco;
            }
            /// <summary>创建连击效果 prefab；默认效果文本作为提示文案的本地化 key。</summary>
            public GameObject CreatePrefab(string DefaultEffectText = "")
            {
                GameObject ModPrefab = new($"ModItemCategory_{Name}");
                if (SetComboEffect == null)
                {
                    ComboEffectBase Effect = ModPrefab.AddComponent<ComboEffectBase>();
                    Effect.defaultEffect = new LocalizedString(DefaultEffectText);
                    Effect.enabled = false;
                    if (Stat.Count > 0) Effect.addStatByCombo = Stat.ToArray();
                }
                else
                {
                    SetComboEffect.Invoke(ModPrefab);
                }
                ModAssetId NetId = ModPrefab.AddComponent<ModAssetId>();
                NetId.AssetId = ToolBoxRuntime.NewAssetId();
                ToolBoxRuntime.RegisterModPrefab(NetId.AssetId, ModPrefab);
                Object.DontDestroyOnLoad(ModPrefab);
                return ModPrefab;
            }
            /// <summary>追加一条连击属性。</summary>
            public ModItemCategory SetStat(ComboStat stat)
            {
                Stat.Add(stat);
                return this;
            }
            /// <summary>用自定义回调替换默认 ComboEffectBase 创建逻辑。</summary>
            public ModItemCategory SetCustomComboEffect(Action<GameObject> action)
            {
                SetComboEffect = action;
                return this;
            }
            /// <summary>创建并填充 ItemCategoryEntity，包含名称/图标/连击效果 prefab。</summary>
            public ItemCategoryEntity EndCreate()
            {
                ItemCategoryEntity ModCategory = ScriptableObject.CreateInstance<ItemCategoryEntity>();
                ModCategory.id = ID;
                ModCategory.categoryName = new LocalizedString($"ModItemCategory_{Name}");
                ModCategory.categoryFruitName = new LocalizedString($"ModItemCategory_{Name}Fruit");
                ModCategory.categoryIcon = Tools.LoadModSpriteForPath("Categories", $"Categories_{Name}");
                ModCategory.categoryFruitIcon = Tools.LoadModSpriteForPath("Categories", $"Fruits_{FruitIco}0");
                ModCategory.categoryIceFruitIcon = Tools.LoadModSpriteForPath("Categories", $"Fruits_{FruitIco}1");
                ModCategory.comboEffectPrefab = CreatePrefab();
                return ModCategory;
            }
        }

        /// <summary>以原版 UnitAvatar 为模板创建模组单位 prefab，可替换 AI/属性/动画贴图。</summary>
        public class ModUnitAvatar
        {
            private static readonly FieldInfo? RigidbodyCacheField = AccessTools.Field(typeof(TopdownRigidbody), "cachedRigidbodies");

            /// <summary>确保 TopdownRigidbody 的静态缓存已初始化，避免复制单位时 NRE。</summary>
            public static void EnsureRigidbodyCache()
            {
                if (RigidbodyCacheField != null && RigidbodyCacheField.GetValue(null) == null)
                    TopdownRigidbody.Initialize();
            }

            /// <summary>单位名称，同时用于本地化 key。</summary>
            public string Name;
            /// <summary>复制出来的模板 GameObject。</summary>
            public GameObject Template;
            /// <summary>模板上的 UnitAvatar 组件。</summary>
            public UnitAvatar? Avatar;
            /// <summary>构造完成前对模板执行的额外修改。</summary>
            public Action<GameObject>? SetUnit = null;
            public ModUnitAvatar(string name, GameObject copyTarget)
            {
                Name = name;
                if (copyTarget == null)
                {
                    ToolBoxRuntime.LogError($"[ModUnitAvatar]{name} 创建失败：复制目标为空");
                    Template = new GameObject($"ModUnitAvatar_{name}");
                    return;
                }
                EnsureRigidbodyCache();
                Template = Object.Instantiate(copyTarget);
                Template.name = $"ModUnitAvatar_{name}";
                Template.SetActive(false);
                Object.DontDestroyOnLoad(Template);
                Avatar = Template.GetComponent<UnitAvatar>();
                if (Avatar == null)
                    ToolBoxRuntime.LogError($"[ModUnitAvatar]{name} 复制目标上没有 UnitAvatar");
                UnitAI_NewBasic? AI = Template.GetComponent<UnitAI_NewBasic>();
                if (AI == null)
                    ToolBoxRuntime.LogError($"[ModUnitAvatar]{name} 复制目标上没有 UnitAI_NewBasic");
                else UnitAI_NewBasic.AllInstances.Remove(AI);
            }

            /// <summary>登记创建模板时的自定义修改回调。</summary>
            public ModUnitAvatar SetCustom(Action<GameObject> action)
            {
                SetUnit = action;
                return this;
            }

            /// <summary>直接修改模板上的 UnitAvatar 组件。</summary>
            public ModUnitAvatar SetAvatar(Action<UnitAvatar> action)
            {
                if (Avatar != null) action(Avatar);
                return this;
            }

            /// <summary>按状态批量替换单位动画 sprite；路径、原版前缀和模组前缀用于拼资源名。</summary>
            public ModUnitAvatar SetAnimationSprites(string path, string vanillaPrefix, string modPrefix, params (string State, int Count)[] states)
            {
                SpriteReplaceData Data = new(Owner => Owner != null && Owner.defaultNameKey == "ModUnit_" + Name, []);
                foreach ((string State, int Count) in states)
                {
                    for (int i = 0; i < Count; i++)
                    {
                        Sprite? Repl = Tools.LoadModSpriteForPath(path, $"{modPrefix}{State}_{i:00}");
                        if (Repl != null) Data.Sprites[$"{vanillaPrefix}{State}_{i:00}"] = Repl;
                    }
                }
                Skin.Add(Data);
                return this;
            }

            /// <summary>执行自定义修改、重建 NetworkIdentity 并登记 prefab；返回最终模板。</summary>
            public GameObject EndCreate()
            {
                if (Template == null) return null!;
                SetUnit?.Invoke(Template);

                NetworkIdentity? NetId = Template.GetComponent<NetworkIdentity>();
                if (NetId != null) Object.DestroyImmediate(NetId);

                uint AssetId = ToolBoxRuntime.NewAssetId();
                ModAssetId? ModId = Template.GetComponent<ModAssetId>();
                if (ModId == null) ModId = Template.AddComponent<ModAssetId>();
                ModId.AssetId = AssetId;

                if (Template.GetComponent<ModUnitTemplate>() == null)
                    Template.AddComponent<ModUnitTemplate>();

                ToolBoxRuntime.RegisterModPrefab(AssetId, Template);
                return Template;
            }
        }
    }
}
