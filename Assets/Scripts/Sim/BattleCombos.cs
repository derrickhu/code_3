using System;
using System.Collections.Generic;

namespace Rescue.Sim
{
    /// <summary>v1.3.1 局内「聚义豪赌」规则常量（固定 15 炊饼，3 连未大吉必触发硬保底大吉）。</summary>
    public static class GambleRules
    {
        public const int Cost = 15;
        public const int PityFails = 3;
        public const int JackpotRebate = 5;
        public const int MissRebate = 4;

        public const int TierMiss = 0;
        public const int TierSmall = 1;
        public const int TierMedium = 2;
        public const int TierJackpot = 3;
    }

    /// <summary>v1.3.1 双将合体绝技定义（纯 C# 无 Unity 依赖）。</summary>
    public sealed class ComboDef
    {
        public int Id;
        public HeroId A;
        public HeroId B;
        public string Name;
        public string PairLabel;
        public string Desc;
        public float Cooldown;
        public string ColorHex;

        public static readonly ComboDef[] All =
        {
            new ComboDef
            {
                Id = 0,
                A = HeroId.ShiJin,
                B = HeroId.ZhuWu,
                Name = "少华龙蛇阵",
                PairLabel = "史进+朱武",
                Desc = "青金龙蛇扫阵 · 全军狂速 3.5 秒 · 返 8 炊饼",
                Cooldown = 18f,
                ColorHex = "C88A1E",
            },
            new ComboDef
            {
                Id = 1,
                A = HeroId.LuZhiShen,
                B = HeroId.LinChong,
                Name = "野猪林断风雪",
                PairLabel = "鲁智深+林冲",
                Desc = "禅杖震地寒矛横扫 · 全屏击退冰封 2.4 秒",
                Cooldown = 18f,
                ColorHex = "2E72B8",
            },
            new ComboDef
            {
                Id = 2,
                A = HeroId.WuSong,
                B = HeroId.SongJiang,
                Name = "血刃及时雨",
                PairLabel = "武松+宋江",
                Desc = "双戒刀狂斩全屏 · 宋江回心/护盾 · 返 12 炊饼",
                Cooldown = 20f,
                ColorHex = "C8281E",
            },
            new ComboDef
            {
                Id = 3,
                A = HeroId.WuYong,
                B = HeroId.GongSunSheng,
                Name = "五雷破天阵",
                PairLabel = "吴用+公孙胜",
                Desc = "五道玄雷劈碎强敌 · 全场减速 3 秒",
                Cooldown = 18f,
                ColorHex = "7B48B2",
            },
            new ComboDef
            {
                Id = 4,
                A = HeroId.QinMing,
                B = HeroId.LiKui,
                Name = "霹雳铁斧狂岚",
                PairLabel = "秦明+李逵",
                Desc = "烈火双斧全屏狂岚 · 引爆火环重创敌阵",
                Cooldown = 19f,
                ColorHex = "E0501E",
            },
            new ComboDef
            {
                Id = 5,
                A = HeroId.HuaRong,
                B = HeroId.LuJunYi,
                Name = "神臂玉麟斩",
                PairLabel = "花荣+卢俊义",
                Desc = "穿云万箭齐射 · 强敌9倍贯心狙杀冰封",
                Cooldown = 19f,
                ColorHex = "2282C4",
            },
            new ComboDef
            {
                Id = 6,
                A = HeroId.GuanSheng,
                B = HeroId.YangZhi,
                Name = "青龙宝刀镇江山",
                PairLabel = "关胜+杨志",
                Desc = "青龙双刃十字刀罡横扫 · 返 10 炊饼",
                Cooldown = 18f,
                ColorHex = "C88A1E",
            },
            new ComboDef
            {
                Id = 7,
                A = HeroId.HuSanNiang,
                B = HeroId.DaiZong,
                Name = "一丈神行奇袭",
                PairLabel = "扈三娘+戴宗",
                Desc = "疾风双刃连斩全屏 · 全军狂速 4.5 秒",
                Cooldown = 18f,
                ColorHex = "8E54E9",
            },
        };

        public static ComboDef Get(int id) => id >= 0 && id < All.Length ? All[id] : All[0];

        /// <summary>找出当前我方场上双将齐全的合体绝技（若有多组，优先双将总等级最高者）。</summary>
        public static ComboDef FindActive(IList<HeroInstance> heroes)
        {
            if (heroes == null || heroes.Count < 2) return null;
            ComboDef best = null;
            int bestLv = -1;
            for (int i = 0; i < All.Length; i++)
            {
                var c = All[i];
                int lvA = 0, lvB = 0;
                for (int k = 0; k < heroes.Count; k++)
                {
                    var h = heroes[k];
                    if (h.Def.Id == c.A && h.Level > lvA) lvA = h.Level;
                    if (h.Def.Id == c.B && h.Level > lvB) lvB = h.Level;
                }
                if (lvA > 0 && lvB > 0 && lvA + lvB > bestLv)
                {
                    bestLv = lvA + lvB;
                    best = c;
                }
            }
            return best;
        }

        /// <summary>返回本回卡池中可触发的合体搭档提示，供战斗右下角常驻提示。</summary>
        public static ComboDef FindInPool(IList<HeroDef> pool)
        {
            if (pool == null || pool.Count < 2) return null;
            for (int i = 0; i < All.Length; i++)
            {
                var c = All[i];
                bool hasA = false, hasB = false;
                for (int k = 0; k < pool.Count; k++)
                {
                    if (pool[k].Id == c.A) hasA = true;
                    if (pool[k].Id == c.B) hasB = true;
                }
                if (hasA && hasB) return c;
            }
            return null;
        }
    }
}
