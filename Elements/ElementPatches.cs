using System;
using System.Reflection;
using HarmonyLib;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static AvatarStatsHooker;
using Object = UnityEngine.Object;

namespace StarToolBox
{
    /// <summary>
    /// 元素伤害加成结算：接管 UnitAvatar.UpdateHighestElementalBonus。
    /// 原版只处理四元素；这里遍历 ElementRegistry 注册的全部元素，并把队伍共享元素伤害加进去。
    /// </summary>
    public static class ElementBonus
    {
        /// <summary>最高元素加成刷新完成后触发，供元素栏/相关 UI 重新读取数值。</summary>
        public static event Action? OnUpdated;

        private static readonly FieldInfo? RequestUpdateField = AccessTools.Field(typeof(UnitAvatar), "requestUpdateHighestElementalBonus");

        public static void Refresh(UnitAvatar Avatar)
        {
            if (Avatar == null) return;

            foreach (string Key in EffectConstant.BaseStatsName)
                Avatar.calculatedBonusStats[Key] = 0;

            int AddElemental = Avatar.highestElementalBonus + Avatar.GetCustomStatUnsafe(TextFile.HighestElemental);
            if (AddElemental >= 0)
            {
                int MaxValue = Tools.BaseOrigStatToMax(Avatar);
                if (MaxValue > 0)
                {
                    foreach (string Key in EffectConstant.BaseStatsName)
                    {
                        if (Avatar.customStats.GetValueOrDefault(Key, 0) == MaxValue)
                            Avatar.calculatedBonusStats[Key] = AddElemental;
                    }
                }
            }

            OnUpdated?.Invoke();
        }

        internal static void RequestRefresh(UnitAvatar Avatar)
        {
            if (Avatar == null || !Avatar.isServer) return;
            if (Avatar.highestElementalBonus < 0) return;
            RequestUpdateField?.SetValue(Avatar, true);
        }
    }

    /// <summary>
    /// 组合元素匹配：原版 IsSameElementalType 只写死了火冰/火雷/冰雷三种组合，
    /// 这里把 ElementCombinationRegistry 注册的模组组合按同样语义补上。
    /// DamageInstance 同时有静态双参数和实例单参数两个重载，必须显式指定参数类型。
    /// </summary>
    [HarmonyPatch(typeof(DamageInstance), nameof(DamageInstance.IsSameElementalType),
        new[] { typeof(EDamageElementalType), typeof(EDamageElementalType) })]
    internal static class DamageInstance_ElementCombinationPatch
    {
        [HarmonyPostfix]
        static void IsSameElementalType_Postfix(EDamageElementalType a, EDamageElementalType b, ref bool __result)
        {
            if (!__result) __result = ElementCombinationRegistry.Matches(a, b);
        }
    }

    /// <summary>
    /// 扩展元素属性变化后请求重算最高元素加成。原版只监听四元素，扩展元素的属性 id 由这里补上。
    /// </summary>
    [HarmonyPatch(typeof(UnitAvatar))]
    internal static class UnitAvatar_ElementBonusPatch
    {
        [HarmonyPatch("UpdateHighestElementalBonus")]
        [HarmonyPrefix]
        static bool UpdateHighestElementalBonus_Prefix(UnitAvatar __instance)
        {
            ElementBonus.Refresh(__instance);
            return false;
        }

        [HarmonyPatch("OnCustomStatChanged")]
        [HarmonyPostfix]
        static void OnCustomStatChanged_Postfix(UnitAvatar __instance, string key)
        {
            if (key != TextFile.HighestElemental && !ElementRegistry.IsExtendedElementStat(key)) return;
            ElementBonus.RequestRefresh(__instance);
        }

        [HarmonyPatch("OnCustomStatAmpChanged")]
        [HarmonyPostfix]
        static void OnCustomStatAmpChanged_Postfix(UnitAvatar __instance, string key)
        {
            if (key != TextFile.HighestElemental && !ElementRegistry.IsExtendedElementStat(key)) return;
            ElementBonus.RequestRefresh(__instance);
        }
    }

    /// <summary>
    /// 扩展元素颜色接入：CombatManager.Start 只写原版元素颜色，
    /// 这里把 ElementRegistry 注册的扩展元素补进去。原版四元素仍由游戏自己初始化。
    /// </summary>
    [HarmonyPatch(typeof(CombatManager))]
    public static class CombatManager_ElementColorsPatch
    {
        [HarmonyPatch("Start")]
        [HarmonyPostfix]
        static void Start_Postfix(CombatManager __instance)
        {
            foreach (ElementDefinition Element in ElementRegistry.Elements)
            {
                switch (Element.ElementalType)
                {
                    case EDamageElementalType.Physical:
                    case EDamageElementalType.Fire:
                    case EDamageElementalType.Ice:
                    case EDamageElementalType.Lightning:
                        continue;
                }
                __instance.elementalColors[Element.ElementalType] = Element.Color;
            }
            foreach (ElementCombination Combo in ElementCombinationRegistry.Combinations)
                __instance.elementalColors[Combo.Type] = Combo.Color;
        }
    }

    /// <summary>
    /// 伤害元素属性读取：接管 WeaponSimple.GetRelatedStatMultiplier。
    /// 空公式按元素类型取对应基础属性——原版四元素和 ElementRegistry 注册的扩展元素都走同一张表；
    /// BASE_STATUS、HIGHEST、AVERAGEALL、CHAOS_HIGHEST 等公式保持原版语义。
    /// 内容模组只要注册元素，不再需要自己写这个前缀。
    /// </summary>
    [HarmonyPatch(typeof(WeaponSimple))]
    public static class WeaponSimple_RelatedStatPatch
    {
        [HarmonyPatch("GetRelatedStatMultiplier")]
        [HarmonyPrefix]
        static bool GetRelatedStatMultiplier_Prefix(UnitAvatar owner, EDamageElementalType elementalType,
            string relatedStatFormula, ref EDamageElementalType result, ref float __result)
        {
            if (string.IsNullOrEmpty(relatedStatFormula))
            {
                result = elementalType;
                // 已注册元素按 ElementType 反查属性 id；未注册的元素类型保持原版默认值 1。
                __result = ElementRegistry.TryGetByType(elementalType, out ElementDefinition? Element)
                    ? owner.GetCustomStatUnsafe(Element!.StatName)
                    : 1f;
                return false;
            }
            if (EffectConstant.BaseStatusToElemental.TryGetValue(relatedStatFormula, out EDamageElementalType BaseElemental))
            {
                result = BaseElemental;
                __result = owner.GetCustomStatUnsafe(relatedStatFormula);
                return false;
            }
            if (relatedStatFormula == "HIGHEST" || relatedStatFormula.StartsWith("HIGHEST/", StringComparison.Ordinal))
            {
                result = Tools.GetHighestDamageElemental(owner, out _, out int MaxValue);
                __result = MaxValue;
                return false;
            }
            if (relatedStatFormula == "AVERAGEALL" || relatedStatFormula.StartsWith("AVERAGEALL/", StringComparison.Ordinal))
            {
                result = elementalType;
                __result = Tools.BaseStatToAverage(owner);
                return false;
            }
            if (relatedStatFormula == "CHAOS_HIGHEST" || relatedStatFormula.StartsWith("CHAOS_HIGHEST/", StringComparison.Ordinal))
            {
                result = EDamageElementalType.Chaos;
                __result = Tools.BaseStatToMax(owner);
                return false;
            }
            return true;
        }
    }

    /// <summary>
    /// 扩展元素的原生 UI 接入：
    /// 1) 属性面板元素栏——按 ElementRegistry 里 ShowInStatsPanel 的元素克隆原版行并重新均分间距；
    /// 2) AvatarStatsHooker——让扩展元素的 STAT / _BASE / _AMP 能被 tooltip 正常读取。
    /// 工具库只处理注册过的扩展元素，原版四元素仍走游戏原生逻辑。
    /// </summary>
    public static class ElementUIPatches
    {
        private static readonly MethodInfo? UpdateStatusNameTextMethod = AccessTools.Method(typeof(UI_StatusName), "UpdateText");

        /// <summary>
        /// 把 ShowInStatsPanel 的扩展元素行注入属性面板。
        /// 玩家自己的属性面板（UI_StatsPanel）和查看队友的 UI_OtherCharacterPanel 共用：
        /// 两者都持有 statElements 数组，并且面板连接/打开时会对数组里的每一行 SetAvatar。
        /// </summary>
        internal static UI_StatusTooltipOpener[] InjectStatRows(UI_StatusTooltipOpener[] Rows, AvatarStatsHooker Hooker)
        {
            bool Added = false;
            foreach (ElementDefinition Element in ElementRegistry.Elements)
            {
                if (!Element.ShowInStatsPanel || string.IsNullOrEmpty(Element.KeywordId)) continue;

                // 已经存在该行（例如面板重建）：只刷新 avatar，不重复克隆。
                UI_StatusTooltipOpener? Exists = Rows.FirstOrDefault(x => x != null && x.statHookID == Element.StatsPanelHookId);
                if (Exists != null)
                {
                    Exists.SetAvatar(Hooker);
                    continue;
                }

                UI_StatusTooltipOpener? Template = Rows.FirstOrDefault(x => x != null && x.statHookID == Element.TemplateStatName)
                    ?? Rows.FirstOrDefault(x => x != null && x.statHookID == "LIGHTNING_DAMAGE");
                if (Template == null) continue;

                GameObject Clone = Object.Instantiate(Template.gameObject, Template.transform.parent);
                Clone.name = "StatRow_" + Element.StatName;
                Clone.transform.SetSiblingIndex(Template.transform.GetSiblingIndex() + 1);

                UI_StatusTooltipOpener? Opener = Clone.GetComponent<UI_StatusTooltipOpener>();
                if (Opener == null) { Object.Destroy(Clone); continue; }

                Opener.statHookID = Element.StatsPanelHookId;
                Opener.statKeyword = Element.KeywordId;

                KeywordEntity? Keyword = KeywordDatabase.GetEntity(Element.KeywordId);
                // 模板行的 statKeyword 才是关键词 id（如 LightningDamage），不能用 UI 的 statHookID 去查。
                KeywordEntity? TemplateKeyword = KeywordDatabase.GetEntity(Template.statKeyword);
                Sprite? TemplateIcon = TemplateKeyword?.keywordImage;
                Image[] Icons = Opener.GetComponentsInChildren<Image>(true);
                Image? Icon = Icons.FirstOrDefault(I => I.sprite != null && I.sprite == TemplateIcon) ?? Icons.FirstOrDefault(I => I.sprite != null);
                if (Icon != null && Keyword?.keywordImage != null) Icon.sprite = Keyword.keywordImage;

                // 部分面板行带 UI_StatusName 文本标签：克隆后把标签关键词一起换掉，否则会显示模板元素的名称。
                if (Keyword != null)
                {
                    foreach (UI_StatusName StatusName in Opener.GetComponentsInChildren<UI_StatusName>(true))
                    {
                        StatusName.statKeyword = Element.KeywordId;
                        StatusName.Initialize();
                        UpdateStatusNameTextMethod?.Invoke(StatusName, null);
                    }
                }

                Opener.applySignColor = false;
                Opener.statusValueText.color = Element.Color;

                Rows = Rows.Append(Opener).ToArray();
                Opener.SetAvatar(Hooker);
                Added = true;
            }

            if (Added) Rebalance(Rows);
            return Rows;
        }

        [HarmonyPatch(typeof(UI_StatsPanel))]
        public static class UI_StatsPanel_Patch
        {
            [HarmonyPatch("Connect")]
            [HarmonyPostfix]
            static void Connect_Postfix(UI_StatsPanel __instance, GameObject playerObject)
            {
                if (!playerObject.TryGetComponent(out AvatarStatsHooker Hooker)) return;
                __instance.statElements = InjectStatRows(__instance.statElements, Hooker);
            }
        }

        /// <summary>
        /// 查看队友属性的面板（联机点队友血条或地牢队友图标打开）。
        /// 原版 OnOpened 只对 statElements 里已有的行 SetAvatar；扩展元素行在这里补进去，
        /// 之后每次打开都会随原版循环一起刷新。
        /// </summary>
        [HarmonyPatch(typeof(UI_OtherCharacterPanel))]
        public static class UI_OtherCharacterPanel_Patch
        {
            private static readonly FieldInfo? OtherCharacterField = AccessTools.Field(typeof(UI_OtherCharacterPanel), "otherCharacter");

            [HarmonyPatch("OnOpened")]
            [HarmonyPostfix]
            static void OnOpened_Postfix(UI_OtherCharacterPanel __instance)
            {
                if (OtherCharacterField?.GetValue(__instance) is not UnitAvatar Other) return;
                if (!Other.TryGetComponent(out AvatarStatsHooker Hooker)) return;
                __instance.statElements = InjectStatRows(__instance.statElements, Hooker);
            }
        }

        /// <summary>
        /// 把同一父节点下所有已注册元素行按容器宽度/高度均分间距。
        /// 原版行与新增行一起参与排列，避免新增后挤在角落。
        /// </summary>
        private static void Rebalance(UI_StatusTooltipOpener[] Rows)
        {
            IEnumerable<Transform?> Parents = Rows
                .Where(Row => Row != null && Row.transform != null)
                .Select(Row => Row.transform.parent)
                .Distinct();

            foreach (Transform? Parent in Parents)
            {
                if (Parent == null) continue;

                List<RectTransform> Group = [];
                foreach (UI_StatusTooltipOpener Row in Rows)
                {
                    if (Row == null || Row.transform == null || Row.transform.parent != Parent) continue;
                    if (!ElementRegistry.IsStatsPanelHook(Row.statHookID)) continue;
                    if (Row.transform is not RectTransform Rect) continue;
                    if (Group.Contains(Rect)) continue; // 面板里同一行可能在数组中出现两次
                    Group.Add(Rect);
                }
                if (Group.Count <= 1) continue;

                Group.Sort((A, B) => A.GetSiblingIndex().CompareTo(B.GetSiblingIndex()));
                Vector2 First = Group[0].anchoredPosition;
                Vector2 Last = Group[^1].anchoredPosition;
                Vector2 Dir = (Last - First).normalized;
                bool Horizontal = Mathf.Abs(Last.x - First.x) >= Mathf.Abs(Last.y - First.y);
                float Extent = Group.Max(R => Horizontal ? R.rect.width : R.rect.height);

                Vector2 Center = (First + Last) * 0.5f;
                float HalfSpan = (Last - First).magnitude * 0.5f;
                if (Parent is RectTransform Container)
                {
                    float ContainerSize = Horizontal ? Container.rect.width : Container.rect.height;
                    if (ContainerSize > 0f) HalfSpan = Mathf.Max((ContainerSize - Extent) * 0.5f, 0f);
                }
                float Step = HalfSpan * 2f / (Group.Count - 1);
                for (int i = 0; i < Group.Count; i++)
                    Group[i].anchoredPosition = Center + Dir * (-HalfSpan + Step * i);
            }
        }

        /// <summary>
        /// 扩展元素 tooltip 的 BASE/AMP 两行。原版只有基础元素行，自定义元素需要在这里补出
        /// “基础值/增幅”明细，否则 tooltip 只有总数。
        /// </summary>
        [HarmonyPatch(typeof(UI_StatusTooltipOpener))]
        public static class UI_StatusTooltipOpener_Patch
        {
            public static FieldInfo? hookerField = AccessTools.Field(typeof(UI_StatusTooltipOpener), "hooker");

            [HarmonyPatch("GetKeywords")]
            [HarmonyPrefix]
            static bool GetKeywords_Prefix(UI_StatusTooltipOpener __instance, ref Loc.KeywordValue[] __result)
            {
                if (hookerField == null) return true;
                AvatarStatsHooker? Hooker = (AvatarStatsHooker)hookerField.GetValue(__instance);
                if (Hooker == null) return true;

                foreach (ElementDefinition Element in ElementRegistry.Elements)
                {
                    if (!Element.EnableStatHook) continue;
                    if (__instance.statHookID != Element.StatsPanelHookId && __instance.statHookID != Element.StatName) continue;

                    __result =
                    [
                        new("BASE", Hooker.HookStat(Element.StatName + "_BASE", out _, out _)),
                        new("AMP", Hooker.HookStat(Element.StatName + "_AMP", out _, out _)),
                    ];
                    return false;
                }
                return true;
            }
        }

        /// <summary>
        /// 扩展元素属性读取：STAT（含加成）、STAT_BASE（原始值）、STAT_AMP（增幅）。
        /// 只有 EnableStatHook=true 的扩展元素会被接管。
        /// </summary>
        [HarmonyPatch(typeof(AvatarStatsHooker))]
        public static class AvatarStatsHooker_Patch
        {
            [HarmonyPatch("HasStat")]
            [HarmonyPrefix]
            static bool HasStat_Prefix(AvatarStatsHooker __instance, string id, ref bool __result)
            {
                if (!__instance.TryGetComponent(out UnitAvatar Player)) return true;
                if (!ElementRegistry.TryGetStatHook(id, out ElementDefinition Element, out string Suffix)) return true;

                int Value = Suffix switch
                {
                    "_BASE" => Player.GetCustomBaseStatUnsafe(Element.StatName),
                    "_AMP" => Player.GetCustomStatAmpUnsafe(Element.StatName),
                    _ => Player.GetCustomStatUnsafe(Element.StatName),
                };
                __result = Value != 0;
                return false;
            }

            [HarmonyPatch("HookStat")]
            [HarmonyPrefix]
            static bool HookStat_Prefix(AvatarStatsHooker __instance, string id, ref EStatValueSign sign, ref bool hasStat, ref string __result)
            {
                if (!__instance.TryGetComponent(out UnitAvatar Player)) return true;
                if (!ElementRegistry.TryGetStatHook(id, out ElementDefinition Element, out string Suffix)) return true;

                int Value = Suffix switch
                {
                    "_BASE" => Player.GetCustomBaseStatUnsafe(Element.StatName),
                    "_AMP" => Player.GetCustomStatAmpUnsafe(Element.StatName),
                    _ => Player.GetCustomStatUnsafe(Element.StatName),
                };
                sign = Tools.GetStandardSign(Value);
                hasStat = Value != 0;
                __result = Value.ToString();
                return false;
            }
        }
    }
}
