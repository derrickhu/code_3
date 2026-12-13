using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rescue.Sim;

namespace Rescue.Tests
{
    /// <summary>
    /// v1.3.1 第 4 刀回归护栏：
    /// 1. 局内「聚义豪赌」（固定 15 炊饼、3 连未大吉硬保底、N-1 精准补缺金字）；
    /// 2. 4 组经典「双将合体绝技」（少华龙蛇阵 / 野猪林断风雪 / 血刃及时雨 / 五雷破天阵）激活、生效、冷却与事件校验。
    /// </summary>
    public sealed class GambleAndComboV131Tests
    {
        [Test]
        public void GambleRecruit_DeductsCostAndEnforces3FailHardPity()
        {
            var m = new Match(ChapterDef.All[0], 20261211u, new Loadout());
            var s = m.Player;
            s.Buns = 10;
            Assert.IsFalse(s.CanGamble, "炊饼不足 15 不应允许豪赌");
            Assert.IsFalse(s.GambleRecruit());

            // 满槽时不应允许豪赌（保护玩家山寨里的金字）
            s.Buns = 500;
            for (int i = 0; i < s.Camp.Length; i++) s.Camp[i] = Piece.Unit(UnitKind.Dao, 1);
            Assert.IsFalse(s.CanGamble, "山寨满槽时不应允许豪赌");
            Assert.IsFalse(s.GambleRecruit());

            // 连续豪赌 120 次，校验每次扣 15 饼、保底必出大吉且连续未大吉永不超 3 次
            int jackpots = 0, mediums = 0, smalls = 0, misses = 0;
            for (int i = 0; i < 120; i++)
            {
                Array.Clear(s.Camp, 0, s.Camp.Length);
                s.Buns = 100;
                m.Events.Clear();
                bool expectedPity = s.GambleFailStreak >= GambleRules.PityFails;
                Assert.IsTrue(s.GambleRecruit(), $"第 {i + 1} 次豪赌应成功");
                Assert.IsNotNull(s.Camp[0], "豪赌应向空槽发放 1 枚棋子");
                Assert.LessOrEqual(s.GambleFailStreak, GambleRules.PityFails, "连未大吉次数绝不可超过硬保底阈值 3");

                SimEvent ev = default;
                bool found = false;
                foreach (var e in m.Events)
                    if (e.Type == Ev.Gamble) { ev = e; found = true; break; }
                Assert.IsTrue(found, "豪赌必须发出 Ev.Gamble 事件");

                if (expectedPity)
                {
                    Assert.AreEqual(GambleRules.TierJackpot, ev.Flag, "触发 3 连保底时必须 100% 大吉");
                    Assert.AreEqual(1, ev.B, "触发保底时事件 B 应为 1");
                    Assert.AreEqual(PieceType.HeroChar, s.Camp[0].Type);
                    Assert.AreEqual(2, s.Camp[0].Level);
                    Assert.AreEqual(100 - GambleRules.Cost + GambleRules.JackpotRebate, s.Buns);
                }

                if (ev.Flag == GambleRules.TierJackpot) jackpots++;
                else if (ev.Flag == GambleRules.TierMedium) mediums++;
                else if (ev.Flag == GambleRules.TierSmall) smalls++;
                else misses++;
            }

            Assert.Greater(jackpots, 25, "含 3 连保底后 120 次豪赌大吉次数应 > 25");
            Assert.Greater(mediums, 0);
            Assert.Greater(smalls, 0);
            Assert.Greater(misses, 0);
        }

        [Test]
        public void GambleRecruit_JackpotSnipesMissingNMinus1HeroChar()
        {
            var m = new Match(ChapterDef.All[0], 777u, new Loadout());
            var s = m.Player;
            // 在棋盘放一个孤字「史」，使「史进」处于 N-1 缺「进」态
            bool placed = false;
            for (int r = 0; r < Board.Rows && !placed; r++)
                for (int c = 0; c < Board.Cols && !placed; c++)
                    if (s.Board.Placeable(c, r))
                    {
                        s.Board.Pieces[c, r] = Piece.Hero('史', 1);
                        placed = true;
                    }
            Assert.IsTrue(placed);
            s.RecomputeHeroes();

            Array.Clear(s.Camp, 0, s.Camp.Length);
            s.Buns = 50;
            s.GambleFailStreak = GambleRules.PityFails; // 触发必出大吉
            Assert.IsTrue(s.GambleRecruit());
            Assert.IsNotNull(s.Camp[0]);
            Assert.AreEqual(PieceType.HeroChar, s.Camp[0].Type);
            Assert.AreEqual('进', s.Camp[0].Char, "大吉应精准补齐 N-1 孤字所缺的「进」字");
            Assert.AreEqual(2, s.Camp[0].Level, "大吉金字应自带 2 级");
        }

        [Test]
        public void DualHeroCombos_AllFourActivateCastAndCooldownProperly()
        {
            var pairs = new[]
            {
                (id: 0, a: HeroId.ShiJin, b: HeroId.ZhuWu),
                (id: 1, a: HeroId.LuZhiShen, b: HeroId.LinChong),
                (id: 2, a: HeroId.WuSong, b: HeroId.SongJiang),
                (id: 3, a: HeroId.WuYong, b: HeroId.GongSunSheng),
            };

            foreach (var p in pairs)
            {
                var team = new List<HeroId> { p.a, p.b, HeroId.HuaRong, HeroId.LiKui, HeroId.YangZhi };
                var ch = ChapterDef.Endless(1, team, 12345u, false);
                var m = new Match(ch, 12345u, new Loadout());
                var s = m.Player;

                // 寻找两段相邻水平可放格拼出 A 和 B 两位好汉
                PlaceHeroName(s, HeroDef.Get(p.a).Name);
                PlaceHeroName(s, HeroDef.Get(p.b).Name);
                s.RecomputeHeroes();

                Assert.IsNotNull(s.ActiveCombo, $"拼出 {p.a}+{p.b} 后应激活合体绝技");
                Assert.AreEqual(p.id, s.ActiveCombo.Id);
                Assert.IsTrue(s.ComboReady, "首次双将同场应立刻满能就绪");

                // 无敌军时拒绝空放，保护大招
                Assert.IsFalse(s.CastComboUlt(), "场上无可见敌军时不应空放合体绝技");

                // 放 3 名可见敌军后释放合体绝技
                for (int k = 0; k < 3; k++)
                    m.SpawnOn(s, EnemyKind.Jia, Tuning.SpawnCover + 0.8f + k * 0.4f);

                int bunsBefore = s.Buns;
                m.Events.Clear();
                Assert.IsTrue(s.CastComboUlt(), $"合体绝技 #{p.id} 应释放成功");
                Assert.AreEqual(1, s.CombosCast);
                Assert.Greater(s.ComboCd, 0f, "释放后必须进入冷却");
                Assert.IsFalse(s.ComboReady);

                bool sawComboEv = false;
                foreach (var e in m.Events)
                    if (e.Type == Ev.ComboUlt && e.A == p.id) sawComboEv = true;
                Assert.IsTrue(sawComboEv, $"应触发 Ev.ComboUlt (id={p.id})");

                if (p.id == 0)
                {
                    Assert.GreaterOrEqual(s.HasteAllT, 2.4f);
                    Assert.GreaterOrEqual(s.Buns, bunsBefore + 4);
                }
                else if (p.id == 2)
                {
                    Assert.GreaterOrEqual(s.Buns, bunsBefore + 6);
                    Assert.GreaterOrEqual(s.ShieldT, 2.7f);
                }
                else if (p.id == 3)
                {
                    Assert.GreaterOrEqual(s.EnemySlowT, 1.9f);
                }

                // 冷却转完后再次就绪（清理残敌避免单步巨幅 Tick 直接将残兵瞬移过终点）
                s.Enemies.Clear();
                s.Tick(s.ActiveCombo.Cooldown + 0.2f);
                Assert.IsTrue(s.ComboReady, $"合体绝技 #{p.id} 冷却结束后应再次就绪");
            }
        }

        static void PlaceHeroName(Side s, string name)
        {
            for (int r = 0; r < Board.Rows; r++)
            {
                for (int c = 0; c + name.Length <= Board.Cols; c++)
                {
                    bool ok = true;
                    for (int k = 0; k < name.Length; k++)
                        if (!s.Board.Placeable(c + k, r) || s.Board.Pieces[c + k, r] != null) { ok = false; break; }
                    if (!ok) continue;
                    for (int k = 0; k < name.Length; k++)
                        s.Board.Pieces[c + k, r] = Piece.Hero(name[k], 2);
                    return;
                }
            }
            Assert.Fail($"棋盘未能找到足够连续空位放置好汉「{name}」");
        }
    }
}
