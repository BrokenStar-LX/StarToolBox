using System;

namespace StarToolBox
{
    /// <summary>
    /// 工具库通用配置。目前只有调试日志分类；内容模组直接读 <see cref="ToolBoxConfig.Instance"/>
    /// 里对应的开关，把自己的日志方法绑定到分类上。
    /// </summary>
    public sealed class ToolBoxConfigData
    {
        public bool DebugLogging { get; set; } = false;
        public bool DebugWeapon { get; set; } = false;
        public bool DebugDungeon { get; set; } = false;
        public bool DebugBoss { get; set; } = false;
        public bool DebugBullet { get; set; } = false;
        public bool DebugItem { get; set; } = false;
        public bool DebugMiracle { get; set; } = false;
        public bool DebugCharm { get; set; } = false;
        public bool DebugCostume { get; set; } = false;
        public bool DebugSkill { get; set; } = false;
        public bool DebugPassive { get; set; } = false;
        public bool DebugStatus { get; set; } = false;
        public bool DebugNetwork { get; set; } = false;
    }

    /// <summary>
    /// 工具库配置入口：把调试分类注册成工具库自己的模组选项。
    /// 默认全部关闭；日志分类通过 <see cref="ToolBoxLog"/> 输出。
    /// </summary>
    public static class ToolBoxConfig
    {
        /// <summary>设置项定义表：注册和读取共用，避免两处各维护一份 key/字段映射。</summary>
        private static readonly (string Key, string Label, Func<ToolBoxConfigData, bool> Get, Action<ToolBoxConfigData, bool> Set)[] Toggles =
        [
            ("debug_logging", "ToolBoxOption_DebugLogging", D => D.DebugLogging, (D, V) => D.DebugLogging = V),
            ("debug_weapon", "ToolBoxOption_DebugWeapon", D => D.DebugWeapon, (D, V) => D.DebugWeapon = V),
            ("debug_dungeon", "ToolBoxOption_DebugDungeon", D => D.DebugDungeon, (D, V) => D.DebugDungeon = V),
            ("debug_boss", "ToolBoxOption_DebugBoss", D => D.DebugBoss, (D, V) => D.DebugBoss = V),
            ("debug_bullet", "ToolBoxOption_DebugBullet", D => D.DebugBullet, (D, V) => D.DebugBullet = V),
            ("debug_item", "ToolBoxOption_DebugItem", D => D.DebugItem, (D, V) => D.DebugItem = V),
            ("debug_miracle", "ToolBoxOption_DebugMiracle", D => D.DebugMiracle, (D, V) => D.DebugMiracle = V),
            ("debug_charm", "ToolBoxOption_DebugCharm", D => D.DebugCharm, (D, V) => D.DebugCharm = V),
            ("debug_costume", "ToolBoxOption_DebugCostume", D => D.DebugCostume, (D, V) => D.DebugCostume = V),
            ("debug_skill", "ToolBoxOption_DebugSkill", D => D.DebugSkill, (D, V) => D.DebugSkill = V),
            ("debug_passive", "ToolBoxOption_DebugPassive", D => D.DebugPassive, (D, V) => D.DebugPassive = V),
            ("debug_status", "ToolBoxOption_DebugStatus", D => D.DebugStatus, (D, V) => D.DebugStatus = V),
            ("debug_network", "ToolBoxOption_DebugNetwork", D => D.DebugNetwork, (D, V) => D.DebugNetwork = V),
        ];

        public static ToolBoxConfigData Instance { get; private set; } = new();

        private static ModOptions? _options;
        private static bool _registered;

        public static void Initialize(ModOptions? Options)
        {
            _options = Options;
            if (_options != null && !_registered)
            {
                RegisterOptions(_options);
                _registered = true;
            }
            ApplyOptions();
        }

        private static void RegisterOptions(ModOptions O)
        {
            O.DisplayName = "Star's ToolBox";

            foreach ((string Key, string Label, Func<ToolBoxConfigData, bool> Get, Action<ToolBoxConfigData, bool> Set) Toggle in Toggles)
            {
                ModToggleOption Option = O.AddToggle(Toggle.Key, Toggle.Get(Instance), new LocalizedString(Toggle.Label), V =>
                {
                    Toggle.Set(Instance, V);
                    O.Save();
                });
                Toggle.Set(Instance, Option.Value);
            }
        }

        private static void ApplyOptions()
        {
            if (_options == null) return;
            foreach ((string Key, string Label, Func<ToolBoxConfigData, bool> Get, Action<ToolBoxConfigData, bool> Set) Toggle in Toggles)
                Toggle.Set(Instance, _options.GetBool(Toggle.Key, Toggle.Get(Instance)));
        }
    }

    /// <summary>工具库调试日志分类。和 <see cref="ToolBoxConfigData"/> 里的开关一一对应。</summary>
    public enum ToolBoxLogCategory
    {
        General,
        Weapon,
        Dungeon,
        Boss,
        Bullet,
        Item,
        Miracle,
        Charm,
        Costume,
        Skill,
        Passive,
        Status,
        Network,
    }

    /// <summary>
    /// 分类调试日志。内容模组可以直接调用这里的分类方法，
    /// 例如 <c>ToolBoxLog.Item($"注册物品 {Name}")</c>；
    /// 也可以先读 <c>ToolBoxConfig.Instance.DebugItem</c> 再决定是否拼接耗时字符串。
    /// </summary>
    public static class ToolBoxLog
    {
        /// <summary>该分类是否开启。</summary>
        public static bool IsEnabled(ToolBoxLogCategory Category)
        {
            ToolBoxConfigData Config = ToolBoxConfig.Instance;
            return Category switch
            {
                ToolBoxLogCategory.General => Config.DebugLogging,
                ToolBoxLogCategory.Weapon => Config.DebugWeapon,
                ToolBoxLogCategory.Dungeon => Config.DebugDungeon,
                ToolBoxLogCategory.Boss => Config.DebugBoss,
                ToolBoxLogCategory.Bullet => Config.DebugBullet,
                ToolBoxLogCategory.Item => Config.DebugItem,
                ToolBoxLogCategory.Miracle => Config.DebugMiracle,
                ToolBoxLogCategory.Charm => Config.DebugCharm,
                ToolBoxLogCategory.Costume => Config.DebugCostume,
                ToolBoxLogCategory.Skill => Config.DebugSkill,
                ToolBoxLogCategory.Passive => Config.DebugPassive,
                ToolBoxLogCategory.Status => Config.DebugStatus,
                ToolBoxLogCategory.Network => Config.DebugNetwork,
                _ => false,
            };
        }

        /// <summary>分类输出；未开启或消息为空时直接返回。</summary>
        public static void Write(ToolBoxLogCategory Category, string Message)
        {
            if (string.IsNullOrEmpty(Message) || !IsEnabled(Category)) return;
            ToolBoxRuntime.LogDebug($"[{Category}] {Message}");
        }

        public static void General(string Message) => Write(ToolBoxLogCategory.General, Message);
        public static void Weapon(string Message) => Write(ToolBoxLogCategory.Weapon, Message);
        public static void Dungeon(string Message) => Write(ToolBoxLogCategory.Dungeon, Message);
        public static void Boss(string Message) => Write(ToolBoxLogCategory.Boss, Message);
        public static void Bullet(string Message) => Write(ToolBoxLogCategory.Bullet, Message);
        public static void Item(string Message) => Write(ToolBoxLogCategory.Item, Message);
        public static void Miracle(string Message) => Write(ToolBoxLogCategory.Miracle, Message);
        public static void Charm(string Message) => Write(ToolBoxLogCategory.Charm, Message);
        public static void Costume(string Message) => Write(ToolBoxLogCategory.Costume, Message);
        public static void Skill(string Message) => Write(ToolBoxLogCategory.Skill, Message);
        public static void Passive(string Message) => Write(ToolBoxLogCategory.Passive, Message);
        public static void Status(string Message) => Write(ToolBoxLogCategory.Status, Message);
        public static void Network(string Message) => Write(ToolBoxLogCategory.Network, Message);
    }
}
