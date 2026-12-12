using Mirror;
using System;
using System.Collections.Generic;
using UnityEngine;
using static StarToolBox.ModuleComponents;

namespace StarToolBox
{
    /// <summary>收到服务端冷却进度。</summary>
    public interface IModCooldownReceiver
    {
        void OnClientCooldown(float PhaseEnd);
    }

    /// <summary>收到服务端施法状态。</summary>
    public interface IModCastStateReceiver
    {
        void OnClientCastState(float CastTime, byte Event);
    }

    /// <summary>收到服务端两个整数值。</summary>
    public interface IModValueReceiver
    {
        void OnClientValues(int A, int B);
    }

    /// <summary>通用模组事件接收器；Charm、Debuff、ActiveSkill 等都可以实现。</summary>
    public interface IModEventReceiver
    {
        void OnClientEvent(byte Event, Vector3 Pos, string S1, string S2);
    }

    /// <summary>
    /// 通用模组 RPC 框架：把 ModRpc 的通道名、事件负载、解析/广播逻辑集中在这里。
    /// 具体模组只需要在加载时设置 <see cref="ModId"/>，再实现上面的接口即可。
    /// 内容专属的 HUD/幻化同步放在各模组自己的网络类里，不进入工具库。
    /// </summary>
    public static class ModNetwork
    {
        public const byte KindCooldown = 0;
        public const byte KindCastState = 1;
        public const byte KindValues = 2;
        public const byte KindEvent = 3;
        public const byte KindWeaponTime = 4;
        public const byte SwingFxMoment = 0;

        /// <summary>模组 RPC 通道前缀，必须与 metadata.modId 一致。宿主在加载时设置。</summary>
        public static string ModId = "stars-toolbox";

        private static string RpcCharm => ModId + ":charm";
        private static string RpcSwingFx => ModId + ":swingFx";
        private static string RpcWeaponFx => ModId + ":weaponFx";
        private static string RpcBulletSpeed => ModId + ":bulletSpeed";

        private static readonly Dictionary<byte, Func<NewWeaponFireData?>> SwingFxSources = [];
        private static readonly Dictionary<byte, string> WeaponFxKeys = [];

        /// <summary>收到武器时间同步（KindWeaponTime）时触发；内容模组在这里写自己的计时字段。</summary>
        public static event Action<UnitAvatar, float, int>? WeaponTimeReceived;

        /// <summary>
        /// 注册通用 RPC 处理函数。RegisterRpc 是覆盖式的，重复调用无害。
        /// 内容模组自己的额外通道（HUD/幻化等）请自行用 ModRpc.RegisterRpc 注册。
        /// </summary>
        public static void RegisterHandlers()
        {
            ToolBoxLog.Network($"注册通用网络通道：{ModId}");
            ModRpc.RegisterRpc<NetworkBehaviour>(ModId, "charm", OnModCharmRpc);
            ModRpc.RegisterRpc<WeaponSimple>(ModId, "swingFx", OnModWeaponSwingFxRpc);
            ModRpc.RegisterRpc<UnitAvatar>(ModId, "weaponFx", OnModWeaponFxRpc);
            ModRpc.RegisterRpc<Bullet>(ModId, "bulletSpeed", OnModBulletSpeedRpc);
        }

        public static void RegisterClientHandlers()
        {
            RegisterHandlers();
        }

        /// <summary>把武器 FX 事件 id 映射到 ModFxPool 的 key（例如气阀触发/脉冲、风铸、暗影荆棘）。</summary>
        public static void RegisterWeaponFx(byte Event, string FxKey)
        {
            if (string.IsNullOrEmpty(FxKey)) return;
            WeaponFxKeys[Event] = FxKey;
        }

        /// <summary>服务端广播武器 FX；事件 id → FX key 由内容模组通过 RegisterWeaponFx 登记。</summary>
        public static void SendWeaponFx(uint OwnerNetId, Vector3 Position, byte Event)
        {
            UnitAvatar? Owner = Resolve<UnitAvatar>(OwnerNetId);
            if (Owner == null) return;
            ModRpc.Send(Owner, RpcWeaponFx, Writer =>
            {
                Writer.WriteByte(Event);
                Writer.WriteVector3(Position);
            });
        }

        private static void OnModWeaponFxRpc(UnitAvatar Owner, NetworkReader Reader)
        {
            if (NetworkServer.active) return;

            byte Event = Reader.ReadByte();
            Vector3 Position = Reader.ReadVector3();
            if (WeaponFxKeys.TryGetValue(Event, out string Key) && Key.Length > 0)
                ModFxPool.Spawn(Key, Position, Owner.isOwned ? 1 : 0);
        }

        /// <summary>服务端给模组子弹补发速度倍率；客户端写入 ModBulletSpeedDecay.StartScale。</summary>
        public static void SendBulletStartScale(Bullet Bullet, float StartScale)
        {
            if (!NetworkServer.active || Bullet == null) return;
            ModRpc.Send(Bullet, RpcBulletSpeed, Writer => Writer.WriteFloat(StartScale));
        }

        private static void OnModBulletSpeedRpc(Bullet Bullet, NetworkReader Reader)
        {
            // 主机本地已经改过同一个组件
            if (NetworkServer.active) return;
            float StartScale = Reader.ReadFloat();
            if (Bullet.TryGetComponent(out ModBulletSpeedDecay Decay))
                Decay.StartScale = StartScale;
        }

        /// <summary>
        /// 注册“按 Kind 生成刀光”所用的 ModFireData。每个客户端都要注册，服务端发送后才能解析。
        /// </summary>
        public static void RegisterSwingFx(byte Kind, Func<NewWeaponFireData?> Getter)
        {
            if (Getter == null) return;
            SwingFxSources[Kind] = Getter;
        }

        private static void OnModWeaponSwingFxRpc(WeaponSimple Weapon, NetworkReader Reader)
        {
            byte Kind = Reader.ReadByte();
            Vector3 Position = Reader.ReadVector3();
            Vector3 EulerAngles = Reader.ReadVector3();

            // 主机客户端也会收到，但本机已经直接生成过了
            if (NetworkServer.active) return;
            if (!SwingFxSources.TryGetValue(Kind, out Func<NewWeaponFireData?> Getter)) return;

            NewWeaponFireData? Data = Getter();
            if (Data == null) return;
            Weapon.CreateBasicAttackSwingFxFullyManual(Data, Position, EulerAngles);
        }

        private static void WriteCharmPayload(NetworkWriter Writer, byte Kind, byte Event, float Time, int A, int B, Vector3 Pos, string S1, string S2)
        {
            Writer.WriteByte(Kind);
            Writer.WriteByte(Event);
            Writer.WriteFloat(Time);
            Writer.WriteVarInt(A);
            Writer.WriteVarInt(B);
            Writer.WriteVector3(Pos);
            Writer.WriteString(S1 ?? string.Empty);
            Writer.WriteString(S2 ?? string.Empty);
        }

        private static void OnModCharmRpc(NetworkBehaviour Behaviour, NetworkReader Reader)
        {
            byte Kind = Reader.ReadByte();
            byte Event = Reader.ReadByte();
            float Time = Reader.ReadFloat();
            int A = Reader.ReadVarInt();
            int B = Reader.ReadVarInt();
            Vector3 Pos = Reader.ReadVector3();
            string S1 = Reader.ReadString();
            string S2 = Reader.ReadString();

            // 不能在这里因为 NetworkServer.active 直接 return：SendEventToOwner 需要主机自己的客户端处理（如 Lottery 提示）。
            if (Behaviour is Charm_Basic Charm)
            {
                switch (Kind)
                {
                    case KindCooldown:
                        (Charm as IModCooldownReceiver)?.OnClientCooldown(Time);
                        break;
                    case KindCastState:
                        (Charm as IModCastStateReceiver)?.OnClientCastState(Time, Event);
                        break;
                    case KindValues:
                        (Charm as IModValueReceiver)?.OnClientValues(A, B);
                        break;
                    case KindEvent:
                        (Charm as IModEventReceiver)?.OnClientEvent(Event, Pos, S1, S2);
                        break;
                }
                return;
            }

            // 非 Charm 的模组网络物体（如 CharacterDebuff、ActiveSkill）也可以接收事件
            if (Kind == KindEvent && Behaviour is IModEventReceiver Receiver)
            {
                Receiver.OnClientEvent(Event, Pos, S1, S2);
                return;
            }

            if (Kind == KindWeaponTime && !NetworkServer.active && Behaviour is UnitAvatar Avatar)
            {
                WeaponTimeReceived?.Invoke(Avatar, Time, B);
            }
        }

        /// <summary>服务端按 netId 找到目标组件；KindWeaponTime 的目标是 UnitAvatar，其余优先找 Charm，再找事件接收器。</summary>
        private static NetworkBehaviour? Resolve(uint NetId, byte Kind)
        {
            if (Kind == KindWeaponTime) return Resolve<UnitAvatar>(NetId);

            if (!NetworkServer.active || NetId == 0) return null;
            if (!NetworkServer.spawned.TryGetValue(NetId, out NetworkIdentity Identity) || Identity == null) return null;
            if (Identity.TryGetComponent(out Charm_Basic Charm)) return Charm;
            foreach (NetworkBehaviour Behaviour in Identity.GetComponents<NetworkBehaviour>())
            {
                if (Behaviour is IModEventReceiver) return Behaviour;
            }
            return null;
        }

        /// <summary>按 netId 取已 spawn 的指定 NetworkBehaviour；内容模组的扩展通道也会用到。</summary>
        public static T? Resolve<T>(uint NetId) where T : NetworkBehaviour
        {
            if (!NetworkServer.active || NetId == 0) return null;
            if (!NetworkServer.spawned.TryGetValue(NetId, out NetworkIdentity Identity) || Identity == null) return null;
            return Identity.TryGetComponent(out T Target) ? Target : null;
        }

        private static void SendCharm(uint NetId, byte Kind, byte Event = 0, float Time = 0f, int A = 0, int B = 0, Vector3 Pos = default, string S1 = "", string S2 = "")
        {
            NetworkBehaviour? Target = Resolve(NetId, Kind);
            if (Target == null) return;
            ModRpc.Send(Target, RpcCharm, Writer => WriteCharmPayload(Writer, Kind, Event, Time, A, B, Pos, S1, S2));
        }

        /// <summary>把“结束时刻”换算成 0~1 的剩余冷却比例（服务器/客户端时钟差由 NetworkTime 处理）。</summary>
        public static float ClientCooldown(float PhaseEnd, float Total)
        {
            if (PhaseEnd <= 0f) return 0f;
            return Mathf.Clamp01((PhaseEnd - (float)NetworkTime.time) / Total);
        }

        public static void SendCooldown(uint CharmNetId, float PhaseEnd)
        {
            SendCharm(CharmNetId, KindCooldown, Time: PhaseEnd);
        }

        public static void SendCastState(uint CharmNetId, float CastTime, byte Event)
        {
            SendCharm(CharmNetId, KindCastState, Event, CastTime);
        }

        public static void SendValues(uint CharmNetId, int A, int B = 0)
        {
            SendCharm(CharmNetId, KindValues, A: A, B: B);
        }

        /// <summary>服务端向所有客户端广播一次事件；目标 NetId 可以是 Charm，也可以是实现了 IModEventReceiver 的其他模组网络物体。</summary>
        public static void SendEvent(uint CharmNetId, byte Event, Vector3 Pos, string S1 = "", string S2 = "")
        {
            SendCharm(CharmNetId, KindEvent, Event, Pos: Pos, S1: S1, S2: S2);
        }

        /// <summary>服务端只向目标网络物体的拥有者发送一次事件。</summary>
        public static void SendEventToOwner(uint CharmNetId, byte Event, Vector3 Pos, string S1 = "", string S2 = "")
        {
            if (!NetworkServer.active || CharmNetId == 0) return;
            if (!NetworkServer.spawned.TryGetValue(CharmNetId, out NetworkIdentity Identity) || Identity == null) return;
            if (!Identity.TryGetComponent(out Charm_Basic Charm)) return;
            NetworkConnectionToClient? Conn = Charm.connectionToClient;
            if (Conn == null) return;
            ModRpc.SendTo(Conn, Charm, RpcCharm, Writer => WriteCharmPayload(Writer, KindEvent, Event, 0f, 0, 0, Pos, S1, S2));
        }

        public static void SendWeaponTime(uint AvatarNetId, float Time, float Progress)
        {
            SendCharm(AvatarNetId, KindWeaponTime, Time: Time, B: Mathf.RoundToInt(Progress * 1000f));
        }

        /// <summary>
        /// 服务端广播一次刀光。WeaponNetId 必须是已 spawn 的武器；主机不会重复生成（handler 里跳过 NetworkServer.active）。
        /// </summary>
        public static void SendWeaponSwingFx(uint WeaponNetId, byte Kind, Vector3 Position, Vector3 EulerAngles)
        {
            WeaponSimple? Weapon = Resolve<WeaponSimple>(WeaponNetId);
            if (Weapon == null) return;
            ModRpc.Send(Weapon, RpcSwingFx, Writer =>
            {
                Writer.WriteByte(Kind);
                Writer.WriteVector3(Position);
                Writer.WriteVector3(EulerAngles);
            });
        }
    }
}
