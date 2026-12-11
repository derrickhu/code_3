using System;
using System.Collections.Generic;

namespace Rescue.Sim
{
    /// <summary>
    /// v1.3.2 社交裂变「借义兄助战」纯逻辑规则：
    /// - 合规自愿分享（零强制分享解锁主线），每日最多借 3 次义兄助阵；
    /// - 借到的义兄下局开场直接进卡池、山寨空降 2 级金将首字 + 12 炊饼，且战力保底 3★（若好友真有 4★/5★ 则直接继承）；
    /// - 好友点开分享卡零摩擦落地：首次受邀新人立领十连聚义券×1 + 萧让代笔×2 + 铜钱×150 + 好友义兄助战；老友每日回流互助领铜钱×100 + 体力×5 + 好友义兄互借。
    /// </summary>
    public static class SocialAssistRules
    {
        public const int DailyBorrowLimit = 3;
        public const int MinAssistStar = 3;
        public const int MaxAssistStar = 5;
        public const int AssistStartBuns = 12;
        public const int AssistStartCharLevel = 2;

        /// <summary>梁山六大招牌天罡义兄（易凑合体绝技且口碑辨识度最高）。</summary>
        public static readonly HeroId[] IconicPool =
        {
            HeroId.WuSong,
            HeroId.LinChong,
            HeroId.LuZhiShen,
            HeroId.ShiJin,
            HeroId.HuaRong,
            HeroId.WuYong,
        };

        public static int ClampAssistStar(int star)
        {
            if (star < MinAssistStar) return MinAssistStar;
            if (star > MaxAssistStar) return MaxAssistStar;
            return star;
        }

        public static bool IsValidBorrowHero(int heroId)
        {
            if (heroId < 0 || heroId >= HeroDef.All.Length) return false;
            var d = HeroDef.Get((HeroId)heroId);
            return d != null && !d.Hidden && d.Rank > 0 && !string.IsNullOrEmpty(d.Name);
        }

        /// <summary>
        /// 为玩家挑选最契合的助战义兄：
        /// 1. 若好友链接携带合法好汉 ID（forcedHeroId），直接借出好友真实好汉；
        /// 2. 否则优先挑当前关卡 Boss 克星（卡关破局爽感最强）；
        /// 3. 再从六大招牌天罡中按关卡号轮换挑选，保证次次有新鲜感。
        /// </summary>
        public static HeroId PickBorrowHero(int chapterIndex, int forcedHeroId = -1)
        {
            if (IsValidBorrowHero(forcedHeroId)) return (HeroId)forcedHeroId;

            if (chapterIndex >= 0 && chapterIndex < ChapterDef.StoryCount)
            {
                var ch = ChapterDef.All[chapterIndex];
                if (ch?.Boss != null && IsValidBorrowHero((int)ch.Boss.Nemesis))
                    return ch.Boss.Nemesis;
            }

            int idx = Math.Abs(chapterIndex) % IconicPool.Length;
            return IconicPool[idx];
        }

        /// <summary>发分享卡时选出玩家自己最有面子的代表好汉（优先最高星天罡），写入分享参数供好友点进来借用。</summary>
        public static HeroId PickMyShowcaseHero(IList<int> joinedIds, Func<HeroId, int> starOf, out int outStar)
        {
            HeroId best = HeroId.ShiJin;
            int bestScore = -1;
            int bestStar = 1;

            if (joinedIds != null)
            {
                for (int i = 0; i < joinedIds.Count; i++)
                {
                    int raw = joinedIds[i];
                    if (!IsValidBorrowHero(raw)) continue;
                    var hid = (HeroId)raw;
                    var def = HeroDef.Get(hid);
                    int st = starOf != null ? MetaGrowth.ClampStar(starOf(hid)) : 1;
                    int score = st * 1000 + (def.Disha ? 0 : 200) + (109 - def.Rank);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = hid;
                        bestStar = st;
                    }
                }
            }

            outStar = ClampAssistStar(bestStar);
            return best;
        }

        /// <summary>生成高 CTR 合规水浒分享卡标题（求助挑衅 + 双方共赢，零虚假现金诱导）。</summary>
        public static string BuildShareTitle(HeroDef hero, int star, bool defeat, int wave = 0)
        {
            string name = hero != null ? hero.Name : "武松";
            int st = ClampAssistStar(star);
            if (defeat)
                return wave > 0
                    ? $"撑到第{wave}波就差一步！快来把你的{st}星{name}借我镇场，你也领好礼！"
                    : $"这回官兵太猛！快借我{st}星{name}救宋江，点开你也领聚义厚礼！";
            return $"我派{st}星{name}跨山助阵，点开即借进阵还能领十连聚义券！";
        }
    }
}
