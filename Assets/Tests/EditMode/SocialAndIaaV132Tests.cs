using System.Collections.Generic;
using NUnit.Framework;
using Rescue.Sim;

namespace Rescue.Tests
{
    public sealed class SocialAndIaaV132Tests
    {
        [Test]
        public void SocialAssistRulesPickNemesisAndShowcaseCorrectly()
        {
            Assert.AreEqual(3, SocialAssistRules.DailyBorrowLimit);
            Assert.AreEqual(3, SocialAssistRules.ClampAssistStar(1));
            Assert.AreEqual(4, SocialAssistRules.ClampAssistStar(4));
            Assert.AreEqual(5, SocialAssistRules.ClampAssistStar(9));

            // 好友链接透传合法好汉时优先采用
            Assert.AreEqual(HeroId.WuSong, SocialAssistRules.PickBorrowHero(0, (int)HeroId.WuSong));

            // 无透传时优先挑本回 Boss 克星
            var ch0 = ChapterDef.All[0];
            Assert.AreEqual(ch0.Boss.Nemesis, SocialAssistRules.PickBorrowHero(0, -1));

            // 我方代表名将优先选最高星天罡
            var joined = new List<int> { (int)HeroId.ShiJin, (int)HeroId.LinChong, (int)HeroId.ZhuWu };
            var best = SocialAssistRules.PickMyShowcaseHero(joined, h => h == HeroId.LinChong ? 4 : 1, out int star);
            Assert.AreEqual(HeroId.LinChong, best);
            Assert.AreEqual(4, star);

            string title = SocialAssistRules.BuildShareTitle(HeroDef.Get(HeroId.WuSong), 4, true, 6);
            Assert.IsTrue(title.Contains("4星武松"));
            Assert.IsTrue(title.Contains("第6波"));
        }

        [Test]
        public void BorrowedAssistHeroInjectsPoolStartCharBunsAndMinThreeStar()
        {
            var ch = ChapterDef.All[0]; // 史家村默认池不含林冲
            var baseMatch = new Match(ch, 20261211u, new Loadout());
            int baseBuns = baseMatch.Player.Buns;

            var loadout = new Loadout
            {
                GuestHero = (int)HeroId.LuZhiShen,
                AssistHero = (int)HeroId.LinChong,
                AssistStar = 4,
                AssistOwner = "义兄林冲",
            };
            var m = new Match(ch, 20261211u, loadout);
            var p = m.Player;

            Assert.AreEqual(baseBuns + SocialAssistRules.AssistStartBuns, p.Buns, "义兄助阵开局应增加 12 炊饼");
            Assert.IsTrue(p.Pool.Exists(h => h.Id == HeroId.LinChong), "义兄应注入我方卡池");
            Assert.IsTrue(p.Pool.Exists(h => h.Id == HeroId.LuZhiShen), "义兄不应覆盖原有亲兵位");
            Assert.AreEqual(4, p.Items.HeroStar(HeroId.LinChong), "义兄应继承好友 4★ 星阶");

            bool foundStartChar = false;
            for (int i = 0; i < p.Camp.Length; i++)
            {
                var q = p.Camp[i];
                if (q != null && q.Type == PieceType.HeroChar && q.Char == '林' && q.Level == SocialAssistRules.AssistStartCharLevel)
                {
                    foundStartChar = true;
                    break;
                }
            }
            Assert.IsTrue(foundStartChar, "山寨开局应空降 2 级义兄金将首字");
        }

        [Test]
        public void GambleJackpotFreeWorksWithZeroBunsAndSnipesMissingChar()
        {
            var m = new Match(ChapterDef.All[0], 987654u, new Loadout());
            var p = m.Player;
            p.Buns = 0; // 炊饼不足 15
            p.GambleFailStreak = 2;

            // 先放「史」字形成史进 N-1 听牌
            for (int r = 0; r < Board.Rows; r++)
                for (int c = 0; c < Board.Cols; c++)
                    if (p.Board.Placeable(c, r))
                    {
                        p.Board.Pieces[c, r] = Piece.Hero('史', 1);
                        goto Placed;
                    }
            Placed:
            Assert.IsFalse(p.CanGamble, "0 炊饼常规豪赌应不可点");
            Assert.IsTrue(p.CanGambleJackpotFree, "有空槽时视频直通大吉应可用");

            m.Events.Clear();
            Assert.IsTrue(p.GambleJackpotFree());
            Assert.AreEqual(GambleRules.JackpotRebate, p.Buns, "直通大吉免扣 15 饼并返 5 饼");
            Assert.AreEqual(0, p.GambleFailStreak, "命中大吉应重置连败保底计数");

            SimEvent? gambleEv = null;
            foreach (var ev in m.Events)
                if (ev.Type == Ev.Gamble) { gambleEv = ev; break; }
            Assert.IsTrue(gambleEv.HasValue);
            Assert.AreEqual(GambleRules.TierJackpot, gambleEv.Value.Flag);
            Assert.AreEqual(2, gambleEv.Value.B, "B=2 标识视频直通大吉");
            Assert.IsTrue(gambleEv.Value.Text.Contains("进"), "应精准狙击史进所缺「进」字");
        }

        [Test]
        public void FourTierBreakZeroAdMilestonesGrantTicketAtThreeAds()
        {
            Assert.AreEqual(4, AdMilestoneRules.Tiers.Length);
            Assert.AreEqual(1, AdMilestoneRules.Tiers[0].NeedAds);
            Assert.AreEqual(3, AdMilestoneRules.Tiers[1].NeedAds);
            Assert.AreEqual(6, AdMilestoneRules.Tiers[2].NeedAds);
            Assert.AreEqual(10, AdMilestoneRules.Tiers[3].NeedAds);

            Assert.AreEqual(0, AdMilestoneRules.ClaimableCount(0, 0));
            Assert.AreEqual(1, AdMilestoneRules.ClaimableCount(1, 0), "首看 1 次立即达标开首映礼破零");
            Assert.AreEqual(2, AdMilestoneRules.ClaimableCount(3, 0));
            Assert.AreEqual(3, AdMilestoneRules.ClaimableCount(6, 0));
            Assert.AreEqual(4, AdMilestoneRules.ClaimableCount(10, 0));
            Assert.AreEqual(1, AdMilestoneRules.ClaimableCount(10, 0b0111));

            bool tier3HasTicket = false;
            foreach (var g in AdMilestoneRules.Tiers[1].Gifts)
                if (g.Kind == LiveGiftKind.TavernTicket && g.Count >= 1) tier3HasTicket = true;
            Assert.IsTrue(tier3HasTicket, "3 次档聚义宝箱应赠十连聚义券联动酒馆养成");
        }
    }
}
