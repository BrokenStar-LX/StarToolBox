using HarmonyLib;
using Mirror;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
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
        /// <summary>模组 EffectHUD 构造器：克隆原版 HUD prefab，替换名称/描述/图标后注册。</summary>
        public class ModEffectHUD
        {
            /// <summary>HUD 名称，同时用于本地化 key（ModEffectHUD_{Name}）。</summary>
            public string Name;
            /// <summary>是否显示详细说明文本。</summary>
            public bool FlavorText;
            /// <summary>堆叠 HUD 是否显示数字文本。</summary>
            public bool UseNumText;
            public ModEffectHUD(string name, bool Text = false, bool flavor = false)
            {
                Name = name;
                FlavorText = flavor;
                UseNumText = Text;
            }
            /// <summary>把克隆出来的 HUD prefab 改成该 EffectHUD 的名称/描述/图标。</summary>
            public void SetEffectHUD(GameObject prefab)
            {
                UI_EffectHUD_Basic component = prefab.GetComponent<UI_EffectHUD_Basic>();
                component.effectName = new LocalizedString($"ModEffectHUD_{Name}");
                component.effectFlavorText = FlavorText ? Tools.GetModTooltip($"ModEffectHUD_{Name}_Effect") : new LocalizedString("");
                component.effectType = UI_EffectHUD_Basic.EEffectType.Condition;
                if (prefab.transform is RectTransform rectTransform)
                {
                    Image component2 = rectTransform.GetChild(1).GetComponent<Image>();
                    component2.sprite = Tools.LoadModSprite($"ModEffectHUD_{Name}");
                }
                if (component is UI_EffectHUD_Stack Stack && !UseNumText)
                {
                    Stack.stackText.text = "";
                }
            }

            /// <summary>创建 EffectHUDEntity；由工具库注册进 EffectHUDDatabase。</summary>
            public EffectHUDEntity EndCreate(GameObject prefab)
            {
                EffectHUDEntity HUD = ScriptableObject.CreateInstance<EffectHUDEntity>();
                HUD.name = "ModEffectHUD_" + Name;
                HUD.id = Name;
                HUD.hudPrefab = prefab;
                return HUD;
            }
        }

        /// <summary>模组减益构造器：创建 CharacterDebuff prefab，可复制原版减益的叠层 UI 和循环 FX 外观。</summary>
        public class ModCharacterDebuff
        {
            /// <summary>减益名称/ID，同时用于本地化 key。</summary>
            public string Name;
            /// <summary>叠层图标资源名。</summary>
            public string IconName;
            /// <summary>循环 FX 贴图资源名（EffectFx 目录）。</summary>
            public string FxName;
            /// <summary>叠层数字颜色。</summary>
            public Color TextColor;
            /// <summary>复制哪个原版减益的 UI/FX 外观；为空则不复制。</summary>
            public string VisualFrom = "";
            /// <summary>创建后的减益 GameObject。</summary>
            public GameObject? ThisDebuff = null;
            /// <summary>创建后的 CharacterDebuff 组件。</summary>
            public CharacterDebuff? Prefab = null;
            /// <summary>创建 prefab 时的自定义组件回调。</summary>
            public Action<GameObject>? SetDebuff = null;
            public ModCharacterDebuff(string name, string iconName, string fxName, Color color)
            {
                Name = name;
                IconName = iconName;
                FxName = fxName;
                TextColor = color;
            }
            /// <summary>指定复制外观的原版减益 ID。</summary>
            public ModCharacterDebuff SetVisual(string from)
            {
                VisualFrom = from;
                return this;
            }
            /// <summary>添加对减益 prefab 的自定义修改回调。</summary>
            public ModCharacterDebuff SetCustomDebuff(Action<GameObject> action)
            {
                SetDebuff = action;
                return this;
            }
            /// <summary>创建 prefab、复制外观并登记；TilesX 为循环 FX 贴图横向帧数。</summary>
            public ModCharacterDebuff EndCreate(int TilesX = 0)
            {
                GameObject ModPrefab = new($"ModCharacterDebuff_{Name}");
                Object.DontDestroyOnLoad(ModPrefab);
                SetDebuff?.Invoke(ModPrefab);
                CharacterDebuff? Debuff = ModPrefab.GetComponent<CharacterDebuff>();
                if (Debuff == null)
                {
                    ToolBoxRuntime.LogError($"[ModCharacterDebuff]创建失败：{Name} 没有添加 CharacterDebuff 组件");
                    return this;
                }
                Debuff.enabled = false;
                Debuff.defaultDuration = 10f;
                if (VisualFrom != "")
                {
                    CharacterDebuff? Orig = UnitDatabase.GetDebuff(VisualFrom);
                    if (Orig != null)
                    {
                        if (Orig.buffStackUIPrefab != null)
                        {
                            var StackUI = Object.Instantiate(Orig.buffStackUIPrefab);
                            StackUI.stackText.color = TextColor;
                            Sprite? IconSprite = Tools.LoadModSprite(IconName);
                            if (IconSprite != null)
                            {
                                foreach (Image Icon in StackUI.GetComponentsInChildren<Image>(true))
                                {
                                    if (Icon.gameObject != StackUI.gameObject) Icon.sprite = IconSprite;
                                }
                            }
                            Object.DontDestroyOnLoad(StackUI);
                            Debuff.buffStackUIPrefab = StackUI;
                        }
                        if (Orig.loopFxPrefab != null)
                        {
                            GameObject LoopFx = Object.Instantiate(Orig.loopFxPrefab);
                            Texture2D? Tex = Tools.LoadModSpriteForPath("EffectFx", FxName)?.texture;
                            if (Tex != null && TilesX > 0)
                            {
                                foreach (ParticleSystemRenderer Rend in LoopFx.GetComponentsInChildren<ParticleSystemRenderer>(true))
                                {
                                    Rend.material.mainTexture = Tex;
                                }
                                foreach (ParticleSystem PS in LoopFx.GetComponentsInChildren<ParticleSystem>(true))
                                {
                                    ParticleSystem.TextureSheetAnimationModule Sheet = PS.textureSheetAnimation;
                                    if (Sheet.enabled)
                                    {
                                        Sheet.numTilesX = TilesX;
                                        Sheet.numTilesY = 1;
                                    }
                                    ParticleSystem.EmissionModule Em = PS.emission;
                                    Em.rateOverTimeMultiplier *= 0.5f;
                                }
                            }
                            Object.DontDestroyOnLoad(LoopFx);
                            Debuff.loopFxPrefab = LoopFx;
                        }
                    }
                    else ToolBoxRuntime.LogError($"[ModCharacterDebuff]{Name} 找不到视觉来源减益：{VisualFrom}");
                }
                ModAssetId NetId = ModPrefab.AddComponent<ModAssetId>();
                NetId.AssetId = ToolBoxRuntime.NewAssetId();
                ToolBoxRuntime.RegisterModPrefab(NetId.AssetId, ModPrefab);
                ThisDebuff = ModPrefab;
                Prefab = Debuff;
                return this;
            }
        }

        /// <summary>
        /// 通用 Sprite FX 对象池：按 key 预创建 SpriteFx_Simple，Spawn 时复用，Despawn 时归还。
        /// 池子每次进存档会重建，工具库在 OnLocalizationReady 时自动重新登记已注册的条目。
        /// </summary>
        public static class ModFxPool
        {
            private class PoolEntry
            {
                public List<Sprite> Sprites = [];
                public float Fps;
                public bool Loop;
                public int Max;
                public string SortingLayer = "";
                public int SortingOrder;
                public readonly Queue<SpriteFx_Simple> Free = new();
                public readonly HashSet<SpriteFx_Simple> FreeSet = [];
                public readonly List<SpriteFx_Simple> All = [];
                public int Cursor;
            }
            private static readonly Dictionary<string, PoolEntry> Pools = [];

            /// <summary>用 EffectFx 目录的帧名注册一个 FX 池。</summary>
            public static void Register(string key, int prewarm, int max, float fps, bool loop, params string[] frameNames)
            {
                Register(key, prewarm, max, fps, loop, "", 0, frameNames);
            }

            /// <summary>sortingLayer/sortingOrder 用来把 FX 放到更高的排序层（游戏里 Background→Ground→Default→FX→UI）。留空则保持 Default/0。</summary>
            public static void Register(string key, int prewarm, int max, float fps, bool loop, string sortingLayer, int sortingOrder, params string[] frameNames)
            {
                RegisterFromPath(key, "EffectFx", prewarm, max, fps, loop, sortingLayer, sortingOrder, frameNames);
            }

            /// <summary>用指定资源子目录的帧名注册一个 FX 池。</summary>
            public static void RegisterFromPath(string key, string path, int prewarm, int max, float fps, bool loop, params string[] frameNames)
            {
                RegisterFromPath(key, path, prewarm, max, fps, loop, "", 0, frameNames);
            }

            public static void RegisterFromPath(string key, string path, int prewarm, int max, float fps, bool loop, string sortingLayer, int sortingOrder, params string[] frameNames)
            {
                if (Pools.ContainsKey(key)) return;

                var frames = new List<Sprite>();
                foreach (string name in frameNames)
                {
                    Sprite? sp = Tools.LoadModSpriteForPath(path, name);
                    if (sp != null) frames.Add(sp);
                }
                if (frames.Count == 0)
                {
                    ToolBoxRuntime.LogError($"[ModFxPool] {key} 没有可用帧");
                    return;
                }

                var entry = new PoolEntry
                {
                    Sprites = frames,
                    Fps = fps,
                    Loop = loop,
                    Max = Mathf.Max(1, max),
                    SortingLayer = sortingLayer,
                    SortingOrder = sortingOrder
                };
                Pools[key] = entry;

                for (int i = 0; i < Mathf.Min(prewarm, entry.Max); i++)
                {
                    SpriteFx_Simple fx = Create(entry);
                    Return(entry, fx);
                }
            }

            /// <summary>从池中取一个 FX 放到指定位置；池满时回收最旧的实例。</summary>
            public static SpriteFx_Simple? Spawn(string key, Vector3 pos)
            {
                if (!Pools.TryGetValue(key, out PoolEntry entry)) return null;

                SpriteFx_Simple fx;
                if (entry.Free.Count > 0)
                {
                    fx = entry.Free.Dequeue();
                    entry.FreeSet.Remove(fx);
                }
                else if (entry.All.Count < entry.Max)
                {
                    fx = Create(entry);
                }
                else
                {
                    SpriteFx_Simple victim = entry.All[entry.Cursor++ % entry.All.Count];
                    victim.Despawn();
                    if (entry.Free.Count == 0) return null;
                    fx = entry.Free.Dequeue();
                    entry.FreeSet.Remove(fx);
                }

                fx.transform.position = pos;
                fx.gameObject.SetActive(true);
                fx.simpleAnimator2D.animationTimer.SetTimer(0f);
                fx.OnSpawn();
                if (fx.TryGetComponent(out ModFxVisibility Vis) && Vis != null)
                {
                    Vis.BaseColor = Color.white;
                    Vis.SetVisibility(-1);
                }
                return fx;
            }

            /// <summary>ownerIndex：0 = 队友 FX，1 = 自己的 FX。透明度按多人可见度设置与 SetColor 的 alpha 相乘。</summary>
            public static SpriteFx_Simple? Spawn(string key, Vector3 pos, int ownerIndex)
            {
                SpriteFx_Simple? fx = Spawn(key, pos);
                if (fx != null && fx.TryGetComponent(out ModFxVisibility Vis) && Vis != null)
                    Vis.SetVisibility(ownerIndex);
                return fx;
            }

            /// <summary>归还 FX；会自动触发 onDespawned 并放回所属池。</summary>
            public static void Despawn(SpriteFx_Simple fx)
            {
                if (fx != null && fx.gameObject.activeSelf) fx.Despawn();
            }

            private static SpriteFx_Simple Create(PoolEntry entry)
            {
                GameObject go = new("ModFx");
                go.SetActive(false);
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                if (!string.IsNullOrEmpty(entry.SortingLayer))
                {
                    sr.sortingLayerName = entry.SortingLayer;
                    sr.sortingOrder = entry.SortingOrder;
                }
                var anim = go.AddComponent<SimpleAnimator2D_FX>();
                anim.renderers = [sr];
                anim.sprites = entry.Sprites.ToArray();
                anim.animationType = entry.Loop
                    ? SimpleAnimator2D_FX.EAnimationType.Loop
                    : SimpleAnimator2D_FX.EAnimationType.Once;
                anim.animationTimer = new Timer(1f / entry.Fps);
                anim.defaultMaterial = sr.sharedMaterial;

                var fx = go.AddComponent<SpriteFx_Simple>();
                fx.simpleAnimator2D = anim;
                fx.onDespawned += () => Return(entry, fx);
                go.AddComponent<ModFxVisibility>();
                entry.All.Add(fx);
                Object.DontDestroyOnLoad(go);
                return fx;
            }

            private static void Return(PoolEntry entry, SpriteFx_Simple fx)
            {
                if (entry.FreeSet.Add(fx))
                    entry.Free.Enqueue(fx);
            }
        }
    }

    /// <summary>
    /// ModFxVisibility 的底色同步：SpriteFx_Simple.SetColor 每次改色时记录基础色，
    /// 可见度调整时再乘 alpha。FX 池每次存档重建，用 ConditionalWeakTable 避免旧实例泄漏。
    /// </summary>
    [HarmonyPatch(typeof(SpriteFx_Simple))]
    internal static class SpriteFx_Simple_ModFxVisibilityPatch
    {
        private sealed class VisibilityHolder
        {
            public ModFxVisibility? Value;
            public bool Resolved;
        }

        private static readonly ConditionalWeakTable<SpriteFx_Simple, VisibilityHolder> VisibilityCache = new();

        [HarmonyPatch("SetColor")]
        [HarmonyPostfix]
        static void SetColor_Postfix(SpriteFx_Simple __instance, Color color)
        {
            if (__instance == null) return;

            VisibilityHolder Holder = VisibilityCache.GetOrCreateValue(__instance);
            if (!Holder.Resolved)
            {
                Holder.Value = __instance.GetComponent<ModFxVisibility>();
                Holder.Resolved = true;
            }
            Holder.Value?.SetBaseColor(color);
        }
    }
}
