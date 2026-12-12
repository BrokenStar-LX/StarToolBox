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
    /// <summary>给克隆出来的 NetworkIdentity 标记资产 ID，供旧版资产注册/还原使用。</summary>
    public class ModAssetId : MonoBehaviour
    {
        /// <summary>注册到 Mirror/工具库资产表的 uint ID，与本对象的 prefab 一一对应。</summary>
        public uint AssetId = 0u;
    }
    /// <summary>
    /// 模组 FX 可见度控制：按 MyFX / PartyMemberFX 选项调整透明度与材质。
    /// 与 <see cref="SpriteFx_Simple.SetColor"/> 的补丁配合，把基础色和多人可见度 alpha 相乘。
    /// </summary>
    public class ModFxVisibility : MonoBehaviour
    {
        /// <summary>FX 的原始颜色；由 SetColor 补丁持续同步。</summary>
        public Color BaseColor = Color.white;
        /// <summary>多人可见度系数：1 正常、0.5 半透明、0.15 很淡、0 隐藏。</summary>
        public float VisibilityAlpha = 1f;
        /// <summary>是否改用受光材质；跟随 MyFX / PartyMemberFX 选项自动切换。</summary>
        public bool UseLitMaterial = false;

        /// <summary>记录 FX 的新基础色并立即重新应用材质/透明度。</summary>
        public void SetBaseColor(Color color)
        {
            BaseColor = color;
            Apply();
        }

        /// <summary>ownerIndex：0 = 队友 FX，1 = 自己的 FX，负数 = 不套用多人可见度（系数 1）。</summary>
        public void SetVisibility(int ownerIndex)
        {
            int Mode = 0;
            if (ownerIndex >= 0 && OptionsBinding.Instance != null && OptionsBinding.Instance.Options != null)
            {
                Mode = ownerIndex == 1 ? OptionsBinding.Instance.Options.GetInt("MyFX", 0) : OptionsBinding.Instance.Options.GetInt("PartyMemberFX", 1);
            }
            switch (Mode)
            {
                case 1: VisibilityAlpha = 0.5f; break;
                case 2: VisibilityAlpha = 0.15f; break;
                case 3: VisibilityAlpha = 0f; break;
                default: VisibilityAlpha = 1f; break;
            }
            UseLitMaterial = Mode >= 1 && Mode <= 3;
            Apply();
        }

        /// <summary>把 <see cref="BaseColor"/>、<see cref="VisibilityAlpha"/> 和材质设置应用到所有 SpriteRenderer。</summary>
        public void Apply()
        {
            SpriteFx_Simple? Fx = GetComponent<SpriteFx_Simple>();
            if (Fx == null || Fx.simpleAnimator2D == null) return;

            Material? Mat = UseLitMaterial && CombatManager.Instance != null
                ? CombatManager.Instance.spriteLitMaterial
                : Fx.simpleAnimator2D.defaultMaterial;

            foreach (SpriteRenderer Renderer in Fx.simpleAnimator2D.renderers)
            {
                if (Renderer == null) continue;
                Color C = BaseColor;
                C.a = BaseColor.a * VisibilityAlpha;
                Renderer.color = C;
                Renderer.sharedMaterial = Mat;
            }
        }
    }
    /// <summary>模板标记：该对象的复制体在 Instantiate 后需要激活。</summary>
    public class ModSpawnTemplate : MonoBehaviour
    {
        // 标记：该模板的复制体在 Instantiate 后需要激活
    }
    /// <summary>单位模板标记。</summary>
    public class ModUnitTemplate : ModSpawnTemplate
    {
        // 单位模板标记
    }
    /// <summary>子弹模板标记。</summary>
    public class ModBulletTemplate : ModSpawnTemplate
    {
        // 子弹模板标记
    }
    /// <summary>给子弹设置速度倍率（创建后由补丁/组件持续同步）。</summary>
    public class ModBulletSpeed : MonoBehaviour
    {
        /// <summary>子弹速度倍率；组件启用/运行时持续写回 Bullet.speedScale。</summary>
        public float Scale = 1f;
        private Bullet? bullet;

        private void Awake()
        {
            bullet = GetComponent<Bullet>();
        }

        private void OnEnable()
        {
            if (bullet != null) bullet.speedScale = Scale;
        }

        private void Update()
        {
            if (bullet != null && bullet.speedScale != Scale) bullet.speedScale = Scale;
        }
    }
    /// <summary>发射后把子弹速度倍率从 Start 快速衰减到 End，之后保持。</summary>
    public class ModBulletSpeedDecay : MonoBehaviour
    {
        /// <summary>发射瞬间的速度倍率。</summary>
        public float StartScale = 3f;
        /// <summary>衰减结束后的速度倍率。</summary>
        public float EndScale = 0.6f;
        /// <summary>从 StartScale 衰减到 EndScale 的耗时（秒）。</summary>
        public float DecayTime = 0.2f;
        private Bullet? bullet;
        private float elapsed;

        private void Awake()
        {
            bullet = GetComponent<Bullet>();
        }

        private void OnEnable()
        {
            elapsed = 0f;
        }

        private void Update()
        {
            if (bullet == null) return;
            elapsed += Time.deltaTime;
            float t = DecayTime <= 0f ? 1f : Mathf.Clamp01(elapsed / DecayTime);
            // ease-out：出膛后掉得最快，尾段柔和
            float ease = 1f - (1f - t) * (1f - t);
            bullet.speedScale = Mathf.Lerp(StartScale, EndScale, ease);
        }
    }
    /// <summary>子弹模板的伤害统计 ID；Bullet.Initialize 之后由补丁覆盖。</summary>
    public class ModBulletDamageId : MonoBehaviour
    {
        /// <summary>伤害统计/飘字使用的伤害 ID；由 Bullet.Initialize 后的补丁写入 Bullet.damageId。</summary>
        public string DamageId = "";
    }
    /// <summary>子弹/武器换皮的贴图映射 key。</summary>
    public class ModSpriteMap : MonoBehaviour
    {
        /// <summary>对应 ModBullet 贴图表的 key；Skin 补丁按它取替换图。</summary>
        public string Key = "";
    }
}
