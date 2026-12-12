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
        /// <summary>模组子弹构造器：复制原版子弹模板、替换贴图/尾迹/速度/伤害 ID 后登记为联机 prefab。</summary>
        public class ModBullet
        {
            /// <summary>所有创建过的模组子弹。</summary>
            public static readonly List<ModBullet> AllBullets = [];
            private static readonly Dictionary<string, Dictionary<string, Sprite>> SpriteMaps = new(StringComparer.OrdinalIgnoreCase);
            private static readonly HashSet<string> SpriteNames = new(StringComparer.OrdinalIgnoreCase);
            private static readonly List<GameObject> PendingPoolFx = [];
            private static int FxCounter = 0;
            private static FieldInfo? tPrefabsField = null;
            /// <summary>检查某个 sprite 名是否存在于任意模组子弹换皮表。</summary>
            public static bool HasSpriteName(string name)
            {
                return SpriteNames.Contains(name);
            }

            /// <summary>按换皮 key 取原版 sprite 名 → 模组 sprite 的表。</summary>
            public static bool TryGetSpriteMap(string key, out Dictionary<string, Sprite> map)
            {
                return SpriteMaps.TryGetValue(key, out map!);
            }

            /// <summary>查找某把武器上光箭类附加组件使用的子弹预制体。</summary>
            public static GameObject? FindLightArrowBulletPrefab(int WeaponId)
            {
                WeaponEntity? Entity = WeaponDatabase.FindWeaponById(WeaponId);
                WeaponSimple? Simple = Entity?.mainWeaponPrefab?.GetComponent<WeaponSimple>();
                if (Simple == null) return null;
                foreach (WeaponAddon Addon in Simple.addons)
                {
                    if (Addon is not WeaponAddonCrossbow_LightArrow Light) continue;
                    return Light.lightArrowFireData switch
                    {
                        NewWeaponFireData_Bullet BulletData => BulletData.bulletPrefab,
                        NewWeaponFireData_BulletSpread SpreadData => SpreadData.bulletPrefab,
                        NewWeaponFireData_BulletBurst BurstData => BurstData.bulletPrefab,
                        _ => null,
                    };
                }
                return null;
            }

            /// <summary>子弹名称，用于 prefab/资源名。</summary>
            public string Name;
            /// <summary>创建后的 Bullet 组件。</summary>
            public Bullet? BulletComp;
            /// <summary>是否输出贴图名探测日志。</summary>
            public bool SpriteDebug = false;
            private readonly Func<GameObject?> TemplateGetter;
            private readonly List<Action<GameObject>> Builders = [];
            private GameObject? _template;
            public GameObject Template => _template ??= Create();

            /// <summary>第一个可用的移动尾迹 FX，用于给没有尾迹的子弹补一个。</summary>
            public GameObject? FirstTailFx
            {
                get
                {
                    Bullet? Comp = Template.GetComponent<Bullet>();
                    if (Comp?.MoveModule == null) return null;
                    object Module = Comp.MoveModule;
                    foreach (FieldInfo Field in Module.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                    {
                        if (Field.FieldType == typeof(GameObject[]) &&
                            (Field.Name == "tailFxPrefabs" || Field.Name == "moveFxPrefabs"))
                        {
                            if (Field.GetValue(Module) is GameObject[] Prefabs)
                                foreach (GameObject Prefab in Prefabs)
                                    if (Prefab != null) return Prefab;
                        }
                        else if (Field.FieldType == typeof(GameObject) &&
                            (Field.Name == "tailFxPrefab" || Field.Name == "moveFxPrefab"))
                        {
                            if (Field.GetValue(Module) is GameObject Prefab && Prefab != null) return Prefab;
                        }
                    }
                    return null;
                }
            }

            /// <summary>用固定 prefab 作为复制模板。</summary>
            public ModBullet(string name, GameObject copyTarget)
                : this(name, () => copyTarget)
            {
            }
            /// <summary>用延迟获取函数作为复制模板；适合依赖其他数据库/组件延迟初始化的场景。</summary>
            public ModBullet(string name, Func<GameObject?> copyTargetGetter)
            {
                Name = name;
                TemplateGetter = copyTargetGetter;
            }

            private ModBullet Then(Action<GameObject> action)
            {
                if (_template != null) action(_template);
                else Builders.Add(action);
                return this;
            }

            private GameObject Create()
            {
                GameObject? Source = TemplateGetter();
                if (Source == null)
                {
                    ToolBoxRuntime.LogError($"[ModBullet]{Name} 创建失败：复制目标为空");
                    return new GameObject($"ModBullet_{Name}");
                }

                ModUnitAvatar.EnsureRigidbodyCache();
                GameObject Result = Object.Instantiate(Source);
                Result.name = $"ModBullet_{Name}";
                BulletComp = Result.GetComponent<Bullet>();
                if (BulletComp == null)
                    ToolBoxRuntime.LogError($"[ModBullet]{Name} 复制目标上没有 Bullet");

                TrailRenderer? Trail = BulletComp?.trailRenderer;
                Transform? TrailParent = Trail?.transform.parent;
                Vector3 TrailPos = Trail != null ? Trail.transform.localPosition : default;
                Quaternion TrailRot = Trail != null ? Trail.transform.localRotation : default;
                Vector3 TrailScale = Trail != null ? Trail.transform.localScale : default;

                Result.SetActive(false);
                Object.DontDestroyOnLoad(Result);
                _template = Result;

                if (Trail != null && BulletComp != null)
                {
                    Trail.transform.SetParent(TrailParent != null ? TrailParent : Result.transform, false);
                    Trail.transform.localPosition = TrailPos;
                    Trail.transform.localRotation = TrailRot;
                    Trail.transform.localScale = TrailScale;
                    BulletComp.trailRenderer = Trail;
                }

                if (SpriteDebug) DumpSpriteNames(Result, BulletComp);

                foreach (Action<GameObject> Build in Builders) Build(Result);

                NetworkIdentity? NetId = Result.GetComponent<NetworkIdentity>();
                if (NetId != null) Object.DestroyImmediate(NetId);

                uint AssetId = ToolBoxRuntime.NewAssetId();
                ModAssetId? ModId = Result.GetComponent<ModAssetId>();
                if (ModId == null) ModId = Result.AddComponent<ModAssetId>();
                ModId.AssetId = AssetId;

                if (Result.GetComponent<ModBulletTemplate>() == null)
                    Result.AddComponent<ModBulletTemplate>();

                ToolBoxRuntime.RegisterModPrefab(AssetId, Result);
                AllBullets.Add(this);
                TryRegisterToPool();
                // 模板可能是在游戏中途才懒加载创建的，新建的 FX 要立刻补登记进当前池子
                if (SpriteFx.Pool != null) RegisterPendingFxToPool();
                return Result;
            }

            /// <summary>开启/关闭子弹 sprite 名探测日志。</summary>
            public ModBullet SetSpriteDebug(bool Enable = true)
            {
                SpriteDebug = Enable;
                return this;
            }

            /// <summary>添加对子弹 prefab 的自定义修改回调。</summary>
            public ModBullet SetCustom(Action<GameObject> action)
            {
                return Then(action);
            }

            /// <summary>添加对 Bullet 组件的自定义修改回调。</summary>
            public ModBullet SetBullet(Action<Bullet> action)
            {
                return Then(T =>
                {
                    Bullet? Comp = T.GetComponent<Bullet>();
                    if (Comp != null) action(Comp);
                });
            }

            /// <summary>给子弹模板挂固定速度倍率；Bullet.OnSpawn 会把 speedScale 重置，所以用组件持续补回。</summary>
            public ModBullet SetSpeedScale(float scale)
            {
                return Then(T =>
                {
                    ModBulletSpeed Speed = T.GetComponent<ModBulletSpeed>();
                    if (Speed == null) Speed = T.AddComponent<ModBulletSpeed>();
                    Speed.Scale = scale;
                });
            }

            /// <summary>子弹发射后速度倍率从 Start 快速衰减到 End；用于“出膛快、随后变慢”的弹体。不要和 SetSpeedScale 同时用。</summary>
            public ModBullet SetSpeedScaleDecay(float Start, float End, float DecayTime)
            {
                return Then(T =>
                {
                    ModBulletSpeedDecay Decay = T.GetComponent<ModBulletSpeedDecay>();
                    if (Decay == null) Decay = T.AddComponent<ModBulletSpeedDecay>();
                    Decay.StartScale = Start;
                    Decay.EndScale = End;
                    Decay.DecayTime = DecayTime;
                });
            }

            /// <summary>子弹贴图是否跟随移动方向旋转（false = 保持预制体自身朝向）。</summary>
            public ModBullet SetLookAtDirection(bool Enable)
            {
                return Then(T =>
                {
                    Bullet? Comp = T.GetComponent<Bullet>();
                    if (Comp == null) return;
                    switch (Comp.MoveModule)
                    {
                        case BulletMoveModule_UniformVector2 Uniform:
                            Uniform.lookAtDirection = Enable;
                            break;
                        case BulletMoveModule_AccelerationVector3 Accel:
                            Accel.lookAtDirection = Enable;
                            break;
                        case BulletMoveModule_LightArrow Arrow:
                            Arrow.lookAtDirection = Enable;
                            break;
                    }
                });
            }

            /// <summary>打开并统一染色 TrailRenderer；模板没有时新建一条。</summary>
            public ModBullet SetTrailRendererColor(Color Color)
            {
                return Then(T =>
                {
                    if (T.GetComponentsInChildren<TrailRenderer>(true).Length == 0)
                    {
                        Bullet? Comp = T.GetComponent<Bullet>();
                        // 挂到 body 上，跟子弹贴图一样的视觉高度
                        Transform Parent = Comp?.TopdownActor?.body != null ? Comp.TopdownActor.body : T.transform;
                        GameObject TrailObject = new("ModTrail");
                        TrailObject.transform.SetParent(Parent, false);

                        TrailRenderer Trail = TrailObject.AddComponent<TrailRenderer>();
                        Shader? Shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                            ?? Shader.Find("Sprites/Default");
                        if (Shader != null) Trail.material = new Material(Shader);
                        Trail.time = 0.18f;
                        Trail.startWidth = 0.15f;
                        Trail.endWidth = 0f;
                        Trail.minVertexDistance = 0.05f;
                        Trail.numCapVertices = 2;
                        Trail.numCornerVertices = 2;
                        Trail.textureMode = LineTextureMode.Stretch;

                        SpriteRenderer? Renderer = Comp?.TopdownActor?.bodyRenderer
                            ?? T.GetComponentInChildren<SpriteRenderer>(true);
                        if (Renderer != null)
                        {
                            Trail.sortingLayerID = Renderer.sortingLayerID;
                            Trail.sortingOrder = Renderer.sortingOrder;
                        }
                    }

                    foreach (TrailRenderer Trail in T.GetComponentsInChildren<TrailRenderer>(true))
                    {
                        Gradient Fade = new();
                        Fade.SetKeys(
                            [new GradientColorKey(Color, 0f), new GradientColorKey(Color, 1f)],
                            [new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f)]);
                        Trail.colorGradient = Fade;
                        Trail.emitting = true;
                        Trail.enabled = true;
                    }
                });
            }

            /// <summary>设置该模板的伤害统计 ID；生成时由 Bullet.Initialize 后处理覆盖传入的 damageId。</summary>
            /// <summary>设置子弹伤害 ID；Bullet.Initialize 后会写入 Bullet.damageId。</summary>
            public ModBullet SetDamageId(string Id)
            {
                return Then(T =>
                {
                    ModBulletDamageId Marker = T.GetComponent<ModBulletDamageId>();
                    if (Marker == null) Marker = T.AddComponent<ModBulletDamageId>();
                    Marker.DamageId = Id;
                });
            }

            /// <summary>按“原版 sprite 名 = 模组 sprite 名”批量登记换皮。</summary>
            public ModBullet SetSpriteSet(string path, params string[] spriteNames)
            {
                return Then(T =>
                {
                    Dictionary<string, Sprite> Map = new(StringComparer.OrdinalIgnoreCase);
                    foreach (string SpriteName in spriteNames)
                    {
                        Sprite? Sprite = Tools.LoadModSpriteForPath(path, SpriteName);
                        if (Sprite != null) Map[SpriteName] = Sprite;
                    }
                    if (Map.Count == 0)
                    {
                        ToolBoxRuntime.LogError($"[ModBullet]{Name} 没有加载到任何贴图");
                        return;
                    }

                    ModSpriteMap Marker = T.GetComponent<ModSpriteMap>();
                    if (Marker == null) Marker = T.AddComponent<ModSpriteMap>();
                    Marker.Key = Name;
                    SpriteMaps[Name] = Map;
                    foreach (string Key in Map.Keys) SpriteNames.Add(Key);

                    List<string> Original = SpriteDebug ? CollectSpriteNames(T) : [];
                    int Replaced = ReplaceDirect(T, Map);
                    if (SpriteDebug)
                    {
                        List<string> Missed = [];
                        foreach (string Key in Map.Keys)
                            if (!Original.Contains(Key)) Missed.Add(Key);
                        ToolBoxRuntime.LogError($"[ModBullet]{Name} SetSpriteSet 命中 {Replaced} 个" +
                            (Missed.Count > 0 ? $"; 原版里没有这些名字: {string.Join(", ", Missed)}" : ""));
                    }
                });
            }

            /// <summary>按顺序直接替换子弹动画帧，不依赖模板原 sprite 名。</summary>
            /// <summary>把一组帧名当作动画帧替换到子弹贴图表。</summary>
            public ModBullet SetSpriteFrames(string path, params string[] spriteNames)
            {
                return Then(T =>
                {
                    List<Sprite> Frames = [];
                    foreach (string SpriteName in spriteNames)
                    {
                        Sprite? Frame = Tools.LoadModSpriteForPath(path, SpriteName);
                        if (Frame != null) Frames.Add(Frame);
                    }
                    if (Frames.Count == 0)
                    {
                        ToolBoxRuntime.LogError($"[ModBullet]{Name} 没有加载到子弹贴图");
                        return;
                    }
                    Sprite[] Array = Frames.ToArray();
                    if (ApplyDirectFrames(T, Array)) return;
                    if (!ApplyFallbackAnimator(T, Array))
                        ToolBoxRuntime.LogError($"[ModBullet]{Name} 未找到任何 SpriteRenderer，子弹贴图未替换");
                });
            }

            private static bool ApplyDirectFrames(GameObject Root, Sprite[] Frames)
            {
                bool Replaced = false;
                foreach (SimpleAnimator2D Anim in Root.GetComponentsInChildren<SimpleAnimator2D>(true)) { Anim.sprites = Frames; Replaced = true; }
                foreach (SimpleAnimator2D_FX Anim in Root.GetComponentsInChildren<SimpleAnimator2D_FX>(true)) { Anim.sprites = Frames; Replaced = true; }
                foreach (BulletSimpleAnimator Anim in Root.GetComponentsInChildren<BulletSimpleAnimator>(true)) { Anim.sprites = Frames; Replaced = true; }
                return Replaced;
            }

            private static bool ApplyFallbackAnimator(GameObject Root, Sprite[] Frames)
            {
                SpriteRenderer? Target = null;
                SpriteRenderer? First = null;
                foreach (SpriteRenderer Renderer in Root.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    First ??= Renderer;
                    if (Renderer.GetComponent<Animator2D_Basic>() != null)
                    {
                        Target = Renderer;
                        break;
                    }
                }
                Target ??= First;
                if (Target == null) return false;

                foreach (Animator2D_Basic Old in Root.GetComponentsInChildren<Animator2D_Basic>(true)) Old.enabled = false;
                BulletSimpleAnimator Anim = Target.GetComponent<BulletSimpleAnimator>();
                if (Anim == null) Anim = Target.gameObject.AddComponent<BulletSimpleAnimator>();
                Anim.sprites = Frames;
                Anim.spriteRenderer = Target;
                Anim.loop = true;
                Target.sprite = Frames[0];
                return true;
            }

            private static int ReplaceDirect(GameObject Root, Dictionary<string, Sprite> Map)
            {
                int Replaced = 0;
                void Replace(Sprite[] Sprites)
                {
                    for (int i = 0; i < Sprites.Length; i++)
                    {
                        Sprite? Orig = Sprites[i];
                        if (Orig != null && Map.TryGetValue(Orig.name, out Sprite? Repl))
                        {
                            Sprites[i] = Skin.FixPivot(Orig, Repl);
                            Replaced++;
                        }
                    }
                }
                foreach (SimpleAnimator2D Anim in Root.GetComponentsInChildren<SimpleAnimator2D>(true)) Replace(Anim.sprites);
                foreach (SimpleAnimator2D_FX Anim in Root.GetComponentsInChildren<SimpleAnimator2D_FX>(true)) Replace(Anim.sprites);
                foreach (BulletSimpleAnimator Anim in Root.GetComponentsInChildren<BulletSimpleAnimator>(true)) Replace(Anim.sprites);
                return Replaced;
            }

            /// <summary>替换子弹生成时的 Sprite FX 帧。</summary>
            public ModBullet SetCreateFxSprites(string path, params string[] spriteNames)
            {
                Dictionary<string, string> NameToFile = new(StringComparer.OrdinalIgnoreCase);
                foreach (string SpriteName in spriteNames) NameToFile[SpriteName] = SpriteName;
                return SetCreateFxSprites(path, NameToFile);
            }

            /// <summary>按“原版帧名 → 模组文件名”映射替换生成 FX。</summary>
            public ModBullet SetCreateFxSprites(string path, Dictionary<string, string> NameToFile)
            {
                return Then(T =>
                {
                    Bullet? Comp = T.GetComponent<Bullet>();
                    if (Comp != null && Comp.createFxPrefab != null)
                        Comp.createFxPrefab = CloneFxWithMap(Comp.createFxPrefab, path, NameToFile);
                });
            }

            /// <summary>直接替换命中成功 FX（attackSucceededFxPrefab）。传进来的 prefab 需要能进 SpriteFx.Pool，通常用下面带 Sprites 的重载更省事。</summary>
            /// <summary>直接指定攻击命中时生成的 FX prefab。</summary>
            public ModBullet SetAttackSucceededFx(GameObject Fx)
            {
                return Then(T =>
                {
                    Bullet? Comp = T.GetComponent<Bullet>();
                    if (Comp != null) Comp.attackSucceededFxPrefab = Fx;
                });
            }

            /// <summary>克隆命中成功 FX，并按传入顺序强制替换动画帧（不依赖原版 sprite 名）。</summary>
            /// <summary>用帧名替换攻击命中 FX 的贴图。</summary>
            public ModBullet SetAttackSucceededFxSprites(string path, params string[] spriteNames)
            {
                return SetAttackSucceededFxSpritesInternal(path, null, spriteNames);
            }

            /// <summary>命中成功 FX：模板没有现成 FX 时，先用 Fallback 提供的 FX 补一个再替换贴图。</summary>
            /// <summary>用帧名替换命中 FX；资源缺失时可回退到指定 prefab。</summary>
            public ModBullet SetAttackSucceededFxSprites(string path, Func<GameObject?> Fallback, params string[] spriteNames)
            {
                return SetAttackSucceededFxSpritesInternal(path, Fallback, spriteNames);
            }

            private ModBullet SetAttackSucceededFxSpritesInternal(string path, Func<GameObject?>? Fallback, string[] spriteNames)
            {
                return Then(T =>
                {
                    Bullet? Comp = T.GetComponent<Bullet>();
                    if (Comp == null) return;

                    List<Sprite> Frames = [];
                    foreach (string SpriteName in spriteNames)
                    {
                        Sprite? Frame = Tools.LoadModSpriteForPath(path, SpriteName);
                        if (Frame != null) Frames.Add(Frame);
                    }
                    if (Frames.Count == 0)
                    {
                        ToolBoxRuntime.LogError($"[ModBullet]{Name} FX 没有加载到任何贴图");
                        return;
                    }

                    GameObject? Source = Comp.attackSucceededFxPrefab;
                    if (Source == null)
                    {
                        Source = Fallback?.Invoke();
                        if (Source == null)
                        {
                            ToolBoxRuntime.LogError($"[ModBullet]{Name} 没有命中成功 FX（attackSucceededFxPrefab 为空）");
                            return;
                        }
                    }

                    GameObject Clone = CloneFx(Source);
                    Sprite[] FrameArray = Frames.ToArray();
                    bool Replaced = ApplyFramesToAnimationSets(Clone, FrameArray);
                    Replaced |= ApplyDirectFrames(Clone, FrameArray);
                    if (!Replaced)
                    {
                        ToolBoxRuntime.LogError($"[ModBullet]{Name} 命中 FX 上未找到可换帧的动画组件，贴图未替换");
                        Object.Destroy(Clone);
                        return;
                    }
                    Comp.attackSucceededFxPrefab = Clone;
                });
            }

            /// <summary>同上，但可以给同名原版 sprite 指定不同的替换文件（NameToFile: 原版 sprite 名 → 内嵌 PNG 名）。</summary>
            /// <summary>按“原版帧名 → 模组文件名”映射替换命中 FX。</summary>
            public ModBullet SetAttackSucceededFxSprites(string path, Dictionary<string, string> NameToFile)
            {
                return Then(T =>
                {
                    Bullet? Comp = T.GetComponent<Bullet>();
                    if (Comp != null && Comp.attackSucceededFxPrefab != null)
                        Comp.attackSucceededFxPrefab = CloneFxWithMap(Comp.attackSucceededFxPrefab, path, NameToFile);
                });
            }

            /// <summary>命中成功 FX 的旋转基准角与随机误差（度）。</summary>
            /// <summary>设置命中 FX 的随机角度偏移和误差范围。</summary>
            public ModBullet SetAttackSucceededFxAngle(float Offset, float Error = 20f)
            {
                return Then(T =>
                {
                    Bullet? Comp = T.GetComponent<Bullet>();
                    if (Comp == null) return;
                    Comp.attackSucceededFxAngleOffset = Offset;
                    Comp.attackSucceededFxAngleError = Error;
                });
            }

            /// <summary>替换子弹销毁 FX 的帧贴图。</summary>
            public ModBullet SetDestroyFxSprites(string path, params string[] spriteNames)
            {
                Dictionary<string, string> NameToFile = new(StringComparer.OrdinalIgnoreCase);
                foreach (string SpriteName in spriteNames) NameToFile[SpriteName] = SpriteName;
                return SetDestroyFxSprites(path, NameToFile);
            }

            /// <summary>按“原版帧名 → 模组文件名”映射替换销毁 FX。</summary>
            public ModBullet SetDestroyFxSprites(string path, Dictionary<string, string> NameToFile)
            {
                return Then(T =>
                {
                    Bullet? Comp = T.GetComponent<Bullet>();
                    if (Comp?.DestroyModule != null && Comp.DestroyModule.destroyFxPrefab != null)
                        Comp.DestroyModule.destroyFxPrefab = CloneFxWithMap(Comp.DestroyModule.destroyFxPrefab, path, NameToFile);
                });
            }

            /// <summary>替换子弹尾迹 FX 的帧贴图。</summary>
            public ModBullet SetTailFxSprites(string path, params string[] spriteNames)
            {
                return SetTailFxSpritesInternal(path, null, spriteNames);
            }

            /// <summary>移动尾迹 FX：模板没有现成尾迹时，先用 Fallback 提供的 FX 补一个再替换贴图。</summary>
            /// <summary>替换尾迹 FX，资源缺失时回退到指定 prefab。</summary>
            public ModBullet SetTailFxSprites(string path, Func<GameObject?> Fallback, params string[] spriteNames)
            {
                return SetTailFxSpritesInternal(path, Fallback, spriteNames);
            }

            /// <summary>按“原版帧名 → 模组文件名”映射替换尾迹 FX。</summary>
            public ModBullet SetTailFxSprites(string path, Dictionary<string, string> NameToFile)
            {
                return SetTailFxSpritesInternal(path, null, NameToFile);
            }

            /// <summary>替换尾迹 FX：按传入顺序强制替换帧（不依赖原版 sprite 名），模板没有尾迹时用 Fallback 补一个。</summary>
            public ModBullet SetTailFxFrames(string path, Func<GameObject?>? Fallback, params string[] spriteNames)
            {
                return Then(T =>
                {
                    Bullet? Comp = T.GetComponent<Bullet>();
                    if (Comp?.MoveModule == null) return;

                    List<Sprite> Frames = [];
                    foreach (string SpriteName in spriteNames)
                    {
                        Sprite? Frame = Tools.LoadModSpriteForPath(path, SpriteName);
                        if (Frame != null) Frames.Add(Frame);
                    }
                    if (Frames.Count == 0)
                    {
                        ToolBoxRuntime.LogError($"[ModBullet]{Name} 尾迹 FX 没有加载到任何贴图");
                        return;
                    }
                    Sprite[] FrameArray = Frames.ToArray();

                    object Module = Comp.MoveModule;
                    FieldInfo? Slot = null;
                    bool HasAny = false;
                    foreach (FieldInfo Field in Module.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                    {
                        bool IsArray = Field.FieldType == typeof(GameObject[]);
                        bool IsSingle = Field.FieldType == typeof(GameObject);
                        if (!(IsArray && (Field.Name == "tailFxPrefabs" || Field.Name == "moveFxPrefabs")) &&
                            !(IsSingle && (Field.Name == "tailFxPrefab" || Field.Name == "moveFxPrefab"))) continue;
                        Slot ??= Field;

                        if (IsArray && Field.GetValue(Module) is GameObject[] Prefabs)
                        {
                            for (int i = 0; i < Prefabs.Length; i++)
                            {
                                if (Prefabs[i] == null) continue;
                                HasAny = true;
                                Prefabs[i] = CloneFxByOrder(Prefabs[i], FrameArray);
                            }
                        }
                        else if (IsSingle && Field.GetValue(Module) is GameObject Prefab && Prefab != null)
                        {
                            HasAny = true;
                            Field.SetValue(Module, CloneFxByOrder(Prefab, FrameArray));
                        }
                    }

                    // 模板完全没有尾迹：用备用 FX 补一个
                    if (Slot == null || HasAny) return;
                    GameObject? Donor = Fallback?.Invoke();
                    if (Donor == null)
                    {
                        ToolBoxRuntime.LogError($"[ModBullet]{Name} 没有移动尾迹 FX，且备用 FX 为空");
                        return;
                    }
                    GameObject Clone = CloneFxByOrder(Donor, FrameArray);
                    Slot.SetValue(Module, Slot.FieldType == typeof(GameObject[]) ? new[] { Clone } : Clone);
                });
            }

            /// <summary>克隆尾迹 FX，并按顺序强制替换动画帧。</summary>
            private GameObject CloneFxByOrder(GameObject Source, Sprite[] Frames)
            {
                GameObject Clone = CloneFx(Source);
                bool Replaced = ApplyFramesToAnimationSets(Clone, Frames);
                Replaced |= ApplyDirectFrames(Clone, Frames);
                if (!Replaced)
                    ToolBoxRuntime.LogError($"[ModBullet]{Name} 尾迹 FX 上未找到可换帧的动画组件，贴图未替换");
                return Clone;
            }

            private ModBullet SetTailFxSpritesInternal(string path, Func<GameObject?>? Fallback, params string[] spriteNames)
            {
                Dictionary<string, string> NameToFile = new(StringComparer.OrdinalIgnoreCase);
                foreach (string SpriteName in spriteNames) NameToFile[SpriteName] = SpriteName;
                return SetTailFxSpritesInternal(path, Fallback, NameToFile);
            }

            private ModBullet SetTailFxSpritesInternal(string path, Func<GameObject?>? Fallback, Dictionary<string, string> NameToFile)
            {
                return Then(T =>
                {
                    Bullet? Comp = T.GetComponent<Bullet>();
                    if (Comp?.MoveModule == null) return;
                    object Module = Comp.MoveModule;
                    FieldInfo? Slot = null;
                    bool HasAny = false;
                    foreach (FieldInfo Field in Module.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                    {
                        bool IsArray = Field.FieldType == typeof(GameObject[]);
                        bool IsSingle = Field.FieldType == typeof(GameObject);
                        if (!(IsArray && (Field.Name == "tailFxPrefabs" || Field.Name == "moveFxPrefabs")) &&
                            !(IsSingle && (Field.Name == "tailFxPrefab" || Field.Name == "moveFxPrefab"))) continue;
                        Slot ??= Field;

                        if (IsArray && Field.GetValue(Module) is GameObject[] Prefabs)
                        {
                            for (int i = 0; i < Prefabs.Length; i++)
                            {
                                if (Prefabs[i] == null) continue;
                                HasAny = true;
                                Prefabs[i] = CloneFxWithMap(Prefabs[i], path, NameToFile);
                            }
                        }
                        else if (IsSingle && Field.GetValue(Module) is GameObject Prefab && Prefab != null)
                        {
                            HasAny = true;
                            Field.SetValue(Module, CloneFxWithMap(Prefab, path, NameToFile));
                        }
                    }

                    // 模板完全没有尾迹：用备用 FX 补一个
                    if (Slot == null || HasAny) return;
                    GameObject? Donor = Fallback?.Invoke();
                    if (Donor == null)
                    {
                        ToolBoxRuntime.LogError($"[ModBullet]{Name} 没有移动尾迹 FX，且备用 FX 为空");
                        return;
                    }
                    GameObject Clone = CloneFxWithMap(Donor, path, NameToFile);
                    Slot.SetValue(Module, Slot.FieldType == typeof(GameObject[]) ? new[] { Clone } : Clone);
                });
            }

            private GameObject CloneFxWithMap(GameObject Source, string path, string[] spriteNames)
            {
                Dictionary<string, string> NameToFile = new(StringComparer.OrdinalIgnoreCase);
                foreach (string SpriteName in spriteNames) NameToFile[SpriteName] = SpriteName;
                return CloneFxWithMap(Source, path, NameToFile);
            }

            private GameObject CloneFx(GameObject Source)
            {
                GameObject Clone = Object.Instantiate(Source);
                FxCounter++;
                Clone.name = $"ModFx_{Name}_{FxCounter}";
                Clone.SetActive(false);
                Object.DontDestroyOnLoad(Clone);
                PendingPoolFx.Add(Clone);
                return Clone;
            }

            /// <summary>按顺序强制替换 Animator2D_Basic（SpriteFx 命中特效常用）的 AnimationSet 帧。</summary>
            private static bool ApplyFramesToAnimationSets(GameObject Root, Sprite[] Frames)
            {
                bool Replaced = false;
                Dictionary<AnimationSet, AnimationSet> Cache = [];
                foreach (Animator2D_Basic Animator in Root.GetComponentsInChildren<Animator2D_Basic>(true))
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

                        List<AnimationSet.StateInfo.SpriteKeyFrame> Timeline = State.timeline.OrderBy(Frame => Frame.frameIdx).ToList();
                        int ReplaceCount = Mathf.Min(Timeline.Count, Frames.Length);
                        for (int i = 0; i < ReplaceCount; i++)
                        {
                            Timeline[i].sprite = Timeline[i].sprite != null
                                ? Skin.FixPivot(Timeline[i].sprite, Frames[i])
                                : Frames[i];
                        }

                        if (Frames.Length > Timeline.Count)
                        {
                            Sprite? LastOrigin = Timeline.Count > 0 ? Timeline[^1].sprite : null;
                            int MaxIdx = Timeline.Count > 0 ? Timeline.Max(Frame => Frame.frameIdx) : -1;
                            for (int i = Timeline.Count; i < Frames.Length; i++)
                            {
                                MaxIdx++;
                                State.timeline.Add(new AnimationSet.StateInfo.SpriteKeyFrame
                                {
                                    frameIdx = MaxIdx,
                                    sprite = LastOrigin != null ? Skin.FixPivot(LastOrigin, Frames[i]) : Frames[i]
                                });
                            }
                        }
                        Replaced = true;
                    }

                    Animator.currentSet = Set;
                    if (Animator.IsReady && AnimatorManager.Instance != null) Animator.Initialize(Set);
                }
                return Replaced;
            }

            private GameObject CloneFxWithMap(GameObject Source, string path, Dictionary<string, string> NameToFile)
            {
                Dictionary<string, Sprite> Map = new(StringComparer.OrdinalIgnoreCase);
                foreach (KeyValuePair<string, string> Pair in NameToFile)
                {
                    Sprite? Sprite = Tools.LoadModSpriteForPath(path, Pair.Value);
                    if (Sprite != null) Map[Pair.Key] = Sprite;
                }
                if (Map.Count == 0)
                {
                    ToolBoxRuntime.LogError($"[ModBullet]{Name} FX 没有加载到任何贴图");
                    return Source;
                }

                GameObject Clone = Object.Instantiate(Source);
                FxCounter++;
                Clone.name = $"ModFx_{Name}_{FxCounter}";
                Clone.SetActive(false);
                Object.DontDestroyOnLoad(Clone);

                ModSpriteMap Marker = Clone.GetComponent<ModSpriteMap>();
                if (Marker == null) Marker = Clone.AddComponent<ModSpriteMap>();
                string Key = $"{Name}_Fx{FxCounter}";
                Marker.Key = Key;
                SpriteMaps[Key] = Map;
                foreach (string SpriteName in Map.Keys) SpriteNames.Add(SpriteName);
                ReplaceDirect(Clone, Map);
                PendingPoolFx.Add(Clone);
                return Clone;
            }

            /// <summary>立即物化并返回 prefab。懒用法可以完全不调它，直接访问 Template。</summary>
            /// <summary>确保模板已创建并返回最终 GameObject。</summary>
            public GameObject EndCreate()
            {
                return Template;
            }

            /// <summary>把本子弹涉及的贴图/FX 立即补登记进当前 SpriteFx.Pool。</summary>
            public void TryRegisterToPool()
            {
                if (Bullet.Pool == null || _template == null) return;
                Bullet? Comp = _template.GetComponent<Bullet>();
                if (Comp == null) return;
                tPrefabsField ??= AccessTools.Field(typeof(ProjectileSpawner<Bullet>), "tPrefabsByName");
                if (tPrefabsField?.GetValue(Bullet.Pool) is Dictionary<string, Bullet> Dict)
                    Dict[_template.name] = Comp;
            }

            private void DumpSpriteNames(GameObject Root, Bullet? Comp)
            {
                List<string> Lines =
                [
                    $"[ModBullet]{Name} 可用贴图名（文件名）:"
                ];
                AppendSpriteNames(Lines, "Bullet", Root);
                if (Comp != null)
                {
                    AppendSpriteNames(Lines, "CreateFx", Comp.createFxPrefab);
                    AppendSpriteNames(Lines, "AttackSucceededFx", Comp.attackSucceededFxPrefab);
                    AppendSpriteNames(Lines, "TileHitFx", Comp.tileHitFxPrefab);
                    if (Comp.DestroyModule != null)
                        AppendSpriteNames(Lines, "DestroyFx", Comp.DestroyModule.destroyFxPrefab);
                    if (Comp.MoveModule != null)
                    {
                        object Module = Comp.MoveModule;
                        foreach (FieldInfo Field in Module.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                        {
                            if (Field.FieldType == typeof(GameObject[]) &&
                                (Field.Name == "tailFxPrefabs" || Field.Name == "moveFxPrefabs"))
                            {
                                if (Field.GetValue(Module) is GameObject[] Prefabs)
                                {
                                    for (int i = 0; i < Prefabs.Length; i++)
                                        AppendSpriteNames(Lines, $"{Field.Name}[{i}]", Prefabs[i]);
                                }
                            }
                            else if (Field.FieldType == typeof(GameObject) &&
                                (Field.Name == "tailFxPrefab" || Field.Name == "moveFxPrefab"))
                            {
                                if (Field.GetValue(Module) is GameObject Prefab)
                                    AppendSpriteNames(Lines, Field.Name, Prefab);
                            }
                        }
                    }
                }
                ToolBoxRuntime.LogError(string.Join("\n", Lines));
            }

            private static void AppendSpriteNames(List<string> Lines, string Label, GameObject? Root)
            {
                if (Root == null) return;
                List<string> Names = CollectSpriteNames(Root);
                Lines.Add($"{Label}: {(Names.Count > 0 ? string.Join(", ", Names) : "(无)")}");
            }

            private static List<string> CollectSpriteNames(GameObject Root)
            {
                List<string> Names = [];

                void Add(Sprite? Sprite)
                {
                    if (Sprite == null || Names.Count >= 80) return;
                    if (!Names.Contains(Sprite.name)) Names.Add(Sprite.name);
                }

                foreach (Animator2D_Basic Animator in Root.GetComponentsInChildren<Animator2D_Basic>(true))
                {
                    if (Animator == null || Animator.currentSet == null) continue;
                    foreach (AnimationSet.StateInfo State in Animator.currentSet.sprites)
                    {
                        if (State?.timeline == null) continue;
                        foreach (AnimationSet.StateInfo.SpriteKeyFrame Frame in State.timeline) Add(Frame?.sprite);
                    }
                }
                foreach (SimpleAnimator2D Animator in Root.GetComponentsInChildren<SimpleAnimator2D>(true))
                {
                    if (Animator == null || Animator.sprites == null) continue;
                    foreach (Sprite Sprite in Animator.sprites) Add(Sprite);
                }
                foreach (SimpleAnimator2D_FX Animator in Root.GetComponentsInChildren<SimpleAnimator2D_FX>(true))
                {
                    if (Animator == null || Animator.sprites == null) continue;
                    foreach (Sprite Sprite in Animator.sprites) Add(Sprite);
                }
                foreach (SpriteRenderer Renderer in Root.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (Renderer == null) continue;
                    Add(Renderer.sprite);
                }
                return Names;
            }

            /// <summary>把所有模组子弹的 FX 重新登记进当前池子；进存档后由工具库自动调用。</summary>
            public static void RegisterAllToPool()
            {
                foreach (ModBullet Data in AllBullets) Data.TryRegisterToPool();
                RegisterPendingFxToPool();
            }

            private static void RegisterPendingFxToPool()
            {
                if (SpriteFx.Pool == null || PendingPoolFx.Count == 0) return;
                MethodInfo? MakePool = AccessTools.Method(typeof(ObjectPoolingFactory<SpriteFx>), "MakePool");
                FieldInfo? PooledField = AccessTools.Field(typeof(ObjectPoolingFactory<SpriteFx>), "pooledGameObjects");
                if (MakePool == null || PooledField == null) return;

                foreach (GameObject Fx in PendingPoolFx)
                {
                    if (Fx == null) continue;
                    if (PooledField.GetValue(SpriteFx.Pool) is not Dictionary<GameObject, List<SpriteFx>> Pooled) continue;
                    if (Pooled.ContainsKey(Fx)) continue;

                    Fx.SetActive(true);
                    try
                    {
                        MakePool.Invoke(SpriteFx.Pool, [null!, Fx]);
                    }
                    catch (Exception ex)
                    {
                        ToolBoxRuntime.LogError($"[ModBullet] 注册 FX 到 SpriteFx.Pool 失败: {Fx.name} {ex.Message}");
                    }
                    Fx.SetActive(false);
                }
            }
        }
    }
}
