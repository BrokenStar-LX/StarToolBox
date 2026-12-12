using System;
using System.Collections.Generic;
using UnityEngine;
using static StarToolBox.ModuleComponents;

namespace StarToolBox
{
    /// <summary>
    /// 一条队伍共享属性的定义。
    /// 工具库会从每个玩家的 <see cref="SourceStatId"/> 读取属性，取全队最大值并按人数缩放
    /// （<see cref="ScaleByPlayerCount"/> 为 false 时跳过缩放），
    /// 结果写进 <see cref="AllPlayerStatus"/> 的 <see cref="Key"/> 键。
    /// 如果指定了 <see cref="TargetStatId"/>，该值还会加到目标属性上（例如全队暴击加到 CRITICAL）。
    /// </summary>
    public sealed class PartyStatDefinition
    {
        /// <summary>快照键，也是脚本里读取 AllPlayerStatus 时用的名字（如 "Defense"）。</summary>
        public string Key { get; }

        /// <summary>从玩家身上读取的源属性 id（如 ALL_PLAYER_DEFENSE）。</summary>
        public string SourceStatId { get; }

        /// <summary>可选：把这些共享属性加到哪个目标属性上（如 DAMAGE_REDUCTION）。</summary>
        public string? TargetStatId { get; }

        /// <summary>加到目标属性时的倍率（暴击 100 = 每 1 点共享暴击加 100 点 CRITICAL）。</summary>
        public int TargetScale { get; }

        /// <summary>
        /// 是否按玩家人数缩放共享值（原版默认行为）。
        /// false 时直接使用全队最大值，不乘人数系数，适合“固定共享”类属性。
        /// </summary>
        public bool ScaleByPlayerCount { get; }

        public PartyStatDefinition(string Key, string SourceStatId, string? TargetStatId = null, int TargetScale = 1,
            bool ScaleByPlayerCount = true)
        {
            this.Key = Key;
            this.SourceStatId = SourceStatId;
            this.TargetStatId = TargetStatId;
            this.TargetScale = TargetScale;
            this.ScaleByPlayerCount = ScaleByPlayerCount;
        }
    }

    /// <summary>
    /// 队伍共享属性提供者接口。内容模组实现它并注册到 <see cref="PartyStatsRegistry"/>，
    /// 工具库不需要知道具体有哪些属性。
    /// </summary>
    public interface IPartyStatProvider
    {
        IEnumerable<PartyStatDefinition> GetPartyStats();
    }

    /// <summary>队伍共享属性快照：工具库只按注册的 Key 存值，不绑定任何具体属性名。</summary>
    public sealed class AllPlayerStatus
    {
        private readonly Dictionary<string, int> Values;

        public int this[string Key] =>
            Key != null && Values.TryGetValue(Key, out int Value) ? Value : 0;

        public AllPlayerStatus(Dictionary<string, int> Values)
        {
            this.Values = Values ?? new Dictionary<string, int>(StringComparer.Ordinal);
        }

        public AllPlayerStatus() : this(new Dictionary<string, int>(StringComparer.Ordinal))
        {
        }

        public bool SameAs(AllPlayerStatus Other)
        {
            if (Other == null || Values.Count != Other.Values.Count) return false;
            foreach (KeyValuePair<string, int> Pair in Values)
            {
                if (!Other.Values.TryGetValue(Pair.Key, out int Value) || Value != Pair.Value) return false;
            }
            return true;
        }
    }

    /// <summary>
    /// 队伍共享属性注册表与聚合器。
    /// 内容模组注册自己的 <see cref="PartyStatDefinition"/>；工具库负责收集全队最大值、
    /// 人数缩放，并维护“目标属性 → 共享值”的读取器。
    /// </summary>
    public static class PartyStatsRegistry
    {
        private static readonly List<PartyStatDefinition> DefinitionList = [];
        private static readonly Dictionary<string, PartyStatDefinition> ByKey = new(StringComparer.Ordinal);

        public static IReadOnlyList<PartyStatDefinition> Definitions => DefinitionList;

        /// <summary>最近一次收集的队伍共享属性快照；属性计算管线直接读这里，避免每次查询都扫描全队。</summary>
        public static AllPlayerStatus Current { get; private set; } = new();

        /// <summary>注册一个提供者。重复注册同一 Key 会覆盖旧定义。</summary>
        public static void Register(IPartyStatProvider Provider)
        {
            if (Provider == null) return;
            foreach (PartyStatDefinition Definition in Provider.GetPartyStats())
            {
                Add(Definition);
            }
        }

        /// <summary>直接注册单条定义（不想写 provider 类时用）。</summary>
        public static void Register(PartyStatDefinition Definition)
        {
            Add(Definition);
        }

        private static void Add(PartyStatDefinition Definition)
        {
            if (Definition == null || string.IsNullOrEmpty(Definition.Key) || string.IsNullOrEmpty(Definition.SourceStatId)) return;

            if (ByKey.TryGetValue(Definition.Key, out PartyStatDefinition Existing))
            {
                int Index = DefinitionList.IndexOf(Existing);
                DefinitionList[Index] = Definition;
            }
            else
            {
                DefinitionList.Add(Definition);
            }
            ByKey[Definition.Key] = Definition;

            if (!string.IsNullOrEmpty(Definition.TargetStatId))
                RegisterTarget(Definition.TargetStatId, Definition.Key, Definition.TargetScale);
        }

        /// <summary>
        /// 单独注册“共享属性 Key → 目标属性 id”的映射。
        /// 内容模组也可以用 PartyStatDefinition.TargetStatId 在注册定义时一并完成。
        /// </summary>
        public static void RegisterTarget(string TargetStatId, string Key, int Scale = 1)
        {
            if (string.IsNullOrEmpty(TargetStatId) || string.IsNullOrEmpty(Key)) return;
            EffectConstant.PartyStatsGetter[TargetStatId] = Stats => Stats[Key] * Scale;
        }

        /// <summary>清空注册（工具库卸载/重新初始化时用）。</summary>
        public static void Clear()
        {
            DefinitionList.Clear();
            ByKey.Clear();
            EffectConstant.PartyStatsGetter.Clear();
            Current = new AllPlayerStatus();
        }

        /// <summary>重新收集并缓存队伍属性；发生变化时返回 true。</summary>
        public static bool RefreshCurrent()
        {
            AllPlayerStatus NewValue = Collect();
            if (Current.SameAs(NewValue)) return false;
            Current = NewValue;
            return true;
        }

        /// <summary>
        /// 收集当前全队的共享属性快照：每个 Key 取所有玩家中的最大值，再按人数缩放。
        /// 人数不含自己：k = 除自己外的队友数。k = 0 时 1 倍；
        /// 否则乘 1.5 × H(k)/k（辅助位补偿：1 名队友时基础 1.5 倍，
        /// 之后按调和递减，合计随人数增加但边际收益递减）。
        /// 注册时 ScaleByPlayerCount=false 的定义跳过缩放，直接使用最大值。
        /// </summary>
        public static AllPlayerStatus Collect()
        {
            Dictionary<string, int> Values = new(StringComparer.Ordinal);

            int Others = Math.Max(0, PlayerSpawner.MultiplayerList.Count - 1);
            float Mult = 1f;
            if (Others > 0)
            {
                float Harmonic = 0f;
                for (int i = 1; i <= Others; i++)
                    Harmonic += 1f / i;
                Mult = 1.5f * Harmonic / Others;
            }

            foreach (PartyStatDefinition Definition in DefinitionList)
            {
                // 与原实现一致：从 0 起取最大值，负值不参与队伍共享。
                int Max = 0;
                foreach (PlayerSpawner Spawner in PlayerSpawner.MultiplayerList)
                {
                    PlayerAvatar Player = Spawner.PlayerAvatar;
                    if (Player == null) continue;
                    Max = Math.Max(Max, Player.GetCustomStatUnsafe(Definition.SourceStatId));
                }
                Values[Definition.Key] = Definition.ScaleByPlayerCount ? (int)(Max * Mult) : Max;
            }
            return new AllPlayerStatus(Values);
        }

        /// <summary>把共享值加到目标属性上；没有注册目标映射时返回 0。</summary>
        public static int GetTargetBonus(string TargetStatId, AllPlayerStatus Status)
        {
            if (Status == null || string.IsNullOrEmpty(TargetStatId)) return 0;
            return EffectConstant.PartyStatsGetter.TryGetValue(TargetStatId, out Func<AllPlayerStatus, int> Getter)
                ? Getter(Status)
                : 0;
        }
    }
}
