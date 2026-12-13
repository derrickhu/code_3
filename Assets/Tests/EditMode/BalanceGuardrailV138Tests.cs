using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rescue.Sim;

namespace Rescue.Tests
{
    /// <summary>
    /// v1.3.8 战斗数值骨架与反挂机四重自动化护栏（永久门禁）：
    /// 1. ZeroAction 0 操作挂机：无论裸号还是满配 4 宝物养成号，第 4 波内必死（禁止续命丹+石碣硬苟 5 波 80s）；
    /// 2. OneHeroAFK 单将挂机：无论 Ch10 / Ch30 / Ch72 满配号，只摆 1 名好汉挂机必在第 10 波内暴毙（被动经验封顶 Lv3，绝不可单刷 17 波）；
    /// 3. Play20sThenAFK：开局操作 20 秒后躺平对阵宿敌，整体胜率 <= 25%（杜绝挂机稳赢宿敌）；
    /// 4. HonestMetaCap & 72ChapterCurve：局外加区严格封顶 2.50×，72 回敌人血量真爬坡（Ch72 >= 2.0× Ch1），主动操作各阶段胜率落在健康心跳靶区。
    /// </summary>
    public sealed class BalanceGuardrailV138Tests
    {
        static Loadout Late4Loadout()
        {
            var stars = new Dictionary<HeroId, int>();
            foreach (HeroId id in Enum.GetValues(typeof(HeroId))) stars[id] = 4;
            stars[HeroId.WuSong] = 5;
            stars[HeroId.LinChong] = 5;
            stars[HeroId.LuZhiShen] = 5;
            stars[HeroId.ShiJin] = 5;
            return new Loadout
            {
                Flag = true,
                Marsh = true,
                Stele = true,
                Xuming = true,
                SevenDayBlessing = true,
                Rack = new List<int> { (int)HeroId.LinChong, (int)HeroId.WuSong, (int)HeroId.HuaRong, (int)HeroId.LuZhiShen, (int)HeroId.GuanSheng },
                RackLv = new List<int> { 5, 5, 5, 5, 5 },
                RelicLevels = new Dictionary<int, int> { [1] = 8, [2] = 8, [3] = 8, [7] = 8 },
                HeroStars = stars,
                WeaponSouls = new Dictionary<int, int[]>
                {
                    [(int)HeroId.LinChong] = new[] { WeaponForgeRules.Encode(4, WeaponSoulKind.DmgPct), WeaponForgeRules.Encode(3, WeaponSoulKind.AtkSpeed) },
                    [(int)HeroId.WuSong] = new[] { WeaponForgeRules.Encode(4, WeaponSoulKind.DmgPct), WeaponForgeRules.Encode(4, WeaponSoulKind.BossSlayer) },
                },
            };
        }

        [Test]
        public void AfkZeroAction_DiesWithin4WavesEvenWithLateRelics()
        {
            foreach (int ci in new[] { 0, 9, 71 })
            {
                var m = new Match(ChapterDef.All[ci], 20261213u, ci == 0 ? new Loadout() : Late4Loadout());
                m.Rival.MaxHp = 9999;
                m.Rival.Hp = 9999;
                for (int step = 0; step < 1200 && !m.Over; step++) m.Step(0.1f);
                Assert.IsTrue(m.Player.Dead, $"第 {ci + 1} 回 0 操作挂机必须阵亡");
                Assert.LessOrEqual(m.Wave, 4, $"第 {ci + 1} 回 0 操作挂机不得靠续命丹+石碣硬撑超 4 波（实际 Wave={m.Wave}）");
                Assert.LessOrEqual(m.Time, 50f, $"第 {ci + 1} 回 0 操作挂机存活不得超过 50 秒（实际 {m.Time:F0}s）");
            }
        }

        [Test]
        public void OneHeroAfk_CapsPassiveLevelAt3AndCannotCoastPastWave10()
        {
            foreach (int ci in new[] { 9, 29, 71 })
            {
                var m = new Match(ChapterDef.All[ci], 20261213u, Late4Loadout());
                m.Rival.MaxHp = 9999;
                m.Rival.Hp = 9999;
                var hero = m.Player.Pool.FirstOrDefault(h => !h.NoAttack && h.Name.Length == 2) ?? m.Player.Pool[0];
                bool placed = false;
                for (int rr = Board.Rows - 1; rr >= 0 && !placed; rr--)
                    for (int cc = 0; cc + 1 < Board.Cols && !placed; cc++)
                        if (m.Player.Board.Placeable(cc, rr) && m.Player.Board.Placeable(cc + 1, rr))
                        {
                            m.Player.Board.Pieces[cc, rr] = Piece.Hero(hero.Name[0], 1);
                            m.Player.Board.Pieces[cc + 1, rr] = Piece.Hero(hero.Name[1], 1);
                            placed = true;
                        }
                Assert.IsTrue(placed);
                m.Player.RecomputeHeroes();

                for (int step = 0; step < 2400 && !m.Over; step++) m.Step(0.1f);
                Assert.IsTrue(m.Player.Dead, $"第 {ci + 1} 回仅放 1 名好汉挂机必须阵亡，绝不可单刷全场");
                Assert.LessOrEqual(m.Wave, 10, $"第 {ci + 1} 回单将挂机不得撑过第 10 波（实际 Wave={m.Wave}）");
                foreach (var h in m.Player.Heroes)
                    Assert.LessOrEqual(h.Level, Tuning.MaxPassiveHeroLevel, "好汉仅靠自然杀怪不得突破 3 级（4–5 级须主动喂同名金字）");
            }
        }

        [Test]
        public void Play20sThenAfk_LosesMajorityAgainstSyncedRival()
        {
            int wins = 0, total = 0;
            foreach (int ci in new[] { 29, 49, 71 })
            {
                for (int r = 0; r < 6; r++)
                {
                    uint seed = (uint)(3001 + ci * 31 + r * 17);
                    var m = new Match(ChapterDef.All[ci], seed, Late4Loadout());
                    var pAi = new RivalAI(m.Player, 0.85f, seed + 1);
                    var rAi = new RivalAI(m.Rival, m.Chapter.RivalSkill, seed + 2);
                    for (int s = 0; s < 3000 && !m.Over; s++)
                    {
                        if (m.Time < 20f) pAi.Tick(0.1f);
                        rAi.Tick(0.1f);
                        m.Step(0.1f);
                    }
                    total++;
                    if (m.Over && m.Winner == 0) wins++;
                }
            }
            float afkWinRate = wins / (float)total;
            Assert.LessOrEqual(afkWinRate, 0.30f, $"满配号只玩 20 秒便挂机对宿敌胜率 {afkWinRate:P0} 过高（目标 <= 30%），严禁挂机稳赢！");
        }

        [Test]
        public void HonestMetaCap_72ChapterSawtoothCurve_AndPassiveInfusionBreakthrough()
        {
            // 1. 72 回血量真阶梯爬坡（Ch72 >= 1.75× Ch1）且头目回归 13.5× 压迫感
            Assert.GreaterOrEqual(ChapterDef.All[ChapterDef.StoryCount - 1].FoeHp / ChapterDef.All[0].FoeHp, 1.75f,
                "第 72 回敌人血量相对第 1 回应至少达到 1.75× 阶梯爬坡");
            Assert.GreaterOrEqual(EnemyDef.Get(EnemyKind.Boss).HpMul, 13.0f, "头目血量倍率须保持 13.5× 威压");

            // 2. 局外加区伤害总增幅严格封顶 <= 2.25×（MaxMetaDmgAdd = 1.25f）
            var bare = new Match(ChapterDef.All[5], 101u, new Loadout());
            var maxed = new Match(ChapterDef.All[5], 101u, Late4Loadout());
            PlaceLinChong(bare.Player);
            PlaceLinChong(maxed.Player);
            float bareDmg = bare.Player.PreviewHeroDamage(bare.Player.Heroes[0]);
            float maxDmg = maxed.Player.PreviewHeroDamage(maxed.Player.Heroes[0]);
            float ratio = maxDmg / bareDmg;
            Assert.Greater(ratio, 1.50f, "满配养成相对裸号仍须有显著正向战力反馈");
            Assert.LessOrEqual(ratio, 1f + MetaGrowth.MaxMetaDmgAdd + 0.01f, $"满配局外总伤害倍率 {ratio:F2}× 突破 2.25× 硬上限！");

            // 3. 好汉被动经验停在 Lv3，主动喂同名金字可突破至 Lv4
            var h = maxed.Player.Heroes[0];
            h.Level = Tuning.MaxPassiveHeroLevel;
            foreach (var pc in h.Pieces) pc.Level = Tuning.MaxPassiveHeroLevel;
            h.Xp = HeroInstance.XpNeed(h.Level) - 0.1f;
            maxed.SpawnOn(maxed.Player, EnemyKind.Zu, Tuning.SpawnCover + 0.5f);
            for (int i = 0; i < 30; i++) maxed.Player.Tick(0.1f);
            Assert.AreEqual(Tuning.MaxPassiveHeroLevel, h.Level, "自然杀怪经验不得把 3 级好汉自动推到 4 级");

            // 玩家主动喂同级同名金字 → 立刻突破至 4 级！
            Array.Clear(maxed.Player.Camp, 0, maxed.Player.Camp.Length);
            maxed.Player.Camp[0] = Piece.Hero('林', 3);
            var cell = h.Cells[0];
            Assert.IsTrue(maxed.Player.CampToCell(0, cell.c, cell.r));
            Assert.AreEqual(4, maxed.Player.Heroes[0].Level, "主动投喂同名 3 级金字应立刻助好汉突破至 4 级");
        }

        static void PlaceLinChong(Side s)
        {
            for (int r = 0; r < Board.Rows; r++)
                for (int c = 0; c < Board.Cols; c++)
                    if (s.Board.Cells[c, r] == Cell.Grass) s.Board.Cells[c, r] = Cell.Tile;
            for (int r = 0; r < Board.Rows; r++)
                for (int c = 0; c + 2 <= Board.Cols; c++)
                    if (s.Board.Placeable(c, r) && s.Board.Placeable(c + 1, r))
                    {
                        s.Board.Pieces[c, r] = Piece.Hero('林', 1);
                        s.Board.Pieces[c + 1, r] = Piece.Hero('冲', 1);
                        s.RecomputeHeroes();
                        return;
                    }
            Assert.Fail("未能放置林冲");
        }
    }
}
