using System;
using System.Collections.Generic;
using System.Reflection;
using Mirror;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StarToolBox
{
    /// <summary>
    /// 工具库与宿主模组之间的运行时桥接。宿主在 OnModLoaded 最早期把自身状态挂到这里，
    /// 工具库本身不引用任何具体模组。
    /// </summary>
    public static class ToolBoxRuntime
    {
        public const string ModId = "stars-toolbox";
        public const string HarmonyId = "stars-toolbox";

        #region 日志
        public static void LogDebug(string Message) => Debug.Log("[StarToolBox] " + Message);

        public static void LogError(string Message) => Debug.LogError("[StarToolBox] " + Message);

        public static void LogWarning(string Message) => Debug.LogWarning("[StarToolBox] " + Message);

        public static void LogInfo(string Message) => Debug.Log("[StarToolBox] " + Message);
        #endregion

        #region 事件
        // 逐个调用订阅者：某个订阅者抛异常只记录日志，不影响其余订阅者和游戏流程。
        public static void SafeInvoke(Action? Handler, string Name)
        {
            if (Handler == null) return;
            foreach (Action Callback in Handler.GetInvocationList())
            {
                try { Callback(); }
                catch (Exception Ex) { LogError($"[{Name}] 订阅回调失败: {Ex}"); }
            }
        }

        public static void SafeInvoke<T1>(Action<T1>? Handler, T1 Arg1, string Name)
        {
            if (Handler == null) return;
            foreach (Action<T1> Callback in Handler.GetInvocationList())
            {
                try { Callback(Arg1); }
                catch (Exception Ex) { LogError($"[{Name}] 订阅回调失败: {Ex}"); }
            }
        }

        public static void SafeInvoke<T1, T2>(Action<T1, T2>? Handler, T1 Arg1, T2 Arg2, string Name)
        {
            if (Handler == null) return;
            foreach (Action<T1, T2> Callback in Handler.GetInvocationList())
            {
                try { Callback(Arg1, Arg2); }
                catch (Exception Ex) { LogError($"[{Name}] 订阅回调失败: {Ex}"); }
            }
        }

        public static void SafeInvoke<T1, T2, T3>(Action<T1, T2, T3>? Handler, T1 Arg1, T2 Arg2, T3 Arg3, string Name)
        {
            if (Handler == null) return;
            foreach (Action<T1, T2, T3> Callback in Handler.GetInvocationList())
            {
                try { Callback(Arg1, Arg2, Arg3); }
                catch (Exception Ex) { LogError($"[{Name}] 订阅回调失败: {Ex}"); }
            }
        }

        public static void SafeInvoke<T1, T2, T3, T4, T5>(Action<T1, T2, T3, T4, T5>? Handler, T1 Arg1, T2 Arg2, T3 Arg3, T4 Arg4, T5 Arg5, string Name)
        {
            if (Handler == null) return;
            foreach (Action<T1, T2, T3, T4, T5> Callback in Handler.GetInvocationList())
            {
                try { Callback(Arg1, Arg2, Arg3, Arg4, Arg5); }
                catch (Exception Ex) { LogError($"[{Name}] 订阅回调失败: {Ex}"); }
            }
        }
        #endregion

        #region 宿主配置与内容属性 id
        /// <summary>内容模组把本地化 key 转成带图标/颜色的富文本；未挂接时退回纯文本。</summary>
        public static Func<string, LocalizedString>? ModTooltipProvider;
        #endregion

        #region 运行时状态
        // 通用状态由工具库维护；内容模组直接读写这些字典，不再接管引用。
        public static readonly Dictionary<string, int> PlayerWeaponIds = new(StringComparer.Ordinal);
        public static readonly Dictionary<string, string> KeyWordToStatusNames = new(StringComparer.Ordinal);
        public static readonly Dictionary<string, GameObject> Projectiles = new(StringComparer.Ordinal);
        public static readonly Dictionary<int, float> CrossbowFireTimes = [];
        public static readonly Dictionary<string, string> CostumeSkinKeys = new(StringComparer.Ordinal);

        /// <summary>数据库就绪后重建“关键词 → Status id”表；原版状态和工具库注册的模组关键词都包含在内。</summary>
        internal static void BuildKeywordStatusMap()
        {
            KeyWordToStatusNames.Clear();

            foreach (StatusEntity Status in Resources.LoadAll<StatusEntity>("Status"))
            {
                if (Status == null || string.IsNullOrWhiteSpace(Status.statKeyword) || string.IsNullOrWhiteSpace(Status.id)) continue;
                string Key = Status.statKeyword.ToUpperInvariant();
                if (!KeyWordToStatusNames.ContainsKey(Key)) KeyWordToStatusNames.Add(Key, Status.id);
            }

            foreach (ModuleComponents.ModKeyWord Data in ToolBoxContent.Keywords)
            {
                if (Data.Status == null) continue;
                string Key = Data.Status.statKeyword.ToUpperInvariant();
                if (!string.IsNullOrWhiteSpace(Key) && !KeyWordToStatusNames.ContainsKey(Key))
                    KeyWordToStatusNames.Add(Key, Data.Status.id);
            }
        }
        #endregion

        #region 资源来源
        // 宿主在静态构造/OnModLoaded 最早期登记自己的嵌入资源前缀。
        public readonly struct SpriteSource
        {
            public Assembly Assembly { get; }
            public string Prefix { get; }

            public SpriteSource(Assembly assembly, string prefix)
            {
                Assembly = assembly;
                Prefix = prefix;
            }
        }

        public static readonly List<SpriteSource> SpriteSources = [];

        public static void RegisterSpriteSource(Assembly Assembly, string Prefix)
        {
            foreach (SpriteSource Source in SpriteSources)
            {
                if (Source.Assembly == Assembly && Source.Prefix == Prefix) return;
            }
            SpriteSources.Add(new SpriteSource(Assembly, Prefix));
        }

        /// <summary>
        /// 枚举所有已登记来源中某个子目录下的 png 资源名（不含扩展名）。
        /// Folder 为空表示根目录；同名资源只返回一次。
        /// </summary>
        public static List<string> GetSpriteNamesInFolder(string Folder)
        {
            List<string> Names = [];
            HashSet<string> Seen = new(StringComparer.OrdinalIgnoreCase);
            foreach (SpriteSource Source in SpriteSources)
            {
                string Prefix = string.IsNullOrEmpty(Folder) ? Source.Prefix : $"{Source.Prefix}{Folder}.";
                foreach (string Resource in Source.Assembly.GetManifestResourceNames())
                {
                    if (!Resource.StartsWith(Prefix, StringComparison.Ordinal)) continue;
                    if (!Resource.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;

                    string Name = Resource.Substring(Prefix.Length, Resource.Length - Prefix.Length - 4);
                    if (Seen.Add(Name)) Names.Add(Name);
                }
            }
            return Names;
        }
        #endregion

        #region 资产 ID 与模组预制体
        private static uint _nextAssetId = 1000000000u;

        public static uint NewAssetId()
        {
            uint AssetId = _nextAssetId;
            _nextAssetId += 1u;
            return AssetId;
        }

        private static readonly PropertyInfo? AssetIdProperty = typeof(NetworkIdentity).GetProperty("assetId");

        /// <summary>给克隆出来的 NetworkIdentity 手动写 assetId（旧版资产注册方式保留给内容模组使用）。</summary>
        public static void SetModAssetId(NetworkIdentity Target, uint AssetId)
        {
            AssetIdProperty?.SetValue(Target, AssetId);
        }

        public static readonly Dictionary<uint, Object> RegisteredPrefabs = [];

        public static readonly HashSet<Object> ModPrefabs = [];

        public static void RegisterModPrefab(Object? Prefab)
        {
            if (Prefab == null) return;
            if (Prefab is Component Component) Prefab = Component.gameObject;
            ModPrefabs.Add(Prefab);
        }

        /// <summary>登记模组预制体：同时写入 Mirror 资产 ID 表和 Instantiate 修复用的集合。</summary>
        public static void RegisterModPrefab(uint AssetId, Object? Prefab)
        {
            if (Prefab == null) return;
            if (Prefab is Component Component) Prefab = Component.gameObject;
            RegisteredPrefabs[AssetId] = Prefab;
            ModPrefabs.Add(Prefab);
        }
        #endregion
    }
}
