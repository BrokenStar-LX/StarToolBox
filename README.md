# 星的工具库 / Star's ToolBox

SPMod 的前置工具库。单独订阅不会改变任何玩法；它只提供通用工具、内容注册接口、触发器与元素扩展接口。

## 功能一览

### 内容构造与注册
- `ModItem`：神器/药水/自定义物品；自动分配 ID、补图标、创建 prefab；支持自定义价格、双持、女巫商店、不可丢弃。
- 图鉴/抽取控制：`SetCannotBeReward()`（图鉴可见但不进随机池）、`SetLocked()` + 自定义解锁条件。
- 物品数据库覆盖：`RegisterItemRarities` / `RegisterItemStatuses` 批量修改原版物品稀有度、价格和成长数据。
- `ModWeapon`：复制原版武器模板、改攻击组/强化来源/弩参数/换皮；数据库回调结束后自动创建并注册。
- `ModFireData`：普通/冲刺/特殊/拔刀/多段命中/刀光换皮等攻击数据构造。
- `ModBullet`：复制原版子弹、换贴图/帧、速度、伤害 ID、生成/命中/销毁/尾迹 FX。
- `ModActiveSkill`：创建主动技能 prefab/实体，并可直接绑定到 `Charm_Magic`。
- `ModKeyWord` / `ModDamageKey`：关键词、Status、伤害统计条目及图标。
- `ModMiracle` / `ModItemCategory` / `ModHardModeShardEntity` / `ModEffectHUD` / `ModCharacterDebuff` / `ModUnitAvatar`：奇迹、连击分类、困难模式碎片、HUD、减益、单位模板。
- `ModFxPool`：通用 Sprite FX 对象池；进存档自动补登记。

### 元素扩展
- `ElementRegistry`：注册新的伤害元素（属性、颜色、UI 模板、关键词、玩家出生默认值）。
- 自动接入最高元素判定、元素伤害倍率、属性面板元素栏、元素颜色和 `AvatarStatsHooker`。
- `ElementBonus`：接管最高元素加成计算，支持 `STAT_HIGHESTELEMENTAL` 通用属性。

### 属性与队伍
- `GetStatMultiplier`（1 + stat%）、`GetStatPercent`（stat%）等常用属性读取。
- `CustomStatPipeline`：`Add` / `Mult` / `MultAdd` / `Finally` 四阶段自定义属性计算，统一处理队伍属性、属性增幅和服装 key。
- `CommonStats`：通用模组属性词条、显示名、倍率与累计逻辑。
- `PartyStatsRegistry`：队伍共享属性注册、全队最大值 + 人数缩放、快照缓存。
- 武器/服装判定：`IsWeapon` / `IsWeaponUseNet` / `CostumeSkinUse`；`CostumeSkins` 提供原版皮肤名 ↔ GUID 映射。

### 触发器与游戏事件
- 从城镇进入地牢、金钱花费/获得、喝药、太阳剑加剑、技能创建、物品生成列表、电/等离子减益伤害、BOSS 击败。
- `TrimAppearedItems`：生成物品后自动裁剪 `appearedItems` 到 `appearLimit`。
- `GameTriggers` 与 `ToolBoxEvents` 都是服务端检测，内容模组只订阅事件。

### 战斗与武器辅助
- `WeaponAttackTracker`：记录玩家当前武器和 Basic/Special/Dash 攻击下标。
- 四类攻击修改器接口：弹幕、连发弹幕、近战、特殊投射物。
- `DaggerGauge`：匕首系怒气/蓄力槽工具。
- 组合效果常量与 `GetComboEffect` / `GetComboEffect<T>`。
- `ResetPassiveStat`、伤害/减益倍率、元素最高值等通用扩展。

### 资源、皮肤与网络
- 内嵌 Sprite 加载、TMP 关键词图标注入、`Skin` 通用贴图替换框架。
- `ModNetwork`：通用 ModRpc 事件、冷却、施法状态、刀光、武器 FX。
- `ModPrefabSync`：`NetworkClient.GetPrefab` 兜底，以及 `Instantiate` 克隆后补 `NetworkIdentity`/assetId、激活模板复制体。
- 运行时资产 ID、模组 prefab 注册、玩家武器/服装/关键词状态表。

### 调试与配置
- `ToolBoxConfig`：General / Weapon / Dungeon / Boss / Bullet / Item / Miracle / Charm / Costume / Skill / Passive / Status / Network 分类调试开关。
- `ToolBoxLog`：按分类输出，未开启时零开销。
- F2 开发者命令行、F3 自定义属性显示、F4 按分类 dump、F5 怪物 dump。

## 构建

需要 .NET SDK 和 Sephiria 的 `Sephiria_Data/Managed` 原版 DLL。

默认按 `..\..\..\SteamLibrary\steamapps\common\Sephiria\Sephiria_Data\Managed` 查找；如果仓库不在这个目录结构下，构建时传 `SephiriaManagedPath`：

```bash
dotnet build StarToolBox.csproj -c Release \
  -p:SephiriaManagedPath="C:\Path\To\Sephiria_Data\Managed"
```

## 部署

1. 编译本工程，得到 `bin/Debug/netstandard2.1/StarToolBox.dll`。
2. 和本目录的 `metadata.json` 一起放到 `Sephiria/WorkshopLocal/StarToolBox/`。
3. SPMod 的 `metadata.json` 必须声明依赖（`mod` 对象内）：

```json
"dependencies": [
  { "modId": "stars-toolbox" }
]
```

游戏会先加载工具库，再加载 SPMod。SPMod 编译时通过 `ProjectReference` 引用本工程，但发布包不需要把 StarToolBox.dll 拷进 SPMod 文件夹。

## 目录与职责

| 文件 | 作用 |
| --- | --- |
| `StarToolBoxMod.cs` | 工具库入口：初始化 Config/注册表、打通用 Harmony 补丁、订阅数据库加载回调。 |
| `Core/ToolBoxRuntime.cs` | 与宿主之间的运行时桥接：日志、资源程序集、资产 ID、玩家武器/关键词/投影物等状态字典。 |
| `Core/ToolBoxConfig.cs` | 工具库模组选项 + 分类调试日志：`DebugLogging` / `DebugWeapon` / `DebugItem` 等设置项与 `ToolBoxLog.Weapon` / `Item` / … 共用一张分类表，未开启时零开销。 |
| `Content/ToolBoxContent.cs` | 通用内容注册表 + 写数据库的 Harmony 补丁（原 `ContentPatches`）：物品、武器、奇迹、关键词、伤害 ID、分类、困难碎片、EffectHUD、减益，以及物品稀有度/成长数据覆盖。 |
| `Content/Stats/CommonStats.cs` | 通用属性词条的显示名、关键词/Status、倍率与累计逻辑；六个属性 id 常量位于 `Tool/TextFile.cs` 的「通用模组属性文本」区。 |
| `Content/Stats/PartyStats.cs` | 队伍共享属性注册表：内容模组实现 `IPartyStatProvider` 注册 `PartyStatDefinition`；工具库只按 key 存 `AllPlayerStatus` 字典、取全队最大值并按人数缩放，不绑定具体属性名。 |
| `Content/Stats/CustomStatPipeline.cs` | 通用模组属性计算管线：`OnAdd` / `OnMult` / `OnMultAdd` / `OnFinally` 四阶段注册；工具库统一应用队伍共享属性、属性增幅和服装 key，并接管 `GetCustomStatUnsafe`。 |
| `Content/CostumeSkins.cs` | 原版服装皮肤资源名 ↔ skinID/GUID 映射；`TryGetId` / `TryGetName` 供 `CostumeSkinUse` 和内容模组查询。 |
| `Content/DebuffReplace.cs` | 减益规则：`DebuffReplaceRule`（原减益类型[]、新减益、条件）统一在 `ApplyDebuff` 前缀替换；`DebuffMatchRegistry` 注册自定义类型匹配，补充 `GetMatchDebuffType` 的内置判定。 |
| `Elements/ElementRegistry.cs` | 基础元素注册表：原版四元素内置，模组可追加（SPMod 的风走这里）。 |
| `Elements/ElementPatches.cs` | 元素相关补丁：`ElementBonus` 最高元素结算（含 `STAT_HIGHESTELEMENTAL`）、`WeaponSimple.GetRelatedStatMultiplier` 属性读取 + 属性面板元素栏/BASE-AMP tooltip/`AvatarStatsHooker`。 |
| `Elements/EffectConstant.cs` | 通用颜色、元素基础表（`BaseStatsName` / `BaseStatusToElemental`）、队伍属性读取器。 |
| `Events/GameEvents.cs` | 通用触发器 + 游戏事件：`OnEnterDungeonFromTown`、`OnMoneyChanged`、`OnMoneySpent` / `OnMoneyGained`、`OnDrinkPotion`、`OnFlameSwordAddSword`、`OnSkillCreatedServerside`、`OnGenerateItemsList`、`OnElectricDebuffAttack`、`OnBossDefeated`。 |
| `Debug/ToolBoxDebug.cs` | 调试热键与 dump 框架：F2 开关内置开发者命令行，F3 切换自定义属性显示，F4 按分类 dump，F5 dump 怪物；内置数据库 dump 段落也在这里，热键只在 `Enable()` 后生效。 |
| `Weapons/WeaponHooks.cs` | 武器攻击钩子：`WeaponAttackTracker` + 四类 `IBulletFireModifier` / `IBulletBurstFireModifier` / `IMeleeFireModifier` / `ISpecialProjectileFireModifier` 的注册与派发。 |
| `Weapons/WeaponIDs.cs` | 原版武器 ID 与元素判定扩展方法；模组武器 ID 留在各模组自己的 `ModWeaponIDs`。 |
| `Weapons/DaggerGauge.cs` | 匕首系怒气/蓄力槽通用工具：`DaggerGauge.ModAddFurey`、`DaggerGauge.UpdateDaggerGauge`、`DaggerFuryColor`。 |
| `Tool/Tools.cs` | 通用扩展方法：武器 addon、伤害倍率、元素判定、贴图加载、TMP 图标注入、`GetStatMultiplier`（1 + stat%）/ `GetStatPercent`（stat%）、`CostumeSkinUse`、`GetComboEffect` / `GetComboEffect<T>`、`TrimAppearedItems` 等。 |
| `Tool/TextFile.cs` | 原版玩家属性 id（对应旧 SPMod TextFile 第 12-211 行），以及原版全部 22 个组合效果分类常量（`Combo_Academy` / `Combo_Alchemy` / … / `Combo_Windsong`）。 |
| `Tool/Network/ModNetwork.cs` | 通用 ModRpc 框架：事件、冷却、施法状态、刀光、武器 FX。 |
| `Tool/Network/ModPrefabSync.cs` | 模组预制体联机同步：`NetworkClient.GetPrefab` 从 `RegisteredPrefabs` 兜底；`Object.Instantiate` 克隆后补 `NetworkIdentity`/assetId 并激活 `ModSpawnTemplate` 复制体。 |
| `Tool/Skin.cs` | 通用贴图替换框架（FixPivot + Animator2D Harmony 补丁）。 |
| `Tool/Components/ModuleComponents.*.cs` | 通用内容构造器，拆成 partial：`Components`（顶层组件/数据）、`Items`（物品/关键词/技能）、`Weapons`（武器）、`Bullets`（弹幕）、`FireData`（攻击数据）、`Effects`（EffectHUD/减益/FX，含 `ModFxVisibility` 的 `SpriteFx_Simple.SetColor` 底色同步）、`Core`（奇迹/分类/单位/通用数据）。 |

## 内容模组接入示例

```csharp
// 注册内容（通常在 OnModLoaded 最早期）
ToolBoxContent.RegisterItems(ModItemList, data => !data.IsCharm || ModConfig.Instance.ModifyCharm);
ToolBoxContent.RegisterWeapons(ModWeaponList, _ => ModConfig.Instance.EnableWeaponModifier);
ToolBoxContent.RegisterMiracles(ModMiracleList, () => ModConfig.Instance.ModifyMiracle);
ToolBoxContent.RegisterKeywords(ModKeywordList);
ToolBoxContent.RegisterDamageKeys(ModDamageKeyList);

// 隐藏原版物品：数据库初始化时设为 Hidden，玩家出生/换装后也会从解锁列表移除
ToolBoxContent.RegisterHiddenItems(MyDisabledItemIds);

// 已注册的模组物品会在 PlayerSpawner.OnStartServer 后自动补解锁，
// 不需要再自己写 PlayerSpawner 补丁（原版只遍历 Resources 里的物品）。

// 预制体联机同步由工具库统一处理，内容模组只需要让 ModuleComponents 正常登记 prefab；
// 不需要再自己补 NetworkClient.GetPrefab / Object.Instantiate。

// 武器由工具库在 OnLoadWeaponDatabase 回调结束后自动创建：
// 此时内容模组已经改完原版模板，且 WeaponDatabase 还没开始构建强化/派生表。
// 不要在 OnLoadWeaponDatabase 里手动调用 CreateWeapons。
// 如果需要在武器创建后做二次修改，订阅 WeaponsCreated：
ToolBoxContent.WeaponsCreated += () => { /* 修改已创建的 ModWeapon.WeaponEntity */ };

// 武器判定：不传 bool 是纯工具；需要跟自己的配置联动时用带 bool 的重载
// 服装判定：CostumeSkinUse 的第四个参数就是 Enabled，默认 true
bool IsModWeapon = Player.IsWeapon(WeaponId);                                  // 纯工具
bool IsModWeaponIfEnabled = Player.IsWeapon(MyConfig.EnableWeaponModifier, WeaponId); // 带开关
bool HasSkin = Tools.CostumeSkinUse(Player.Name, "Turtle_2", false);           // 纯工具
bool HasSkinIfEnabled = Tools.CostumeSkinUse(Player.Name, "Turtle_2", false, MyConfig.EnableCostumeModifier); // 带开关

// 新增元素（以风为例）
ElementRegistry.Register("STAT_WINDDAMAGE", (EDamageElementalType)100, windColor, "LIGHTNING_DAMAGE",
    StatsPanelHookId: "STAT_WINDDAMAGE", KeywordId: "WindDamage",
    ShowInStatsPanel: true, EnableStatHook: true,
    DefaultPlayerValue: () => KeywordDatabase.GetConstValue("playerDefaultElementalDamage", true));
// 注册的扩展元素颜色会自动写进 CombatManager.elementalColors，不需要再写 CombatManager 补丁。
// DefaultPlayerValue 会在玩家出生时由工具库自动加进该元素属性。

// 队伍共享属性：实现接口后注册，具体读哪些属性由内容模组决定
public sealed class MyPartyStats : IPartyStatProvider
{
    public IEnumerable<PartyStatDefinition> GetPartyStats()
    {
        // 快照键、源属性 id、目标属性 id（可选）、目标倍率（可选）
        yield return new PartyStatDefinition("Defense", "ALL_PLAYER_DEFENSE", TextFile.DamageReduction);
        yield return new PartyStatDefinition("Crit", "ALL_PLAYER_CRIT", TextFile.Critical, 100);
    }
}
PartyStatsRegistry.Register(new MyPartyStats());

// 减益替换：满足条件时把原减益换成新减益
DebuffReplaceRegistry.Register(new DebuffReplaceRule(
    [typeof(CharacterDebuff_Electric)],
    () => CombatManager.Instance?.frostbiteDebuffPrefab,
    caster => caster.GetCustomStatUnsafe("STAT_ELECTRICICE") > 0));

// 额外的减益类型匹配：电冰体激活时，冻伤在判定上视为燃烧/触电
DebuffMatchRegistry.Register((debuff, player, baseType) =>
    player.GetCustomStatUnsafe("STAT_ELECTRICICE") > 0
    && debuff is CharacterDebuff_Frostbite
    && (baseType == typeof(CharacterDebuff_Burn) || baseType == typeof(CharacterDebuff_Electric)));

// 武器攻击修改器：NewWeaponFireData 本身不带攻击类型，
// 工具库已把 WeaponAttackInfo（武器 ID / Basic|Special|Dash / 下标）作为最后一个参数传入
public sealed class MyBulletModifier : IBulletFireModifier
{
    public bool InstantiateProjectile_Prefix(NewWeaponFireData_Bullet __instance, EDamageFromType damageFromType,
        ref float damage, string damageId, bool canBeTransparentOnMultiplayer, UnitAvatar owner,
        Vector2 motionFrom, Vector2 motionTo, float height, List<CombatBehaviour> sharedTarget,
        Action<CombatBehaviour, DamageInstance, ProjectileBase> onAttack, float rangeBonus,
        ref EDamageElementalType elementalType, ref Action<int, ProjectileBase> onCreateAttack,
        float swingMultiplier, float finalDamageMultiplier, WeaponAttackInfo AttackInfo)
    {
        if (AttackInfo.HasWeapon && AttackInfo.HasAttack)
        {
            // AttackInfo.WeaponId / AttackInfo.AttackType / AttackInfo.AttackIndex
        }
        return true; // false 会截断原方法
    }
}
WeaponFireModifierRegistry.Register(new MyBulletModifier());

// 自定义属性四阶段：增加/减少 → 乘/除 → 获取量 → 最终结算
CustomStatPipeline.OnAdd += (UnitAvatar player, string id, ref int result, string skinKey) => { /* ... */ };
CustomStatPipeline.OnMult += (UnitAvatar player, string id, ref int result, string skinKey) => { /* ... */ };
CustomStatPipeline.OnMultAdd += (UnitAvatar player, string id, ref int result, string skinKey) => { /* ... */ };
CustomStatPipeline.OnFinally += (UnitAvatar player, string id, ref int result, string skinKey) => { /* ... */ };

// 分类调试日志：开关在 设置 → 模组设置 → 星的工具库 里；没开时方法立即返回
ToolBoxLog.Item($"注册物品：{Item.name} ID={Item.id}");
ToolBoxLog.Weapon($"攻击触发：{WeaponId}");
ToolBoxLog.Network($"发送 HUD：{Player.netId}");

// 也可以直接读分类开关，自己决定是否拼接耗时字符串
if (ToolBoxConfig.Instance.DebugBullet)
{
    ToolBoxLog.Bullet($"生成弹幕：{PrefabName}");
}

// 工具库日志直接走 Unity 的 Debug.Log/LogWarning/LogError，不需要宿主转发。

// 通用游戏事件
ToolBoxEvents.OnMoneyChanged += (UnitAvatar avatar, int oldMoney, int newMoney) => { /* 原始前后值 */ };
ToolBoxEvents.OnMoneySpent += (UnitAvatar avatar, int down) => { /* 花费叶子 */ };
ToolBoxEvents.OnMoneyGained += (UnitAvatar avatar, int add) => { /* 获得叶子 */ };
ToolBoxEvents.OnDrinkPotion += (UnitAvatar avatar, NewItemOwnInstance item) => { /* 喝药 */ };
ToolBoxEvents.OnGenerateItemsList += (Sephirite sephirite, UnitAvatar avatar) =>
{
    // 可以追加 appearedItems / 提高 appearLimit；工具库会在 GenerateItems 结束后统一裁剪到 appearLimit
};
ToolBoxEvents.OnElectricDebuffAttack += (CharacterDebuff debuff, UnitAvatar target, int stack, float ratio, bool isPlasma) =>
{
    // 电（isPlasma=false）和等离子（true）减益的 Attack 都会走这里
};
ToolBoxEvents.OnBossDefeated += (BossSpawner spawner, UnitAvatar boss, string bossName) =>
{
    // 挂在 BossSpawner.ServerEndBossDramaticDie 上，和 BossRush 楼层判定同一时机；
    // bossName 已去掉 "(Clone)"。
};

// 调试 dump：启用热键后按分类追加自己的数据
ToolBoxDebug.Enable();
ToolBoxDebug.RegisterSection(DebugDumpCategory.Monster, "MyMonster", () =>
    MyMonsterList.Select(M => $"—怪物名称：{M.Name} 生命值：{M.Life}").ToList());

// 触发器
GameTriggers.OnEnterDungeonFromTown += OnEnterDungeon;

// 网络通道（每个使用 ModNetwork 的模组设置自己的 modId）
ModNetwork.ModId = "your-mod-id";
ModNetwork.RegisterHandlers();
```

### 宿主可选挂接

工具库自己维护通用状态，只有内容模组独有的东西才需要挂接：

- `RegisterSpriteSource(assembly, prefix)`：嵌入资源前缀（例如 `SPMod.Sprites.`）。
- `ModTooltipProvider`：内容模组自己的本地化富文本格式化；未挂接时退回纯文本。

电冰体这类内容独有属性不再挂接：`GetMatchDebuffType(debuff, player, baseType, electricIceStatId)` 由调用方直接传属性 id。
武器/服装的“是否启用修改”属于内容模组自己的配置，工具库不感知：内容模组决定是否往 `PlayerWeaponIds` / `CostumeSkinKeys` 写值即可。

以下状态已经由工具库自己维护，内容模组直接读写字典即可，不需要再赋值：

- `PlayerWeaponIds` / `CostumeSkinKeys` / `CrossbowFireTimes`：内容模组在武器/服装逻辑里写入。
- `KeyWordToStatusNames`：工具库在 `OnAllDatabasesReady` 自动构建（原版状态 + 注册的模组关键词）。
- `Projectiles`：工具库在调试模式（`ToolBoxDebug.DisplayCustomStats`）下自动缓存见过的子弹/近战预制体。

“武器直接伤害”“近战伤害”直接使用工具库 `TextFile.DirectWeaponDamage` / `MeleeDamage` 常量，不再由宿主注入。轮回层数等独有公式留在内容模组自己的工具类里。

## 注意

- 工具库不引用任何内容模组；内容模组也不能被工具库反向引用。
- 所有 Harmony 补丁只属于工具库程序集，由 `StarToolBoxMod.OnModLoaded` 统一 `PatchAll`。
- 修改 `metadata.json` 的版本号后，依赖方若写了精确版本需要同步升级；依赖项不写 `version` 表示接受任意版本。
