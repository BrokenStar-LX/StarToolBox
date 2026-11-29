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
        /// <summary>模组武器构造器：复制原版武器模板、替换攻击数据/贴图/派生关系后注册到 WeaponDatabase。</summary>
        public class ModWeapon
        {
            /// <summary>新武器的唯一 ID。</summary>
            public int Id;
            /// <summary>武器名称，同时用于本地化/图标资源名。</summary>
            public string Name;
            /// <summary>复制哪一把原版武器作为模板。</summary>
            public int TemplateId;
            /// <summary>强化来源武器 ID；0 表示没有派生关系。</summary>
            public int EnhanceFromId;
            /// <summary>图标资源名，默认 ModWeapon_{Name}_Icon。</summary>
            public string IconName;
            /// <summary>是否输出换皮命中的调试日志。</summary>
            public bool SpriteDebug = false;

            /// <summary>注册到 Mirror/工具库资产表的 prefab ID。</summary>
            public uint AssetId { get; private set; }
            /// <summary>创建后的 WeaponEntity。</summary>
            public WeaponEntity? WeaponEntity { get; private set; }
            /// <summary>创建后的武器 prefab。</summary>
            public GameObject? Prefab { get; private set; }
            /// <summary>prefab 上的 WeaponSimple 组件。</summary>
            public WeaponSimple? Simple { get; private set; }

            private readonly List<Action<WeaponSimple>> Builders = [];
            private readonly Dictionary<string, (string Name, string Path)> SpriteMap = [];
            private readonly List<string> SpriteFolders = [];
            private readonly Dictionary<(Sprite Origin, Sprite Replacement), Sprite> SpritePivotCache = [];
            public ModWeapon(string name, int id, int templateId)
            {
                Name = name;
                Id = id;
                TemplateId = templateId;
                IconName = "ModWeapon_" + name + "_Icon";
            }
            /// <summary>对构造器自身执行自定义修改。</summary>
            public ModWeapon CustomSet(Action<ModWeapon> Set)
            {
                Set.Invoke(this);
                return this;
            }
            /// <summary>设置强化来源武器，建立强化/派生关系。</summary>
            public ModWeapon SetEnhanceFrom(int TargetId)
            {
                EnhanceFromId = TargetId;
                return this;
            }
            /// <summary>添加对 WeaponSimple 的自定义修改回调，在创建武器时执行。</summary>
            public ModWeapon CustomCreateWeapon(Action<WeaponSimple> Action)
            {
                Builders.Add(Action);
                return this;
            }
            /// <summary>设置弩类武器的射速、装填时间、默认弹匣数量和容量。</summary>
            public ModWeapon SetCrossBowValue(float FireSpeed, float RoldSpeed, int MagazineCount, int MagazineCapacity)
            {
                Builders.Add(Weapon =>
                {
                    if (Weapon is WeaponSimple_Crossbow Crossbow)
                    {
                        Crossbow.fireIntervalTimer.time = FireSpeed;
                        Crossbow.reloadTime = RoldSpeed;
                        Crossbow.defaultMagazineCount = MagazineCount;
                        Crossbow.defaultMagazineCapacity = MagazineCapacity;
                    }
                });
                return this;
            }

            /// <summary>登记单张换皮：原版 sprite 名 → 模组资源名/路径。</summary>
            public ModWeapon SetSprite(string original, string modName, string path = "")
            {
                SpriteMap[original] = (modName, path);
                return this;
            }

            /// <summary>
            /// 自动把 Sprites/&lt;Path&gt;/ 下所有 PNG 按“文件名 = 原版 sprite 名”加入换皮表。
            /// 例：SetSpriteFolder("Weapon.Katana_Wind")
            /// 显式 SetSprite 的优先级更高，文件夹只补缺失的键。
            /// </summary>
            public ModWeapon SetSpriteFolder(string Path)
            {
                if (!string.IsNullOrEmpty(Path)) SpriteFolders.Add(Path);
                return this;
            }
            /// <summary>开启/关闭换皮命中日志。</summary>
            public ModWeapon SetSpriteDebug(bool Enable = true)
            {
                SpriteDebug = Enable;
                return this;
            }
            /// <summary>替换指定下标的普通攻击数据，下标越界/数据为空时记录错误并跳过。</summary>
            public ModWeapon SetBasicAttack(int Index, ModFireData Fire)
            {
                Builders.Add(Weapon =>
                {
                    NewWeaponFireData? Data = Fire?.Data;
                    if (Data == null)
                    {
                        ToolBoxRuntime.LogError($"[ModWeapon]{Name} SetBasicAttack: ModFireData 为空");
                        return;
                    }
                    if (Index < 0 || Index >= Weapon.basicComboAttacks.Length)
                    {
                        ToolBoxRuntime.LogError($"[ModWeapon]{Name} basicComboAttacks 下标 {Index} 越界（长度 {Weapon.basicComboAttacks.Length}）");
                        return;
                    }
                    Weapon.basicComboAttacks[Index] = Data;
                });
                return this;
            }
            /// <summary>替换指定下标的冲刺攻击数据。</summary>
            public ModWeapon SetDashAttack(int Index, ModFireData Fire)
            {
                Builders.Add(Weapon =>
                {
                    NewWeaponFireData? Data = Fire?.Data;
                    if (Data == null)
                    {
                        ToolBoxRuntime.LogError($"[ModWeapon]{Name} SetDashAttack: ModFireData 为空");
                        return;
                    }
                    if (Index < 0 || Index >= Weapon.dashAttacks.Length)
                    {
                        ToolBoxRuntime.LogError($"[ModWeapon]{Name} dashAttacks 下标 {Index} 越界（长度 {Weapon.dashAttacks.Length}）");
                        return;
                    }
                    Weapon.dashAttacks[Index] = Data;
                });
                return this;
            }
            /// <summary>替换指定下标的特殊攻击数据。</summary>
            public ModWeapon SetSpecialAttack(int Index, ModFireData Fire)
            {
                Builders.Add(Weapon =>
                {
                    NewWeaponFireData? Data = Fire?.Data;
                    if (Data == null)
                    {
                        ToolBoxRuntime.LogError($"[ModWeapon]{Name} SetSpecialAttack: ModFireData 为空");
                        return;
                    }
                    if (Index < 0 || Index >= Weapon.specialAttacks.Length)
                    {
                        ToolBoxRuntime.LogError($"[ModWeapon]{Name} specialAttacks 下标 {Index} 越界（长度 {Weapon.specialAttacks.Length}）");
                        return;
                    }
                    Weapon.specialAttacks[Index] = Data;
                });
                return this;
            }
            /// <summary>从下标 0 开始批量设置普通攻击数据。</summary>
            public ModWeapon SetBasicAttacks(params ModFireData[] Fires)
            {
                return SetAttackGroup(0, Fires, "basicComboAttacks", Weapon => Weapon.basicComboAttacks);
            }
            /// <summary>从指定下标开始批量设置普通攻击数据。</summary>
            public ModWeapon SetBasicAttacks(int StartIndex, params ModFireData[] Fires)
            {
                return SetAttackGroup(StartIndex, Fires, "basicComboAttacks", Weapon => Weapon.basicComboAttacks);
            }
            /// <summary>从下标 0 开始批量设置冲刺攻击数据。</summary>
            public ModWeapon SetDashAttacks(params ModFireData[] Fires)
            {
                return SetAttackGroup(0, Fires, "dashAttacks", Weapon => Weapon.dashAttacks);
            }
            /// <summary>从指定下标开始批量设置冲刺攻击数据。</summary>
            public ModWeapon SetDashAttacks(int StartIndex, params ModFireData[] Fires)
            {
                return SetAttackGroup(StartIndex, Fires, "dashAttacks", Weapon => Weapon.dashAttacks);
            }
            /// <summary>从下标 0 开始批量设置特殊攻击数据。</summary>
            public ModWeapon SetSpecialAttacks(params ModFireData[] Fires)
            {
                return SetAttackGroup(0, Fires, "specialAttacks", Weapon => Weapon.specialAttacks);
            }
            /// <summary>从指定下标开始批量设置特殊攻击数据。</summary>
            public ModWeapon SetSpecialAttacks(int StartIndex, params ModFireData[] Fires)
            {
                return SetAttackGroup(StartIndex, Fires, "specialAttacks", Weapon => Weapon.specialAttacks);
            }
            /// <summary>设置太刀的拔刀（Quick Draw）攻击数据。</summary>
            public ModWeapon SetKatanaQuickDraw(ModFireData Fire)
            {
                Builders.Add(Weapon =>
                {
                    WeaponSimple_Katana? Katana = Weapon as WeaponSimple_Katana;
                    if (Katana == null)
                    {
                        ToolBoxRuntime.LogError($"[ModWeapon]{Name} SetKatanaQuickDraw: 基底不是 WeaponSimple_Katana");
                        return;
                    }
                    NewWeaponFireData? Data = Fire?.Data;
                    if (Data == null)
                    {
                        ToolBoxRuntime.LogError($"[ModWeapon]{Name} SetKatanaQuickDraw: ModFireData 为空");
                        return;
                    }
                    Katana.quickDrawFireData = Data;
                });
                return this;
            }
            /// <summary>设置太刀的大拔刀（Great Draw）攻击数据。</summary>
            public ModWeapon SetKatanaGreatDraw(ModFireData Fire)
            {
                Builders.Add(Weapon =>
                {
                    WeaponSimple_Katana? Katana = Weapon as WeaponSimple_Katana;
                    if (Katana == null)
                    {
                        ToolBoxRuntime.LogError($"[ModWeapon]{Name} SetKatanaGreatDraw: 基底不是 WeaponSimple_Katana");
                        return;
                    }
                    NewWeaponFireData? Data = Fire?.Data;
                    if (Data == null)
                    {
                        ToolBoxRuntime.LogError($"[ModWeapon]{Name} SetKatanaGreatDraw: ModFireData 为空");
                        return;
                    }
                    Katana.greatDrawFireData = Data;
                });
                return this;
            }

            private ModWeapon SetAttackGroup(int StartIndex, ModFireData[] Fires, string Label, Func<WeaponSimple, NewWeaponFireData[]> Select)
            {
                Builders.Add(Weapon =>
                {
                    if (Fires == null || Fires.Length == 0) return;

                    NewWeaponFireData[] Target = Select(Weapon);
                    if (StartIndex < 0 || StartIndex + Fires.Length > Target.Length)
                    {
                        ToolBoxRuntime.LogError($"[ModWeapon]{Name} {Label} 范围越界：start={StartIndex}, count={Fires.Length}, length={Target.Length}");
                        return;
                    }

                    for (int i = 0; i < Fires.Length; i++)
                    {
                        NewWeaponFireData? Data = Fires[i]?.Data;
                        if (Data == null)
                        {
                            ToolBoxRuntime.LogError($"[ModWeapon]{Name} {Label} 第 {i} 个 ModFireData 为空");
                            continue;
                        }
                        Target[StartIndex + i] = Data;
                    }
                });
                return this;
            }

            /// <summary>创建/注册武器；重复调用会复用已有实体，缺模板或 ID 冲突时返回 null。</summary>
            public WeaponEntity CreateWeapon()
            {
                if (WeaponEntity != null)
                {
                    if (WeaponDatabase.FindWeaponById(Id) == null)
                        WeaponDatabase.Register(WeaponEntity);
                    return WeaponEntity;
                }

                WeaponEntity? Template = WeaponDatabase.FindWeaponById(TemplateId);
                if (Template == null || Template.mainWeaponPrefab == null)
                {
                    ToolBoxRuntime.LogError($"[ModWeapon]找不到模板武器{TemplateId}或它的 prefab");
                    return null!;
                }
                if (WeaponDatabase.FindWeaponById(Id) != null)
                {
                    ToolBoxRuntime.LogError($"[ModWeapon]{Name} 的 ID: {Id} 已被占用");
                    return null!;
                }
                Prefab = CreatePrefab(Template, Id);
                Simple = Prefab.GetComponent<WeaponSimple>();
                if (Simple == null)
                {
                    ToolBoxRuntime.LogError($"[ModWeapon]{Name}没有WeaponSimple");
                    return null!;
                }

                foreach (Action<WeaponSimple> Build in Builders)
                    Build(Simple);

                Dictionary<string, (string Name, string Path)> Map = BuildSpriteMap();
                if (Map.Count > 0)
                    ApplySpriteMap(Prefab, Map);

                WeaponEntity = CreateWeaponCore(Template, Id);
                WeaponDatabase.Register(WeaponEntity);
                return WeaponEntity;
            }

            private GameObject CreatePrefab(WeaponEntity Template, int Id)
            {
                GameObject Source = Template.mainWeaponPrefab;
                bool SourceActive = Source.activeSelf;
                GameObject NewPrefab;
                try
                {
                    if (SourceActive) Source.SetActive(false);
                    NewPrefab = Object.Instantiate(Source);
                }
                finally
                {
                    if (SourceActive) Source.SetActive(true);
                }

                NewPrefab.name = "ModWeaponEntity_" + Name;
                NewPrefab.SetActive(false);
                NewPrefab.AddComponent<ModSpawnTemplate>();
                Object.DontDestroyOnLoad(NewPrefab);
                NewPrefab.transform.position = new Vector3(100000f, 100000f, 0f);

                WeaponSimple Weapon = NewPrefab.GetComponent<WeaponSimple>();
                Weapon.entityId = Id;
                Weapon.basicComboAttacks = CloneFireData(Weapon.basicComboAttacks).ToArray();
                Weapon.specialAttacks = CloneFireData(Weapon.specialAttacks).ToArray();
                Weapon.dashAttacks = CloneFireData(Weapon.dashAttacks).ToArray();

                AssetId = ToolBoxRuntime.NewAssetId();

                NetworkIdentity? Identity = NewPrefab.GetComponent<NetworkIdentity>() ?? NewPrefab.AddComponent<NetworkIdentity>();
                ResetNetworkIdentity(Identity);
                ToolBoxRuntime.SetModAssetId(Identity, AssetId);

                ModAssetId ModId = NewPrefab.GetComponent<ModAssetId>() ?? NewPrefab.AddComponent<ModAssetId>();
                ModId.AssetId = AssetId;
                ToolBoxRuntime.RegisterModPrefab(AssetId, NewPrefab);
                return NewPrefab;
            }

            private static readonly MethodInfo? resetStateMethod = AccessTools.Method(typeof(NetworkIdentity), "ResetState");
            private static readonly FieldInfo? hasSpawnedField = AccessTools.Field(typeof(NetworkIdentity), "hasSpawned");
            private static readonly FieldInfo? sceneIdField = AccessTools.Field(typeof(NetworkIdentity), "sceneId");
            private static void ResetNetworkIdentity(NetworkIdentity Identity)
            {
                try
                {
                    resetStateMethod?.Invoke(Identity, null);
                    hasSpawnedField?.SetValue(Identity, false);
                    sceneIdField?.SetValue(Identity, 0uL);
                }
                catch (Exception Ex)
                {
                    ToolBoxRuntime.LogError($"[ModWeapon] 重置 NetworkIdentity 失败: {Ex.Message}");
                }
            }

            private WeaponEntity CreateWeaponCore(WeaponEntity Template, int Id)
            {
                Sprite? Icon = Tools.LoadModSpriteForPath("Weapon", IconName);
                WeaponEntity Weapon = ScriptableObject.CreateInstance<WeaponEntity>();
                Weapon.name = "ModWeaponEntity_" + Name;
                Weapon.id = Id;
                Weapon.enabled = true;
                Weapon.activeState = WeaponEntity.EActiveState.Active;
                Weapon.aName = new LocalizedString("ModWeapon_" + Name);
                Weapon.icon = Icon ?? Template.icon;
                Weapon.bigIcon = Icon ?? Template.bigIcon;
                Weapon.mainWeaponPrefab = Prefab;
                Weapon.subWeaponPrefab = Template.subWeaponPrefab;
                Weapon.standardEnhancements = [];
                Weapon.isDefaultWeapon = false;
                Weapon.enhanceFromId = EnhanceFromId;
                return Weapon;
            }

            private List<NewWeaponFireData> CloneFireData(NewWeaponFireData[] Target)
            {
                List<NewWeaponFireData> DataList = [];
                foreach (NewWeaponFireData Data in Target)
                {
                    DataList.Add(Object.Instantiate(Data));
                }
                return DataList;
            }

            private Sprite FixPivot(Sprite Origin, Sprite Replacement)
            {
                if (SpritePivotCache.TryGetValue((Origin, Replacement), out Sprite? Cached) && Cached != null)
                    return Cached;

                Vector2 Pivot = new(Origin.pivot.x / Origin.rect.width, Origin.pivot.y / Origin.rect.height);

                Vector4 Border = Origin.border;
                if (Origin.rect.width > 0f && Origin.rect.height > 0f)
                {
                    float ScaleX = Replacement.rect.width / Origin.rect.width;
                    float ScaleY = Replacement.rect.height / Origin.rect.height;
                    Border = new Vector4(Border.x * ScaleX, Border.y * ScaleY, Border.z * ScaleX, Border.w * ScaleY);
                }
                if (Border.x + Border.z >= Replacement.rect.width) Border = new Vector4(0f, Border.y, 0f, Border.w);
                if (Border.y + Border.w >= Replacement.rect.height) Border = new Vector4(Border.x, 0f, Border.z, 0f);

                Sprite Fixed = Sprite.Create(Replacement.texture, Replacement.rect, Pivot, Origin.pixelsPerUnit, 0, SpriteMeshType.FullRect, Border);
                Fixed.name = Replacement.name;
                SpritePivotCache[(Origin, Replacement)] = Fixed;
                return Fixed;
            }

            private string PathOf(Transform T)
            {
                string Result = T.name;
                Transform? Root = Prefab?.transform;
                while (T.parent != null && T.parent != Root)
                {
                    T = T.parent;
                    Result = T.name + "/" + Result;
                }
                return Result;
            }

            private Dictionary<string, (string Name, string Path)> BuildSpriteMap()
            {
                Dictionary<string, (string Name, string Path)> Map = new(SpriteMap);
                if (SpriteFolders.Count == 0) return Map;

                // 资源来源由宿主登记，不再假设是 executing assembly。
                foreach (string Folder in SpriteFolders)
                {
                    foreach (string Name in ToolBoxRuntime.GetSpriteNamesInFolder(Folder))
                    {
                        if (!Map.ContainsKey(Name)) Map[Name] = (Name, Folder);
                    }
                }
                return Map;
            }

            private void ApplySpriteMap(GameObject Prefab, Dictionary<string, (string Name, string Path)> Map)
            {
                Dictionary<string, Sprite> Sprites = new(StringComparer.OrdinalIgnoreCase);
                foreach (KeyValuePair<string, (string Name, string Path)> Pair in Map)
                {
                    Sprite? Value = string.IsNullOrEmpty(Pair.Value.Path)
                        ? Tools.LoadModSprite(Pair.Value.Name)
                        : Tools.LoadModSpriteForPath(Pair.Value.Path, Pair.Value.Name);
                    if (Value != null) Sprites[Pair.Key] = Value;
                }
                if (Sprites.Count == 0) return;

                HashSet<string> Used = new(StringComparer.OrdinalIgnoreCase);
                List<string> Seen = [];
                int FrameCount = 0;
                int SimpleCount = 0;
                int RendererCount = 0;

                if (SpriteDebug)
                {
                    foreach (SpriteRenderer Renderer in Prefab.GetComponentsInChildren<SpriteRenderer>(true))
                    {
                        if (Renderer == null) continue;
                        ToolBoxLog.Weapon(
                            $"[ModWeapon]{Name} renderer {PathOf(Renderer.transform)} sprite={(Renderer.sprite != null ? Renderer.sprite.name : "null")} " +
                            $"enabled={Renderer.enabled} active={Renderer.gameObject.activeInHierarchy} sort={Renderer.sortingLayerName}/{Renderer.sortingOrder} " +
                            $"mat={(Renderer.sharedMaterial != null ? Renderer.sharedMaterial.name : "null")}");
                    }
                }
                Dictionary<AnimationSet, AnimationSet> Cache = [];
                foreach (Animator2D_Basic Animator in Prefab.GetComponentsInChildren<Animator2D_Basic>(true))
                {
                    if (Animator == null || Animator.currentSet == null) continue;

                    AnimationSet Original = Animator.currentSet;
                    if (!Cache.TryGetValue(Original, out AnimationSet? Set) || Set == null)
                    {
                        Set = Object.Instantiate(Original);
                        foreach (AnimationSet.StateInfo State in Set.sprites)
                        {
                            if (State?.timeline == null) continue;
                            foreach (AnimationSet.StateInfo.SpriteKeyFrame Frame in State.timeline)
                            {
                                if (Frame?.sprite == null) continue;
                                if (SpriteDebug && Seen.Count < 80 && !Seen.Contains(Frame.sprite.name)) Seen.Add(Frame.sprite.name);
                                if (!Sprites.TryGetValue(Frame.sprite.name, out Sprite? Replacement) || Replacement == null) continue;

                                Used.Add(Frame.sprite.name);
                                Frame.sprite = FixPivot(Frame.sprite, Replacement);
                                FrameCount++;
                            }
                        }
                        Cache[Original] = Set;
                    }

                    Animator.currentSet = Set;
                    if (Animator.IsReady && AnimatorManager.Instance != null) Animator.Initialize(Set);
                }

                foreach (SimpleAnimator2D Animator in Prefab.GetComponentsInChildren<SimpleAnimator2D>(true))
                {
                    if (Animator == null) continue;
                    SimpleCount += ReplaceSpriteArray(Animator.sprites, Sprites, Used);
                }
                foreach (SimpleAnimator2D_FX Animator in Prefab.GetComponentsInChildren<SimpleAnimator2D_FX>(true))
                {
                    if (Animator == null) continue;
                    SimpleCount += ReplaceSpriteArray(Animator.sprites, Sprites, Used);
                }

                foreach (SpriteRenderer Renderer in Prefab.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (Renderer == null || Renderer.sprite == null) continue;
                    if (SpriteDebug && Seen.Count < 80 && !Seen.Contains(Renderer.sprite.name)) Seen.Add(Renderer.sprite.name);
                    if (!Sprites.TryGetValue(Renderer.sprite.name, out Sprite? Replacement) || Replacement == null) continue;

                    Used.Add(Renderer.sprite.name);
                    Renderer.sprite = FixPivot(Renderer.sprite, Replacement);
                    RendererCount++;
                }

                if (SpriteDebug)
                {
                    List<string> Missed = [];
                    foreach (string Key in Map.Keys)
                    {
                        if (!Used.Contains(Key)) Missed.Add(Key);
                    }

                    ToolBoxLog.Weapon($"[ModWeapon]{Name} 换皮: AnimationSet {FrameCount} 帧, SimpleAnimator {SimpleCount} 帧, SpriteRenderer {RendererCount} 个" +
                        (Missed.Count > 0 ? $"; 未命中: {string.Join(", ", Missed)}" : ""));

                    if (Missed.Count > 0 && Seen.Count > 0)
                    {
                        List<string> Unmapped = [];
                        foreach (string SeenName in Seen)
                        {
                            if (!Sprites.ContainsKey(SeenName) && !Unmapped.Contains(SeenName)) Unmapped.Add(SeenName);
                        }
                        if (Unmapped.Count > 0)
                            ToolBoxLog.Weapon($"[ModWeapon]{Name} prefab 上未映射的 sprite 名: {string.Join(", ", Unmapped)}");
                    }

                    if (FrameCount + SimpleCount + RendererCount == 0)
                        ToolBoxLog.Weapon($"[ModWeapon]{Name} 换皮没命中任何映射；prefab 上见到的 sprite 名: {string.Join(", ", Seen)}");
                }
                else if (FrameCount + SimpleCount + RendererCount == 0)
                {
                    ToolBoxRuntime.LogError($"[ModWeapon]{Name} 换皮没有命中任何 sprite（检查 SetSprite 的原名）");
                }
            }

            private int ReplaceSpriteArray(Sprite[] Sprites, Dictionary<string, Sprite> Map, HashSet<string> Used)
            {
                int Count = 0;
                if (Sprites == null) return 0;

                for (int i = 0; i < Sprites.Length; i++)
                {
                    Sprite? Original = Sprites[i];
                    if (Original == null) continue;
                    if (!Map.TryGetValue(Original.name, out Sprite? Replacement) || Replacement == null) continue;

                    Used.Add(Original.name);
                    Sprites[i] = FixPivot(Original, Replacement);
                    Count++;
                }
                return Count;
            }
        }
    }
}
