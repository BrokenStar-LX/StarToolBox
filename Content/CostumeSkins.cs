using System;
using System.Collections.Generic;

namespace StarToolBox
{
    /// <summary>
    /// 原版服装皮肤资源名（如 PinkRabbit_3）与 skinID/GUID 的映射。
    /// 工具库只保存通用映射，具体服装效果仍由内容模组实现。
    /// </summary>
    public static class CostumeSkins
    {
        /// <summary>资源名 → skinID/GUID。</summary>
        public static readonly Dictionary<string, string> NameToId = new(StringComparer.Ordinal);

        /// <summary>skinID/GUID → 资源名。</summary>
        public static readonly Dictionary<string, string> IdToName = new(StringComparer.Ordinal);

        private static bool Initialized;

        /// <summary>按资源名查 skinID。</summary>
        public static bool TryGetId(string Name, out string Id)
        {
            EnsureInitialized();
            return NameToId.TryGetValue(Name, out Id!);
        }

        /// <summary>按 skinID 查资源名。</summary>
        public static bool TryGetName(string Id, out string Name)
        {
            EnsureInitialized();
            return IdToName.TryGetValue(Id, out Name!);
        }

        /// <summary>
        /// 注册内容模组自己的皮肤：运行时 skinID → 资源名。
        /// 登记后 CostumeSkinUse / 皮肤效果 / 皮肤描述可以沿用原版皮肤的流程。
        /// </summary>
        public static void RegisterModSkin(string Name, string Id)
        {
            if (string.IsNullOrEmpty(Name) || string.IsNullOrEmpty(Id)) return;
            EnsureInitialized();
            AddEntry(Name, Id);
        }

        /// <summary>初始化原版服装皮肤表；重复调用无副作用。</summary>
        public static void EnsureInitialized()
        {
            if (Initialized) return;
            Initialized = true;
            NameToId.Clear();
            IdToName.Clear();

            AddEntry("PinkRabbit_1", "c3a1568b-ead1-4aeb-9f5b-832d6e9d19d7");
            AddEntry("PinkRabbit_2", "cd6fd202-3b9b-4d17-a092-3b14ddbcb873");
            AddEntry("PinkRabbit_3", "45f46af6-46fa-48e6-ad6a-f6c75b0ee225");

            // 盔甲兔
            AddEntry("ArmoredRabbit_1", "e0f66eeb-d1fe-4f62-a9e4-bdca10781d99");
            AddEntry("ArmoredRabbit_2", "cf013e07-e084-4d93-aceb-96237a53f259");
            AddEntry("ArmoredRabbit_3", "3355c7f1-0649-4426-9020-1dbf3b0a7843");

            // 棕兔
            AddEntry("BrownRabbit_1", "723cb1ed-22de-4e51-9802-ae1530474004");
            AddEntry("BrownRabbit_2", "95cebcc9-ee70-485f-b230-025db11fbe39");
            AddEntry("BrownRabbit_3", "1f33b6a7-cec8-44d8-9483-0c3f84137ad3");

            // 辫发兔 DarkBrownRabbit
            AddEntry("DarkBrownRabbit_1", "b699989a-6095-4bb1-b7b2-542108f735f4");
            AddEntry("DarkBrownRabbit_2", "55072adc-6de9-4beb-856e-f3c058e4704b");
            AddEntry("DarkBrownRabbit_3", "4330177f-210a-4e4f-8c7c-3613a7628478");

            // 橙兔 MandarinRabbit
            AddEntry("MandarinRabbit_1", "ca0c6f38-a37d-4703-b8c6-23286e2a8454");
            AddEntry("MandarinRabbit_2", "bbb60a5d-3034-4359-9968-3fa4001508cd");
            AddEntry("MandarinRabbit_3", "121df93e-b53d-4922-93b5-73e3ff53aead");

            // 红衣兔 RedHolyRabbit
            AddEntry("RedHolyRabbit_1", "ce9214ed-ef4c-43e3-942e-0dc3c9ab70b0");
            AddEntry("RedHolyRabbit_2", "0af43604-00fb-4d47-b807-979f9453ec5c");
            AddEntry("RedHolyRabbit_3", "5599730b-a9dc-42aa-9f82-87cc27b6bb63");

            // 白兔 WhiteRabbit
            AddEntry("WhiteRabbit_1", "04600976-14e6-48d3-9e91-f5edb8abf04c");
            AddEntry("WhiteRabbit_2", "a74a2c68-e11f-4f62-adc3-47e29bc463c8");
            AddEntry("WhiteRabbit_3", "cdab303b-a90c-4047-a20e-f0149a864900");

            // 翼耳兔 HolyRabbit
            AddEntry("HolyRabbit_1", "0d5855c6-1304-43a4-a4ef-b0e331fbbdb5");
            AddEntry("HolyRabbit_2", "3c9580e8-5477-4f18-a069-98023b866df4");
            AddEntry("HolyRabbit_3", "cbda3cf0-212a-4ade-861a-6d609611bc4a");

            // 火猫 FireCat
            AddEntry("FireCat_1", "c8b464d6-8e38-4524-9da4-143e3e63084d");
            AddEntry("FireCat_2", "1b4f07a5-0802-4a54-ae0f-d88a650d4050");
            AddEntry("FireCat_3", "0f41fe45-1eb8-499f-99c6-293b033115b5");

            // 狐狸 Fox
            AddEntry("Fox_1", "7906db2b-f2b1-4c8c-ada9-bba4ff2ee8ca");
            AddEntry("Fox_2", "412c516c-1540-48a4-97d7-bdbe4b525fed");
            AddEntry("Fox_3", "851a47ff-cea8-431f-8e66-4079587cf183");

            // 青蛙 Frog
            AddEntry("Frog_1", "60f43f28-1922-4516-88a0-67635c21cdc9");
            AddEntry("Frog_2", "eb9ba662-5206-4a43-acc3-ca67c619be6a");
            AddEntry("Frog_3", "7325e939-9da2-42eb-87b1-7317f83dbc95");

            // 鼹鼠 Mole
            AddEntry("Mole_1", "a12909d1-7700-4ccf-bd52-2b1277a6d99c");
            AddEntry("Mole_2", "55b9c5c1-a607-4f88-9a8a-fa3d10f5d50d");
            AddEntry("Mole_3", "21619904-31f6-4efa-8836-de00ba276f1b");

            // 水獭 Otter
            AddEntry("Otter_1", "50f73ef0-9869-43b3-b0b4-ae3cd0c60806");
            AddEntry("Otter_2", "84cf85b7-32ca-4633-85fa-629e22a6d853");
            AddEntry("Otter_3", "fe5091e1-909b-4f34-8a9e-d71a9ce6a406");

            // 白狼 WhiteWolf
            AddEntry("WhiteWolf_1", "6e311e37-63ad-473e-8f27-d56e0d9a8517");
            AddEntry("WhiteWolf_2", "ea126e4d-a900-4250-94ff-9eddf758f357");
            AddEntry("WhiteWolf_3", "b91a3227-14e7-4812-aece-5db9736f6eff");

            // 巫师兔子 WizardRabbit
            AddEntry("WizardRabbit_1", "7cc54a8d-afde-4e1f-8dd0-2eadde171ecd");
            AddEntry("WizardRabbit_2", "fdfda8b9-ebc2-4103-8cd8-b9df2ea7a55a");
            AddEntry("WizardRabbit_3", "9f934136-4cae-41d3-8bfb-490c0d2bb5f0");

            // 老鹰 Bird
            AddEntry("Bird_1", "434b70ab-da3e-4e4a-a600-18222134604f");
            AddEntry("Bird_2", "0514cabf-44ce-4b11-93fb-6a684468cfdd");
            AddEntry("Bird_3", "39f83800-8449-40c6-b79f-6d253e746a5c");

            // 鳄鱼 Crocodile
            AddEntry("Crocodile_1", "58b41830-b04e-4310-ba22-99f1106be973");
            AddEntry("Crocodile_2", "17379100-2e13-40ae-af70-431c257f6c38");
            AddEntry("Crocodile_3", "0d790443-c110-4e0b-aabe-a89731a21a3d");

            // 鹿 Deer
            AddEntry("Deer_1", "f7562045-ec92-45d0-9b3d-2b10581dd191");
            AddEntry("Deer_2", "7ddaea18-e3bc-4c4c-a5a0-b4fb68be466a"); 
            AddEntry("Deer_3", "842c0706-3777-4dc5-8608-495ca7894888");

            // 幸运仙子 Luck
            AddEntry("Luck_1", "d0b48c5c-fa55-431b-88f6-86ce82ba6f19");
            AddEntry("Luck_2", "9568c777-4666-4f76-ad9e-b1b442dcec84");
            AddEntry("Luck_3", "e103a732-39e3-4fd8-accf-d1abf83c5cd0");

            // 农夫松鼠 Squirrel
            AddEntry("Squirrel_1", "f239ecad-6781-4703-ae04-793b78516c4e");
            AddEntry("Squirrel_2", "477aff25-86ca-49cb-b608-aefbe2a41d55");
            AddEntry("Squirrel_3", "582fd8ad-8d6d-4596-a8b3-93221dbe5251");

            // 鬼魂 Ghost
            AddEntry("Ghost_1", "ea8d7300-eaab-429f-beb8-09feefb84826");
            AddEntry("Ghost_2", "1e58b852-5d04-4c1c-ad71-8f762f1d7787");
            AddEntry("Ghost_3", "52537107-4a0f-4509-a896-500a55a50c77");

            // 学者蜥蜴 Seren
            AddEntry("Seren_1", "1336dfc6-5e16-4b90-bc14-5419a82f75cc");
            AddEntry("Seren_2", "efd1b711-a014-43c1-82ed-6e7418a00d5c");
            AddEntry("Seren_3", "5fa99515-b39d-4482-a3d6-9806eee3e302");

            // 失去翅膀的蝙蝠 Bat
            AddEntry("Bat_1", "ecaceae8-f5d6-4a40-85a3-22c4959e8696");
            AddEntry("Bat_2", "b7130f46-ecc6-476b-87c4-233791eb1c96");
            AddEntry("Bat_3", "1d1cbc87-2d05-4a67-af2e-d82cd9926f36");

            // 骷髅 Skeleton
            AddEntry("Skeleton_1", "2d43983e-0d40-44fa-8cd6-cb4493f6a82f");
            AddEntry("Skeleton_2", "15615e60-8dc5-49fb-b329-5566193ac442");
            AddEntry("Skeleton_3", "376d981c-9034-4956-834a-a1da49e539d7");

            // 乌龟 Turtle
            AddEntry("Turtle_1", "860cc326-bed5-460f-a92a-652f82f6f1bc");
            AddEntry("Turtle_2", "7a3cbf22-a2c3-4744-be3b-6f9460927634");
            AddEntry("Turtle_3", "a52fcc6d-d050-4e43-a1c2-a5725e23ec08");

            // 森林猫 ForestCat
            AddEntry("ForestCat_1", "11ec244e-b4b9-483f-9abb-296c18c7f4da");
            AddEntry("ForestCat_2", "b766e49e-98c3-41a1-82a8-e8ed3e1d5432");
            AddEntry("ForestCat_3", "fa867788-8c11-448e-978c-1dcba8f1a80c");
        }

        private static void AddEntry(string Name, string Id)
        {
            NameToId[Name] = Id;
            IdToName[Id] = Name;
        }
    }
}
