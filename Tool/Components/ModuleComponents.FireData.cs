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
        /// <summary>
        /// 模组攻击数据构造器：复制原版 NewWeaponFireData，修改伤害/元素/位移/刀光/多段命中后
        /// 可直接塞进 ModWeapon 的攻击下标。支持延迟获取模板，避免数据库未就绪。
        /// </summary>
        public class ModFireData
        {
            private readonly Func<NewWeaponFireData?> TemplateGetter;
            private readonly List<Action<NewWeaponFireData>> Builders = [];
            private readonly Dictionary<string, (string Name, string Path)> SwingSpriteMap = [];
            private readonly List<string> SwingSpriteFolders = [];
            private readonly HashSet<string> ExtendFrameFolders = new(StringComparer.OrdinalIgnoreCase);
            private readonly Dictionary<(Sprite Origin, Sprite Replacement), Sprite> SwingPivotCache = [];
            private static readonly List<GameObject> SwingFxPrefabs = [];//所有创建过的刀光 FX，跨 GameDataLoader 生命周期保留
            private static int SwingFxCounter;
            /// <summary>是否输出刀光换皮命中日志。</summary>
            public bool SwingSpriteDebug = false;
            /// <summary>刀光整体缩放。</summary>
            public float SwingScale = 1f;
            private NewWeaponFireData? _data;

            /// <summary>创建后的攻击数据；首次访问时克隆模板并执行所有 builder。</summary>
            public NewWeaponFireData Data
            {
                get
                {
                    if (_data == null) _data = Create();
                    return _data;
                }
            }

            /// <summary>直接复制一个已有攻击数据。</summary>
            public ModFireData(NewWeaponFireData Source)
            {
                NewWeaponFireData Captured = Source;
                TemplateGetter = () => Captured;
            }

            private ModFireData(Func<NewWeaponFireData?> SourceGetter)
            {
                TemplateGetter = SourceGetter;
            }

            /// <summary>以某把武器的普通攻击为模板。</summary>
            public static ModFireData Basic(int WeaponId, int Index = 0)
            {
                return new ModFireData(() => GetAt(GetWeapon(WeaponId)?.basicComboAttacks, Index));
            }

            /// <summary>以某把武器的冲刺攻击为模板。</summary>
            public static ModFireData Dash(int WeaponId, int Index = 0)
            {
                return new ModFireData(() => GetAt(GetWeapon(WeaponId)?.dashAttacks, Index));
            }

            /// <summary>以某把武器的特殊攻击为模板。</summary>
            public static ModFireData Special(int WeaponId, int Index = 0)
            {
                return new ModFireData(() => GetAt(GetWeapon(WeaponId)?.specialAttacks, Index));
            }

            /// <summary>以剑盾武器的海獭突袭攻击为模板。</summary>
            public static ModFireData HaetaeStrike(int WeaponId)
            {
                return new ModFireData(() => (GetWeapon(WeaponId) as WeaponSimple_SwordAndShield)?.haetaeStrikeAttackFireData);
            }

            /// <summary>以太刀的拔刀攻击为模板。</summary>
            public static ModFireData QuickDraw(int WeaponId)
            {
                return new ModFireData(() => (GetWeapon(WeaponId) as WeaponSimple_Katana)?.quickDrawFireData);
            }

            /// <summary>以太刀的大拔刀攻击为模板。</summary>
            public static ModFireData GreatDraw(int WeaponId)
            {
                return new ModFireData(() => (GetWeapon(WeaponId) as WeaponSimple_Katana)?.greatDrawFireData);
            }

            /// <summary>以棍类武器的第二段特殊攻击为模板，可指定强化版本。</summary>
            public static ModFireData SecondSpecial(int WeaponId, bool Enhanced = false)
            {
                return new ModFireData(() =>
                {
                    WeaponSimple_QuartterStaff? Staff = GetWeapon(WeaponId) as WeaponSimple_QuartterStaff;
                    return Enhanced ? Staff?.secondSpecialAttackEnhancedFireData : Staff?.secondSpecialAttackFireData;
                });
            }

            /// <summary>以匕首的 BladeZone 冲刺攻击为模板。</summary>
            public static ModFireData BladeZone(int WeaponId)
            {
                return new ModFireData(() => (GetWeapon(WeaponId) as WeaponSimple_Dagger)?.dashAttackFireData_BladeZone);
            }

            private static WeaponSimple? GetWeapon(int WeaponId)
            {
                WeaponEntity? Entity = WeaponDatabase.FindWeaponById(WeaponId);
                if (Entity == null || Entity.mainWeaponPrefab == null) return null;
                return Entity.mainWeaponPrefab.GetComponent<WeaponSimple>();
            }

            private static NewWeaponFireData? GetAt(NewWeaponFireData[]? Source, int Index)
            {
                if (Source == null || Index < 0 || Index >= Source.Length) return null;
                return Source[Index];
            }

            private NewWeaponFireData Create()
            {
                NewWeaponFireData? Source = TemplateGetter();
                if (Source == null)
                {
                    ToolBoxRuntime.LogError("[ModFireData] 模板为空，检查武器 ID / 下标 / 加载顺序");
                    return null!;
                }

                NewWeaponFireData Result = Object.Instantiate(Source);
                foreach (Action<NewWeaponFireData> Build in Builders) Build(Result);
                ApplySwingFx(Result);
                return Result;
            }

            /// <summary>添加对 NewWeaponFireData 的自定义修改回调。</summary>
            public ModFireData CustomSet(Action<NewWeaponFireData> Set)
            {
                Builders.Add(Set);
                return this;
            }

            /// <summary>设置伤害倍率。</summary>
            public ModFireData SetDamage(float Multiplier)
            {
                Builders.Add(Data => Data.damageMultiplier = Multiplier);
                return this;
            }

            /// <summary>设置每点已消耗 MP 追加的伤害。</summary>
            public ModFireData SetDamagePerMP(int Value)
            {
                Builders.Add(Data => Data.addDamagePerUsedMP = Value);
                return this;
            }

            /// <summary>设置硬直/失衡等级。</summary>
            public ModFireData SetStagger(int Level)
            {
                Builders.Add(Data => Data.staggeringLevel = Level);
                return this;
            }

            /// <summary>设置击退/外力强度。</summary>
            public ModFireData SetForce(float Power)
            {
                Builders.Add(Data => Data.externalForcePower = Power);
                return this;
            }

            /// <summary>设置刀光/挥砍识别 ID。</summary>
            public ModFireData SetSwingID(string Id)
            {
                Builders.Add(Data => Data.swingID = Id);
                return this;
            }

            /// <summary>设置伤害元素类型（可作为风等扩展元素）。</summary>
            public ModFireData SetElement(EDamageElementalType Element)
            {
                Builders.Add(Data => Data.damageElementalType = Element);
                return this;
            }

            /// <summary>设置关联属性公式，并让元素类型跟随该公式结果。</summary>
            public ModFireData SetRelatedStat(string Formula)
            {
                Builders.Add(Data =>
                {
                    Data.relatedStatFormula = Formula;
                    Data.useElementalTypeFromRelatedStatFormula = true;
                });
                return this;
            }

            /// <summary>设置攻击位移速度和持续时间。</summary>
            public ModFireData SetDash(float Speed, float Time = -1f)
            {
                Builders.Add(Data =>
                {
                    Data.attackDashSpeed = Speed;
                    if (Time >= 0f) Data.attackDashTime = Time;
                });
                return this;
            }

            /// <summary>标记/取消最后一段连击。</summary>
            public ModFireData SetFinalCombo(bool Final = true)
            {
                Builders.Add(Data => Data.forceFinalCombo = Final);
                return this;
            }

            /// <summary>直接指定刀光/挥砍 FX prefab。</summary>
            public ModFireData SetSwingFx(GameObject Fx)
            {
                Builders.Add(Data => Data.swingFxPrefab = Fx);
                return this;
            }

            /// <summary>
            /// 换刀光（swingFxPrefab）里的某个 sprite：original 是原 FX 的 sprite 名，modName 是内嵌 PNG 名。
            /// 会在 Data 创建时克隆 FX prefab、替换帧、并注册进 SpriteFx.Pool。
            /// </summary>
            public ModFireData SetSwingSprite(string original, string modName, string path = "EffectFx")
            {
                SwingSpriteMap[original] = (modName, path);
                return this;
            }

            /// <summary>
            /// 自动把 Sprites/&lt;Path&gt;/ 下所有 PNG 按“文件名 = 原 FX sprite 名”加入刀光换皮表。
            /// 例：SetSwingSpriteFolder("EffectFx.WindSlash")
            /// </summary>
            public ModFireData SetSwingSpriteFolder(string Path)
            {
                if (!string.IsNullOrEmpty(Path)) SwingSpriteFolders.Add(Path);
                return this;
            }

            /// <summary>
            /// 换皮时如果文件夹里的图比原 FX 的帧多，会把多出来的图按文件名数字顺序追加到动画末尾。
            /// 例：原 FX 8 帧 Tornado01~08，文件夹有 Tornado01~10 → 动画变成 10 帧。
            /// </summary>
            public ModFireData SetSwingSpriteFolder(string Path, bool extendFrames)
            {
                SetSwingSpriteFolder(Path);
                if (extendFrames && !string.IsNullOrEmpty(Path)) ExtendFrameFolders.Add(Path);
                return this;
            }

            /// <summary>
            /// 换 BladeZone 投射物上 bladeZoneFxPrefab / bladeZoneFxSlashHitPrefab 的贴图：
            /// 按“文件名 = 原 FX sprite 名”从 Sprites/&lt;Path&gt;/ 取图。
            /// 会克隆 projectilePrefab 和 FX prefab，不影响共用同一套原版资源的武器。
            /// </summary>
            public ModFireData SetBladeZoneFxSprites(string Path)
            {
                Builders.Add(Data =>
                {
                    if (Data is not NewWeaponFireData_SpecialProjectile FireData || FireData.projectilePrefab == null)
                    {
                        ToolBoxRuntime.LogError("[ModFireData] SetBladeZoneFxSprites 需要 NewWeaponFireData_SpecialProjectile");
                        return;
                    }

                    Dictionary<string, Sprite> Sprites = LoadFxSpriteFolder(Path);
                    if (Sprites.Count == 0)
                    {
                        ToolBoxRuntime.LogError($"[ModFireData] BladeZone 换皮没有加载到任何贴图: {Path}");
                        return;
                    }

                    // 克隆投射物 prefab，避免改到原版无光之刃共用的资源
                    GameObject Source = FireData.projectilePrefab;
                    bool SourceActive = Source.activeSelf;
                    GameObject Projectile;
                    try
                    {
                        if (SourceActive) Source.SetActive(false);
                        Projectile = Object.Instantiate(Source);
                    }
                    finally
                    {
                        if (SourceActive) Source.SetActive(true);
                    }

                    SwingFxCounter++;
                    Projectile.name = "ModBladeZoneProjectile_" + SwingFxCounter;
                    Projectile.SetActive(false);
                    Object.DontDestroyOnLoad(Projectile);
                    Projectile.AddComponent<ModSpawnTemplate>();

                    SpecialProjectile_BladeZone? Zone = Projectile.GetComponent<SpecialProjectile_BladeZone>();
                    if (Zone == null)
                    {
                        ToolBoxRuntime.LogError($"[ModFireData] {Source.name} 上没有 SpecialProjectile_BladeZone");
                        Object.Destroy(Projectile);
                        return;
                    }

                    GameObject? ZoneFx = CloneFxWithSprites(Zone.bladeZoneFxPrefab, Sprites, "BladeZoneFx");
                    if (ZoneFx != null) Zone.bladeZoneFxPrefab = ZoneFx;

                    GameObject? HitFx = CloneFxWithSprites(Zone.bladeZoneFxSlashHitPrefab, Sprites, "BladeZoneSlashHitFx");
                    if (HitFx != null) Zone.bladeZoneFxSlashHitPrefab = HitFx;

                    FireData.projectilePrefab = Projectile;

                    // 换成模组自己的 assetId 并注册；否则客机会按原版 assetId 生成原版投射物（贴图也是原版）
                    NetworkIdentity? NetId = Projectile.GetComponent<NetworkIdentity>();
                    if (NetId != null) Object.DestroyImmediate(NetId);

                    uint AssetId = ToolBoxRuntime.NewAssetId();
                    ModAssetId? ModId = Projectile.GetComponent<ModAssetId>() ?? Projectile.AddComponent<ModAssetId>();
                    ModId.AssetId = AssetId;

                    ToolBoxRuntime.RegisterModPrefab(AssetId, Projectile);
                });
                return this;
            }

            /// <summary>
            /// 近战（NewWeaponFireData_MeleeAttack）专用换皮：按顺序把文件夹里的图替换到原 FX 帧上。
            /// originalPrefix 为空时匹配所有原帧；否则原帧名需以该前缀开头。
            /// extendFrames 为 true 时，多出来的图会追加到动画末尾；swingScale 缩放整个 FX prefab；
            /// collisionScale 缩放伤害体 MeleeCollision 的判定范围。
            /// 会同时处理 FireData 自己的 swingFxPrefab 和伤害体 MeleeCollision 的 swingFxPrefab。
            /// </summary>
            /// <summary>近战攻击专用换皮：按文件名替换刀光帧，并同步调整刀光和碰撞体的缩放。</summary>
            public ModFireData SetMeleeSwingSpriteFolder(string Path, string originalPrefix, bool extendFrames, float swingScale = 1f, float collisionScale = 1f)
            {
                return SetMeleeSwingSpriteFolder(Path, originalPrefix, extendFrames, new Vector2(swingScale, swingScale), new Vector2(collisionScale, collisionScale));
            }

            /// <summary>swingScale / collisionScale 支持宽高分别缩放（x = 宽，y = 高）。</summary>
            /// <summary>近战攻击换皮，刀光和碰撞体分别使用 Vector2 缩放。</summary>
            public ModFireData SetMeleeSwingSpriteFolder(string Path, string originalPrefix, bool extendFrames, Vector2 swingScale, Vector2 collisionScale)
            {
                Builders.Add(Data =>
                {
                    if (Data is not NewWeaponFireData_MeleeAttack Melee)
                    {
                        ToolBoxRuntime.LogError("[ModFireData] SetMeleeSwingSpriteFolder 只支持 NewWeaponFireData_MeleeAttack");
                        return;
                    }

                    List<Sprite> Ordered = LoadFxSpriteFolderOrdered(Path);
                    if (Ordered.Count == 0)
                    {
                        ToolBoxRuntime.LogError($"[ModFireData] 近战换皮没有加载到任何贴图: {Path}");
                        return;
                    }

                    bool Matched = false;

                    GameObject? OwnFx = ReskinFxByOrder(Melee.swingFxPrefab, Ordered, originalPrefix, extendFrames, swingScale);
                    if (OwnFx != null)
                    {
                        Melee.swingFxPrefab = OwnFx;
                        Matched = true;
                    }

                    if (Melee.projectilePrefab != null)
                    {
                        MeleeCollision? SourceCollision = Melee.projectilePrefab.GetComponent<MeleeCollision>();
                        bool FxMatch = SourceCollision != null && FxHasFramesWithPrefix(SourceCollision.swingFxPrefab, originalPrefix);
                        if (SourceCollision != null && (FxMatch || !IsOne(collisionScale)))
                        {
                            GameObject Projectile = CloneInactive(Melee.projectilePrefab);
                            SwingFxCounter++;
                            Projectile.name = "ModMeleeProjectile_" + SwingFxCounter;
                            Projectile.SetActive(false);
                            Object.DontDestroyOnLoad(Projectile);
                            Projectile.AddComponent<ModSpawnTemplate>();

                            MeleeCollision? Collision = Projectile.GetComponent<MeleeCollision>();
                            if (Collision != null)
                            {
                                if (FxMatch)
                                {
                                    GameObject? CollisionFx = ReskinFxByOrder(Collision.swingFxPrefab, Ordered, originalPrefix, extendFrames, swingScale);
                                    if (CollisionFx != null) Collision.swingFxPrefab = CollisionFx;
                                }
                                ScaleMeleeCollision(Collision, collisionScale);
                            }

                            Melee.projectilePrefab = Projectile;
                            RegisterModNetworkPrefab(Projectile);
                            Matched = true;
                        }
                    }

                    if (!Matched)
                    {
                        ToolBoxRuntime.LogError($"[ModFireData] 近战换皮没有命中任何帧（前缀 {originalPrefix}）");
                    }
                });
                return this;
            }

            /// <summary>
            /// 近战（NewWeaponFireData_MeleeAttack）：设置伤害体 MeleeCollision 的攻击次数和频率。
            /// multiHit = 总命中次数（1 = 单段）；hitInterval = 每段间隔（秒）；
            /// duration &lt; 0 时保留原持续时间，否则设为该值。
            /// 注意持续时间至少要 (multiHit - 1) * hitInterval，否则打不满。
            /// 建议放在 SetMeleeSwingSpriteFolder 之后调用，这样会复用已经克隆好的伤害体。
            /// </summary>
            /// <summary>把近战攻击改成多段命中；可指定每段间隔和总持续时间。</summary>
            public ModFireData SetMeleeMultiHit(int MultiHit, float HitInterval, float Duration = -1f)
            {
                Builders.Add(Data =>
                {
                    if (Data is not NewWeaponFireData_MeleeAttack Melee || Melee.projectilePrefab == null)
                    {
                        ToolBoxRuntime.LogError("[ModFireData] SetMeleeMultiHit 需要 NewWeaponFireData_MeleeAttack 且 projectilePrefab 不为空");
                        return;
                    }

                    GameObject Projectile = Melee.projectilePrefab;
                    MeleeCollision? Collision = Projectile.GetComponent<MeleeCollision>();
                    if (Collision == null)
                    {
                        ToolBoxRuntime.LogError("[ModFireData] SetMeleeMultiHit 伤害体上没有 MeleeCollision");
                        return;
                    }

                    // 还是原版 prefab 的话先克隆，避免改到共用资源
                    if (Projectile.GetComponent<ModAssetId>() == null)
                    {
                        Projectile = CloneInactive(Projectile);
                        SwingFxCounter++;
                        Projectile.name = "ModMeleeProjectile_" + SwingFxCounter;
                        Projectile.SetActive(false);
                        Object.DontDestroyOnLoad(Projectile);
                        Projectile.AddComponent<ModSpawnTemplate>();
                        RegisterModNetworkPrefab(Projectile);

                        Collision = Projectile.GetComponent<MeleeCollision>();
                        Melee.projectilePrefab = Projectile;
                    }

                    Collision.multiHit = Mathf.Max(1, MultiHit);
                    Collision.multiHitIntervalTimer.time = Mathf.Max(0.01f, HitInterval);
                    if (Duration >= 0f) Collision.durationTimer.time = Duration;

                    float Needed = (Collision.multiHit - 1) * Collision.multiHitIntervalTimer.time + 0.05f;
                    if (Collision.durationTimer.time < Needed)
                    {
                        ToolBoxRuntime.LogError($"[ModFireData] 持续时间 {Collision.durationTimer.time:0.##}s 不足以打满 {Collision.multiHit} 段（至少需要约 {Needed:0.##}s）");
                    }
                });
                return this;
            }

            /// <summary>开启/关闭刀光换皮命中日志。</summary>
            public ModFireData SetSwingSpriteDebug(bool Enable = true)
            {
                SwingSpriteDebug = Enable;
                return this;
            }

            /// <summary>
            /// 刀光整体大小倍率（相对原版 FX）。默认 1。
            /// </summary>
            /// <summary>设置刀光整体缩放。</summary>
            public ModFireData SetSwingScale(float Scale)
            {
                SwingScale = Scale <= 0f ? 1f : Scale;
                return this;
            }

            /// <summary>
            /// 是否让刀光跟随武器范围（WeaponRange）放大。默认跟随；固定大小传 false。
            /// </summary>
            /// <summary>是否让刀光大小随攻击范围一起缩放。</summary>
            public ModFireData SetSwingRangeScaling(bool Enable)
            {
                Builders.Add(Data => Data.relatedToMeleeAttackRangeBonus = Enable);
                return this;
            }

            /// <summary>设置命中停顿时间。</summary>
            public ModFireData SetHitStop(float Time)
            {
                Builders.Add(Data => Data.hitStopTime = Time);
                return this;
            }

            private void ApplySwingFx(NewWeaponFireData Data)
            {
                GameObject? SourceFx = Data.swingFxPrefab;
                if (SourceFx == null) return;

                bool NeedSprite = SwingSpriteMap.Count > 0 || SwingSpriteFolders.Count > 0;
                bool NeedScale = !Mathf.Approximately(SwingScale, 1f);
                if (!NeedSprite && !NeedScale) return;

                Dictionary<string, Sprite> Sprites = new(StringComparer.OrdinalIgnoreCase);
                List<List<Sprite>> ExtendSets = [];
                if (NeedSprite)
                {
                    foreach (KeyValuePair<string, (string Name, string Path)> Pair in SwingSpriteMap)
                    {
                        Sprite? Value = string.IsNullOrEmpty(Pair.Value.Path)
                            ? Tools.LoadModSprite(Pair.Value.Name)
                            : Tools.LoadModSpriteForPath(Pair.Value.Path, Pair.Value.Name);
                        if (Value != null) Sprites[Pair.Key] = Value;
                    }

                    if (SwingSpriteFolders.Count > 0)
                    {
                        // 资源来源由宿主登记，不再假设是 executing assembly。
                        foreach (string Folder in SwingSpriteFolders)
                        {
                            List<Sprite> FolderSprites = [];
                            foreach (string Name in ToolBoxRuntime.GetSpriteNamesInFolder(Folder))
                            {
                                Sprite? Value = Tools.LoadModSpriteForPath(Folder, Name);
                                if (Value == null) continue;

                                FolderSprites.Add(Value);
                                if (!Sprites.ContainsKey(Name)) Sprites[Name] = Value;
                            }

                            if (ExtendFrameFolders.Contains(Folder) && FolderSprites.Count > 0)
                            {
                                FolderSprites.Sort((A, B) => CompareSpriteNames(A.name, B.name));
                                ExtendSets.Add(FolderSprites);
                            }
                        }
                    }

                    if (Sprites.Count == 0)
                    {
                        ToolBoxRuntime.LogError("[ModFireData] 刀光换皮没有加载到任何贴图");
                        NeedSprite = false;
                    }
                }

                if (!NeedSprite && !NeedScale) return;

                bool SourceActive = SourceFx.activeSelf;
                GameObject Fx;
                try
                {
                    if (SourceActive) SourceFx.SetActive(false);
                    Fx = Object.Instantiate(SourceFx);
                }
                finally
                {
                    if (SourceActive) SourceFx.SetActive(true);
                }

                SwingFxCounter++;
                Fx.name = "ModSwingFx_" + SwingFxCounter;
                Fx.SetActive(false);
                Object.DontDestroyOnLoad(Fx);

                if (NeedScale) Fx.transform.localScale *= SwingScale;

                int FrameCount = 0;
                int SimpleCount = 0;
                int RendererCount = 0;

                if (NeedSprite)
                {
                    Dictionary<AnimationSet, AnimationSet> Cache = [];
                    foreach (Animator2D_Basic Animator in Fx.GetComponentsInChildren<Animator2D_Basic>(true))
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
                                    if (!Sprites.TryGetValue(Frame.sprite.name, out Sprite? Replacement) || Replacement == null) continue;

                                    Frame.sprite = FixSwingPivot(Frame.sprite, Replacement);
                                    FrameCount++;
                                }
                            }
                            Cache[Original] = Set;
                        }

                        Animator.currentSet = Set;
                        if (Animator.IsReady && AnimatorManager.Instance != null) Animator.Initialize(Set);
                    }

                    foreach (SimpleAnimator2D Animator in Fx.GetComponentsInChildren<SimpleAnimator2D>(true))
                    {
                        if (Animator == null) continue;
                        SimpleCount += ReplaceSwingArray(Animator.sprites, Sprites);
                    }
                    foreach (SimpleAnimator2D_FX Animator in Fx.GetComponentsInChildren<SimpleAnimator2D_FX>(true))
                    {
                        if (Animator == null) continue;
                        SimpleCount += ReplaceSwingArray(Animator.sprites, Sprites);
                    }

                    foreach (SpriteRenderer Renderer in Fx.GetComponentsInChildren<SpriteRenderer>(true))
                    {
                        if (Renderer == null || Renderer.sprite == null) continue;
                        if (!Sprites.TryGetValue(Renderer.sprite.name, out Sprite? Replacement) || Replacement == null) continue;

                        Renderer.sprite = FixSwingPivot(Renderer.sprite, Replacement);
                        RendererCount++;
                    }

                    if (SwingSpriteDebug || FrameCount + SimpleCount + RendererCount == 0)
                    {
                        List<string> Seen = CollectSwingSpriteNames(Fx);
                        if (SwingSpriteDebug)
                        {
                            ToolBoxLog.Weapon($"[ModFireData] 刀光换皮: AnimationSet {FrameCount} 帧, SimpleAnimator {SimpleCount} 帧, SpriteRenderer {RendererCount} 个; 看到的 sprite: {string.Join(", ", Seen)}");
                        }
                        if (FrameCount + SimpleCount + RendererCount == 0)
                        {
                            ToolBoxRuntime.LogError($"[ModFireData] 刀光换皮没有命中任何 sprite；看到的 sprite: {string.Join(", ", Seen)}");
                        }
                    }
                }

                if (ExtendSets.Count > 0)
                {
                    int Added = ExtendSwingFrames(Fx, ExtendSets);
                    if (SwingSpriteDebug && Added > 0)
                    {
                        ToolBoxLog.Weapon($"[ModFireData] 刀光追加帧: {Added} 帧");
                    }
                }

                if (SwingSpriteDebug)
                {
                    ToolBoxLog.Weapon($"[ModFireData] 刀光大小: x{SwingScale}, 跟随武器范围 {Data.relatedToMeleeAttackRangeBonus}");
                }

                Data.swingFxPrefab = Fx;
                RegisterSwingFx(Fx);
            }

            /// <summary>
            /// 把扩展文件夹里多出来的图按顺序追加到 FX 的动画末尾。
            /// 只处理“现有的帧全部来自这个文件夹”的动画，避免误伤同一 FX 里的其它贴图。
            /// </summary>
            private static int ExtendSwingFrames(GameObject Fx, List<List<Sprite>> ExtendSets)
            {
                int Added = 0;
                foreach (List<Sprite> Ordered in ExtendSets)
                {
                    HashSet<string> Names = new(Ordered.Select(Sprite => Sprite.name), StringComparer.OrdinalIgnoreCase);

                    foreach (SimpleAnimator2D Animator in Fx.GetComponentsInChildren<SimpleAnimator2D>(true))
                    {
                        if (Animator == null || Animator.sprites == null || Animator.sprites.Length == 0) continue;
                        if (!Animator.sprites.All(Sprite => Sprite != null && Names.Contains(Sprite.name))) continue;

                        List<Sprite> Extras = Ordered
                            .Where(Sprite => Animator.sprites.All(Own => Own == null || !string.Equals(Own.name, Sprite.name, StringComparison.OrdinalIgnoreCase)))
                            .ToList();
                        if (Extras.Count == 0) continue;

                        Animator.sprites = [.. Animator.sprites, .. Extras];
                        Added += Extras.Count;
                    }

                    foreach (SimpleAnimator2D_FX Animator in Fx.GetComponentsInChildren<SimpleAnimator2D_FX>(true))
                    {
                        if (Animator == null || Animator.sprites == null || Animator.sprites.Length == 0) continue;
                        if (!Animator.sprites.All(Sprite => Sprite != null && Names.Contains(Sprite.name))) continue;

                        List<Sprite> Extras = Ordered
                            .Where(Sprite => Animator.sprites.All(Own => Own == null || !string.Equals(Own.name, Sprite.name, StringComparison.OrdinalIgnoreCase)))
                            .ToList();
                        if (Extras.Count == 0) continue;

                        Animator.sprites = [.. Animator.sprites, .. Extras];
                        Added += Extras.Count;
                    }

                    foreach (Animator2D_Basic Animator in Fx.GetComponentsInChildren<Animator2D_Basic>(true))
                    {
                        AnimationSet? Set = Animator?.currentSet;
                        if (Set?.sprites == null) continue;

                        foreach (AnimationSet.StateInfo State in Set.sprites)
                        {
                            if (State?.timeline == null || State.timeline.Count == 0) continue;
                            if (!State.timeline.All(Frame => Frame?.sprite != null && Names.Contains(Frame.sprite.name))) continue;

                            List<Sprite> Extras = Ordered
                                .Where(Sprite => State.timeline.All(Frame => Frame?.sprite == null || !string.Equals(Frame.sprite.name, Sprite.name, StringComparison.OrdinalIgnoreCase)))
                                .ToList();
                            if (Extras.Count == 0) continue;

                            int MaxIdx = State.timeline.Max(Frame => Frame?.frameIdx ?? 0);
                            foreach (Sprite Extra in Extras)
                            {
                                MaxIdx += 1;
                                State.timeline.Add(new AnimationSet.StateInfo.SpriteKeyFrame { frameIdx = MaxIdx, sprite = Extra });
                                Added += 1;
                            }
                        }
                    }
                }
                return Added;
            }

            // 名字按“前缀 + 末尾数字”排序，Tornado2 排在 Tornado10 前面。
            private static int CompareSpriteNames(string A, string B)
            {
                int StartA = A.Length;
                while (StartA > 0 && char.IsDigit(A[StartA - 1])) StartA--;
                int StartB = B.Length;
                while (StartB > 0 && char.IsDigit(B[StartB - 1])) StartB--;

                int Prefix = string.Compare(A[..StartA], B[..StartB], StringComparison.OrdinalIgnoreCase);
                if (Prefix != 0) return Prefix;

                long NumA = 0;
                long NumB = 0;
                bool HasNumA = StartA < A.Length && long.TryParse(A[StartA..], out NumA);
                bool HasNumB = StartB < B.Length && long.TryParse(B[StartB..], out NumB);
                if (HasNumA && HasNumB) return NumA.CompareTo(NumB);
                return string.Compare(A, B, StringComparison.OrdinalIgnoreCase);
            }

            private static GameObject CloneInactive(GameObject Source)
            {
                bool Active = Source.activeSelf;
                try
                {
                    if (Active) Source.SetActive(false);
                    return Object.Instantiate(Source);
                }
                finally
                {
                    if (Active) Source.SetActive(true);
                }
            }

            private static void RegisterModNetworkPrefab(GameObject Prefab)
            {
                NetworkIdentity? NetId = Prefab.GetComponent<NetworkIdentity>();
                if (NetId != null) Object.DestroyImmediate(NetId);

                uint AssetId = ToolBoxRuntime.NewAssetId();
                ModAssetId? ModId = Prefab.GetComponent<ModAssetId>();
                if (ModId == null) ModId = Prefab.AddComponent<ModAssetId>();
                ModId.AssetId = AssetId;

                ToolBoxRuntime.RegisterModPrefab(AssetId, Prefab);
            }

            /// <summary>宽高都为 1 时视为不缩放。</summary>
            private static bool IsOne(Vector2 Scale) => Mathf.Approximately(Scale.x, 1f) && Mathf.Approximately(Scale.y, 1f);

            private static void ScaleMeleeCollision(MeleeCollision Collision, Vector2 Scale)
            {
                if (Collision == null || IsOne(Scale)) return;

                switch (Collision)
                {
                    case MeleeCollision_Circle_Distance Distance:
                        Distance.radius *= (Scale.x + Scale.y) * 0.5f;
                        if (!Mathf.Approximately(Scale.x, Scale.y))
                            ToolBoxRuntime.LogError("[ModFireData] 圆形判定不支持宽高分别缩放，取平均值");
                        break;
                    case MeleeCollision_Circle Circle:
                        Circle.radius *= (Scale.x + Scale.y) * 0.5f;
                        if (!Mathf.Approximately(Scale.x, Scale.y))
                            ToolBoxRuntime.LogError("[ModFireData] 圆形判定不支持宽高分别缩放，取平均值");
                        break;
                    case MeleeCollision_Rectangle Rectangle:
                        Rectangle.size = new Vector2(Rectangle.size.x * Scale.x, Rectangle.size.y * Scale.y);
                        Rectangle.offset = new Vector2(Rectangle.offset.x * Scale.x, Rectangle.offset.y * Scale.y);
                        break;
                    case MeleeCollision_Capsule Capsule:
                        Capsule.size = new Vector2(Capsule.size.x * Scale.x, Capsule.size.y * Scale.y);
                        Capsule.offset = new Vector2(Capsule.offset.x * Scale.x, Capsule.offset.y * Scale.y);
                        break;
                    default:
                        ToolBoxRuntime.LogError($"[ModFireData] 未支持的 MeleeCollision 类型，判定范围没有缩放：{Collision.GetType().Name}");
                        break;
                }
            }

            private static bool FxHasFramesWithPrefix(GameObject? Fx, string Prefix)
            {
                if (Fx == null) return false;
                if (string.IsNullOrEmpty(Prefix)) return true;

                foreach (SimpleAnimator2D Animator in Fx.GetComponentsInChildren<SimpleAnimator2D>(true))
                {
                    if (Animator != null && Animator.sprites != null && Animator.sprites.Any(Sprite => Sprite != null && Sprite.name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))) return true;
                }
                foreach (SimpleAnimator2D_FX Animator in Fx.GetComponentsInChildren<SimpleAnimator2D_FX>(true))
                {
                    if (Animator != null && Animator.sprites != null && Animator.sprites.Any(Sprite => Sprite != null && Sprite.name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))) return true;
                }
                foreach (Animator2D_Basic Animator in Fx.GetComponentsInChildren<Animator2D_Basic>(true))
                {
                    if (Animator?.currentSet?.sprites == null) continue;
                    foreach (AnimationSet.StateInfo State in Animator.currentSet.sprites)
                    {
                        if (State?.timeline != null && State.timeline.Any(Frame => Frame?.sprite != null && Frame.sprite.name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))) return true;
                    }
                }
                return false;
            }

            private static List<Sprite> LoadFxSpriteFolderOrdered(string Path)
            {
                List<Sprite> Result = [];
                if (string.IsNullOrEmpty(Path)) return Result;

                // 资源来源由宿主登记，不再假设是 executing assembly。
                foreach (string Name in ToolBoxRuntime.GetSpriteNamesInFolder(Path))
                {
                    Sprite? Value = Tools.LoadModSpriteForPath(Path, Name);
                    if (Value != null) Result.Add(Value);
                }
                Result.Sort((A, B) => CompareSpriteNames(A.name, B.name));
                return Result;
            }

            private GameObject? ReskinFxByOrder(GameObject? SourceFx, List<Sprite> Ordered, string Prefix, bool ExtendFrames, Vector2 Scale)
            {
                if (SourceFx == null || Ordered.Count == 0) return null;
                if (!FxHasFramesWithPrefix(SourceFx, Prefix)) return null;

                GameObject Fx = CloneInactive(SourceFx);
                SwingFxCounter++;
                Fx.name = "ModSwingFx_" + SwingFxCounter;
                Fx.SetActive(false);
                Object.DontDestroyOnLoad(Fx);

                if (!IsOne(Scale))
                {
                    Vector3 LocalScale = Fx.transform.localScale;
                    Fx.transform.localScale = new Vector3(LocalScale.x * Scale.x, LocalScale.y * Scale.y, LocalScale.z);
                }

                Dictionary<AnimationSet, AnimationSet> Cache = [];
                foreach (Animator2D_Basic Animator in Fx.GetComponentsInChildren<Animator2D_Basic>(true))
                {
                    if (Animator == null || Animator.currentSet == null) continue;

                    AnimationSet Original = Animator.currentSet;
                    if (!Cache.TryGetValue(Original, out AnimationSet? Set) || Set == null)
                    {
                        Set = Object.Instantiate(Original);
                        Cache[Original] = Set;
                    }

                    foreach (AnimationSet.StateInfo State in Set.sprites)
                    {
                        if (State?.timeline == null || State.timeline.Count == 0) continue;

                        List<AnimationSet.StateInfo.SpriteKeyFrame> Frames = State.timeline.OrderBy(Frame => Frame.frameIdx).ToList();
                        if (!Frames.All(Frame => Frame?.sprite != null && Frame.sprite.name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))) continue;

                        Sprite LastOrigin = Frames[^1].sprite;
                        int ReplaceCount = Math.Min(Frames.Count, Ordered.Count);
                        for (int i = 0; i < ReplaceCount; i++)
                        {
                            Frames[i].sprite = FixSwingPivot(Frames[i].sprite, Ordered[i]);
                        }

                        if (ExtendFrames && Ordered.Count > Frames.Count)
                        {
                            int MaxIdx = Frames.Max(Frame => Frame.frameIdx);
                            for (int i = Frames.Count; i < Ordered.Count; i++)
                            {
                                MaxIdx += 1;
                                State.timeline.Add(new AnimationSet.StateInfo.SpriteKeyFrame { frameIdx = MaxIdx, sprite = FixSwingPivot(LastOrigin, Ordered[i]) });
                            }
                        }
                    }

                    Animator.currentSet = Set;
                    if (Animator.IsReady && AnimatorManager.Instance != null) Animator.Initialize(Set);
                }

                foreach (SimpleAnimator2D Animator in Fx.GetComponentsInChildren<SimpleAnimator2D>(true))
                {
                    if (Animator == null || Animator.sprites == null || Animator.sprites.Length == 0) continue;
                    if (!Animator.sprites.All(Sprite => Sprite != null && Sprite.name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))) continue;
                    Animator.sprites = ReplaceSpritesByOrder(Animator.sprites, Ordered, ExtendFrames);
                }

                foreach (SimpleAnimator2D_FX Animator in Fx.GetComponentsInChildren<SimpleAnimator2D_FX>(true))
                {
                    if (Animator == null || Animator.sprites == null || Animator.sprites.Length == 0) continue;
                    if (!Animator.sprites.All(Sprite => Sprite != null && Sprite.name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))) continue;
                    Animator.sprites = ReplaceSpritesByOrder(Animator.sprites, Ordered, ExtendFrames);
                }

                RegisterSwingFx(Fx);
                return Fx;
            }

            private Sprite[] ReplaceSpritesByOrder(Sprite[] Original, List<Sprite> Ordered, bool ExtendFrames)
            {
                bool Extend = ExtendFrames && Ordered.Count > Original.Length;
                int Length = Extend ? Ordered.Count : Original.Length;
                Sprite[] Result = new Sprite[Length];

                for (int i = 0; i < Length; i++)
                {
                    if (i < Original.Length && i < Ordered.Count)
                        Result[i] = FixSwingPivot(Original[i], Ordered[i]);
                    else if (i < Original.Length)
                        Result[i] = Original[i];
                    else
                        Result[i] = FixSwingPivot(Original[^1], Ordered[i]);
                }
                return Result;
            }

            private static Dictionary<string, Sprite> LoadFxSpriteFolder(string Path)
            {
                Dictionary<string, Sprite> Sprites = new(StringComparer.OrdinalIgnoreCase);
                if (string.IsNullOrEmpty(Path)) return Sprites;

                // 资源来源由宿主登记，不再假设是 executing assembly。
                foreach (string Name in ToolBoxRuntime.GetSpriteNamesInFolder(Path))
                {
                    if (Sprites.ContainsKey(Name)) continue;

                    Sprite? Value = Tools.LoadModSpriteForPath(Path, Name);
                    if (Value != null) Sprites[Name] = Value;
                }
                return Sprites;
            }

            private GameObject? CloneFxWithSprites(GameObject? Source, Dictionary<string, Sprite> Sprites, string Label)
            {
                if (Source == null) return null;

                bool SourceActive = Source.activeSelf;
                GameObject Fx;
                try
                {
                    if (SourceActive) Source.SetActive(false);
                    Fx = Object.Instantiate(Source);
                }
                finally
                {
                    if (SourceActive) Source.SetActive(true);
                }

                SwingFxCounter++;
                Fx.name = $"Mod{Label}_{SwingFxCounter}";
                Fx.SetActive(false);
                Object.DontDestroyOnLoad(Fx);

                int FrameCount = 0;
                int SimpleCount = 0;
                int RendererCount = 0;

                Dictionary<AnimationSet, AnimationSet> Cache = [];
                foreach (Animator2D_Basic Animator in Fx.GetComponentsInChildren<Animator2D_Basic>(true))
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
                                if (!Sprites.TryGetValue(Frame.sprite.name, out Sprite? Replacement) || Replacement == null) continue;

                                Frame.sprite = FixSwingPivot(Frame.sprite, Replacement);
                                FrameCount++;
                            }
                        }
                        Cache[Original] = Set;
                    }

                    Animator.currentSet = Set;
                    if (Animator.IsReady && AnimatorManager.Instance != null) Animator.Initialize(Set);
                }

                foreach (SimpleAnimator2D Animator in Fx.GetComponentsInChildren<SimpleAnimator2D>(true))
                {
                    if (Animator != null) SimpleCount += ReplaceSwingArray(Animator.sprites, Sprites);
                }
                foreach (SimpleAnimator2D_FX Animator in Fx.GetComponentsInChildren<SimpleAnimator2D_FX>(true))
                {
                    if (Animator != null) SimpleCount += ReplaceSwingArray(Animator.sprites, Sprites);
                }

                foreach (SpriteRenderer Renderer in Fx.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (Renderer == null || Renderer.sprite == null) continue;
                    if (!Sprites.TryGetValue(Renderer.sprite.name, out Sprite? Replacement) || Replacement == null) continue;

                    Renderer.sprite = FixSwingPivot(Renderer.sprite, Replacement);
                    RendererCount++;
                }

                if (FrameCount + SimpleCount + RendererCount == 0)
                {
                    ToolBoxRuntime.LogError($"[ModFireData] {Label} 换皮没有命中任何 sprite；看到的 sprite: {string.Join(", ", CollectSwingSpriteNames(Fx))}");
                }

                RegisterSwingFx(Fx);
                return Fx;
            }

            private Sprite FixSwingPivot(Sprite Origin, Sprite Replacement)
            {
                if (SwingPivotCache.TryGetValue((Origin, Replacement), out Sprite? Cached) && Cached != null)
                    return Cached;

                Vector2 Pivot = new(
                    Origin.pivot.x / Origin.rect.width,
                    Origin.pivot.y / Origin.rect.height);
                Sprite Fixed = Sprite.Create(Replacement.texture, Replacement.rect, Pivot, Origin.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                Fixed.name = Replacement.name;
                SwingPivotCache[(Origin, Replacement)] = Fixed;
                return Fixed;
            }

            private int ReplaceSwingArray(Sprite[] Sprites, Dictionary<string, Sprite> Map)
            {
                int Count = 0;
                if (Sprites == null) return 0;

                for (int i = 0; i < Sprites.Length; i++)
                {
                    Sprite? Original = Sprites[i];
                    if (Original == null) continue;
                    if (!Map.TryGetValue(Original.name, out Sprite? Replacement) || Replacement == null) continue;

                    Sprites[i] = FixSwingPivot(Original, Replacement);
                    Count++;
                }
                return Count;
            }

            private static List<string> CollectSwingSpriteNames(GameObject Fx)
            {
                List<string> Names = [];

                void Add(Sprite? Sprite)
                {
                    if (Sprite == null || Names.Count >= 80) return;
                    if (!Names.Contains(Sprite.name)) Names.Add(Sprite.name);
                }

                foreach (Animator2D_Basic Animator in Fx.GetComponentsInChildren<Animator2D_Basic>(true))
                {
                    if (Animator == null || Animator.currentSet == null) continue;
                    foreach (AnimationSet.StateInfo State in Animator.currentSet.sprites)
                    {
                        if (State?.timeline == null) continue;
                        foreach (AnimationSet.StateInfo.SpriteKeyFrame Frame in State.timeline) Add(Frame?.sprite);
                    }
                }
                foreach (SimpleAnimator2D Animator in Fx.GetComponentsInChildren<SimpleAnimator2D>(true))
                {
                    if (Animator == null || Animator.sprites == null) continue;
                    foreach (Sprite Sprite in Animator.sprites) Add(Sprite);
                }
                foreach (SimpleAnimator2D_FX Animator in Fx.GetComponentsInChildren<SimpleAnimator2D_FX>(true))
                {
                    if (Animator == null || Animator.sprites == null) continue;
                    foreach (Sprite Sprite in Animator.sprites) Add(Sprite);
                }
                foreach (SpriteRenderer Renderer in Fx.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (Renderer == null) continue;
                    Add(Renderer.sprite);
                }
                return Names;
            }

            private static void RegisterSwingFx(GameObject Fx)
            {
                if (Fx == null) return;
                if (!SwingFxPrefabs.Contains(Fx)) SwingFxPrefabs.Add(Fx);//不管池子当前在不在，都要留底
                if (SpriteFx.Pool == null) return;
                TryRegisterSwingFx(Fx);
            }

            /// <summary>把所有创建过的刀光 FX 重新登记进当前 SpriteFx.Pool；进存档后由工具库自动调用。</summary>
            public static void RegisterAllFxToPool()
            {
                if (SpriteFx.Pool == null || SwingFxPrefabs.Count == 0) return;

                SwingFxPrefabs.RemoveAll(Fx => Fx == null);//源 FX 是 DontDestroyOnLoad 的，这里只清真正被销毁的
                foreach (GameObject Fx in SwingFxPrefabs) TryRegisterSwingFx(Fx);
            }

            private static void TryRegisterSwingFx(GameObject Fx)
            {
                if (Fx == null || SpriteFx.Pool == null) return;

                MethodInfo? MakePool = AccessTools.Method(typeof(ObjectPoolingFactory<SpriteFx>), "MakePool");
                FieldInfo? PooledField = AccessTools.Field(typeof(ObjectPoolingFactory<SpriteFx>), "pooledGameObjects");
                if (MakePool == null || PooledField == null) return;
                if (PooledField.GetValue(SpriteFx.Pool) is not Dictionary<GameObject, List<SpriteFx>> Pooled) return;
                if (Pooled.ContainsKey(Fx)) return;

                bool Active = Fx.activeSelf;
                Fx.SetActive(true);
                try
                {
                    MakePool.Invoke(SpriteFx.Pool, [null!, Fx]);
                }
                catch (Exception Ex)
                {
                    ToolBoxRuntime.LogError($"[ModFireData] 注册刀光 FX 到 SpriteFx.Pool 失败: {Fx.name} {Ex.Message}");
                }
                finally
                {
                    Fx.SetActive(Active);
                }
            }

            /// <summary>把创建后的攻击数据转成具体的 NewWeaponFireData 子类；类型不符时返回 null。</summary>
            public T As<T>() where T : NewWeaponFireData
            {
                return (T)Data;
            }
        }
    }
}
