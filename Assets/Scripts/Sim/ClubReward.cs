using System;

namespace Rescue.Sim
{
    /// <summary>
    /// 游戏圈每日发帖的奖励。打开面板时抽一份并存下来。
    /// 铜钱跟着已解锁回目变宽，大约是半回的进账，领了有感觉，替代不了打关。
    /// 通了前五回（和每日一战同一档）之后，有三成半的机会再带 5 点体力。
    /// 转发刷新：八成只往上加，两成整份重抽，可能变差。
    /// </summary>
    public static class ClubReward
    {
        public const int StaminaChancePercent = 35;
        public const int StaminaGrant = 5;
        public const int StaminaUnlocked = 5;
        /// <summary>转发刷新里，完全重抽、可能变差的比例。其余只会比原来好。</summary>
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

        /// <summary>当天这份已经抽好了。八成在它上面加一点，两成当没看过、整份重抽。</summary>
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

        /// <summary>铜钱和体力都不降，并且能涨的里面随机涨一样。都到顶时再给 5 铜钱，刷新仍看得到变化。</summary>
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
