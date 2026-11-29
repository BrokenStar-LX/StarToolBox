using HarmonyLib;
using Mirror;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StarToolBox
{
    /// <summary>
    /// 模组预制体的联机同步补丁。工具库创建的预制体不在 Mirror 原生 prefab 表里：
    /// - NetworkClient.GetPrefab 从 ToolBoxRuntime.RegisteredPrefabs 兜底；
    /// - Instantiate 克隆后补 NetworkIdentity/assetId，并激活 ModSpawnTemplate 复制体。
    /// 内容模组只负责创建/登记预制体，不需要再写这套补丁。
    /// </summary>
    [HarmonyPatch(typeof(NetworkClient))]
    internal static class NetworkClient_ModPrefabPatch
    {
        [HarmonyPatch("GetPrefab")]
        [HarmonyPostfix]
        static void GetPrefab_Postfix(uint assetId, ref GameObject prefab, ref bool __result)
        {
            if (ToolBoxRuntime.RegisteredPrefabs.TryGetValue(assetId, out Object? ModPrefab) && ModPrefab is GameObject Target)
            {
                prefab = Target;
                __result = true;
            }
        }
    }

    /// <summary>
    /// 克隆模组预制体时的同步修复。Unity 的 Instantiate 不会复制运行时添加的组件状态，
    /// 这里给复制体补 NetworkIdentity 并重新启用模板上原本关闭的关键组件。
    /// </summary>
    [HarmonyPatch(typeof(Object))]
    internal static class Object_ModPrefabPatch
    {
        private static bool IsModPrefab(Object Original)
        {
            if (Original == null) return false;
            if (Original is Component Component) Original = Component.gameObject;
            return ToolBoxRuntime.ModPrefabs.Contains(Original);
        }

        [HarmonyPatch("Internal_InstantiateSingle")]
        [HarmonyPostfix]
        static void Internal_InstantiateSingle_Postfix(ref Object __result, Object data, Vector3 pos, Quaternion rot)
        {
            if (IsModPrefab(data)) __result = TryPatch(__result);
        }

        [HarmonyPatch("Internal_CloneSingle", [typeof(Object)])]
        [HarmonyPostfix]
        static void Internal_CloneSingle_Postfix(ref Object __result, Object data)
        {
            if (IsModPrefab(data)) __result = TryPatch(__result);
        }

        [HarmonyPatch("Instantiate", [typeof(Object), typeof(Vector3), typeof(Quaternion), typeof(Transform)])]
        [HarmonyPostfix]
        static void Instantiate_Postfix(ref Object __result, Object original, Vector3 position, Quaternion rotation, Transform parent)
        {
            if (IsModPrefab(original)) __result = TryPatch(__result);
        }

        [HarmonyPatch("Instantiate", [typeof(Object), typeof(Vector3), typeof(Quaternion)])]
        [HarmonyPostfix]
        static void Instantiate_Postfix(ref Object __result, Object original, Vector3 position, Quaternion rotation)
        {
            if (IsModPrefab(original)) __result = TryPatch(__result);
        }

        [HarmonyPatch("Instantiate", [typeof(Object), typeof(Transform), typeof(bool)])]
        [HarmonyPostfix]
        static void Instantiate_Postfix(ref Object __result, Object original, Transform parent, bool instantiateInWorldSpace)
        {
            if (IsModPrefab(original)) __result = TryPatch(__result);
        }

        [HarmonyPatch("Instantiate", [typeof(Object), typeof(Transform)])]
        [HarmonyPostfix]
        static void Instantiate_Postfix(ref Object __result, Object original, Transform parent)
        {
            if (IsModPrefab(original)) __result = TryPatch(__result);
        }

        private static Object TryPatch(Object Clone)
        {
            GameObject? Target;
            if (Clone is GameObject go)
            {
                Target = go;
            }
            else if (Clone is Component Component)
            {
                Target = Component.gameObject;
            }
            else
            {
                return Clone;
            }

            ModAssetId? AssetId = Target.GetComponent<ModAssetId>();
            if (Target.GetComponent<NetworkIdentity>() == null && AssetId != null)
            {
                NetworkIdentity NetId = Target.AddComponent<NetworkIdentity>();
                ToolBoxRuntime.SetModAssetId(NetId, AssetId.AssetId);
                ToolBoxLog.Network($"已经为复制体 {Target.name} 挂上 NetworkIdentity");

                if (Target.GetComponent<ComboEffectBase>() is ComboEffectBase Combo)
                    Combo.enabled = true;
                if (Target.GetComponent<Charm_Basic>() is Charm_Basic Charm)
                    Charm.enabled = true;
                if (Target.GetComponent<ChargingCharm>() is ChargingCharm Charging)
                    Charging.enabled = true;
                if (Target.GetComponent<CharacterDebuff>() is CharacterDebuff DeBuff)
                    DeBuff.enabled = true;
            }

            if (Target.GetComponent<ModSpawnTemplate>() != null && !Target.activeSelf)
                Target.SetActive(true);

            return Clone;
        }
    }
}
