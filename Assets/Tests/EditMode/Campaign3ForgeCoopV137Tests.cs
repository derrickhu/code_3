using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rescue.Sim;

namespace Rescue.Tests
{
    /// <summary>
    /// v1.3.7 战役三核心回归护栏：
    /// 1. 兵器铸魂双词条洗炼概率、10 次紫/红金硬保底与视频精铸零绿词条校验；
    /// 2. 铸魂词条经 Loadout.WeaponSouls 真实注入战中伤害、绝技冷却与对头目增伤校验；
    /// 3. 双人结义共守 50 波（6 心共享防线、零跨墙偷袭、跨墙赠饼回赠 N-1 听牌金字 + 双方 5s 狂速）；
    /// 4. 聚义厅「炼狱天罡」敌血 ×1.45 与首波双反制敕令生效校验。
    /// </summary>
    public sealed class Campaign3ForgeCoopV137Tests
    {
        [Test]
        public void WeaponForge_Enforces10PityAndPremiumAdZeroGreen()
        {
            int pity = 0;
            int maxDry = 0;
            int purplesOrBetter = 0;
            for (int i = 0; i < 120; i++)
            {
                int code = WeaponForgeRules.RollOne((uint)(1001 + i * 37), false, pity, out pity);
                int tier = WeaponForgeRules.Tier(code);
                Assert.That(tier, Is.InRange(1, 4));
                Assert.AreNotEqual(WeaponSoulKind.None, WeaponForgeRules.Kind(code));
                if (tier >= 3) { purplesOrBetter++; Assert.AreEqual(0, pity); }
                else maxDry = Math.Max(maxDry, pity);
            }
            Assert.Less(maxDry, WeaponForgeRules.PityThreshold, "连未出绝品/天罡次数绝不可超过 9 次（第 10 次必出）");
            Assert.Greater(purplesOrBetter, 18, "含保底 120 次洗炼绝品/天罡总数应 > 18");

            // 免费视频精铸：100 次均不可出绿品(1)，且红金(4)明显出货
            int adRedGold = 0;
            int adPity = 0;
            for (int i = 0; i < 100; i++)
            {
                int code = WeaponForgeRules.RollOne((uint)(7001 + i * 53), true, adPity, out adPity);
                int tier = WeaponForgeRules.Tier(code);
                Assert.GreaterOrEqual(tier, 2, "免费视频精铸绝不可产出绿品词条");
                if (tier == 4) adRedGold++;
            }
            Assert.Greater(adRedGold, 5, "100 次视频精铸应稳定产出天罡红金词条");
        }

        [Test]
        public void WeaponForge_SoulsBoostHeroDamageAndUltCooldownInBattle()
        {
            var team = new List<HeroId> { HeroId.WuSong, HeroId.LinChong, HeroId.LuZhiShen, HeroId.HuaRong, HeroId.SongJiang };
            var ch = ChapterDef.Endless(1, team, 4242u, false);

            var bareLoadout = new Loadout { Rack = new List<int> { (int)HeroId.HuaRong }, RackLv = new List<int> { 3 } };
            var soulLoadout = new Loadout
            {
                Rack = new List<int> { (int)HeroId.HuaRong },
                RackLv = new List<int> { 3 },
                WeaponSouls = new Dictionary<int, int[]>
                {
                    [(int)HeroId.HuaRong] = new[]
                    {
                        WeaponForgeRules.Encode(4, WeaponSoulKind.DmgPct),   // +24% 伤
                        WeaponForgeRules.Encode(4, WeaponSoulKind.UltHaste), // -20% 绝技冷却
                    },
                },
            };

            var mBare = new Match(ch, 4242u, bareLoadout);
            var mSoul = new Match(ch, 4242u, soulLoadout);
            PlaceHuaRong(mBare.Player);
            PlaceHuaRong(mSoul.Player);

            var hBare = mBare.Player.Heroes[0];
            var hSoul = mSoul.Player.Heroes[0];
            Assert.Less(mSoul.Player.UltMax(hSoul), mBare.Player.UltMax(hBare) * 0.88f, "天罡疾蓄词条应显著缩短好汉大招冷却");

            // 花荣全图射程直接远程射中出兵口外重甲兵，校验天罡破军 +16%（受控加区）真实提升战中普攻伤害
            var eBare = mBare.SpawnOn(mBare.Player, EnemyKind.Jia, Tuning.SpawnCover + 1.2f);
            var eSoul = mSoul.SpawnOn(mSoul.Player, EnemyKind.Jia, Tuning.SpawnCover + 1.2f);
            float hpBefore = eBare.Hp;
            for (int i = 0; i < 40 && eBare.Hp == hpBefore; i++) mBare.Player.Tick(0.1f);
            for (int i = 0; i < 40 && eSoul.Hp == hpBefore; i++) mSoul.Player.Tick(0.1f);
            float dmgBare = hpBefore - eBare.Hp;
            float dmgSoul = hpBefore - eSoul.Hp;
            Assert.Greater(dmgBare, 0f, "基线花荣应命中敌军");
            Assert.Greater(dmgSoul, dmgBare * 1.08f, "天罡破军词条应真实提升战中普攻伤害");
        }

        [Test]
        public void Coop50Waves_SharedHeartsAndCrossWallGiftWork()
        {
            var team = new List<HeroId> { HeroId.WuSong, HeroId.LinChong, HeroId.LuZhiShen, HeroId.HuaRong, HeroId.SongJiang };
            var ch = ChapterDef.Coop(team, "好友·及时雨", HeroId.SongJiang, 5, 9999u);
            Assert.IsTrue(ch.IsCoop);
            Assert.AreEqual(CoopRules.MaxWaves, ch.MaxWaves);

            var m = new Match(ch, 9999u, new Loadout());
            Assert.AreEqual(CoopRules.SharedHearts, m.Player.MaxHp, "结义共守应启用 6 心共享防线");
            Assert.AreEqual(CoopRules.SharedHearts, m.Rival.MaxHp);

            // 结义共守绝不向友军跨墙派怪
            Assert.IsFalse(m.Player.TrySendPressure(EnemyKind.Jia, new V2(2, 2), "test", true), "共守模式不可向友军跨墙偷袭");

            // 放置「武」孤字，触发跨墙传饼，验证扣 12 饼、义兄+18饼、双方 5s 狂速、山寨回赠 N-1「松」2 级金字
            Array.Clear(m.Player.Camp, 0, m.Player.Camp.Length);
            for (int r = 0; r < Board.Rows; r++)
                for (int c = 0; c < Board.Cols; c++)
                    if (m.Player.Board.Cells[c, r] == Cell.Grass) m.Player.Board.Cells[c, r] = Cell.Tile;
            bool put = false;
            for (int r = 0; r < Board.Rows && !put; r++)
                for (int c = 0; c < Board.Cols && !put; c++)
                    if (m.Player.Board.Placeable(c, r))
                    {
                        m.Player.Board.Pieces[c, r] = Piece.Hero('武', 1);
                        put = true;
                    }
            m.Player.RecomputeHeroes();
            m.Player.Buns = 50;
            int allyBefore = m.Rival.Buns;
            m.Events.Clear();

            Assert.IsTrue(m.Player.SendCoopBuns(), "炊饼与空槽充足时应可跨墙赠饼");
            Assert.AreEqual(50 - CoopRules.GiftCostBuns, m.Player.Buns);
            Assert.AreEqual(allyBefore + CoopRules.GiftAllyBuns, m.Rival.Buns);
            Assert.GreaterOrEqual(m.Player.HasteAllT, CoopRules.GiftHasteSec - 0.1f);
            Assert.GreaterOrEqual(m.Rival.HasteAllT, CoopRules.GiftHasteSec - 0.1f);
            Assert.IsNotNull(m.Player.Camp[0]);
            Assert.AreEqual(PieceType.HeroChar, m.Player.Camp[0].Type);
            Assert.AreEqual('松', m.Player.Camp[0].Char, "义兄应精准回赠听牌金字「松」");
            Assert.AreEqual(2, m.Player.Camp[0].Level);
            Assert.IsTrue(m.Events.Exists(e => e.Type == Ev.CoopGift), "应发射 Ev.CoopGift 事件");

            // 共享血量同步校验：若义兄漏怪掉 1 血，Step 后我方同步扣 1 血
            m.Rival.Hp = CoopRules.SharedHearts - 1;
            m.Step(0.05f);
            Assert.AreEqual(CoopRules.SharedHearts - 1, m.Player.Hp, "结义共守上下双赛道应实时共享防线血量");
        }

        [Test]
        public void InfernoEndless_Applies145HpAndDoubleOpeningRivalDecrees()
        {
            var team = new List<HeroId> { HeroId.WuSong, HeroId.LinChong, HeroId.LuZhiShen, HeroId.HuaRong, HeroId.SongJiang };
            var normal = ChapterDef.Endless(1, team, 123u, false, false);
            var inferno = ChapterDef.Endless(1, team, 123u, true, true);
            Assert.IsTrue(inferno.Inferno);
            Assert.Greater(inferno.FoeHp, normal.FoeHp * 1.40f, "炼狱天罡敌血倍率应达到 1.45×");

            var m = new Match(inferno, 123u, new Loadout());
            float t = 0f;
            while (m.Wave < 1 && t < 30f) { m.Step(0.1f); t += 0.1f; }
            Assert.AreEqual(1, m.Wave);
            Assert.GreaterOrEqual(m.RivalDecrees.Count, 2, "炼狱天罡第 1 波开局即应叠加至少 2 道朝廷反制敕令");
        }

        static void PlaceHuaRong(Side s)
        {
            for (int r = 0; r < Board.Rows; r++)
                for (int c = 0; c < Board.Cols; c++)
                    if (s.Board.Cells[c, r] == Cell.Grass) s.Board.Cells[c, r] = Cell.Tile;
            for (int r = 0; r < Board.Rows; r++)
                for (int c = 0; c + 2 <= Board.Cols; c++)
                    if (s.Board.Placeable(c, r) && s.Board.Placeable(c + 1, r))
                    {
                        s.Board.Pieces[c, r] = Piece.Hero('花', 2);
                        s.Board.Pieces[c + 1, r] = Piece.Hero('荣', 2);
                        s.RecomputeHeroes();
                        return;
                    }
            Assert.Fail("未能放置花荣");
        }
    }
}
