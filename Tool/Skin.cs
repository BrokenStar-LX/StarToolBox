using HarmonyLib;
using System;
using System.Collections.Generic;
using UnityEngine;
using static StarToolBox.ModuleComponents;

namespace StarToolBox
{
    /// <summary>
    /// 通用贴图替换（皮肤）框架：内容模组通过 <see cref="Add"/> 注册替换规则，
    /// 这里用 Harmony 补丁挂在 Animator2D 的 SetSprite 上，按玩家状态决定是否换图。
    /// 具体皮肤规则（例如 SPMod 的太阳剑冰霜形态）属于内容，不放在工具库。
    /// </summary>
    [HarmonyPatch]
    public static class Skin
    {
        private static readonly List<SpriteReplaceData> SkinList = [];
        private static readonly Dictionary<string, SpriteReplaceData> SpriteToSkin = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<(Sprite Origin, Sprite Replacement), Sprite> PivotFixed = [];

        /// <summary>
        /// 用原图的中轴/锚点重建替换图，避免不同尺寸贴图换皮后位置偏移。
        /// 同一 (原图, 替换图) 组合会缓存。
        /// </summary>
        public static Sprite FixPivot(Sprite origin, Sprite repl)
        {
            if (PivotFixed.TryGetValue((origin, repl), out Sprite Cached)) return Cached;

            Vector2 Pivot = new(origin.pivot.x / origin.rect.width,
                                        origin.pivot.y / origin.rect.height);
            Sprite Fixed = Sprite.Create(repl.texture, repl.rect, Pivot, origin.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            Fixed.name = repl.name;
            PivotFixed[(origin, repl)] = Fixed;
            return Fixed;
        }

        /// <summary>注册一条皮肤规则；同名 sprite 后注册的规则覆盖先注册的。</summary>
        public static void Add(SpriteReplaceData Data)
        {
            SkinList.Add(Data);
            foreach (string Name in Data.Sprites.Keys)
                SpriteToSkin[Name] = Data;
        }

        private static void Handle(Animator2D_Basic animator, ref Sprite sprite)
        {
            if (sprite == null) return;
            if (ModBullet.HasSpriteName(sprite.name))
            {
                ModSpriteMap? Marker = animator.GetComponentInParent<ModSpriteMap>(true);
                if (Marker != null && ModBullet.TryGetSpriteMap(Marker.Key, out Dictionary<string, Sprite> ModMap)
                    && ModMap.TryGetValue(sprite.name, out Sprite? ModSprite) && ModSprite != null)
                {
                    sprite = FixPivot(sprite, ModSprite);
                    return;
                }
            }
            if (!SpriteToSkin.TryGetValue(sprite.name, out SpriteReplaceData Data)) return;
            UnitAvatar? Player = GetPlayer(animator);
            if (Player == null) return;
            if (!Data.GetModSprite(Player, sprite.name, out Sprite? Value) || Value == null) return;
            sprite = FixPivot(sprite, Value);
        }

        private static UnitAvatar? GetPlayer(Animator2D_Basic animator)
        {
            if (animator.TryGetComponentInParent(out UnitAvatar? Player) && Player != null) return Player;

            SpriteFx? Fx = animator.GetComponentInParent<SpriteFx>();
            if (Fx == null) return null;
            if (Fx.FollowParent != null && Fx.FollowParent.TryGetComponent<UnitAvatar>(out Player) && Player != null) return Player;
            return null;
        }

        [HarmonyPatch(typeof(Animator2D_MultipleSpriteRenderer))]
        public static class Animator2D_MultipleSpriteRenderer_Patch
        {
            [HarmonyPatch("SetSprite")]
            [HarmonyPrefix]
            static void SetSprite_Prefix(Animator2D_MultipleSpriteRenderer __instance, ref Sprite sprite)
            {
                if (sprite == null) return;
                Handle(__instance, ref sprite);
            }
        }

        [HarmonyPatch(typeof(Animator2D_SpriteRenderer))]
        public static class Animator2D_SpriteRenderer_Patch
        {
            [HarmonyPatch("SetSprite")]
            [HarmonyPrefix]
            static void SetSprite_Prefix(Animator2D_SpriteRenderer __instance, ref Sprite sprite)
            {
                if (sprite == null) return;
                Handle(__instance, ref sprite);
            }
        }
    }
}
