using HarmonyLib;
using System.Reflection;

namespace StarToolBox
{
    /// <summary>
    /// 星的工具库入口。它本身是一个工坊模组，被其他模组通过 metadata.dependencies 依赖；
    /// 负责打通用补丁，并在数据库加载时把 <see cref="ToolBoxContent"/> 中登记的内容注册进去。
    /// 工具库不包含具体内容，单独订阅时不会有任何玩法变化。
    /// </summary>
    public class StarToolBoxMod : WorkshopModBase
    {
        private static Harmony? _harmony;

        protected override void OnModLoaded()
        {
            // 工具库自己的配置（调试日志分类）先初始化，内容模组的日志开关直接引用这里。
            ToolBoxConfig.Initialize(Context != null ? Context.Options : HorayModAPI.GetModOptions(ToolBoxRuntime.ModId));

            // 通用属性词条先入注册表，后续 OnLoadKeyword/Status 统一创建。
            CommonStats.RegisterDefaults();
            // 原版服装皮肤名/GUID 映射供 CostumeSkinUse 和内容模组查询。
            CostumeSkins.EnsureInitialized();

            // 通用补丁只属于工具库自身程序集（皮肤替换、内容注册补丁）。
            if (_harmony == null)
            {
                _harmony = new Harmony(ToolBoxRuntime.HarmonyId);
                _harmony.PatchAll(typeof(StarToolBoxMod).Assembly);
            }

            HorayModAPI.OnLoadItemDatabase += ToolBoxContent.CreateItems;
            HorayModAPI.OnLoadMiracleDatabase += ToolBoxContent.RegisterMiraclesToDatabase;
            HorayModAPI.OnLoadStatusDatabase += ToolBoxContent.RegisterStatuses;
            HorayModAPI.OnLoadKeywordDatabase += ToolBoxContent.RegisterKeywordDatabase;
            HorayModAPI.OnAllDatabasesReady += ToolBoxRuntime.BuildKeywordStatusMap;
            HorayModAPI.OnPlayerAvatarSpawnedServerside += ElementRegistry.ApplyPlayerDefaults;
            HorayModAPI.OnPlayerAvatarSpawnedServerside += ToolBoxContent.TryUnlockLockedItems;
            HorayModAPI.OnLocalizationReady += OnLocalizationReady;
        }

        protected override void OnModUnloaded()
        {
            HorayModAPI.OnLoadItemDatabase -= ToolBoxContent.CreateItems;
            HorayModAPI.OnLoadMiracleDatabase -= ToolBoxContent.RegisterMiraclesToDatabase;
            HorayModAPI.OnLoadStatusDatabase -= ToolBoxContent.RegisterStatuses;
            HorayModAPI.OnLoadKeywordDatabase -= ToolBoxContent.RegisterKeywordDatabase;
            HorayModAPI.OnAllDatabasesReady -= ToolBoxRuntime.BuildKeywordStatusMap;
            HorayModAPI.OnPlayerAvatarSpawnedServerside -= ElementRegistry.ApplyPlayerDefaults;
            HorayModAPI.OnPlayerAvatarSpawnedServerside -= ToolBoxContent.TryUnlockLockedItems;
            HorayModAPI.OnLocalizationReady -= OnLocalizationReady;

            _harmony?.UnpatchAll(ToolBoxRuntime.HarmonyId);
            _harmony = null;
        }

        private static void OnLocalizationReady(HorayModLocalizationContext Context)
        {
            // 池子每次进存档重建，这里幂等补登记弹幕/刀光 FX。
            ToolBoxContent.RegisterPools();
        }
    }
}
