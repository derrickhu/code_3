using System;
using System.Collections.Generic;

namespace Rescue.Sim
{
    /// <summary>通用活服奖励类型（纯逻辑定义，由游戏层 Save 统一发奖）。</summary>
    public enum LiveGiftKind { Coins, Stamina, ShopItem, WeaponBox, LegendWeaponBox, SevenDayBlessing, TavernTicket }

    public readonly struct LiveGift
    {
        public readonly LiveGiftKind Kind;
        public readonly int Id;
        public readonly int Count;

        public LiveGift(LiveGiftKind kind, int count, int id = -1)
        {
            Kind = kind;
            Count = count;
            Id = id;
        }

        public static LiveGift Coins(int n) => new LiveGift(LiveGiftKind.Coins, n);
        public static LiveGift Stamina(int n) => new LiveGift(LiveGiftKind.Stamina, n);
        /// <summary>id 对应 ShopItem.All 序号（如 14=萧让代笔、5=天书、8=方便铲、0=生辰纲、4=蒙汗药）。</summary>
        public static LiveGift Item(int id, int n = 1) => new LiveGift(LiveGiftKind.ShopItem, n, id);
        public static LiveGift Weapon(int n = 1) => new LiveGift(LiveGiftKind.WeaponBox, n);
        public static LiveGift LegendWeapon(int n = 1) => new LiveGift(LiveGiftKind.LegendWeaponBox, n);
        public static LiveGift Blessing() => new LiveGift(LiveGiftKind.SevenDayBlessing, 1);
        public static LiveGift Ticket(int n = 1) => new LiveGift(LiveGiftKind.TavernTicket, n);
    }

    // ─────────────────────────── 每周梁山主题周轮换 ───────────────────────────

    public sealed class WeeklyThemeDef
    {
        public readonly int Index;
        public readonly string Name;
        public readonly string ShortTag;
        public readonly string Desc;

        public WeeklyThemeDef(int index, string name, string shortTag, string desc)
        {
            Index = index; Name = name; ShortTag = shortTag; Desc = desc;
        }

        public static readonly WeeklyThemeDef[] All =
        {
            new WeeklyThemeDef(0, "水泊奇兵周", "水战加持", "开局多赠 8 炊饼，聚义厅与名役水泊地形轮换发威"),
            new WeeklyThemeDef(1, "快刀斩乱麻周", "疾风破阵", "首波整备更紧凑，周末冲阵刀步好汉积分加成"),
            new WeeklyThemeDef(2, "同姓争锋周", "合将赏饼", "每凑出一名梁山好汉立赏 +4 炊饼，拼字更畅快"),
            new WeeklyThemeDef(3, "铁壁破阵周", "重甲演武", "重甲官兵考验阵型，破阵通关战令经验额外 +15%"),
        };

        /// <summary>按北京时间固定周序号（周一零点切周），全服统一。</summary>
        public static int WeekId(DateTimeOffset beijingNow)
        {
            var epochMonday = new DateTimeOffset(2026, 1, 5, 0, 0, 0, TimeSpan.FromHours(8));
            int days = (int)Math.Floor((beijingNow.ToOffset(TimeSpan.FromHours(8)) - epochMonday).TotalDays);
            if (days < 0) days = 0;
            return days / 7;
        }

        public static WeeklyThemeDef Current(DateTimeOffset beijingNow) => All[WeekId(beijingNow) % All.Length];
    }

    // ─────────────────────────── 七日聚义梁山（新手 D1–D7 主轴） ───────────────────────────

    public sealed class SevenDayLoginDef
    {
        public readonly int Day;
        public readonly string Title;
        public readonly string Sub;
        public readonly LiveGift[] Gifts;

        public SevenDayLoginDef(int day, string title, string sub, params LiveGift[] gifts)
        {
            Day = day; Title = title; Sub = sub; Gifts = gifts;
        }
    }

    public sealed class SevenDayMissionDef
    {
        public readonly int Index;
        public readonly int UnlockDay;
        public readonly string Title;
        public readonly int Need;
        public readonly int Points;
        public readonly LiveGift Gift;

        public SevenDayMissionDef(int index, int unlockDay, string title, int need, int points, LiveGift gift)
        {
            Index = index; UnlockDay = unlockDay; Title = title; Need = need; Points = points; Gift = gift;
        }
    }

    public sealed class SevenDayMilestoneDef
    {
        public readonly int Index;
        public readonly int NeedPoints;
        public readonly string Label;
        public readonly LiveGift[] Gifts;

        public SevenDayMilestoneDef(int index, int needPoints, string label, params LiveGift[] gifts)
        {
            Index = index; NeedPoints = needPoints; Label = label; Gifts = gifts;
        }
    }

    public static class SevenDayRules
    {
        public static readonly SevenDayLoginDef[] Logins =
        {
            new SevenDayLoginDef(1, "首日上山", "萧让代笔×2 + 铜钱×200", LiveGift.Item(14, 2), LiveGift.Coins(200)),
            new SevenDayLoginDef(2, "次日备马", "好汉兵器匣×1 + 体力×15", LiveGift.Weapon(1), LiveGift.Stamina(15)),
            new SevenDayLoginDef(3, "三日聚义", "传说天书×1 + 萧让代笔×2", LiveGift.Item(5, 1), LiveGift.Item(14, 2)),
            new SevenDayLoginDef(4, "四日开荒", "方便铲×2 + 铜钱×300", LiveGift.Item(8, 2), LiveGift.Coins(300)),
            new SevenDayLoginDef(5, "五日演武", "好汉兵器匣×1 + 蒙汗药×2", LiveGift.Weapon(1), LiveGift.Item(4, 2)),
            new SevenDayLoginDef(6, "六日犒军", "体力×25 + 铜钱×350", LiveGift.Stamina(25), LiveGift.Coins(350)),
            new SevenDayLoginDef(7, "七日封侯", "神兵秘匣×1 + 萧让代笔×3 + 铜钱×500", LiveGift.LegendWeapon(1), LiveGift.Item(14, 3), LiveGift.Coins(500)),
        };

        public static readonly SevenDayMissionDef[] Missions =
        {
            new SevenDayMissionDef(0, 1, "闯过第 1 回「史家村」", 1, 15, LiveGift.Coins(80)),
            new SevenDayMissionDef(1, 1, "闯过第 3 回「桃花村」", 3, 20, LiveGift.Item(14, 1)),
            new SevenDayMissionDef(2, 1, "入伙 6 位梁山好汉", 6, 15, LiveGift.Coins(100)),
            new SevenDayMissionDef(3, 2, "赢下 1 次「每日一战」", 1, 20, LiveGift.Weapon(1)),
            new SevenDayMissionDef(4, 2, "缴获 3 件好汉兵器", 3, 20, LiveGift.Coins(150)),
            new SevenDayMissionDef(5, 3, "闯过第 7 回「柴进庄」", 7, 25, LiveGift.Item(5, 1)),
            new SevenDayMissionDef(6, 3, "累计看 5 次激励视频", 5, 20, LiveGift.Item(14, 2)),
            new SevenDayMissionDef(7, 4, "累计颁布 3 次梁山军令", 3, 20, LiveGift.Coins(200)),
            new SevenDayMissionDef(8, 5, "闯过第 10 回解锁聚义厅", 10, 25, LiveGift.Weapon(1)),
            new SevenDayMissionDef(9, 6, "聚义厅闯至第 3 阵", 3, 30, LiveGift.LegendWeapon(1)),
        };

        public static readonly SevenDayMilestoneDef[] Milestones =
        {
            new SevenDayMilestoneDef(0, 20, "20分", LiveGift.Item(14, 1), LiveGift.Coins(120)),
            new SevenDayMilestoneDef(1, 45, "45分", LiveGift.Weapon(1), LiveGift.Stamina(10)),
            new SevenDayMilestoneDef(2, 75, "75分", LiveGift.Item(5, 1), LiveGift.Coins(240)),
            new SevenDayMilestoneDef(3, 110, "110分", LiveGift.LegendWeapon(1), LiveGift.Item(14, 2)),
            new SevenDayMilestoneDef(4, 150, "150分终奖", LiveGift.LegendWeapon(1), LiveGift.Coins(500), LiveGift.Blessing()),
        };

        /// <summary>玩家自首次建档起算当前是第几天（1..7 封顶，保证晚归玩家也能领完七日礼）。</summary>
        public static int CurrentDay(string firstDayYmd, string todayYmd)
        {
            if (string.IsNullOrEmpty(firstDayYmd) || string.IsNullOrEmpty(todayYmd)) return 1;
            if (!DateTime.TryParseExact(firstDayYmd, "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out var d0)) return 1;
            if (!DateTime.TryParseExact(todayYmd, "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out var d1)) return 1;
            int diff = (int)Math.Floor((d1 - d0).TotalDays) + 1;
            if (diff < 1) return 1;
            if (diff > 7) return 7;
            return diff;
        }

        public static int MissionProgress(int idx, int unlocked, int joined, int dailyWins, int weapons, int adsTotal, int decreesTotal, int endlessBest) => idx switch
        {
            0 => unlocked,
            1 => unlocked,
            2 => joined,
            3 => dailyWins,
            4 => weapons,
            5 => unlocked,
            6 => adsTotal,
            7 => decreesTotal,
            8 => unlocked,
            9 => endlessBest,
            _ => 0,
        };

        public static int TotalPoints(int missionClaimMask)
        {
            int pts = 0;
            for (int i = 0; i < Missions.Length; i++)
                if ((missionClaimMask & (1 << i)) != 0) pts += Missions[i].Points;
            return pts;
        }
    }

    // ─────────────────────────── 聚义宝箱（每日看广告 1 / 3 / 6 / 10 次四档破零里程碑） ───────────────────────────

    public sealed class AdMilestoneDef
    {
        public readonly int Index;
        public readonly int NeedAds;
        public readonly string Title;
        public readonly string Desc;
        public readonly LiveGift[] Gifts;

        public AdMilestoneDef(int index, int needAds, string title, string desc, params LiveGift[] gifts)
        {
            Index = index; NeedAds = needAds; Title = title; Desc = desc; Gifts = gifts;
        }
    }

    public static class AdMilestoneRules
    {
        public static readonly AdMilestoneDef[] Tiers =
        {
            new AdMilestoneDef(0, 1, "聚义首映礼", "今日首看满 1 次 · 萧让代笔×1 + 铜钱×100", LiveGift.Item(14, 1), LiveGift.Coins(100)),
            new AdMilestoneDef(1, 3, "聚义青铜匣", "今日观戏满 3 次 · 十连聚义券×1 + 铜钱×150", LiveGift.Ticket(1), LiveGift.Coins(150)),
            new AdMilestoneDef(2, 6, "聚义赤金匣", "今日观戏满 6 次 · 好汉兵器匣×1 + 体力×10", LiveGift.Weapon(1), LiveGift.Stamina(10)),
            new AdMilestoneDef(3, 10, "聚义天罡匣", "今日观戏满 10 次 · 神兵秘匣×1 + 萧让代笔×1 + 铜钱×300", LiveGift.LegendWeapon(1), LiveGift.Item(14, 1), LiveGift.Coins(300)),
        };

        public static int ClaimableCount(int todayAds, int claimedMask)
        {
            int n = 0;
            for (int i = 0; i < Tiers.Length; i++)
                if (todayAds >= Tiers[i].NeedAds && (claimedMask & (1 << i)) == 0) n++;
            return n;
        }
    }

    // ─────────────────────────── 山寨离线粮饷（1× 免费 / 2.5× 激励翻倍） ───────────────────────────

    public static class OfflineRules
    {
        public const int MinSeconds = 600;       // 满 10 分钟即可手动领取
        public const int AutoPopSeconds = 3600;  // 满 1 小时回主城自动弹出
        public const int CapSeconds = 43200;     // 最多存 12 小时
        public const int BonusPenSeconds = 14400;// 满 4 小时看视频额外赠 萧让代笔×1

        public static int CoinsPerHour(int unlockedStory) => 24 + Math.Min(72, Math.Max(0, unlockedStory)) * 2;

        public static int BaseCoins(long elapsedSeconds, int unlockedStory)
        {
            if (elapsedSeconds < MinSeconds) return 0;
            long clamped = Math.Min(CapSeconds, elapsedSeconds);
            double hours = clamped / 3600.0;
            return Math.Max(8, (int)Math.Floor(hours * CoinsPerHour(unlockedStory)));
        }

        public static int AdCoins(long elapsedSeconds, int unlockedStory)
        {
            int baseCoins = BaseCoins(elapsedSeconds, unlockedStory);
            return (int)Math.Round(baseCoins * 2.5);
        }

        public static bool AdGrantsPen(long elapsedSeconds) => elapsedSeconds >= BonusPenSeconds;
    }

    // ─────────────────────────── 14 天纯 IAA「替天行道战令」（免费义士轨 + 广告天罡轨） ───────────────────────────

    public sealed class BattlePassTierDef
    {
        public readonly int Level; // 1..15
        public readonly LiveGift FreeGift;
        public readonly LiveGift AdGift;
        public readonly string FreeText;
        public readonly string AdText;

        public BattlePassTierDef(int level, LiveGift freeGift, string freeText, LiveGift adGift, string adText)
        {
            Level = level; FreeGift = freeGift; FreeText = freeText; AdGift = adGift; AdText = adText;
        }
    }

    public static class BattlePassRules
    {
        public const int SeasonDays = 14;
        public const int XpPerLevel = 100;
        public const int MaxLevel = 15;
        /// <summary>本季累计看满 6 次战令视频即永久解锁本季全部天罡轨（免逐阶再看）。</summary>
        public const int FullUnlockAds = 6;

        public static readonly BattlePassTierDef[] Tiers =
        {
            new BattlePassTierDef(1,  LiveGift.Coins(80),       "铜钱×80",     LiveGift.Item(14, 1),       "萧让代笔×1"),
            new BattlePassTierDef(2,  LiveGift.Stamina(8),      "体力×8",      LiveGift.Coins(180),        "铜钱×180"),
            new BattlePassTierDef(3,  LiveGift.Item(8, 2),      "方便铲×2",    LiveGift.Weapon(1),         "好汉兵器匣×1"),
            new BattlePassTierDef(4,  LiveGift.Coins(120),      "铜钱×120",    LiveGift.Item(14, 1),       "萧让代笔×1"),
            new BattlePassTierDef(5,  LiveGift.Weapon(1),       "好汉兵器匣×1", LiveGift.Item(5, 1),        "传说天书×1"),
            new BattlePassTierDef(6,  LiveGift.Stamina(10),     "体力×10",     LiveGift.Coins(240),        "铜钱×240"),
            new BattlePassTierDef(7,  LiveGift.Item(4, 1),      "蒙汗药×1",    LiveGift.Item(14, 2),       "萧让代笔×2"),
            new BattlePassTierDef(8,  LiveGift.Coins(160),      "铜钱×160",    LiveGift.Weapon(1),         "好汉兵器匣×1"),
            new BattlePassTierDef(9,  LiveGift.Item(11, 2),     "陷阱×2",      LiveGift.Stamina(15),       "体力×15"),
            new BattlePassTierDef(10, LiveGift.Weapon(1),       "好汉兵器匣×1", LiveGift.LegendWeapon(1),   "神兵秘匣×1"),
            new BattlePassTierDef(11, LiveGift.Coins(200),      "铜钱×200",    LiveGift.Item(14, 2),       "萧让代笔×2"),
            new BattlePassTierDef(12, LiveGift.Stamina(12),     "体力×12",     LiveGift.Coins(320),        "铜钱×320"),
            new BattlePassTierDef(13, LiveGift.Item(5, 1),      "传说天书×1",   LiveGift.Weapon(1),         "好汉兵器匣×1"),
            new BattlePassTierDef(14, LiveGift.Coins(260),      "铜钱×260",    LiveGift.Item(14, 2),       "萧让代笔×2"),
            new BattlePassTierDef(15, LiveGift.LegendWeapon(1), "神兵秘匣×1",   LiveGift.LegendWeapon(1),   "神兵秘匣×1+铜钱×400"),
        };

        public static int SeasonId(DateTimeOffset beijingNow)
        {
            var epoch = new DateTimeOffset(2026, 1, 5, 0, 0, 0, TimeSpan.FromHours(8));
            int days = (int)Math.Floor((beijingNow.ToOffset(TimeSpan.FromHours(8)) - epoch).TotalDays);
            if (days < 0) days = 0;
            return days / SeasonDays + 1;
        }

        public static int DaysLeft(DateTimeOffset beijingNow)
        {
            var epoch = new DateTimeOffset(2026, 1, 5, 0, 0, 0, TimeSpan.FromHours(8));
            int days = (int)Math.Floor((beijingNow.ToOffset(TimeSpan.FromHours(8)) - epoch).TotalDays);
            if (days < 0) days = 0;
            return SeasonDays - (days % SeasonDays);
        }

        public static int LevelOf(int xp) => Math.Min(MaxLevel, Math.Max(0, xp / XpPerLevel));

        public static int ClaimableFreeCount(int xp, int freeMask)
        {
            int lv = LevelOf(xp);
            int n = 0;
            for (int i = 0; i < lv; i++)
                if ((freeMask & (1 << i)) == 0) n++;
            return n;
        }
    }

    // ─────────────────────────── 周末 20 人同段位聚义冲阵小榜 ───────────────────────────

    public readonly struct WeekendEntry
    {
        public readonly string Name;
        public readonly int Score;
        public readonly bool IsMe;
        public readonly int Rank;

        public WeekendEntry(string name, int score, bool isMe, int rank)
        {
            Name = name; Score = score; IsMe = isMe; Rank = rank;
        }
    }

    public sealed class WeekendMilestoneDef
    {
        public readonly int Index;
        public readonly int NeedScore;
        public readonly string Title;
        public readonly LiveGift[] Gifts;

        public WeekendMilestoneDef(int index, int needScore, string title, params LiveGift[] gifts)
        {
            Index = index; NeedScore = needScore; Title = title; Gifts = gifts;
        }
    }

    public static class WeekendBracketRules
    {
        public const int GroupSize = 20;

        public static readonly WeekendMilestoneDef[] Milestones =
        {
            new WeekendMilestoneDef(0, 150, "冲阵破竹(150分)", LiveGift.Coins(120), LiveGift.Item(14, 1)),
            new WeekendMilestoneDef(1, 400, "威震梁山(400分)", LiveGift.Weapon(1), LiveGift.Stamina(10)),
            new WeekendMilestoneDef(2, 800, "天罡魁首(800分)", LiveGift.LegendWeapon(1), LiveGift.Coins(300)),
        };

        static readonly string[] Prefix =
        {
            "清风", "梁山", "水泊", "景阳", "江州", "二龙", "桃花", "少华", "浔阳", "青州",
            "沧州", "孟州", "大名", "郓城", "石碣", "野猪林", "白龙庙", "祝家庄", "曾头市", "蓼儿洼",
        };
        static readonly string[] Suffix =
        {
            "刀客", "义士", "教头", "提辖", "都头", "水手", "军师", "枪手", "弓手", "行者",
            "豪杰", "先锋", "好汉", "铁骑", "寨主", "头领", "浪子", "神射", "猛将", "侠客",
        };

        /// <summary>周五 18:00 ～ 周日 23:59 为正式冲阵赛期；周一～周五白天可预热累计冲阵分（保周末波峰且平日可体验）。</summary>
        public static bool IsWeekendPeak(DateTimeOffset beijingNow)
        {
            var bj = beijingNow.ToOffset(TimeSpan.FromHours(8));
            return bj.DayOfWeek == DayOfWeek.Saturday
                || bj.DayOfWeek == DayOfWeek.Sunday
                || (bj.DayOfWeek == DayOfWeek.Friday && bj.Hour >= 18);
        }

        public static int BracketTier(int rankMajor) => rankMajor >= 7 ? 2 : rankMajor >= 3 ? 1 : 0;

        public static string BracketName(int rankMajor) => BracketTier(rankMajor) switch
        {
            2 => "天罡精英组（20人）",
            1 => "梁山中坚组（20人）",
            _ => "聚义新锐组（20人）",
        };

        /// <summary>生成同周稳定的 20 人微分组榜单，对手分随本周进度温和爬升，保持冲前 3 与夺魁悬念。</summary>
        public static List<WeekendEntry> BuildBracket(int weekId, int rankMajor, int myScore, string myName, DateTimeOffset beijingNow, out int myRank)
        {
            int bTier = BracketTier(rankMajor);
            var bj = beijingNow.ToOffset(TimeSpan.FromHours(8));
            int dow = bj.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)bj.DayOfWeek; // 1..7
            float progress = Math.Min(1f, Math.Max(0.28f, (dow * 24f + bj.Hour) / 168f));
            int scale = bTier == 2 ? 980 : bTier == 1 ? 640 : 380;

            var rng = new Rng((uint)(weekId * 7919 + bTier * 997 + 31));
            var raw = new List<(string name, int score, bool me)>(GroupSize);
            raw.Add((string.IsNullOrEmpty(myName) ? "我" : myName, Math.Max(0, myScore), true));

            var usedNames = new HashSet<string>();
            for (int i = 0; i < GroupSize - 1; i++)
            {
                string nm;
                int guard = 0;
                do
                {
                    nm = Prefix[rng.Range(0, Prefix.Length)] + Suffix[rng.Range(0, Suffix.Length)];
                    guard++;
                } while (!usedNames.Add(nm) && guard < 12);

                // 分层分布：2 名头部竞品、6 名腰部、11 名轻度活跃，让普通玩家打 2-3 局就能冲进前 10、认真打能冲前 3
                float unit = rng.Range(0, 1000) / 1000f;
                float band = i < 2 ? (0.76f + unit * 0.28f)
                    : i < 8 ? (0.36f + unit * 0.36f)
                    : (0.06f + unit * 0.28f);
                int sc = (int)Math.Round(scale * band * progress / 10f) * 10;
                raw.Add((nm, Math.Max(20, sc), false));
            }
            raw.Sort((a, b) =>
            {
                int cmp = b.score.CompareTo(a.score);
                if (cmp != 0) return cmp;
                return a.me == b.me ? 0 : (a.me ? -1 : 1);
            });

            var list = new List<WeekendEntry>(GroupSize);
            myRank = GroupSize;
            for (int i = 0; i < raw.Count; i++)
            {
                if (raw[i].me) myRank = i + 1;
                list.Add(new WeekendEntry(raw[i].name, raw[i].score, raw[i].me, i + 1));
            }
            return list;
        }
    }

    // ─────────────────────────── 聚义厅天罡升压规则 ───────────────────────────

    public static class EndlessEscalationRules
    {
        /// <summary>聚义厅常规模式：第 5 阵起每 5 阵自动叠加朝廷反制敕令；天罡试炼模式首波即亮敕令、第 6 波叠第二道。</summary>
        public static bool OpeningRivalDecree(int round, bool tiangangTrial) =>
            tiangangTrial || (round >= 5 && round % 5 == 0);

        public static float CoinMultiplier(bool tiangangTrial) => tiangangTrial ? 1.5f : 1f;
        public static int PassXpOnWin(bool tiangangTrial) => tiangangTrial ? 90 : 60;
        public static int WeekendScoreOnWin(bool tiangangTrial) => tiangangTrial ? 200 : 100;
    }
}
