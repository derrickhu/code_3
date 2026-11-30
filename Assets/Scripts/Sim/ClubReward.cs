using System;

namespace Rescue.Sim
{
    public enum ClubMetric
    {
        Join,
        TotalLikes,
        TotalComments,
        DayLikes,
        DayComments,
        DayPosts,
    }

    public enum ClubItemKind
    {
        Coins,
        Stamina,
        ShopItem,
        WeaponBox,
    }

    public readonly struct ClubGift
    {
        public readonly ClubItemKind Kind;
        public readonly int Id;
        public readonly int Count;

        public ClubGift(ClubItemKind kind, int count, int id = 0)
        {
            Kind = kind;
            Id = id;
            Count = count;
        }

        public static ClubGift Coins(int n) => new ClubGift(ClubItemKind.Coins, n);
        public static ClubGift Stamina(int n) => new ClubGift(ClubItemKind.Stamina, n);
        public static ClubGift Shop(int shopId, int n = 1) => new ClubGift(ClubItemKind.ShopItem, n, shopId);
        public static ClubGift Weapon(int n = 1) => new ClubGift(ClubItemKind.WeaponBox, n);
    }

    public sealed class ClubTaskDef
    {
        public int Id;
        public string Name;
        public ClubMetric Metric;
        public int Need;
        public bool Daily;
        public int PreId;
        public ClubGift[] Rewards;
    }

    [Serializable]
    public sealed class ClubProgress
    {
        public int joined;
        public int seen;
        public string syncDay = "";
        public int totalLikes;
        public int totalComments;
        public int totalPosts;
        public int dayLikes;
        public int dayComments;
        public int dayPosts;
        public int onceGot;
        public int dailyGot;
    }

    /// <summary>
    /// 微信游戏圈福利体系（对齐 wx.getGameClubData 官方可查字段：入圈 + 累计链式解锁 + 今日互动日常）。
    /// 同时保留旧版发帖抽奖数值函数供既有测试兼容。
    /// </summary>
    public static class ClubReward
    {
        public static readonly ClubTaskDef[] Tasks =
        {
            new ClubTaskDef
            {
                Id = 0, Name = "加入微信游戏圈", Metric = ClubMetric.Join, Need = 1, Daily = false, PreId = -1,
                Rewards = new[] { ClubGift.Coins(180), ClubGift.Shop(5, 1), ClubGift.Stamina(15) },
            },
            new ClubTaskDef
            {
                Id = 1, Name = "累计点赞帖子 1 次", Metric = ClubMetric.TotalLikes, Need = 1, Daily = false, PreId = -1,
                Rewards = new[] { ClubGift.Coins(60), ClubGift.Stamina(10), ClubGift.Shop(6, 1) },
            },
            new ClubTaskDef
            {
                Id = 2, Name = "累计评论帖子 1 次", Metric = ClubMetric.TotalComments, Need = 1, Daily = false, PreId = -1,
                Rewards = new[] { ClubGift.Coins(60), ClubGift.Shop(11, 1), ClubGift.Stamina(10) },
            },
            new ClubTaskDef
            {
                Id = 3, Name = "累计点赞帖子 3 次", Metric = ClubMetric.TotalLikes, Need = 3, Daily = false, PreId = 1,
                Rewards = new[] { ClubGift.Coins(90), ClubGift.Shop(9, 1), ClubGift.Shop(4, 1) },
            },
            new ClubTaskDef
            {
                Id = 4, Name = "累计点赞帖子 5 次", Metric = ClubMetric.TotalLikes, Need = 5, Daily = false, PreId = 3,
                Rewards = new[] { ClubGift.Coins(150), ClubGift.Shop(5, 1), ClubGift.Weapon(1) },
            },
            new ClubTaskDef
            {
                Id = 5, Name = "累计评论帖子 3 次", Metric = ClubMetric.TotalComments, Need = 3, Daily = false, PreId = 2,
                Rewards = new[] { ClubGift.Coins(90), ClubGift.Shop(14, 1), ClubGift.Shop(9, 1) },
            },
            new ClubTaskDef
            {
                Id = 6, Name = "累计评论帖子 5 次", Metric = ClubMetric.TotalComments, Need = 5, Daily = false, PreId = 5,
                Rewards = new[] { ClubGift.Coins(160), ClubGift.Shop(5, 2), ClubGift.Weapon(1) },
            },
            new ClubTaskDef
            {
                Id = 7, Name = "今日点赞帖子 1 次", Metric = ClubMetric.DayLikes, Need = 1, Daily = true, PreId = 0,
                Rewards = new[] { ClubGift.Coins(35), ClubGift.Stamina(5), ClubGift.Shop(11, 1) },
            },
            new ClubTaskDef
            {
                Id = 8, Name = "今日评论帖子 1 次", Metric = ClubMetric.DayComments, Need = 1, Daily = true, PreId = 0,
                Rewards = new[] { ClubGift.Coins(40), ClubGift.Stamina(5), ClubGift.Shop(6, 1) },
            },
            new ClubTaskDef
            {
                Id = 9, Name = "今日发表帖子 1 次", Metric = ClubMetric.DayPosts, Need = 1, Daily = true, PreId = 0,
                Rewards = new[] { ClubGift.Coins(50), ClubGift.Shop(4, 1), ClubGift.Stamina(5) },
            },
        };

        public static void EnsureDay(ClubProgress p, string today)
        {
            if (p == null) return;
            if (p.syncDay == today) return;
            p.syncDay = today ?? "";
            p.dayLikes = 0;
            p.dayComments = 0;
            p.dayPosts = 0;
            p.dailyGot = 0;
        }

        public static bool SyncData(ClubProgress p, string today, bool joined, int dayLikes, int dayComments, int dayPosts)
        {
            if (p == null) return false;
            EnsureDay(p, today);
            bool changed = false;
            if ((joined || dayLikes > 0 || dayComments > 0 || dayPosts > 0) && p.joined == 0)
            {
                p.joined = 1;
                changed = true;
            }
            if (dayLikes > p.dayLikes)
            {
                p.totalLikes += dayLikes - p.dayLikes;
                p.dayLikes = dayLikes;
                changed = true;
            }
            if (dayComments > p.dayComments)
            {
                p.totalComments += dayComments - p.dayComments;
                p.dayComments = dayComments;
                changed = true;
            }
            if (dayPosts > p.dayPosts)
            {
                p.totalPosts += dayPosts - p.dayPosts;
                p.dayPosts = dayPosts;
                changed = true;
            }
            return changed;
        }

        /// <summary>仅限编辑器与微信开发者工具调试验收：模拟一次游戏圈真实数据返回（入圈 + 当日点赞/评论/发帖各 +1）。</summary>
        public static void SimulateStep(ClubProgress p, string today)
        {
            if (p == null) return;
            EnsureDay(p, today);
            SyncData(p, today, true, p.dayLikes + 1, p.dayComments + 1, p.dayPosts + 1);
        }

        public static bool OnceTaken(ClubProgress p, int id) => p != null && (p.onceGot & (1 << id)) != 0;

        public static bool TaskTaken(ClubProgress p, string today, int i)
        {
            if (p == null || i < 0 || i >= Tasks.Length) return false;
            EnsureDay(p, today);
            var t = Tasks[i];
            return t.Daily ? (p.dailyGot & (1 << t.Id)) != 0 : OnceTaken(p, t.Id);
        }

        public static bool TaskUnlocked(ClubProgress p, int i)
        {
            if (p == null || i < 0 || i >= Tasks.Length) return false;
            var t = Tasks[i];
            return t.PreId < 0 || OnceTaken(p, t.PreId);
        }

        public static int TaskValue(ClubProgress p, string today, int i)
        {
            if (p == null || i < 0 || i >= Tasks.Length) return 0;
            EnsureDay(p, today);
            return Tasks[i].Metric switch
            {
                ClubMetric.Join => p.joined != 0 ? 1 : 0,
                ClubMetric.TotalLikes => p.totalLikes,
                ClubMetric.TotalComments => p.totalComments,
                ClubMetric.DayLikes => p.dayLikes,
                ClubMetric.DayComments => p.dayComments,
                ClubMetric.DayPosts => p.dayPosts,
                _ => 0,
            };
        }

        public static bool CanClaimTask(ClubProgress p, string today, int i) =>
            p != null && i >= 0 && i < Tasks.Length
            && TaskUnlocked(p, i)
            && !TaskTaken(p, today, i)
            && TaskValue(p, today, i) >= Tasks[i].Need;

        public static ClubGift[] MarkClaimed(ClubProgress p, string today, int i)
        {
            if (!CanClaimTask(p, today, i)) return null;
            var t = Tasks[i];
            if (t.Daily) p.dailyGot |= 1 << t.Id;
            else p.onceGot |= 1 << t.Id;
            return t.Rewards;
        }

        public static int ClaimableCount(ClubProgress p, string today)
        {
            if (p == null) return 0;
            EnsureDay(p, today);
            int n = 0;
            for (int i = 0; i < Tasks.Length; i++)
                if (CanClaimTask(p, today, i)) n++;
            return n;
        }

        public static bool ShowBadge(ClubProgress p, string today) =>
            p != null && (ClaimableCount(p, today) > 0 || (p.joined == 0 && p.seen == 0));

        // ───────────── 旧版发帖抽奖公式（保留兼容单元测试） ─────────────

        public const int StaminaChancePercent = 35;
        public const int StaminaGrant = 5;
        public const int StaminaUnlocked = 5;
        public const int WildPercent = 20;

        static Random _rng = new Random();

        public static void Reseed(int seed) => _rng = new Random(seed);

        public static int RollCoins(int unlocked)
        {
            CoinBounds(unlocked, out int min, out int max);
            return Range(min / 5, max / 5 + 1) * 5;
        }

        public static int RollStamina(int unlocked)
        {
            if (unlocked < StaminaUnlocked) return 0;
            if (Range(0, 100) >= StaminaChancePercent) return 0;
            return StaminaGrant;
        }

        public static void Reroll(int unlocked, int coins, int stamina, out int newCoins, out int newStamina)
        {
            if (Range(0, 100) < WildPercent)
            {
                newCoins = RollCoins(unlocked);
                newStamina = RollStamina(unlocked);
                return;
            }
            Improve(unlocked, coins, stamina, out newCoins, out newStamina);
        }

        public static void Improve(int unlocked, int coins, int stamina, out int newCoins, out int newStamina)
        {
            CoinBounds(unlocked, out int min, out int max);
            newCoins = coins < 0 ? 0 : coins;
            newStamina = stamina > 0 ? StaminaGrant : 0;
            int stamCap = unlocked >= StaminaUnlocked ? StaminaGrant : newStamina;
            if (newStamina > stamCap) stamCap = newStamina;

            int choices = 0;
            if (newCoins < max) choices++;
            if (newStamina < stamCap) choices++;
            if (choices == 0)
            {
                newCoins += 5;
                return;
            }

            int pick = Range(0, choices);
            if (newCoins < max)
            {
                if (pick == 0)
                {
                    int span = Math.Max(5, max - min);
                    int step = Math.Max(5, Round5(span / 5));
                    newCoins = Math.Min(max, newCoins + step * Range(1, 3));
                    if (newCoins <= coins) newCoins = coins + 5;
                    return;
                }
                pick--;
            }
            newStamina = StaminaGrant;
        }

        public static void CoinBounds(int unlocked, out int min, out int max)
        {
            int cap = ChapterDef.StoryCount;
            int c = unlocked < 0 ? 0 : unlocked > cap ? cap : unlocked;
            min = Round5(40 + c);
            max = Round5(70 + c * 2);
            if (max < min) max = min;
        }

        static int Round5(int n) => (n + 2) / 5 * 5;

        static int Range(int minInclusive, int maxExclusive) => _rng.Next(minInclusive, maxExclusive);
    }
}
