namespace StarToolBox
{
    /// <summary>
    /// 原版玩家属性名常量（对应 SPMod 旧 TextFile.cs 第 12-211 行）。
    /// 这里的字符串就是 StatusDatabase / 存档 / 状态里使用的 stat id，大小写必须与游戏一致。
    /// 模组自定义属性（STAT_ 前缀、风属性等）不放在这里，留在各自模组的 ModText 中。
    /// </summary>
    public static class TextFile
    {
        #region 原版属性文本
        /// <summary>物理伤害</summary>
        public const string PhysicalDamage = "PHYSICALDAMAGE";
        /// <summary>火焰伤害</summary>
        public const string FireDamage = "FIREDAMAGE";
        /// <summary>冰霜伤害</summary>
        public const string IceDamage = "ICEDAMAGE";
        /// <summary>闪电伤害</summary>
        public const string LightningDamage = "LIGHTNINGDAMAGE";
        /// <summary>无视防御伤害</summary>
        public const string TrueDamage = "TRUEDAMAGE";
        /// <summary>所有伤害加成</summary>
        public const string AllDamageBonus = "ALLDAMAGEBONUS";
        /// <summary>生命偷取</summary>
        public const string HpSteal = "HPSTEAL";
        /// <summary>生命恢复</summary>
        public const string HpRegen = "HPREGEN";
        /// <summary>放弃奖励骰子</summary>
        public const string GiveUpRewardDice = "GIVEUPREWARDDICE";
        /// <summary>Boss奖励骰子</summary>
        public const string BossRewardDice = "BOSSREWARDDICE";
        /// <summary>抽卡免费刷新</summary>
        public const string FreeItemReroll = "FREEITEMREROLL";
        /// <summary>额外物品选择</summary>
        public const string ExtraItemChoices = "EXTRAITEMCHOICES";
        /// <summary>额外奇迹选择</summary>
        public const string ExtraMiracleChoices = "EXTRAMIRACLECHOICES";
        /// <summary>额外武器选择</summary>
        public const string ExtraWeaponChoices = "EXTRAWEAPONCHOICES";
        /// <summary>幸运值</summary>
        public const string Luck = "LUCK";
        /// <summary>水果串数量上限</summary>
        public const string FruitCount = "FRUITCOUNT";
        /// <summary>对Boss伤害加成</summary>
        public const string EliteDamage = "ELITEDAMAGE";
        /// <summary>蓝宝石掉落增加</summary>
        public const string SapphireBonus = "SAPPHIREBONUS";
        /// <summary>武器伤害</summary>
        public const string FinalWeaponDamage = "FINALWEAPONDAMAGE";
        /// <summary>特殊攻击伤害</summary>
        public const string SpecialAttackDamageBonus = "SPECIALATTACKDAMAGEBONUS";
        /// <summary>普通攻击伤害</summary>
        public const string BasicAttackDamageBonus = "BASICATTACKDAMAGEBONUS";
        /// <summary>最后一击造成的伤害</summary>
        public const string LastBasicAttackDamage = "LASTBASICATTACKDAMAGE";
        /// <summary>十字弩弹匣容量</summary>
        public const string CrossbowAmmo = "CROSSBOWAMMO";
        /// <summary>十字弩额外弹夹</summary>
        public const string CrossbowAdditionalMagazine = "CROSSBOWADDITIONALMAGAZINE";
        /// <summary>特殊攻击消耗减少</summary>
        public const string SpecialAttackCostReduction = "SPECIALATTACKCOSTREDUCTION";
        /// <summary>十字弩装填速度</summary>
        public const string CrossbowReloadSpeed = "CROSSBOWRELOADSPEED";
        /// <summary>特殊攻击范围</summary>
        public const string SpecialAttackRange = "SPECIALATTACKRANGE";
        /// <summary>特殊攻击速度</summary>
        public const string SpecialAttackSpeed = "SPECIALATTACKSPEED";
        /// <summary>旋风斩蓄力速度</summary>
        public const string SpecialAttackChargeSpeed = "SPECIALATTACKCHARGESPEED";
        /// <summary>冲刺次数转化为武器造成的伤害</summary>
        public const string WeaponDamageBonusByDashCount = "WEAPONDAMAGEBONUSBYDASHCOUNT";
        /// <summary>攻击速度</summary>
        public const string AttackSpeed = "ATTACKSPEED";
        /// <summary>武器范围</summary>
        public const string WeaponRange = "WEAPONRANGE";
        /// <summary>冲刺攻击伤害</summary>
        public const string DashAttackDamageBonus = "DASHATTACKDAMAGEBONUS";
        /// <summary>专注获取次数</summary>
        public const string DaggerTranceBonus = "DAGGERTRANCEBONUS";
        /// <summary>冲刺次数</summary>
        public const string DashCount = "DASHCOUNT";
        /// <summary>冲刺恢复速度</summary>
        public const string DashRecovery = "DASHRECOVERY";
        /// <summary>冲刺无敌时间</summary>
        public const string DashInvincibleTimeBonus = "DASHINVINCIBLETIMEBONUS";
        /// <summary>冲刺速度加成</summary>
        public const string DashSpeedBonusPercent = "DASHSPEEDBONUSPERCENT";
        /// <summary>无限魔力</summary>
        public const string InfinityMP = "INFINITYMP";
        /// <summary>最大魔法加成</summary>
        public const string FinalMP = "FINALMP";
        /// <summary>MP回复速度</summary>
        public const string MPRegen = "MPREGEN";
        /// <summary>吸取MP</summary>
        public const string MPSteal = "MPSTEAL";
        /// <summary>消耗MP伤害</summary>
        public const string MPSkillDamage = "MPSKILLDAMAGE";
        /// <summary>MP恢复效率</summary>
        public const string MPRegenMultiple = "MPREGENMULTIPLE";
        /// <summary>魔法书伤害</summary>
        public const string MagicDamageBonus = "MAGICDAMAGEBONUS";
        /// <summary>魔法暴击率</summary>
        public const string MagicCritical = "MAGICCRITICAL";
        /// <summary>魔法暴击伤害</summary>
        public const string MagicCriticalDamageBonus = "MAGICCRITICALDAMAGEBONUS";
        /// <summary>魔法书回复速度</summary>
        public const string CooldownRecoverySpeed = "COOLDOWNRECOVERYSPEED";
        /// <summary>闪避率</summary>
        public const string Evasion = "EVASION";
        /// <summary>闪避率倍率</summary>
        public const string EvasionRateReduction = "EVASIONRATEREDUCTION";
        /// <summary>防御转伤害</summary>
        public const string DefenseToAttack = "DEFENSETOATTACK";
        /// <summary>防御力</summary>
        public const string DamageReduction = "DAMAGEREDUCTION";
        /// <summary>荆棘</summary>
        public const string Thorns = "THORNS";
        /// <summary>韧性</summary>
        public const string Toughness = "TOUGHNESS";
        /// <summary>护盾获得量加成</summary>
        public const string ShieldGain = "SHIELDGAIN";
        /// <summary>太阳剑额外触发次数</summary>
        public const string FlameSwordAdditionalAttack = "FLAMESWORDADDITIONALATTACK";
        /// <summary>太阳剑额外触发次数-武器</summary>
        public const string FlameSwordAdditionalAttackFromWeapon = "FLAMESWORDADDITIONALATTACKFROMWEAPON";
        /// <summary>太阳剑额外触发次数-魔法</summary>
        public const string FlameSwordAdditionalAttackFromMagic = "FLAMESWORDADDITIONALATTACKFROMMAGIC";
        /// <summary>太阳剑暴击率</summary>
        public const string FlameSwordCritical = "FLAMESWORDCRITICAL";
        /// <summary>太阳剑无视防御</summary>
        public const string FlameSwordIgnoreDefense = "FLAMESWORDIGNOREDEFENSE";
        /// <summary>太阳剑概率增强</summary>
        public const string FlameSwordLuck = "FLAMESWORDLUCK";
        /// <summary>太阳剑下落速度</summary>
        public const string FlameSwordFastFall = "FLAMESWORDFASTFALL";
        /// <summary>太阳剑最大数量</summary>
        public const string FlameSwordMax = "FLAMESWORDMAX";
        /// <summary>太阳剑暴击伤害</summary>
        public const string FlameSwordCriticalDamageRate = "FLAMESWORDCRITICALDAMAGERATE";
        /// <summary>太阳剑伤害</summary>
        public const string FlameSwordDamage = "FLAMESWORDDAMAGE";
        /// <summary>太阳剑额外获得</summary>
        public const string FlameSwordPickBonus = "FLAMESWORDPICKBONUS";
        /// <summary>太阳剑冷却缩减</summary>
        public const string FlameSwordCooldown = "FLAMESWORDCOOLDOWN";
        /// <summary>暴击率</summary>
        public const string Critical = "CRITICAL";
        /// <summary>暴击伤害</summary>
        public const string CriticalDamageBonus = "CRITICALDAMAGEBONUS";
        /// <summary>武器暴击率</summary>
        public const string WeaponCritical = "WEAPONCRITICAL";
        /// <summary>武器暴击伤害</summary>
        public const string WeaponCriticalDamage = "WEAPONCRITICALDAMAGE";
        /// <summary>超级护甲穿透</summary>
        public const string IgnoreSuperArmor = "IGNORESUPERARMOR";
        /// <summary>乌云消耗速度</summary>
        public const string DarkCloudSpeed = "DARKCLOUDSPEED";
        /// <summary>战斗中乌云恢复速度</summary>
        public const string DarkCloudRestoreDuringBattle = "DARKCLOUDRESTOREDURINGBATTLE";
        /// <summary>乌云伤害</summary>
        public const string DarkCloudDamage = "DARKCLOUDDAMAGE";
        /// <summary>乌云消耗概率</summary>
        public const string DarkCloudKeep = "DARKCLOUDKEEP";
        /// <summary>乌云多重射击</summary>
        public const string DarkCloudMultishot = "DARKCLOUDMULTISHOT";
        /// <summary>乌云攻击速度加成</summary>
        public const string DarkCloudAtkSpeedBonus = "DARKCLOUDATKSPEEDBONUS";
        /// <summary>乌云概率强化</summary>
        public const string DarkCloudLuck = "DARKCLOUDLUCK";
        /// <summary>同伴伤害</summary>
        public const string FollowerDamage = "FOLLOWERDAMAGE";
        /// <summary>同伴攻击速度</summary>
        public const string FollowerAttackSpeed = "FOLLOWERATTACKSPEED";
        /// <summary>同伴复活速度</summary>
        public const string FollowerRevive = "FOLLOWERREVIVE";
        /// <summary>同伴防御</summary>
        public const string FollowerDefense = "FOLLOWERDEFENSE";
        /// <summary>同伴暴击效率</summary>
        public const string FollowerCriticalContribute = "FOLLOWERCRITICALCONTRIBUTE";
        /// <summary>燃烧速度</summary>
        public const string BurnSpeed = "BURNSPEED";
        /// <summary>燃烧伤害</summary>
        public const string BurnDamage = "BURNDAMAGE";
        /// <summary>燃烧施加次数</summary>
        public const string BurnAdd = "BURNADD";
        /// <summary>燃烧叠加层数</summary>
        public const string BurnStack = "BURNSTACK";
        /// <summary>行星攻击速度</summary>
        public const string PlanetAttackSpeed = "PLANETATTACKSPEED";
        /// <summary>行星伤害</summary>
        public const string PlanetDamage = "PLANETDAMAGE";
        /// <summary>冰霜武具充能速度</summary>
        public const string ChargingCharmBonus = "CHARGINGCHARMBONUS";
        /// <summary>祈祷剑鞘充能速度</summary>
        public const string AirSlashHaste = "AIRSLASHHASTE";
        /// <summary>沃尔斯帕充能速度</summary>
        public const string VoluspaHaste = "VOLUSPAHASTE";
        /// <summary>冰霜武具伤害</summary>
        public const string FrostRelicDamage = "FROSTRELICDAMAGE";
        /// <summary>冰霜武具触发次数</summary>
        public const string ChargingCharmAmplify = "CHARGINGCHARMAMPLIFY";
        /// <summary>冰霜武具MP伤害加成</summary>
        public const string FrostRelicMPDamage = "FROSTRELICMPDAMAGE";
        /// <summary>触电施加时额外触电概率</summary>
        public const string ElectricLuck = "ELECTRICLUCK";
        /// <summary>触电触发速度</summary>
        public const string ElectricQuickness = "ELECTRICQUICKNESS";
        /// <summary>触电叠加层数</summary>
        public const string ElectricStack = "ELECTRICSTACK";
        /// <summary>触电伤害</summary>
        public const string ElectricDamage = "ELECTRICDAMAGE";
        /// <summary>生命药水加成</summary>
        public const string HPPotionBonus = "HPPOTIONBONUS";
        /// <summary>冰冻所需次数减少</summary>
        public const string FreezeThreshold = "FREEZETHRESHOLD";
        /// <summary>冰冻伤害</summary>
        public const string FreezeDamage = "FREEZEDAMAGE";
        /// <summary>叶子掉落</summary>
        public const string MoneyDrop = "MONEYDROP";
        /// <summary>经验掉落</summary>
        public const string EXPDrop = "EXPDROP";
        /// <summary>谈判力</summary>
        public const string Negotiation = "NEGOTIATION";
        /// <summary>减益伤害</summary>
        public const string DebuffDamage = "DEBUFFDAMAGE";
        /// <summary>增益持续时间</summary>
        public const string BuffDuration = "BUFFDURATION";
        /// <summary>减益持续时间</summary>
        public const string DebuffDuration = "DEBUFFDURATION";
        /// <summary>模组自定义属性增加</summary>
        public const string ModAddCustomerIntensity = "MODADDCUSTOMERINTENSITY";
        /// <summary>启用石板</summary>
        public const string Tablet = "TABLET";
        /// <summary>启用补给</summary>
        public const string Replenishment = "REPLENISHMENT";
        /// <summary>困难模式解锁</summary>
        public const string HardModeUnlock = "HARDMODEUNLOCK";
        /// <summary>迷你黑暗乌云</summary>
        public const string MinDarkCloud = "MINDARKCLOUD";
        /// <summary>红茶袋计数</summary>
        public const string CountMinibossKill = "COUNTMINIBOSSKILL";
        /// <summary>启用机智20增伤</summary>
        public const string ComboBonusDamage = "COMBOBONUSDAMAGE";
        /// <summary>无视防御</summary>
        public const string IgnoreDefense = "IGNOREDEFENSE";
        /// <summary>防御消耗减少</summary>
        public const string GuardResist = "GUARDRESIST";
        /// <summary>启用冰锤效果</summary>
        public const string DashAttackIceHammer = "DASHATTACKICEHAMMER";
        /// <summary>启用弩炮剑效果</summary>
        public const string EnhancedMiniballista = "ENHANCEDMINIBALLISTA";
        /// <summary>启用超导体效果</summary>
        public const string DarkCloudSweep = "DARKCLOUDSWEEP";
        /// <summary>普攻减少红蛇之眼冷却</summary>
        public const string RedSnakeEyeAtkCooldownBonus = "REDSNAKEEYEATKCOOLDOWNBONUS";
        /// <summary>红蛇之眼造成的伤害</summary>
        public const string RedSnakeEyeDamageBonus = "REDSNAKEEYEDAMAGEBONUS";
        /// <summary>伤口恶化伤害</summary>
        public const string WoundDamage = "WOUNDDAMAGE";
        /// <summary>伤口恶化堆叠</summary>
        public const string WoundStack = "WOUNDSTACK";
        /// <summary>启用裁判官效果</summary>
        public const string WoundExplosion = "WOUNDEXPLOSION";
        /// <summary>启用碧玉残影效果</summary>
        public const string EvasionFury = "EVASIONFURY";
        /// <summary>启用无尽沉浸效果</summary>
        public const string EvasionFuryNext = "EVASIONFURY_NEXT";
        /// <summary>启用加速核心效果</summary>
        public const string CrossbowMG = "CROSSBOWMG";
        /// <summary>启用双子效果</summary>
        public const string MoveSpeedToAttackSpeed = "MOVESPEEDTOATTACKSPEED";
        /// <summary>启用火药合成效果</summary>
        public const string AddAmmoWhenCritical = "ADDAMMOWHENCRITICAL";
        /// <summary>弩发射闪电箭概率</summary>
        public const string LightningCrossbow = "LIGHTNINGCROSSBOW";
        /// <summary>闪电箭命中恢复乌云</summary>
        public const string LightningCrossbowCloud = "LIGHTNINGCROSSBOW_CLOUD";
        /// <summary>闪电箭命中施加触电</summary>
        public const string LightningCrossbowElectric = "LIGHTNINGCROSSBOWELECTRIC";
        /// <summary>中毒叠加</summary>
        public const string PoisonStack = "POISONSTACK";
        /// <summary>水母双重攻击</summary>
        public const string JellyfishDoubleAttack = "JELLYFISHDOUBLEATTACK";
        /// <summary>水母伤害增加</summary>
        public const string JellyfishBasicDamage = "JELLYFISHBASICDAMAGE";
        /// <summary>太刀特攻受攻速加成</summary>
        public const string SpeedSheath = "SPEEDSHEATH";
        /// <summary>启用村正效果</summary>
        public const string FastSheath = "FASTSHEATH";
        /// <summary>启用怪刀伤害</summary>
        public const string RangeSheath = "RANGESHEATH";
        /// <summary>太刀特攻受闪避加成</summary>
        public const string EvasionSheath = "EVASIONSHEATH";
        /// <summary>启用海蒂效果</summary>
        public const string KatanaDashStack = "KATANADASHSTACK";
        /// <summary>启用图书馆效果</summary>
        public const string KatanaGhostCounter = "KATANAGHOSTCOUNTER";
        /// <summary>冰川的回声伤害倍率</summary>
        public const string EchoOfTheGlacierUpgrade = "ECHOOFTHEGLACIERUPGRADE";
        /// <summary>启用永霜的沉默效果</summary>
        public const string EchoOfTheGlacierParry = "ECHOOFTHEGLACIERPARRY";
        /// <summary>启用冰上滑行</summary>
        public const string DeflectingIce = "DEFLECTINGICE";
        /// <summary>启用电光一闪效果</summary>
        public const string KatanaElectricCharge = "KATANAELECTRICCHARGE";
        /// <summary>最终攻击速度</summary>
        public const string FixedAttackSpeed = "FIXEDATTACKSPEED";
        /// <summary>冲刺无敌判定为闪避</summary>
        public const string DashEvasion = "DASHEVASION";
        /// <summary>必定闪避值</summary>
        public const string AbsoluteEvasion = "ABSOLUTEEVASION";
        /// <summary>启用封印的特加斯效果</summary>
        public const string BlueBurnChange = "BLUEBURNCHANGE";
        /// <summary>启用雷霜蝶效果</summary>
        public const string DarkCloudIce = "DARKCLOUDICE";
        /// <summary>启用陨铁耳环效果</summary>
        public const string FlameSwordReturn = "FLAMESWORDRETURN";
        /// <summary>启用永恒蚀效果：冰霜武具触发太阳剑</summary>
        public const string FlameSwordCallbackFrost = "FLAMESWORDCALLBACKFROST";
        /// <summary>启用永恒蚀效果：太阳剑转为冰属性</summary>
        public const string FlameSwordFrost = "FLAMESWORDFROST";
        /// <summary>启用永恒蚀效果：冰霜武具转为火属性</summary>
        public const string FrostRelicFlame = "FROSTRELICFLAME";
        /// <summary>启用冥想书效果</summary>
        public const string MagicQuickCast = "MAGICQUICKCAST";
        /// <summary>启用雷伊星碎片效果</summary>
        public const string RayetStarFragment = "RAYETSTARFRAGMENT";
        /// <summary>启用鼠法师的吊坠效果</summary>
        public const string BoltMagicHoming = "BOLTMAGICHOMING";
        /// <summary>启用贝鲁特之镰效果</summary>
        public const string Execution = "EXECUTION";
        /// <summary>武器附加伤害增加</summary>
        public const string AdditionalElementalDamageBonus = "ADDITIONALELEMENTALDAMAGEBONUS";
        /// <summary>启用乐谱银河效果</summary>
        public const string SuperPlanet = "SUPERPLANET";
        /// <summary>启用霜之帷幕效果</summary>
        public const string IceCrossbowBuff = "ICECROSSBOWBUFF";
        /// <summary>毒减益伤害</summary>
        public const string PoisonDebuffDamageBonus = "POISONDEBUFFDAMAGEBONUS";
        /// <summary>最终冲刺次数</summary>
        public const string FixedDash = "FIXEDDASH";
        /// <summary>使用棍获得防御力%护盾</summary>
        public const string StaffRollingProtection = "STAFFROLLINGPROTECTION";
        /// <summary>禁止主动释放魔法</summary>
        public const string BlockCastMagic = "BLOCKCASTMAGIC";
        /// <summary>棍长度延伸</summary>
        public const string StaffExtend = "STAFFEXTEND";
        /// <summary>破甲刃防御力增加普攻伤害</summary>
        public const string DefenseKatana = "DEFENSEKATANA";
        /// <summary>棍全方向防御</summary>
        public const string StaffAllGuard = "STAFFALLGUARD";
        /// <summary>消耗冲刺获得枪冲刺伤害增加</summary>
        public const string SpearDashAttackBonusByLastDash = "SPEARDASHATTACKBONUSBYLASTDASH";
        /// <summary>武器攻击触发沃尔斯帕</summary>
        public const string IceSpearWithWeaponAttack = "ICESPEARWITHWEAPONATTACK";
        /// <summary>查克拉姆造成的伤害</summary>
        public const string EnhancedChakram = "ENHANCEDCHAKRAM";
        /// <summary>查克拉姆受攻速影响</summary>
        public const string AtkSpChakram = "ATKSPDCHAKRAM";
        /// <summary>鼠标控制查克拉姆位置</summary>
        public const string HomingChakram = "HOMINGCHAKRAM";
        /// <summary>治疗效果衰减</summary>
        public const string HealingPenalty = "HEALINGPENALTY";
        /// <summary>翼耳兔共享增益效果</summary>
        public const string PartyBuff = "PARTYBUFF";
        /// <summary>复活队友的速度</summary>
        public const string RevivePlayerHaste = "REVIVEPLAYERHASTE";
        /// <summary>强化灼烧效果 10余烬</summary>
        public const string BurnEvo = "BURNEVO";
        /// <summary>狂怒无敌时间</summary>
        public const string FuryInvincibilitTime = "FURYINVINCIBLETIME";
        /// <summary>扩展装置减少攻击速度</summary>
        public const string IceBuffDecreaseAttackSpeed = "ICEBUFF_DECREASEATTACKSPEED";
        /// <summary>启用等离子效果</summary>
        public const string PlasmaActive = "PLASMAACTIVE";
        /// <summary>等离子伤害</summary>
        public const string PlasmaDamage = "PLASMADAMAGE";
        /// <summary>冰锤变成冰镰刀</summary>
        public const string IceHammerScythe = "ICEHAMMERSCYTHE";
        /// <summary>武器暴击伤害放大</summary>
        public const string WeaponCriticalDamageAmplify = "WEAPONCRITICALDAMAGEAMPLIFY";
        /// <summary>冲刺计数伤害</summary>
        public const string DashCountDamage = "DASHCOUNTDAMAGE";
        /// <summary>困难模式治疗衰减</summary>
        public const string HardModeHealingPenalty = "HARDMODEHEALINGPENALTY";
        /// <summary>通用易伤</summary>
        public const string ReceivedDamageIncrease = "RECEIVEDDAMAGEINCREASE";
        /// <summary>通用免伤</summary>
        public const string ReceivedDamageReduction = "RECEIVEDDAMAGEREDUCTION";
        /// <summary>武器倍率增加</summary>
        public const string WeaponDamageBonus = "WEAPONDAMAGEBONUS";
        /// <summary>神器伤害</summary>
        public const string CharmDamageBonus = "CHARMDAMAGEBONUS";
        /// <summary>物理抗性</summary>
        public const string PhysicalDefense = "PHYSICALDEFENSE";
        /// <summary>火焰抗性</summary>
        public const string FireDefense = "FIREDEFENSE";
        /// <summary>冰抗性</summary>
        public const string IceDefense = "ICEDEFENSE";
        /// <summary>闪电抗性</summary>
        public const string LighningDefense = "LIGHTNINGDEFENSE";
        /// <summary>强化还击剑碎片</summary>
        public const string RiPostElaser = "RIPOSTELASER";
        /// <summary>霜针花园效果</summary>
        public const string IcicleVineOrbit = "ICICLEVINEORBIT";
        /// <summary>桑德耳环伤害</summary>
        public const string ElectricEarringDamage = "ELECTRICEARRINGDAMAGE";
        /// <summary>桑德耳环攻击次数</summary>
        public const string ElectricEarringCount = "ELECTRICEARRINGCOUNT";
        /// <summary>耀目的寂静效果</summary>
        public const string ElectricEarringSweep = "ELECTRICEARRINGSWEEP";
        #endregion

        #region 组合效果分类
        /// <summary>组合效果分类：学院</summary>
        public const string Combo_Academy = "ACADEMY";
        /// <summary>组合效果分类：炼金术</summary>
        public const string Combo_Alchemy = "ALCHEMY";
        /// <summary>组合效果分类：同伴</summary>
        public const string Combo_Companion = "COMPANION";
        /// <summary>组合效果分类：诅咒</summary>
        public const string Combo_Curse = "CURSE";
        /// <summary>组合效果分类：乌云</summary>
        public const string Combo_DarkCloud = "DARKCLOUD";
        /// <summary>组合效果分类：元素</summary>
        public const string Combo_Elemental = "ELEMENTAL";
        /// <summary>组合效果分类：余烬</summary>
        public const string Combo_Ember = "EMBER";
        /// <summary>组合效果分类：太阳剑</summary>
        public const string Combo_FlameSword = "FLAMESWORD";
        /// <summary>组合效果分类：冰霜武具</summary>
        public const string Combo_Frost = "FROST";
        /// <summary>组合效果分类：冰川</summary>
        public const string Combo_Glacier = "GLACIER";
        /// <summary>组合效果分类：守护</summary>
        public const string Combo_Guardian = "GUARDIAN";
        /// <summary>组合效果分类：湖泊</summary>
        public const string Combo_Lake = "LAKE";
        /// <summary>组合效果分类：魔法科技</summary>
        public const string Combo_Magitech = "MAGITECH";
        /// <summary>组合效果分类：神秘</summary>
        public const string Combo_Mystic = "MYSTIC";
        /// <summary>组合效果分类：派对</summary>
        public const string Combo_Party = "PARTY";
        /// <summary>组合效果分类：行星</summary>
        public const string Combo_Planet = "PLANET";
        /// <summary>组合效果分类：精密</summary>
        public const string Combo_Precision = "PRECISION";
        /// <summary>组合效果分类：谈判</summary>
        public const string Combo_Savvy = "SAVVY";
        /// <summary>组合效果分类：影子</summary>
        public const string Combo_Shadow = "SHADOW";
        /// <summary>组合效果分类：坚固</summary>
        public const string Combo_Sturdy = "STURDY";
        /// <summary>组合效果分类：锻造</summary>
        public const string Combo_Weapon = "WEAPON";
        /// <summary>组合效果分类：风之歌</summary>
        public const string Combo_Windsong = "WINDSONG";
        #endregion

        #region 通用模组属性文本
        /// <summary>武器造成的直接伤害</summary>
        public const string DirectWeaponDamage = "STAT_DIRECTWEAPONDAMAGE";
        /// <summary>近战伤害</summary>
        public const string MeleeDamage = "STAT_MELEEDAMAGE";
        /// <summary>魔法书冷却减少</summary>
        public const string MagicCooldownReduction = "STAT_MAGICCOOLDOWNREDUCTION";
        /// <summary>总获取叶子数量</summary>
        public const string GoldObtained = "STAT_GOLDOBTAINED";
        /// <summary>喝下高级药水数量</summary>
        public const string DrinkPotionStack = "STAT_DRINKPOTIONSTACK";
        /// <summary>最高元素伤害加成</summary>
        public const string HighestElemental = "STAT_HIGHESTELEMENTAL";
        #endregion
    }
}
