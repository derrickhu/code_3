using System.Collections.Generic;
using NUnit.Framework;
using Rescue.Sim;

namespace Rescue.Tests
{
    public class SimTests
    {
        static Match NewMatch(int chapter = 0) => new Match(ChapterDef.All[chapter], 42);
        static Match PoolMatch(params HeroId[] pool) => new Match(ChapterDef.All[0].WithPool(pool), 42);

        static ChapterDef Named(string name)
        {
            foreach (var ch in ChapterDef.All) if (ch.Name == name) return ch;
            Assert.Fail("没有这一回：" + name);
            return null;
        }

        static void Clear(Side s)
        {
            for (int c = 0; c < Board.Cols; c++)
                for (int r = 0; r < Board.Rows; r++)
                    s.Board.Pieces[c, r] = null;
            for (int i = 0; i < s.Camp.Length; i++) s.Camp[i] = null;
        }

        static void OpenAll(Side s)
        {
            for (int c = 0; c < Board.Cols; c++)
                for (int r = 0; r < Board.Rows; r++)
                {
                    if (s.Board.Cells[c, r] == Cell.Grass) s.Board.Cells[c, r] = Cell.Tile;
                    else if (s.Board.Cells[c, r] == Cell.Marsh) s.Board.Cells[c, r] = Cell.Water;
                }
        }

        static CellPos FindRun(Side s, int len, CellPos dir)
        {
            OpenAll(s);
            for (int c = 0; c < Board.Cols; c++)
                for (int r = 0; r < Board.Rows; r++)
                {
                    bool ok = true;
                    for (int i = 0; i < len && ok; i++)
                    {
                        int nc = c + dir.c * i, nr = r + dir.r * i;
                        ok = s.Board.Placeable(nc, nr) && s.Board.Pieces[nc, nr] == null;
                    }
                    if (ok) return new CellPos(c, r);
                }
            Assert.Fail("地图上找不到连续 " + len + " 格可放位置");
            return default;
        }

        [Test]
        public void AllChapterMapsHaveContinuousPath()
        {
            foreach (var ch in ChapterDef.All)
            {
                var b = new Board(ch.Map);
                Assert.Greater(b.Path.Count, 10, ch.Name);
                Assert.AreEqual(b.Goal, b.Path[b.Path.Count - 1], ch.Name);
                int start = b.PlaceableCount, potential = 0;
                for (int c = 0; c < Board.Cols; c++)
                    for (int r = 0; r < Board.Rows; r++)
                        if (b.Cells[c, r] != Cell.Path && b.Cells[c, r] != Cell.Rock) potential++;
                Assert.That(start, Is.InRange(5, ch.Index == 0 ? 10 : 8), ch.Name + " 开局白地应是一小块");
                Assert.GreaterOrEqual(potential, 16, ch.Name + " 能开荒的地太少");
                Assert.IsTrue(b.AnyDiggable(), ch.Name);
            }
        }

        [Test]
        public void MapsHaveNoDeadCells()
        {
            var gong = UnitDef.Get(UnitKind.Gong).Range;
            foreach (var key in ChapterDef.Maps.Keys)
            {
                var b = new Board(ChapterDef.Maps[key]);
                bool pair = false;
                for (int c = 0; c < Board.Cols; c++)
                    for (int r = 0; r < Board.Rows; r++)
                    {
                        var cell = b.Cells[c, r];
                        if (cell == Cell.Path || cell == Cell.Rock) continue;
                        var at = new CellPos(c, r).Center;
                        int melee = 0, bow = 0;
                        for (int i = 1; i < b.Path.Count; i++)
                        {
                            float d = V2.Dist(at, b.Path[i].Center);
                            if (d <= 1.5f) melee++;
                            if (d <= gong) bow++;
                        }
                        Assert.Greater(melee, 0, $"{key} ({c},{r}) 放刀打不到路");
                        Assert.GreaterOrEqual(bow, 3, $"{key} ({c},{r}) 放弓也只够得着一两格路");
                        if (b.Open(c, r) && (b.Open(c + 1, r) || b.Open(c, r - 1))) pair = true;
                    }
                Assert.IsTrue(pair, key + " 开局白地至少要能并排摆下两字好汉");
            }
        }

        [Test]
        public void SameKindSameLevelMerges_OtherwiseSwaps()
        {
            var s = NewMatch().Player;
            Clear(s);
            var at = FindRun(s, 2, new CellPos(1, 0));
            s.Board.Pieces[at.c, at.r] = Piece.Unit(UnitKind.Dao);
            s.Camp[0] = Piece.Unit(UnitKind.Dao);
            Assert.IsTrue(s.CampToCell(0, at.c, at.r));
            Assert.AreEqual(2, s.Board.Pieces[at.c, at.r].Level);
            Assert.IsNull(s.Camp[0]);

            s.Camp[1] = Piece.Unit(UnitKind.Gong);
            Assert.IsTrue(s.CampToCell(1, at.c, at.r));
            Assert.AreEqual(UnitKind.Gong, s.Board.Pieces[at.c, at.r].Kind);
            Assert.AreEqual(UnitKind.Dao, s.Camp[1].Kind);
        }

        [Test]
        public void LevelGrowthFavorsAttackSpeedAndWavesOutpaceBoss()
        {
            var dao = UnitDef.Get(UnitKind.Dao);
            Assert.AreEqual(3.15f * (float)Tuning.LevelMul, dao.DamageAt(2), 0.02f);
            float speedUp = dao.CooldownAt(1) / dao.CooldownAt(5);
            Assert.Greater(speedUp, 1.7f, "五级攻速要比一级快出一截");
            Assert.Less(speedUp, 1.85f);

            var hero = HeroDef.Get(HeroId.LinChong);
            Assert.Less(hero.CooldownAt(5), hero.CooldownAt(1) * 0.6f, "好汉升级也要加快出手");
            Assert.Greater(hero.DamageAt(5), hero.DamageAt(1) * 10f);

            Assert.Less(Tuning.WaveHp(3) / Tuning.WaveHp(1), 1.6f, "前三波别一下子变厚");
            Assert.Greater(Tuning.WaveHp(8) / Tuning.WaveHp(1), 3.4f, "头目那一波的小兵要比开局厚一截");
            float boss = EnemyDef.Get(EnemyKind.Boss).HpMul;
            float elite = EnemyDef.Get(EnemyKind.Bu).HpMul;
            Assert.Greater(boss, elite, "头目要比捕快厚");
            Assert.Less(boss, elite * 2.2f, "头目不要再厚过同波捕快一倍多");

            Assert.AreEqual(1f, ChapterDef.All[0].FoeHp, 0.001f);
            Assert.AreEqual(1f, ChapterDef.All[0].RivalFoeHp, 0.001f);
            Assert.AreEqual(1f, ChapterDef.All[5].RivalFoeHp, 0.001f);
            Assert.Greater(ChapterDef.All[ChapterDef.StoryCount - 1].FoeHp, ChapterDef.All[0].FoeHp);
        }

        [Test]
        public void MaxLevelDoesNotMerge()
        {
            Assert.IsFalse(Side.CanMerge(Piece.Unit(UnitKind.Qi, UnitDef.MaxLevel), Piece.Unit(UnitKind.Qi, UnitDef.MaxLevel)));
            Assert.IsTrue(Side.CanMerge(Piece.Hero('武', 1), Piece.Hero('武', 1)));
            Assert.IsFalse(Side.CanMerge(Piece.Hero('武', UnitDef.MaxLevel), Piece.Hero('武', UnitDef.MaxLevel)));
            Assert.IsFalse(Side.CanMerge(Piece.Hero('武'), Piece.Hero('松')));
            Assert.IsFalse(Side.CanMerge(Piece.Shovel(), Piece.Shovel()));
        }

        [Test]
        public void HeroFormsOnlyInReadingOrder()
        {
            var s = PoolMatch(HeroId.WuSong).Player;
            Clear(s);
            var at = FindRun(s, 2, new CellPos(1, 0));
            s.Board.Pieces[at.c, at.r] = Piece.Hero('松');
            s.Board.Pieces[at.c + 1, at.r] = Piece.Hero('武');
            s.RecomputeHeroes();
            Assert.AreEqual(0, s.Heroes.Count, "松武 不应成名");

            s.CellToCell(at.c, at.r, at.c + 1, at.r);
            Assert.AreEqual(1, s.Heroes.Count);
            Assert.AreEqual(HeroId.WuSong, s.Heroes[0].Def.Id);
        }

        [Test]
        public void VerticalNameReadsTopToBottom()
        {
            var s = new Match(Named("清风寨").WithPool(HeroId.HuaRong), 42).Player;
            Clear(s);
            var at = FindRun(s, 2, new CellPos(0, -1));
            s.Board.Pieces[at.c, at.r] = Piece.Hero('花');
            s.Board.Pieces[at.c, at.r - 1] = Piece.Hero('荣');
            s.RecomputeHeroes();
            Assert.AreEqual(1, s.Heroes.Count);
            Assert.AreEqual(HeroId.HuaRong, s.Heroes[0].Def.Id);
        }

        [Test]
        public void MirroredSideReadsInScreenOrder()
        {
            var s = PoolMatch(HeroId.HuaRong).Rival;
            Clear(s);
            var at = FindRun(s, 2, new CellPos(-1, 0));
            s.Board.Pieces[at.c, at.r] = Piece.Hero('花');
            s.Board.Pieces[at.c - 1, at.r] = Piece.Hero('荣');
            s.RecomputeHeroes();
            Assert.AreEqual(1, s.Heroes.Count);
        }

        [Test]
        public void SharedSurnameServesOnlyOneHero()
        {
            var s = PoolMatch(HeroId.ZhangShun, HeroId.ZhangHeng).Player;
            Clear(s);
            var at = FindRun(s, 3, new CellPos(1, 0));
            s.Board.Pieces[at.c + 1, at.r] = Piece.Hero('张');
            s.Board.Pieces[at.c + 2, at.r] = Piece.Hero('顺');
            s.RecomputeHeroes();
            Assert.AreEqual(HeroId.ZhangShun, s.Heroes[0].Def.Id);

            s.Board.Pieces[at.c, at.r] = Piece.Hero('横');
            s.Board.Pieces[at.c + 2, at.r] = Piece.Hero('横');
            s.RecomputeHeroes();
            Assert.AreEqual(1, s.Heroes.Count);
            Assert.AreEqual(HeroId.ZhangHeng, s.Heroes[0].Def.Id, "张字换了下家");
        }

        [Test]
        public void ThreeCharNameForms()
        {
            var s = PoolMatch(HeroId.RuanXiaoQi).Player;
            Clear(s);
            var at = FindRun(s, 3, new CellPos(1, 0));
            s.Board.Pieces[at.c, at.r] = Piece.Hero('阮');
            s.Board.Pieces[at.c + 1, at.r] = Piece.Hero('小');
            s.Board.Pieces[at.c + 2, at.r] = Piece.Hero('七');
            s.RecomputeHeroes();
            Assert.AreEqual(1, s.Heroes.Count);
            Assert.AreEqual(HeroId.RuanXiaoQi, s.Heroes[0].Def.Id);
            Assert.AreEqual(3, s.Heroes[0].Cells.Length);
        }

        [Test]
        public void HeroCharMergeAndInfuseUpgradesHero()
        {
            var s = PoolMatch(HeroId.WuSong).Player;
            Clear(s);
            var at = FindRun(s, 2, new CellPos(1, 0));
            var wu = Piece.Hero('武', 2);
            var song = Piece.Hero('松', 1);
            s.Board.Pieces[at.c, at.r] = wu;
            s.Board.Pieces[at.c + 1, at.r] = song;
            s.RecomputeHeroes();
            Assert.AreEqual(1, s.Heroes[0].Level, "初始成名等级取名讳各字最低阶");

            var fresh = Piece.Hero('松', 1);
            s.Camp[0] = fresh;
            Assert.IsTrue(s.CanInfuseHero(fresh, at.c + 1, at.r));
            Assert.IsTrue(s.CampToCell(0, at.c + 1, at.r), "重复好汉字拖到同名在场好汉格上应触发灌注升阶");
            Assert.IsNull(s.Camp[0], "灌注消耗山寨中的重复字");
            Assert.AreEqual(2, s.Heroes[0].Level, "灌注后整名好汉直升二级");
            Assert.AreEqual(2, wu.Level);
            Assert.AreEqual(2, song.Level);
        }

        [Test]
        public void RecruitFillsEmptySlotsAndCostRises()
        {
            var s = NewMatch().Player;
            int buns = s.Buns, cost = s.RecruitCost;
            Assert.IsTrue(s.Recruit());
            Assert.AreEqual(0, s.EmptyCampSlots);
            Assert.AreEqual(buns - cost, s.Buns);
            Assert.AreEqual(cost + Tuning.CostStep, s.RecruitCost);
            Assert.IsFalse(s.Recruit(), "对手只补空位，山寨满了不再聚义");
        }

        [Test]
        public void RefreshCampReplacesEveryPiece()
        {
            var s = NewMatch().Player;
            s.Buns = 1000;
            var old = new int[s.Camp.Length];
            for (int i = 0; i < s.Camp.Length; i++)
            {
                s.Camp[i] = i == 0 ? Piece.Shovel() : Piece.Hero((char)('甲' + i));
                old[i] = s.Camp[i].Id;
            }
            int stock = s.ShovelStock;
            int cost = s.RecruitCost;
            Assert.IsTrue(s.RefreshCamp());
            Assert.AreEqual(1000 - cost, s.Buns);
            Assert.AreEqual(cost + Tuning.CostStep, s.RecruitCost);
            Assert.AreEqual(stock + 1, s.ShovelStock, "整排换掉时，铲子退回库存，不和字一起丢掉");
            Assert.AreEqual(0, s.EmptyCampSlots);
            for (int i = 0; i < s.Camp.Length; i++)
                Assert.IsFalse(System.Array.IndexOf(old, s.Camp[i].Id) >= 0, "原来的字必须全部换掉");
        }

        [Test]
        public void GoldPityGuaranteesHeroChar()
        {
            var s = NewMatch().Player;
            s.Buns = 100000;
            int gold = 0;
            for (int i = 0; i < 12; i++)
            {
                for (int k = 0; k < s.Camp.Length; k++) s.Camp[k] = null;
                s.Recruit();
                foreach (var p in s.Camp) if (p.Type == PieceType.HeroChar) gold++;
            }
            Assert.GreaterOrEqual(gold, 12 * 5 / (Tuning.GoldPity + 1));
        }

        [Test]
        public void ShovelDigsGrassIntoTile()
        {
            var s = NewMatch().Player;
            Clear(s);
            CellPos near = default, tile = default;
            for (int c = 0; c < Board.Cols; c++)
                for (int r = 0; r < Board.Rows; r++)
                {
                    if (s.Board.Cells[c, r] == Cell.Grass) near = new CellPos(c, r);
                    if (s.Board.Cells[c, r] == Cell.Tile) tile = new CellPos(c, r);
                }
            Assert.IsFalse(s.Board.Placeable(near.c, near.r), "草地开荒前不能摆");
            s.Camp[1] = Piece.Unit(UnitKind.Dao);
            Assert.IsFalse(s.CampToCell(1, near.c, near.r));

            s.Camp[0] = Piece.Shovel();
            Assert.IsFalse(s.CampToCell(0, s.Board.Spawn.c, s.Board.Spawn.r), "路不能挖");
            Assert.IsFalse(s.CampToCell(0, tile.c, tile.r), "白地不用再挖");
            int before = s.Board.PlaceableCount;
            Assert.IsTrue(s.CampToCell(0, near.c, near.r));
            Assert.IsNull(s.Camp[0]);
            Assert.AreEqual(Cell.Tile, s.Board.Cells[near.c, near.r]);
            Assert.AreEqual(before + 1, s.Board.PlaceableCount);
        }

        [Test]
        public void AdShovelsOverflowIntoStock()
        {
            var s = NewMatch().Player;
            Clear(s);
            for (int i = 1; i < s.Camp.Length; i++) s.Camp[i] = Piece.Unit(UnitKind.Dao);
            s.GrantShovels(Tuning.AdShovels);
            Assert.AreEqual(PieceType.Shovel, s.Camp[0].Type);
            Assert.AreEqual(Tuning.AdShovels - 1, s.ShovelStock);
            s.DismissCamp(1);
            Assert.AreEqual(PieceType.Shovel, s.Camp[1].Type, "空出来的位置自动补铲子");
            Assert.AreEqual(Tuning.AdShovels - 2, s.ShovelStock);
        }

        [Test]
        public void HeroGainsXpAndLevelsUpAllChars()
        {
            var m = PoolMatch(HeroId.WuSong);
            var s = m.Player;
            Clear(s);
            var at = FindRun(s, 2, new CellPos(1, 0));
            s.Board.Pieces[at.c, at.r] = Piece.Hero('武');
            s.Board.Pieces[at.c + 1, at.r] = Piece.Hero('松');
            s.RecomputeHeroes();
            var h = s.Heroes[0];
            h.UltCd = 999;
            h.Xp = HeroInstance.XpNeed(1) - 0.1f;
            m.SpawnOn(s, EnemyKind.Zu, Tuning.SpawnCover);
            s.Enemies[0].Pos = h.Pos;
            s.Enemies[0].StunT = 999;
            for (int i = 0; i < 30 && h.Level == 1; i++) m.Step(0.05f);
            Assert.AreEqual(2, h.Level);
            Assert.AreEqual(2, s.Board.Pieces[at.c, at.r].Level);
            Assert.AreEqual(2, s.Board.Pieces[at.c + 1, at.r].Level);
        }

        [Test]
        public void RescueStaysHiddenUntilEnemyNearsSongJiangAlongThePath()
        {
            var m = new Match(Named("柴进庄"), 7);
            var s = m.Player;
            m.SpawnOn(s, EnemyKind.Zu, Tuning.SpawnCover + 0.3f);
            Assert.IsFalse(s.AtTheGate, "刚走出草堆，还要绕到路尽头，不该亮救");
            s.Enemies[0].Progress = s.Board.PathLength - 1.2f;
            s.Enemies[0].Pos = s.Board.PosAt(s.Enemies[0].Progress);
            Assert.IsTrue(s.AtTheGate, "沿路快到宋江跟前才该亮救");
        }

        [Test]
        public void RescuePushesEnemiesBackToTheFront()
        {
            var m = NewMatch();
            var s = m.Player;
            for (int i = 0; i < 4; i++) m.SpawnOn(s, EnemyKind.Zu, s.Board.PathLength - 0.5f);
            m.SpawnOn(s, EnemyKind.Boss, s.Board.PathLength - 1f);
            var boss = s.Enemies[s.Enemies.Count - 1];
            float bossHp = boss.Hp;
            Assert.IsTrue(s.AtTheGate);
            Assert.IsTrue(s.Rescue());
            Assert.IsFalse(s.Rescue(), "一局只能请一次");
            Assert.AreEqual(bossHp, boss.Hp, "推回去不掉血");
            foreach (var e in s.Enemies)
            {
                Assert.IsFalse(e.Dead);
                Assert.Less(e.Progress, Tuning.SpawnCover + 2f, "应推到路口");
            }
            int hp = s.Hp;
            m.Step(0.4f);
            Assert.AreEqual(hp, s.Hp, "推回路口之后一时漏不到宋江");
        }

        [Test]
        public void BaoziMovesOneHeartEitherWay()
        {
            var s = new Match(ChapterDef.All[0], 42, new Loadout { Baozi = 1 }).Player;
            s.Hp = 2;
            Assert.IsTrue(s.UseBaozi());
            Assert.That(s.Hp == 3 || s.Hp == 1, "包子只会回或掉一颗心");
            Assert.IsFalse(s.UseBaozi());
        }

        [Test]
        public void XumingAddsHeartsOnlyForThePlayer()
        {
            var m = new Match(ChapterDef.All[0], 42, new Loadout { Xuming = true });
            Assert.AreEqual(Tuning.MaxHp + Tuning.XumingHearts, m.Player.Hp);
            Assert.AreEqual(11, m.Player.MaxHearts);
            Assert.AreEqual(Tuning.MaxHp, m.Rival.Hp);
        }

        [Test]
        public void GruntLeakRemovesOneHeartAndPaysBuns()
        {
            var m = NewMatch();
            var s = m.Player;
            Assert.AreEqual(3, s.Hp);
            int buns = s.Buns;
            m.SpawnOn(s, EnemyKind.Zu, s.Board.PathLength - 0.01f);
            m.Step(0.05f);
            Assert.AreEqual(2, s.Hp);
            Assert.AreEqual(buns + Tuning.RainBuns, s.Buns);
            Assert.AreEqual(1, s.Rains);
        }

        [Test]
        public void XumingSurvivesTenGruntLeaks()
        {
            var m = new Match(ChapterDef.All[0], 7, new Loadout { Xuming = true });
            var s = m.Player;
            for (int i = 0; i < 10; i++) m.SpawnOn(s, EnemyKind.Zu, s.Board.PathLength - 0.01f);
            m.Step(0.05f);
            Assert.AreEqual(1, s.Hp, "十一颗心吃满十个卒还剩一颗");
            Assert.IsFalse(s.Dead);
        }

        [Test]
        public void LosingAHeartTriggersTimelyRain()
        {
            var m = NewMatch();
            var s = m.Player;
            int buns = s.Buns;
            for (int i = 0; i < 2; i++) m.SpawnOn(s, EnemyKind.Zu, s.Board.PathLength - 0.01f);
            m.Step(0.05f);
            Assert.AreEqual(1, s.Hp);
            Assert.AreEqual(2, s.Rains, "每掉一颗心发一次及时雨");
            Assert.AreEqual(buns + Tuning.RainBuns * 2, s.Buns);
        }

        [Test]
        public void NemesisDealsFiveTimesToBoss()
        {
            var ch = ChapterDef.All[0].WithPool(HeroId.HuaRong);
            ch.Boss = new BossDef { Name = ch.Boss.Name, Title = ch.Boss.Title, Skill = ch.Boss.Skill, Nemesis = HeroId.HuaRong };
            var m = new Match(ch, 42);
            var s = m.Player;
            Clear(s);
            m.SpawnOn(s, EnemyKind.Boss, 3f);
            var boss = s.Enemies[0];
            float hp = boss.Hp;
            var at = FindRun(s, 2, new CellPos(1, 0));
            s.Board.Pieces[at.c, at.r] = Piece.Hero('花');
            s.Board.Pieces[at.c + 1, at.r] = Piece.Hero('荣');
            s.RecomputeHeroes();
            s.Heroes[0].UltCd = 999;
            m.Step(0.02f);
            float expected = HeroDef.Get(HeroId.HuaRong).DamageAt(1) * Tuning.BossNemesisMul;
            Assert.AreEqual(hp - expected, boss.Hp, 0.01f);
        }

        [Test]
        public void AiVsAiMatchesEndInReasonableTime([Values(0, 1, 2, 30, 50, 71)] int chapter)
        {
            var m = new Match(ChapterDef.All[chapter], 7);
            var a = new RivalAI(m.Player, 0.8f, 11);
            var b = new RivalAI(m.Rival, 0.8f, 23);
            const float dt = 1f / 30f;
            while (!m.Over && m.Time < 20 * 60)
            {
                a.Tick(dt);
                b.Tick(dt);
                m.Step(dt);
                m.Events.Clear();
            }
            UnityEngine.Debug.Log($"[平衡] {m.Chapter.Name}: {m.Time / 60f:0.0} 分钟, 第 {m.Wave} 波, 胜者 {m.Winner}, " +
                $"好汉 {m.Player.FormedEver.Count}/{m.Rival.FormedEver.Count}, 聚义 {m.Player.Recruits}/{m.Rival.Recruits}, 及时雨 {m.Player.Rains}/{m.Rival.Rains}");
            Assert.IsTrue(m.Over, "20 分钟还没分出胜负");
            Assert.Greater(m.Time, 70f, "对局太短");
            Assert.Less(m.Time, 12 * 60f, "对局太长");
        }

        /// <summary>代打玩家打一局。ads 为真时：白地剩两格就看铲子广告，官兵压到家门口就看公孙胜作法。</summary>
        static bool PlayerWins(int chapter, float skill, bool ads, uint seed) =>
            PlayerWins(ChapterDef.All[chapter], skill, ads, seed, LadderRack(ChapterDef.All[chapter]));

        /// <summary>按难度阶梯配的兵器架：正常进度的玩家手里大概有这些。挑本回不出场的人的兵器，不吃原主加成。</summary>
        static Loadout LadderRack(ChapterDef ch) => Generic(ch, WeaponLadder.Expected(ch));

        static Loadout Rack(ChapterDef ch, int slots, int grade, int tier)
        {
            var list = new List<WeaponLadder.Slot>();
            for (int i = 0; i < slots; i++) list.Add(new WeaponLadder.Slot { Grade = grade, Tier = tier });
            return Generic(ch, list);
        }

        static Loadout Generic(ChapterDef ch, IList<WeaponLadder.Slot> slots)
        {
            var l = new Loadout { Rack = new List<int>(), RackLv = new List<int>() };
            foreach (var s in slots)
                foreach (var d in HeroDef.All)
                {
                    if (string.IsNullOrEmpty(d.Weapon) || d.Hidden || d.NoAttack || d.WGrade != s.Grade || System.Array.IndexOf(ch.Pool, d.Id) >= 0) continue;
                    if (Weapons.MoveOf(d) != WeaponMove.None || l.Rack.Contains((int)d.Id)) continue;
                    l.Rack.Add((int)d.Id);
                    l.RackLv.Add(s.Tier);
                    break;
                }
            Assert.AreEqual(slots.Count, l.Rack.Count, "同品级的兵器不够配");
            return l;
        }

        /// <summary>
        /// 强行在棋盘上拼出一位还没凑出的好汉（能出手的），摆不下就先开地。
        /// 代打 AI 很少凑名字，兵器平衡要靠这个把好汉逼出来才量得到。
        /// </summary>
        static bool ForceHero(Side s)
        {
            NameMatcher.ReadDirs(s.Mirrored, out var dh, out _);
            foreach (var d in s.Pool)
            {
                if (d.NoAttack || d.Hidden || s.FormedEver.Contains(d.Id)) continue;
                int len = d.Name.Length;
                for (int r = 0; r < Board.Rows; r++)
                    for (int c = 0; c < Board.Cols; c++)
                    {
                        bool fits = true;
                        for (int i = 0; i < len && fits; i++)
                        {
                            int cc = c + dh.c * i, rr = r + dh.r * i;
                            fits = Board.InBounds(cc, rr) && s.Board.Pieces[cc, rr] == null && !s.Board.Blocked(cc, rr) &&
                                   (s.Board.Open(cc, rr) || s.Board.Diggable(cc, rr));
                        }
                        if (!fits) continue;
                        for (int i = 0; i < len; i++)
                        {
                            int cc = c + dh.c * i, rr = r + dh.r * i;
                            if (s.Board.Diggable(cc, rr)) s.Board.Cells[cc, rr] = Cell.Tile;
                            s.Board.Pieces[cc, rr] = Piece.Hero(d.Name[i]);
                        }
                        s.RecomputeHeroes();
                        return true;
                    }
            }
            return false;
        }

        static bool PlayerWins(ChapterDef ch, float skill, bool ads, uint seed, Loadout items, bool bareRival = false, int forceHeroes = 0)
        {
            var m = new Match(ch, seed, items);
            if (bareRival) { m.Rival.Items.Rack?.Clear(); m.Rival.Items.RackLv?.Clear(); }
            int forced = 0;
            var player = new RivalAI(m.Player, skill, seed * 3);
            var rival = new RivalAI(m.Rival, ch.RivalSkill, seed * 5);
            bool shovelAd = false;
            const float dt = 1f / 20f;
            while (!m.Over && m.Time < 15 * 60)
            {
                player.Tick(dt);
                rival.Tick(dt);
                if (forced < forceHeroes && m.Time >= 40f * (forced + 1))
                {
                    forced++;
                    ForceHero(m.Player);
                    ForceHero(m.Rival);
                }
                var p = m.Player;
                if (ads)
                {
                    bool hasShovel = p.ShovelStock > 0;
                    foreach (var q in p.Camp) if (q != null && q.Type == PieceType.Shovel) hasShovel = true;
                    if (!shovelAd && !hasShovel && p.Board.AnyDiggable() && p.EmptyCells() <= 2) { shovelAd = true; p.GrantShovels(Tuning.AdShovels); }
                    if (p.AtTheGate && !p.RescueUsed) p.Rescue();
                }
                m.Step(dt);
                m.Events.Clear();
            }
            return m.Winner == 0;
        }

        static int WinsOf(int chapter, float skill, bool ads, int runs)
        {
            int wins = 0;
            for (uint s = 1001; s < 1001 + runs; s++) if (PlayerWins(chapter, skill, ads, s)) wins++;
            return wins;
        }

        [Test]
        public void FirstChapterIsFriendly()
        {
            const int runs = 24;
            int plain = WinsOf(0, 0.5f, false, runs), ads = WinsOf(0, 0.5f, true, runs);
            UnityEngine.Debug.Log($"[平衡] 第一回 普通玩家 不看广告 {plain}/{runs}，看广告 {ads}/{runs}");
            Assert.GreaterOrEqual(plain, runs * 4 / 10, "第一回不看广告也该赢一半上下");
            Assert.GreaterOrEqual(ads, runs * 6 / 10, "第一回看广告要明显好打");
        }

        [Test]
        public void MidChaptersNeedSkillOrAds([Values(14, 34)] int chapter)
        {
            const int runs = 48;
            int casual = WinsOf(chapter, 0.5f, false, runs);
            int expert = WinsOf(chapter, 1f, false, runs);
            int helped = WinsOf(chapter, 0.5f, true, runs);
            UnityEngine.Debug.Log($"[平衡] {ChapterDef.All[chapter].Name} 普通不看 {casual}/{runs}，高手不看 {expert}/{runs}，普通看广告 {helped}/{runs}");
            Assert.LessOrEqual(casual, runs / 2, "普通玩家不看广告不该轻松赢");
            Assert.Greater(expert, casual, "打得好要比打得差赢得多");
            Assert.GreaterOrEqual(helped, runs * 6 / 10, "看了铲子广告要相对轻松");
            Assert.GreaterOrEqual(helped - casual, runs / 5, "广告要明显拉开胜率");
        }

        [Test]
        public void FirstChapterPacing()
        {
            var fresh = new Match(ChapterDef.All[0], 1).Player;
            Assert.IsTrue(fresh.Recruit());
            Assert.AreEqual(10, fresh.Buns, "摆完第一轮还剩 10 个包子");
            Assert.IsFalse(fresh.CanRecruit);

            float second = 0, end = 0, foeLeak = 0, playerHp = 0;
            const int runs = 6;
            for (uint seed = 1; seed <= runs; seed++)
            {
                var m = new Match(ChapterDef.All[0], seed);
                var player = new RivalAI(m.Player, 0.6f, seed * 3);
                var rival = new RivalAI(m.Rival, ChapterDef.All[0].RivalSkill, seed * 5);
                float secondAt = 0;
                int leakWave = 0;
                while (!m.Over && m.Time < 20 * 60)
                {
                    player.Tick(1f / 30f);
                    rival.Tick(1f / 30f);
                    m.Step(1f / 30f);
                    m.Events.Clear();
                    if (secondAt == 0 && m.Player.Recruits >= 2) secondAt = m.Time;
                    if (leakWave == 0 && m.Rival.Hp < m.Rival.MaxHp) leakWave = m.Wave;
                }
                second += secondAt;
                end += m.Time;
                foeLeak += leakWave == 0 ? m.Wave : leakWave;
                playerHp += m.Player.Hp;
            }
            second /= runs; end /= runs; foeLeak /= runs; playerHp /= runs;
            UnityEngine.Debug.Log($"[平衡] 第一回 第二次征兵 {second:0}s, 对手首次掉心第 {foeLeak:0.0} 波, 对局 {end:0}s, 玩家剩血 {playerHp:0}");
            Assert.Less(second, 35f, "第一波打完就该接上第二次征兵");
            Assert.Less(foeLeak, 12f, "对手最迟要在头目波开始掉心");
            Assert.Less(end, 130f, "第一回限五波速战，90秒上下收官");
        }

        [Test]
        public void ShuihuLoreCoversAllChaptersAndTutorialDealsShiJin()
        {
            Assert.AreEqual(72, ChapterDef.StoryCount, "主线应扩充至72回");
            Assert.AreEqual(ChapterDef.StoryCount, ShuihuLore.All.Length, "72回水浒小课堂须逐回配齐");
            for (int i = 0; i < ChapterDef.StoryCount; i++)
            {
                var e = ShuihuLore.Of(i);
                Assert.IsNotNull(e, $"第{i + 1}回缺讲古");
                Assert.IsNotEmpty(e.Topic);
                Assert.IsNotEmpty(e.Verse);
                Assert.IsNotEmpty(e.Note);
                Assert.IsNotEmpty(e.Question);
                Assert.AreEqual(3, e.Options.Length);
                Assert.That(e.Answer, Is.InRange(0, 2));
                foreach (var opt in e.Options) Assert.IsNotEmpty(opt);
            }

            var m = new Match(ChapterDef.All[0], 7);
            m.Player.TutorialScript = true;
            Assert.IsTrue(m.Player.RefreshCamp());
            Assert.AreEqual('史', m.Player.Camp[0].Char);
            Assert.AreEqual('进', m.Player.Camp[1].Char);
            Assert.IsTrue(m.Player.CampToCell(0, 2, 3));
            Assert.IsTrue(m.Player.CampToCell(1, 3, 3));
            Assert.AreEqual(1, m.Player.Heroes.Count);
            Assert.AreEqual(HeroId.ShiJin, m.Player.Heroes[0].Def.Id);
        }

        [Test]
        public void EnemyInSpawnBrushCannotBeHit()
        {
            var m = NewMatch();
            var s = m.Player;
            Clear(s);
            var sp = s.Board.Spawn;
            Assert.IsTrue(s.Board.Placeable(sp.c + 1, sp.r - 1));
            s.Board.Pieces[sp.c + 1, sp.r - 1] = Piece.Unit(UnitKind.Gong);
            m.SpawnOn(s, EnemyKind.Zu, 0f);
            var e = s.Enemies[0];
            float hp = e.Hp;
            m.Step(0.05f);
            Assert.AreEqual(hp, e.Hp, 0.01f, "草堆里不该掉血");
            e.Progress = Tuning.SpawnCover;
            m.Step(0.05f);
            Assert.Less(e.Hp, hp, "走出草堆就该挨打");
        }

        [Test]
        public void RankStarsPromoteAndNeverLeaveMajor()
        {
            int tier = 0, stars = 0;
            RankRules.Apply(ref tier, ref stars, false, out bool up, out bool down);
            Assert.AreEqual(0, tier);
            Assert.AreEqual(0, stars, "喽啰·叁没有星，再败也没得掉");
            Assert.IsFalse(down);

            stars = 2;
            RankRules.Apply(ref tier, ref stars, false, out up, out down);
            Assert.AreEqual(1, stars, "最低阶输了也掉星");
            Assert.AreEqual(0, tier);
            Assert.IsFalse(down);

            stars = 0;
            for (int i = 0; i < 4; i++) RankRules.Apply(ref tier, ref stars, true, out up, out down);
            Assert.AreEqual(4, stars);
            Assert.IsFalse(up);
            RankRules.Apply(ref tier, ref stars, true, out up, out down);
            Assert.IsTrue(up, "第五颗星升一小阶");
            Assert.AreEqual(1, tier);
            Assert.AreEqual(0, stars);
            Assert.AreEqual("喽啰·贰", RankRules.Name(tier));

            RankRules.Apply(ref tier, ref stars, false, out up, out down);
            Assert.IsTrue(down, "没星再败降回上一小阶");
            Assert.AreEqual(0, tier);
            Assert.AreEqual(4, stars);

            for (int t = 0; t < RankRules.Top; t++)
                Assert.AreEqual(RankRules.MaxStars, RankRules.StarsAt(t), RankRules.Name(t) + " 应是五星");
            Assert.AreEqual(0, RankRules.StarsAt(RankRules.Top));

            tier = 4 * RankRules.SubPerMajor + 1;
            stars = 0;
            RankRules.Apply(ref tier, ref stars, false, out up, out down);
            Assert.IsTrue(down);
            Assert.AreEqual(4 * RankRules.SubPerMajor, tier);
            Assert.AreEqual(RankRules.MaxStars - 1, stars);

            stars = 0;
            RankRules.Apply(ref tier, ref stars, false, out up, out down);
            Assert.IsFalse(down, "大阶最低一小阶不再往下掉");
            Assert.AreEqual(4 * RankRules.SubPerMajor, tier);

            tier = RankRules.Top;
            stars = 40;
            RankRules.Apply(ref tier, ref stars, true, out up, out down);
            Assert.AreEqual(RankRules.Top, tier, "天魁星封顶");
            Assert.AreEqual(41, stars);
            RankRules.Apply(ref tier, ref stars, false, out up, out down);
            Assert.AreEqual(RankRules.Top, tier, "天魁星败了只掉星");
            Assert.AreEqual(40, stars);
            Assert.AreEqual("天魁星", RankRules.Name(tier));

            Assert.AreEqual(12, RankRules.Majors.Length);
            Assert.AreEqual(RankRules.Count, RankRules.Top + 1);
            for (int t = 0; t + 1 < RankRules.Count; t++)
                Assert.Greater(RankRules.Score(t + 1, 0), RankRules.Score(t, RankRules.StarsAt(t)), "升阶分必须高过满星");
            Assert.Greater(RankRules.Score(RankRules.Top, 285), RankRules.Score(RankRules.Top, 218), "天魁星星数必须拉开名次");
            Assert.Greater(RankRules.Score(RankRules.Top, 218), RankRules.Score(RankRules.Top, 188));
            Assert.Greater(RankRules.Score(RankRules.Top, 188), RankRules.Score(RankRules.Top, 110));
            Assert.Greater(RankRules.Score(RankRules.Top, 110), RankRules.Score(RankRules.Top, 94));
            Assert.AreEqual(0, RankRules.FromLegacy(0));
            Assert.AreEqual(10 * RankRules.SubPerMajor, RankRules.FromLegacy(6));
        }

        [Test]
        public void HundredEightHeroesHaveUniqueRanks()
        {
            var seen = new bool[109];
            int ranked = 0;
            foreach (var d in HeroDef.All)
            {
                Assert.IsFalse(string.IsNullOrEmpty(d.Name), d.Id.ToString());
                if (d.Rank <= 0) { Assert.IsTrue(d.Hidden, d.Name + " 没座次就该是隐藏好汉"); continue; }
                Assert.That(d.Rank, Is.InRange(1, 108), d.Name);
                Assert.IsFalse(seen[d.Rank], d.Name + " 座次重复");
                seen[d.Rank] = true;
                ranked++;
                Assert.IsFalse(string.IsNullOrEmpty(d.Bio), d.Name + " 缺生平");
                Assert.IsFalse(string.IsNullOrEmpty(d.Nick), d.Name + " 缺绰号");
                Assert.AreEqual(d.Rank > 36, d.Disha, d.Name);
            }
            Assert.AreEqual(108, ranked);
        }

        [Test]
        public void StoryJoinsEveryHeroExactlyOnce()
        {
            var joins = new int[HeroDef.All.Length];
            foreach (var ch in ChapterDef.All)
                foreach (var id in ch.Joins)
                {
                    joins[(int)id]++;
                    Assert.Contains(id, ch.Pool, $"{ch.Name}：入伙的 {HeroDef.Get(id).Name} 应在本回出场");
                }
            foreach (var d in HeroDef.All)
            {
                if (d.Rank > 0) Assert.AreEqual(1, joins[(int)d.Id], d.Name + " 入伙次数不对");
                else Assert.LessOrEqual(joins[(int)d.Id], 1, d.Name + " 隐藏好汉最多入伙一次");
            }
            Assert.AreEqual(ChapterDef.All[ChapterDef.StoryCount - 1].Name, "蓼儿洼", "剧情应以蓼儿洼收尾");
        }

        [Test]
        public void ChapterPoolsStaySmallAndNemesisCanFight()
        {
            foreach (var ch in ChapterDef.All)
            {
                Assert.That(ch.Pool.Length, Is.InRange(2, 6), ch.Name + " 池子大小");
                Assert.Contains(ch.Boss.Nemesis, ch.Pool, ch.Name + " 克星不在池里");
                Assert.IsFalse(HeroDef.Get(ch.Boss.Nemesis).NoAttack, ch.Name + " 克星不能出手");
                int fighters = 0;
                foreach (var id in ch.Pool) if (!HeroDef.Get(id).NoAttack) fighters++;
                Assert.GreaterOrEqual(fighters, 2, ch.Name + " 能出手的太少");
                Assert.IsFalse(string.IsNullOrEmpty(ch.Story), ch.Name);
                Assert.IsFalse(string.IsNullOrEmpty(ch.Hui), ch.Name);
            }
            for (int i = 1; i < ChapterDef.StoryCount; i++)
                Assert.GreaterOrEqual(ChapterDef.All[i].RivalSkill, ChapterDef.All[i - 1].RivalSkill, "难度应逐回不降");
        }

        [Test]
        public void EndlessUsesChosenTeamAndRamps()
        {
            var team = new[] { HeroId.WuSong, HeroId.LinChong, HeroId.HuaRong, HeroId.LiKui, HeroId.WuYong };
            var a = ChapterDef.Endless(1, team, 5);
            var b = ChapterDef.Endless(30, team, 5);
            Assert.IsTrue(a.IsEndless);
            CollectionAssert.AreEquivalent(team, a.Pool);
            Assert.Contains(a.Boss.Nemesis, a.Pool);
            Assert.IsFalse(HeroDef.Get(a.Boss.Nemesis).NoAttack);
            Assert.Greater(b.RivalIncome, a.RivalIncome);
            Assert.Greater(b.FoeHp, a.FoeHp);
            var m = new Match(a, 9);
            Assert.Greater(new Board(a.Map).Path.Count, 10);
            Assert.AreEqual(5, m.Player.Pool.Count);
        }

        [Test]
        public void BondBoostsDamageOnlyWhenMembersFormed()
        {
            var m = PoolMatch(HeroId.RuanXiaoEr, HeroId.RuanXiaoWu, HeroId.RuanXiaoQi);
            var s = m.Player;
            Clear(s);
            OpenAll(s);
            var spots = new System.Collections.Generic.List<CellPos>();
            for (int c = 0; c < Board.Cols; c++)
                for (int r = 0; r < Board.Rows; r++)
                    if (s.Board.Placeable(c, r) && s.Board.Placeable(c + 1, r) && s.Board.Placeable(c + 2, r)) spots.Add(new CellPos(c, r));
            Assert.GreaterOrEqual(spots.Count, 1);
            var names = new[] { "阮小二", "阮小五", "阮小七" };
            int placed = 0;
            var used = new System.Collections.Generic.HashSet<(int, int)>();
            foreach (var p in spots)
            {
                if (placed >= 3) break;
                if (used.Contains((p.c, p.r)) || used.Contains((p.c + 1, p.r)) || used.Contains((p.c + 2, p.r))) continue;
                for (int k = 0; k < 3; k++)
                {
                    s.Board.Pieces[p.c + k, p.r] = Piece.Hero(names[placed][k]);
                    used.Add((p.c + k, p.r));
                }
                for (int k = -1; k <= 3; k++) used.Add((p.c + k, p.r));
                placed++;
            }
            if (placed < 3) Assert.Inconclusive("地图放不下三个三字名");
            s.RecomputeHeroes();
            Assert.AreEqual(3, s.Heroes.Count);
            Assert.Greater(s.BondBonus(HeroId.RuanXiaoQi), 0f, "阮氏三雄应触发");
            Assert.Contains("阮氏三雄", s.ActiveBonds.ConvertAll(x => x.Name));
        }

        [Test]
        public void DismissRefundsBuns()
        {
            var m = new Match(ChapterDef.All[0], 3);
            var s = m.Player;
            s.Camp[0] = Piece.Unit(UnitKind.Dao, 3);
            int before = s.Buns;
            Assert.IsTrue(s.DismissCamp(0));
            Assert.IsNull(s.Camp[0]);
            Assert.AreEqual(before + Side.DismissRefund(Piece.Unit(UnitKind.Dao, 3)), s.Buns);
        }

        [Test]
        public void WeaponDropsOnlyAfterJoining()
        {
            var pool = ChapterDef.All[0].Pool;
            var none = new List<HeroId>();
            Weapons.CollectDropCandidates(none, pool, id => false, none);
            Assert.AreEqual(0, none.Count, "第一关没人入伙时，撑过四波也不该掉史进的兵器");

            var formed = new List<HeroId> { HeroId.ShiJin };
            var beforeJoin = new List<HeroId>();
            Weapons.CollectDropCandidates(formed, pool, id => false, beforeJoin);
            Assert.AreEqual(0, beforeJoin.Count, "凑出了名字但还没入伙，也不掉");

            var afterJoin = new List<HeroId>();
            Weapons.CollectDropCandidates(formed, pool, id => id == HeroId.ShiJin, afterJoin);
            Assert.AreEqual(1, afterJoin.Count);
            Assert.AreEqual(HeroId.ShiJin, afterJoin[0]);

            var fallback = new List<HeroId>();
            Weapons.CollectDropCandidates(new List<HeroId>(), pool, id => id == HeroId.ChenDa || id == HeroId.ShiJin, fallback);
            CollectionAssert.AreEquivalent(new[] { HeroId.ChenDa, HeroId.ShiJin }, fallback);
        }

        [Test]
        public void ArmedWeaponScalesAndNeverWeakerThanBare()
        {
            Assert.AreEqual(1f, HeroDef.ArmedMul(0), 0.001f);
            Assert.Greater(HeroDef.ArmedMul(1), 1.25f);
            Assert.LessOrEqual(HeroDef.ArmedMul(5, 3), 1.9f, "神兵五阶封顶，别让兵器一家独大");
            Assert.Greater(HeroDef.ArmedMul(5), HeroDef.ArmedMul(4));
            Assert.AreEqual(HeroDef.ArmedMul(5), HeroDef.ArmedMul(9), 0.001f);
            for (int g = 1; g < Weapons.Grades.Length; g++)
                Assert.Greater(HeroDef.ArmedMul(1, g), HeroDef.ArmedMul(1, g - 1), "品级越高底子越厚");
            foreach (var d in HeroDef.All)
            {
                if (string.IsNullOrEmpty(d.Weapon)) continue;
                Assert.AreNotEqual(WeaponKind.None, d.WKind, d.Name + " 兵器没有分类");
                var aff = Weapons.Affix(d);
                Assert.GreaterOrEqual(aff.Dmg, 0.9f, d.Name);
                Assert.Greater(aff.Cd, 0f, d.Name);
            }
        }

        static void Spell(Side s, HeroId id, int row)
        {
            var name = HeroDef.Get(id).Name;
            for (int i = 0; i < name.Length; i++) s.Board.Pieces[1 + i, row] = Piece.Hero(name[i]);
        }

        static void Unspell(Side s, int row)
        {
            for (int c = 0; c < Board.Cols; c++) s.Board.Pieces[c, row] = null;
        }

        [Test]
        public void RackHandsWeaponsOutInOrderAndOwnerTakesHisBack()
        {
            var m = PoolMatch(HeroId.HuaRong, HeroId.WuSong, HeroId.LinChong);
            var s = m.Player;
            Clear(s);
            OpenAll(s);
            var blade = HeroDef.Get(HeroId.WuSong);
            var spear = HeroDef.Get(HeroId.LinChong);
            s.Items.Rack = new List<int> { (int)blade.Id, (int)spear.Id };
            s.Items.RackLv = new List<int> { 2, 1 };
            var hua = HeroDef.Get(HeroId.HuaRong);
            var song = HeroDef.Get(HeroId.WuSong);

            Spell(s, HeroId.HuaRong, 1);
            s.RecomputeHeroes();
            Assert.AreEqual(blade, s.GearOf(hua), "先凑出来的领架上第一件");
            Assert.AreEqual(2, s.GearRank(hua));
            Assert.AreEqual(HeroDef.ArmedMul(2, blade.WGrade), s.GearMul(hua), 0.001f, "别人的兵器不吃原主加成");
            Assert.AreEqual(1.1f, Weapons.Affix(blade, hua).Dmg, 0.001f);
            bool told = false;
            foreach (var ev in m.Events) if (ev.Type == Ev.GearUp && ev.Text == "花荣领" + blade.Weapon) told = true;
            Assert.IsTrue(told, "领兵器要飘字");
            m.Events.Clear();

            Spell(s, HeroId.WuSong, 3);
            s.RecomputeHeroes();
            Assert.AreEqual(blade, s.GearOf(song), "原主凑出来，自己的兵器一定归他");
            Assert.AreEqual(spear, s.GearOf(hua), "被要走的人改领下一件");
            Assert.AreEqual(HeroDef.ArmedMul(2, blade.WGrade) * Weapons.OwnerMul, s.GearMul(song), 0.001f);
            Unspell(s, 3);
            s.RecomputeHeroes();
            Assert.IsNull(s.GearOf(song));
            Assert.AreEqual(spear, s.GearOf(hua), "拿着的人不换手");

            Unspell(s, 1);
            s.RecomputeHeroes();
            Spell(s, HeroId.LinChong, 1);
            s.RecomputeHeroes();
            Assert.AreEqual(spear, s.GearOf(HeroDef.Get(HeroId.LinChong)), "拆掉的人把兵器放回架上");
            Assert.AreEqual(spear.RangeWith(s.Items.Far) + Weapons.Affix(spear, spear).Range, s.ShownRange(spear), 0.001f, "射程照兵器特性算");
        }

        [Test]
        public void RackLeftoverGoesToBareHeroAndFullRackLeavesOthersBare()
        {
            var m = PoolMatch(HeroId.HuaRong, HeroId.WuSong, HeroId.LinChong);
            var s = m.Player;
            Clear(s);
            OpenAll(s);
            s.Items.Rack = new List<int> { (int)HeroId.LiKui };
            s.Items.RackLv = new List<int> { 1 };
            Spell(s, HeroId.HuaRong, 1);
            Spell(s, HeroId.WuSong, 3);
            s.RecomputeHeroes();
            int armed = 0;
            foreach (var h in s.Heroes) if (s.GearOf(h.Def) != null) armed++;
            Assert.AreEqual(1, armed, "一件兵器只给一个人");
            var holder = s.GearOf(HeroDef.Get(HeroId.HuaRong)) != null ? 1 : 3;
            var other = holder == 1 ? HeroId.WuSong : HeroId.HuaRong;
            Unspell(s, holder);
            s.RecomputeHeroes();
            Assert.IsNotNull(s.GearOf(HeroDef.Get(other)), "空手的人接过放回架上的兵器");
        }

        static string RackText(IList<WeaponLadder.Slot> rack)
        {
            if (rack.Count == 0) return "空";
            var parts = new List<string>();
            foreach (var x in rack) parts.Add(Weapons.Grades[x.Grade].Substring(0, 1) + x.Tier);
            return string.Join(" ", parts);
        }

        [Test]
        public void RivalFollowsHalfwayBetweenTheLadderAndThePlayer()
        {
            var lines = new System.Text.StringBuilder("[难度阶梯] 回目 | 正常玩家兵器架(品级+阶) | 阶梯分量 | 对手(正常/空手/满配)\n");
            float maxed = WeaponLadder.Power(Rack(ChapterDef.All[0], WeaponLadder.MaxSlots, 3, 5));
            float last = -1f;
            for (int c = 0; c < ChapterDef.StoryCount; c++)
            {
                var ch = ChapterDef.All[c];
                var exp = WeaponLadder.Expected(ch);
                float e = WeaponLadder.Power(exp);
                Assert.GreaterOrEqual(e, last - 0.001f, "阶梯只升不降");
                Assert.LessOrEqual(exp.Count, WeaponLadder.BaseSlots);
                last = e;
                float pn = WeaponLadder.Power(WeaponLadder.ForRival(ch, WeaponLadder.Power(LadderRack(ch))));
                float pb = WeaponLadder.Power(WeaponLadder.ForRival(ch, 0f));
                var richRack = WeaponLadder.ForRival(ch, maxed);
                float pr = WeaponLadder.Power(richRack);
                Assert.LessOrEqual(richRack.Rack.Count, WeaponLadder.MaxSlots);
                Assert.AreEqual(e, pn, 0.06f, ch.Name + " 正常玩家，对手照阶梯带");
                Assert.AreEqual(e / 2, pb, 0.16f, ch.Name + " 玩家空手，对手只带一半");
                Assert.AreEqual(WeaponLadder.RivalTarget(ch, maxed), pr, 0.16f, ch.Name + " 玩家满配，对手跟一半");
                Assert.Less(pr, maxed, "对手永远比满配玩家弱");
                if (c % 4 == 0 || c == ChapterDef.StoryCount - 1)
                    lines.Append($"第{c + 1}回 | {RackText(exp)} | {e:0.00} | {pn:0.00}/{pb:0.00}/{pr:0.00}\n");
            }
            var daily = ChapterDef.Daily(20261104);
            Assert.AreEqual(WeaponLadder.ExpectedPower(ChapterDef.All[WeaponLadder.DailyAs]), WeaponLadder.ExpectedPower(daily), 0.001f);
            var team = new[] { HeroId.WuSong, HeroId.LinChong, HeroId.HuaRong, HeroId.LiKui, HeroId.LuZhiShen };
            var endless = ChapterDef.Endless(20, team, 7);
            Assert.AreEqual(WeaponLadder.MaxSlots, WeaponLadder.Expected(endless).Count);
            Assert.Greater(WeaponLadder.ExpectedPower(endless), WeaponLadder.ExpectedPower(ChapterDef.Endless(1, team, 7)));
            lines.Append($"每日一战 {WeaponLadder.ExpectedPower(daily):0.00}　车轮战第1阵 {WeaponLadder.ExpectedPower(ChapterDef.Endless(1, team, 7)):0.00}　第20阵 {WeaponLadder.ExpectedPower(endless):0.00}　满配 {maxed:0.00}");
            UnityEngine.Debug.Log(lines.ToString());
        }

        /// <summary>
        /// 两边每局都凑出三位好汉（40、80、120 秒各逼出一位），兵器每局都生效时量胜率：
        /// 按进度带兵器不能比以前两边空手好打；多练的兵器有用，但满配也赢不到闭眼；落后于进度的更难。
        /// </summary>
        [Test]
        public void WeaponsDoNotMakeTheStoryEasier([Values(8, 14, 27, 46, 71)] int chapter)
        {
            const int runs = 40, heroes = 3;
            var ch = ChapterDef.All[chapter];
            int bare = 0, normal = 0, maxed = 0, under = 0;
            var full = Rack(ch, WeaponLadder.MaxSlots, 3, 5);
            for (uint s = 2001; s < 2001 + runs; s++)
            {
                if (PlayerWins(ch, 0.5f, false, s, new Loadout(), true, heroes)) bare++;
                if (PlayerWins(ch, 0.5f, false, s, LadderRack(ch), false, heroes)) normal++;
                if (PlayerWins(ch, 0.5f, false, s, full, false, heroes)) maxed++;
                if (PlayerWins(ch, 0.5f, false, s, new Loadout(), false, heroes)) under++;
            }
            UnityEngine.Debug.Log($"[难度阶梯] {ch.Name}（第{chapter + 1}回，两边各凑三位好汉）普通玩家胜率：两边空手 {bare}/{runs}，按阶梯 {normal}/{runs}，" +
                $"满配(5格神兵五阶) {maxed}/{runs}，自己空手 {under}/{runs}");
            Assert.LessOrEqual(normal, bare + runs / 6, "按阶梯带兵器，不能比以前两边空手明显好打");
            Assert.GreaterOrEqual(normal, bare - runs / 6, "也不能明显更难");
            Assert.LessOrEqual(maxed, runs * 4 / 5, "满配也不能闭眼赢");
            Assert.LessOrEqual(under, normal + runs / 10, "落后于进度的玩家不会更好打");
        }

        [Test]
        public void OneDayOfCoinsBuysTheCoreAndAdsFundTheForge()
        {
            // 中期：第三十回上下，座次马军头领·贰，四胜两负。入伙赏钱按每胜一人二十文估。
            int ch = 30, tier = 6 * RankRules.SubPerMajor + 1;
            int daily = Economy.DailyCoins(tier, 3);
            int casual = 4 * (Economy.WinCoins(ch, 0) + 20) + 2 * Economy.LoseCoins(9) + daily;
            // 常看广告：十四局十胜，十局双倍铜钱，俸禄双倍。
            int heavy = 10 * Economy.WinCoins(ch, 0) * 2 + 10 * 20 + 4 * Economy.LoseCoins(9) + daily * 2;
            int spend = Economy.CoreCost + Economy.ItemPrices[5] + Economy.ItemPrices[1];
            int spare = heavy - spend;
            UnityEngine.Debug.Log($"[经济] 一天：普通 {casual}，核心四件 {Economy.CoreCost}；常看广告 {heavy}，买齐核心加天书、大旗后剩 {spare}，" +
                $"够兵器铺利器 {spare / Economy.ForgePrice(1)} 阶、宝器 {spare / Economy.ForgePrice(2)} 阶");
            Assert.GreaterOrEqual(casual, Economy.CoreCost, "不看广告打六局，买得起核心四件");
            Assert.Less(casual, Economy.CoreCost + Economy.ItemPrices[5], "但再加一件天书就不够");
            Assert.GreaterOrEqual(spare, 2 * Economy.ForgePrice(1), "常看广告的人，多出来的钱够升两阶");
            Assert.Less(spare, 3 * Economy.ForgePrice(3), "但也就两三阶，不会再越攒越多");
            Assert.LessOrEqual(Economy.DailyCoins(RankRules.Top, 10), 62, "俸禄顶格约六十");
            Assert.Greater(Economy.DailyCoins(RankRules.Top, 10), Economy.DailyCoins(0, 0), "座次越高俸禄越多");
            Assert.AreEqual(Economy.ItemPrices[5] / 5, Economy.LottoRefund(Economy.ItemPrices[5]), "抽奖重复退两成");
            Assert.AreEqual(0, Economy.RecycleValue(2));
            Assert.AreEqual(0, Economy.RecycleValue(3));
            Assert.AreEqual(Economy.RecycleCoins, Economy.RecycleValue(0));
            Assert.Less(Economy.RackSlotPrice(3), Economy.RackSlotPrice(4));
            Assert.AreEqual(0, Economy.RackSlotPrice(WeaponLadder.MaxSlots));
        }

        [Test]
        public void TrapDropsEnemiesAndStunsThem()
        {
            var m = NewMatch();
            var s = m.Player;
            m.SpawnOn(s, EnemyKind.Zu, 4f);
            var e = s.Enemies[0];
            s.Items.Trap = 1;
            Assert.IsTrue(s.UseTrap());
            Assert.AreEqual(0, s.Items.Trap);
            Assert.Less(e.Progress, 3f);
            Assert.GreaterOrEqual(e.StunT, 1.5f);
            Assert.IsFalse(s.UseTrap());
        }

        [Test]
        public void ResistBossHitIsMarkedHalf()
        {
            var ch = Named("白龙庙");
            Assert.AreEqual(BossSkill.Resist, ch.Boss.Skill);
            var m = new Match(ch.WithPool(HeroId.LiKui, ch.Boss.Nemesis), 42);
            var s = m.Player;
            Clear(s);
            m.SpawnOn(s, EnemyKind.Boss, 2f);
            var boss = s.Enemies[0];
            float hp = boss.Hp;
            s.Board.Pieces[5, 2] = Piece.Hero('李');
            s.Board.Pieces[6, 2] = Piece.Hero('逵');
            s.RecomputeHeroes();
            Assert.AreEqual(1, s.Heroes.Count, "白龙庙应能凑出李逵");
            s.Heroes[0].UltCd = 999f;
            m.Events.Clear();
            m.Step(0.05f);
            bool found = false;
            foreach (var ev in m.Events)
            {
                if (ev.Type != Ev.Hit) continue;
                found = true;
                Assert.AreEqual(3, ev.Flag, "铁布衫的伤害应标成半伤");
            }
            Assert.IsTrue(found, "李逵应打到黄文炳");
            float full = HeroDef.Get(HeroId.LiKui).DamageAt(1);
            Assert.AreEqual(hp - full * 0.5f, boss.Hp, 0.05f);
        }

        static Enemy CastFirst(BossSkill skill, out Match m)
        {
            ChapterDef ch = null;
            foreach (var c in ChapterDef.All) if (c.Boss.Skills[0] == skill) { ch = c; break; }
            Assert.IsNotNull(ch, "没有以此绝技开场的头目：" + skill);
            m = new Match(ch, 42);
            var s = m.Player;
            Clear(s);
            OpenAll(s);
            m.SpawnOn(s, EnemyKind.Boss, 2f);
            var boss = s.Enemies[0];
            boss.SkillT = 0f;
            m.Events.Clear();
            return boss;
        }

        [Test]
        public void DazeBossFreezesStrongestPieces()
        {
            var boss = CastFirst(BossSkill.Daze, out var m);
            var s = m.Player;
            var weak = Piece.Unit(UnitKind.Gong);
            var strong = Piece.Unit(UnitKind.Gong);
            strong.Level = 3;
            s.Board.Pieces[1, 1] = weak;
            s.Board.Pieces[2, 1] = strong;
            m.Step(0.05f);
            Assert.Greater(strong.StunT, 0f, "定身要先定最高阶的字");
            bool hex = false;
            foreach (var ev in m.Events) if (ev.Type == Ev.BossHex && ev.B == (int)BossSkill.Daze) hex = true;
            Assert.IsTrue(hex, "定身要发出表现事件");
            for (int i = 0; i < 80; i++) m.Step(0.05f);
            Assert.LessOrEqual(strong.StunT, 0f, "定身几秒后要解开");
        }

        [Test]
        public void SealAndFogBlockPlacement([Values(BossSkill.Seal, BossSkill.Fog)] BossSkill skill)
        {
            var boss = CastFirst(skill, out var m);
            var b = m.Player.Board;
            int before = m.Player.EmptyCells();
            m.Step(0.05f);
            boss.SkillT = 999f;
            int blocked = 0, covered = 0;
            for (int c = 0; c < Board.Cols; c++)
                for (int r = 0; r < Board.Rows; r++)
                {
                    if (b.Open(c, r) && !b.Placeable(c, r)) blocked++;
                    if (b.Seal[c, r] > 0 || b.Fog[c, r] > 0) covered++;
                }
            Assert.AreEqual(skill == BossSkill.Seal ? 3 : 6, covered, "封条封三格、乌云罩六格");
            Assert.GreaterOrEqual(blocked, 3, "罩住的格子不能再摆");
            Assert.AreEqual(before - blocked, m.Player.EmptyCells());
            for (int i = 0; i < 160; i++) m.Step(0.05f);
            int still = 0;
            for (int c = 0; c < Board.Cols; c++)
                for (int r = 0; r < Board.Rows; r++)
                    if (b.Seal[c, r] > 0 || b.Fog[c, r] > 0) still++;
            Assert.AreEqual(0, still, "旧的封条乌云要随时间散去");
        }

        [Test]
        public void BossEnragesAtHalfHp()
        {
            var boss = CastFirst(BossSkill.Summon, out var m);
            boss.SkillT = 5f;
            boss.Hp = boss.MaxHp * 0.45f;
            m.Step(0.05f);
            Assert.IsTrue(boss.Enraged);
            bool rage = false;
            foreach (var ev in m.Events) if (ev.Type == Ev.BossRage) rage = true;
            Assert.IsTrue(rage, "狂暴要通知表现层");
            Assert.LessOrEqual(boss.SkillT, 0.4f, "狂暴马上补放一门绝技");
        }

        [Test]
        public void ManualUltWaitsForTheSkillButton()
        {
            var ch = Named("白龙庙");
            var m = new Match(ch.WithPool(HeroId.LiKui), 42);
            var s = m.Player;
            Clear(s);
            s.ManualUlt = true;
            m.SpawnOn(s, EnemyKind.Boss, 2f);
            s.Board.Pieces[5, 2] = Piece.Hero('李');
            s.Board.Pieces[6, 2] = Piece.Hero('逵');
            s.RecomputeHeroes();
            var h = s.LeadHero;
            Assert.IsNotNull(h);
            h.UltCd = 0f;
            m.Events.Clear();
            m.Step(0.05f);
            foreach (var ev in m.Events)
                Assert.IsFalse(ev.Type == Ev.Ult && ev.A == h.Id && ev.Flag == 0, "手动模式下大招不该自己放");
            Assert.IsTrue(s.LeadUltReady);
            Assert.IsTrue(s.CastLeadUlt(), "点技能钮应能放出大招");
            Assert.Greater(h.UltCd, 0f);
            Assert.IsFalse(s.CastLeadUlt(), "冷却中不能再放");
        }

        [Test]
        public void ActiveItemsWaitOutTheirCooldown()
        {
            var m = NewMatch();
            var s = m.Player;
            s.Items.MengHan = 2;
            s.Items.TianShu = 1;
            s.Items.Fu = 2;

            Clear(s);
            Assert.IsFalse(s.UseTianShu(1, 1), "没有兵不能用天书");
            Assert.AreEqual(1, s.Items.TianShu);
            Assert.AreEqual(0f, s.ShuCd, 0.001f);

            Assert.IsTrue(s.UseFu());
            Assert.AreEqual(1, s.Items.Fu);
            Assert.AreEqual(Tuning.CdFu, s.FuCd, 0.01f);
            Assert.Greater(s.ItemHasteT, 0f);
            Assert.IsFalse(s.UseFu(), "冷却中不能连放");
            Assert.AreEqual(1, s.Items.Fu);

            Assert.IsTrue(s.UseMengHan());
            Assert.AreEqual(1, s.Items.MengHan);
            Assert.IsFalse(s.UseMengHan(), "冷却中不能连放");
            m.Step(1f);
            Assert.AreEqual(Tuning.CdMeng - 1f, s.MengCd, 0.02f);
            s.Tick(s.MengCd);
            Assert.AreEqual(0f, s.MengCd, 0.001f);
            Assert.IsTrue(s.UseMengHan());
            Assert.AreEqual(0, s.Items.MengHan);
        }

        [Test]
        public void TianShuUpgradesOnlyTheChosenCell()
        {
            var m = NewMatch();
            var s = m.Player;
            Clear(s);
            OpenAll(s);
            s.Items.TianShu = 2;
            var low = Piece.Unit(UnitKind.Gong);
            var picked = Piece.Unit(UnitKind.Dao, 3);
            var full = Piece.Unit(UnitKind.Qiang, UnitDef.MaxLevel);
            s.Board.Pieces[0, 0] = low;
            s.Board.Pieces[1, 0] = picked;
            s.Board.Pieces[2, 0] = full;
            s.Board.Pieces[3, 0] = Piece.Hero('林');

            Assert.IsFalse(s.UseTianShu(2, 0), "满级兵不能再升");
            Assert.IsFalse(s.UseTianShu(3, 0), "金字不吃天书");
            Assert.IsFalse(s.UseTianShu(4, 0), "空格落空");
            Assert.AreEqual(2, s.Items.TianShu, "落空不消耗");
            Assert.AreEqual(0f, s.ShuCd, 0.001f, "落空不进冷却");

            Assert.IsTrue(s.UseTianShu(1, 0));
            Assert.AreEqual(4, picked.Level, "拖到谁身上就升谁");
            Assert.AreEqual(1, low.Level, "不会自动挑最低级的");
            Assert.AreEqual(1, s.Items.TianShu);
            Assert.AreEqual(Tuning.CdShu, s.ShuCd, 0.01f);
        }

        [Test]
        public void StoveBakesUpToItsCapAndCannotBeBanked()
        {
            var m = new Match(ChapterDef.All[0], 42, new Loadout { Stove = true });
            var s = m.Player;
            Assert.IsTrue(s.FindStove(out int c, out int r), "带灶开局就摆在场上");
            var stove = s.Board.Pieces[c, r];
            Assert.AreEqual(PieceType.Stove, stove.Type);
            Assert.IsFalse(new Match(ChapterDef.All[0], 42).Player.FindStove(out _, out _), "没带灶就没有");
            Assert.IsFalse(m.Rival.FindStove(out _, out _), "对手不带灶");

            int slot = System.Array.IndexOf(s.Camp, null);
            if (slot < 0) { s.Camp[0] = null; slot = 0; }
            Assert.IsFalse(s.CellToCamp(c, r, slot), "灶不能收进山寨");
            Assert.IsFalse(s.DismissCell(c, r), "灶不能遣散换炊饼");

            int start = s.Buns;
            for (int i = 0; i < 20 * 60; i++) s.Tick(0.1f);
            Assert.AreEqual(Side.StoveCapAt(1), s.StoveMade, "一级灶一局最多出这么多");
            Assert.GreaterOrEqual(s.Buns - start, Side.StoveCapAt(1));

            s.Items.TianShu = 3;
            Assert.IsTrue(s.UseTianShu(c, r), "天书能升灶");
            s.ShuCd = 0;
            Assert.IsTrue(s.UseTianShu(c, r));
            s.ShuCd = 0;
            Assert.AreEqual(Tuning.StoveMaxLevel, stove.Level);
            Assert.IsFalse(s.UseTianShu(c, r), "灶最多三级");
            for (int i = 0; i < 20 * 60; i++) s.Tick(0.1f);
            Assert.AreEqual(Side.StoveCapAt(3), s.StoveMade, "升级抬高上限，但已出的不清零");

            OpenAll(s);
            int tc = (c + 1) % Board.Cols;
            s.Board.Pieces[tc, r] = null;
            Assert.IsTrue(s.CellToCell(c, r, tc, r), "灶可以挪位置");
            for (int i = 0; i < 600; i++) s.Tick(0.1f);
            Assert.AreEqual(Side.StoveCapAt(3), s.StoveMade, "挪灶不会重新计数");
        }

        [Test]
        public void WineRaisesHeroCharOdds()
        {
            int Chars(bool wine)
            {
                var s = new Match(ChapterDef.All[12], 42, new Loadout { Wine = wine }).Player;
                int n = 0;
                for (int i = 0; i < 400; i++)
                {
                    for (int k = 0; k < s.Camp.Length; k++) s.Camp[k] = null;
                    s.Buns = 99999;
                    s.Recruit();
                    foreach (var p in s.Camp) if (p != null && p.Type == PieceType.HeroChar) n++;
                }
                return n;
            }
            int plain = Chars(false), wine = Chars(true);
            UnityEngine.Debug.Log($"[平衡] 招贤酒 金字 {plain} → {wine}");
            Assert.Greater(wine, plain * 1.15f, "带酒金字明显变多");
            Assert.Less(wine, plain * 1.6f, "也不会多得离谱");
        }

        static Side Armed(HeroId wearer, HeroId weapon, out Match m)
        {
            m = new Match(ChapterDef.All[0].WithPool(wearer), 42);
            var s = m.Player;
            Clear(s);
            OpenAll(s);
            s.Items.Rack = new List<int> { (int)weapon };
            s.Items.RackLv = new List<int> { 1 };
            var name = HeroDef.Get(wearer).Name;
            for (int i = 0; i < name.Length; i++) s.Board.Pieces[1 + i, 1] = Piece.Hero(name[i]);
            s.RecomputeHeroes();
            Assert.AreEqual(1, s.Heroes.Count, name + " 应能凑出");
            s.Heroes[0].UltCd = 999f;
            return s;
        }

        /// <summary>在离好汉最近的路上放一个打不死的小兵，让好汉出一下手。</summary>
        static Enemy FirstShot(Side s, Match m)
        {
            var at = s.Heroes[0].Pos;
            float progress = 0f, best = float.MaxValue;
            for (float d = 2f; d < s.Board.PathLength - 1f; d += 0.1f)
            {
                float dist = V2.Dist(s.Board.PosAt(d), at);
                if (dist < best) { best = dist; progress = d; }
            }
            m.SpawnOn(s, EnemyKind.Zu, progress);
            var e = s.Enemies[s.Enemies.Count - 1];
            e.Hp = e.MaxHp = 1e6f;
            s.Heroes[0].Cd = 0f;
            s.Heroes[0].UltCd = 999f;
            s.Tick(0.02f);
            return e;
        }

        [Test]
        public void NamedWeaponsChangeHowHeroesFight()
        {
            Assert.AreEqual(WeaponMove.Snake, Weapons.MoveOf(HeroDef.Get(HeroId.LinChong)));
            Assert.AreEqual(WeaponMove.None, Weapons.MoveOf(HeroDef.Get(HeroId.WuSong)));
            foreach (WeaponMove mv in System.Enum.GetValues(typeof(WeaponMove)))
            {
                if (mv == WeaponMove.None) continue;
                Assert.IsNotEmpty(Weapons.MoveName(mv));
                Assert.IsNotEmpty(Weapons.MoveText(mv));
            }

            Assert.AreEqual(0f, Side.FarBowBonus(0f), 0.001f);
            Assert.AreEqual(Weapons.FarBowCap, Side.FarBowBonus(40f), 0.001f, "雕弓加成封顶");

            var hook = Armed(HeroId.WuSong, HeroId.XuNing, out var m1);
            var slowed = FirstShot(hook, m1);
            Assert.Greater(slowed.SlowT, 0f, "钩镰枪命中就绊住");

            var staff = Armed(HeroId.WuSong, HeroId.LuZhiShen, out var m2);
            var knocked = FirstShot(staff, m2);
            var sameSpot = FirstShot(Armed(HeroId.WuSong, HeroId.XuNing, out var m2b), m2b);
            Assert.Less(knocked.Progress, sameSpot.Progress - Weapons.StaffKnock * 0.8f, "禅杖打退一大步");

            var blade = Armed(HeroId.WuSong, HeroId.YangZhi, out var m3);
            var cut = FirstShot(blade, m3);
            float first = cut.MaxHp - cut.Hp;
            Assert.IsTrue(cut.Cut);
            blade.Heroes[0].Cd = 0f;
            blade.Tick(0.02f);
            float second = cut.MaxHp - cut.Hp - first;
            Assert.Greater(first, second * 1.4f, "宝刀只有头一下重");

            var plain = Armed(HeroId.WuSong, HeroId.WuSong, out var m4);
            var bare = FirstShot(plain, m4);
            Assert.AreEqual(0f, bare.SlowT, 0.001f, "普通兵器没有招式");
            Assert.IsFalse(bare.Cut);
        }

        [Test]
        public void DailyIsSameForEveryoneAndChangesByDay()
        {
            var a = ChapterDef.Daily(20261027);
            var b = ChapterDef.Daily(20261027);
            Assert.IsTrue(a.IsDaily);
            Assert.IsFalse(a.IsEndless);
            Assert.AreEqual(a.Name, b.Name);
            Assert.AreSame(a.Map, b.Map);
            CollectionAssert.AreEqual(a.Boss.Skills, b.Boss.Skills);
            Assert.AreEqual(a.Seed, b.Seed);
            Assert.AreEqual(0, a.Joins.Length, "每日一战不收人");
            Assert.GreaterOrEqual(a.Boss.Skills.Length, 2);
            bool differs = false;
            for (int d = 1; d < 7; d++)
            {
                var o = ChapterDef.Daily(20261027 + d);
                if (o.Name != a.Name || !ReferenceEquals(o.Map, a.Map)) differs = true;
            }
            Assert.IsTrue(differs, "一周里每天不能全一样");
            foreach (var ch in ChapterDef.All) Assert.IsFalse(ch.IsDaily, "生成每日一战不能改到剧情回");

            int casual = 0, expert = 0;
            const int runs = 16;
            for (uint s = 1; s <= runs; s++)
            {
                foreach (var skill in new[] { 0.5f, 1f })
                {
                    var m = new Match(a, a.Seed + s);
                    var p = new RivalAI(m.Player, skill, s * 3);
                    var r = new RivalAI(m.Rival, a.RivalSkill, s * 5);
                    while (!m.Over && m.Time < 15 * 60) { p.Tick(0.05f); r.Tick(0.05f); m.Step(0.05f); m.Events.Clear(); }
                    if (m.Winner == 0) { if (skill < 1f) casual++; else expert++; }
                }
            }
            UnityEngine.Debug.Log($"[平衡] 每日一战 {a.Name} 普通 {casual}/{runs} 高手 {expert}/{runs}");
            Assert.GreaterOrEqual(expert, runs / 3, "每日一战打得好要能赢");
            Assert.LessOrEqual(casual, runs * 9 / 10, "也不能闭眼赢");
        }

        static bool LoadoutWins(int chapter, uint seed, Loadout items)
        {
            var ch = ChapterDef.All[chapter];
            var m = new Match(ch, seed, items);
            var player = new RivalAI(m.Player, 0.5f, seed * 3);
            var rival = new RivalAI(m.Rival, ch.RivalSkill, seed * 5);
            const float dt = 1f / 20f;
            while (!m.Over && m.Time < 15 * 60)
            {
                player.Tick(dt);
                rival.Tick(dt);
                m.Step(dt);
                m.Events.Clear();
            }
            return m.Winner == 0;
        }

        [Test]
        public void FourPassivesHelpButDoNotTrivialize()
        {
            const int runs = 32;
            int Wins(System.Func<Loadout> make)
            {
                int w = 0;
                for (uint s = 2001; s < 2001 + runs; s++) if (LoadoutWins(14, s, make())) w++;
                return w;
            }
            int none = Wins(() => new Loadout());
            int stove = Wins(() => new Loadout { Stove = true, Wine = true, Gang = true, Flag = true });
            int classic = Wins(() => new Loadout { Gang = true, Flag = true, Marsh = true, Stele = true });
            UnityEngine.Debug.Log($"[平衡] {ChapterDef.All[14].Name} 被动：不带 {none}/{runs}，灶酒纲旗 {stove}/{runs}，纲旗泊碣 {classic}/{runs}");
            Assert.Greater(stove, none, "带被动要比不带好打");
            Assert.Greater(classic, none);
            Assert.LessOrEqual(stove, runs * 9 / 10, "四个被动也不该稳赢");
            Assert.LessOrEqual(classic, runs * 9 / 10);
        }

        [Test]
        public void OrphanCharBoostsNearbyUnitAttackSpeed()
        {
            var m = PoolMatch(HeroId.WuSong);
            var s = m.Player;
            Clear(s);
            OpenAll(s);
            // 先测无孤字时 1 级弓兵打一箭后的冷却
            s.Board.Pieces[2, 2] = Piece.Unit(UnitKind.Gong, 1);
            m.SpawnOn(s, EnemyKind.Zu, Tuning.SpawnCover + 0.5f);
            s.Enemies[0].Hp = s.Enemies[0].MaxHp = 999f;
            s.Enemies[0].Pos = new CellPos(2, 2).Center;
            s.Enemies[0].StunT = 99f;
            s.Tick(0.02f); // 第一箭射出，进入基础冷却
            float baseWait = 0f;
            m.Events.Clear();
            while (m.Events.Count == 0 && baseWait < 3f) { s.Tick(0.01f); baseWait += 0.01f; }

            // 再在旁边 (1,2) 摆一枚未成名的孤字「武」，测第二箭冷却变短
            s.Board.Pieces[1, 2] = Piece.Hero('武', 1);
            s.RecomputeHeroes();
            Assert.AreEqual(0, s.Heroes.Count, "单字尚未成名");
            Assert.AreEqual(1, s.OrphanBoostersNear(2, 2), "周围八格应识别到1枚孤字助威");

            // 等下一箭重置冷却后再量一轮完整间隔
            m.Events.Clear();
            while (m.Events.Count == 0 && baseWait < 6f) s.Tick(0.01f);
            float boostedWait = 0f;
            m.Events.Clear();
            while (m.Events.Count == 0 && boostedWait < 3f) { s.Tick(0.01f); boostedWait += 0.01f; }
            Assert.Less(boostedWait, baseWait - 0.03f, "孤字助威应显著缩短周围友军出手间隔");
        }

        [Test]
        public void XiaoRangPenCompletesOrphanAndConvertsUnitToHero()
        {
            // 用法一：点孤字，右边紧邻有可放空地时当场挥毫补字成将
            var m = PoolMatch(HeroId.WuSong, HeroId.LinChong);
            var s = m.Player;
            Clear(s);
            var run1 = FindRun(s, 2, new CellPos(1, 0));
            s.Items.Pen = 3;
            s.Board.Pieces[run1.c, run1.r] = Piece.Hero('武', 2);
            s.RecomputeHeroes();
            Assert.IsTrue(s.PreviewPen(run1.c, run1.r, out char ch1, out var hd1, out bool isUnit1));
            Assert.AreEqual('松', ch1);
            Assert.AreEqual(HeroId.WuSong, hd1.Id);
            Assert.IsFalse(isUnit1);
            Assert.IsTrue(s.UsePen(run1.c, run1.r));
            Assert.AreEqual(1, s.Heroes.Count, "紧邻有空位应直接落笔拼出武松");
            Assert.AreEqual(HeroId.WuSong, s.Heroes[0].Def.Id);
            Assert.AreEqual(2, s.Heroes[0].Level, "补出的字继承孤字等级");

            // 用法二：找另一处两连可放格，点紧挨孤字「林」右侧的 3 级小兵，当场把小兵点化为 3 级「冲」合成林冲
            s.PenCd = 0f;
            CellPos run2 = default;
            bool foundRun2 = false;
            for (int r = 0; r < Board.Rows && !foundRun2; r++)
                for (int c = 0; c + 1 < Board.Cols && !foundRun2; c++)
                    if (s.Board.Placeable(c, r) && s.Board.Placeable(c + 1, r) &&
                        s.Board.Pieces[c, r] == null && s.Board.Pieces[c + 1, r] == null)
                    {
                        run2 = new CellPos(c, r);
                        foundRun2 = true;
                    }
            Assert.IsTrue(foundRun2);
            s.Board.Pieces[run2.c, run2.r] = Piece.Hero('林', 3);
            s.Board.Pieces[run2.c + 1, run2.r] = Piece.Unit(UnitKind.Dao, 3);
            s.RecomputeHeroes();
            Assert.IsTrue(s.PreviewPen(run2.c + 1, run2.r, out char ch2, out var hd2, out bool isUnit2));
            Assert.IsTrue(isUnit2);
            Assert.AreEqual('冲', ch2);
            Assert.AreEqual(HeroId.LinChong, hd2.Id);
            Assert.IsTrue(s.UsePen(run2.c + 1, run2.r));
            Assert.AreEqual(2, s.Heroes.Count, "小兵原地点化后应立即合成林冲");
            var lin = s.Heroes.Find(h => h.Def.Id == HeroId.LinChong);
            Assert.IsNotNull(lin);
            Assert.AreEqual(3, lin.Level, "点化保留小兵原有等级");

            // 用法三：当孤字四周被堵满无法直连落格时，代笔应把配对字稳稳送进山寨
            Clear(s);
            OpenAll(s);
            s.PenCd = 0f;
            for (int c = 0; c < Board.Cols; c++)
                for (int r = 0; r < Board.Rows; r++)
                    if (s.Board.Placeable(c, r)) s.Board.Pieces[c, r] = Piece.Unit(UnitKind.Gong, 1);
            s.Board.Pieces[run1.c, run1.r] = Piece.Hero('武', 1);
            s.RecomputeHeroes();
            Assert.IsTrue(s.UsePen(run1.c, run1.r));
            Assert.IsNotNull(s.Camp[0]);
            Assert.AreEqual('松', s.Camp[0].Char, "四周无空地时配对字应送入山寨");
        }

        [Test]
        public void BondTraitsGrantShieldUltCdrAndKillBuns()
        {
            // 1. 生死护义（铁牛与哥哥）：凑齐瞬间给宋江张开护体金盾
            var m1 = PoolMatch(HeroId.SongJiang, HeroId.LiKui);
            var s1 = m1.Player;
            Clear(s1);
            OpenAll(s1);
            Spell(s1, HeroId.SongJiang, 1);
            Spell(s1, HeroId.LiKui, 3);
            s1.RecomputeHeroes();
            Assert.IsTrue(s1.HasBondTrait(HeroId.LiKui, BondTrait.SwornGuard));
            Assert.GreaterOrEqual(s1.ShieldT, 2.4f, "生死护义结成瞬间为宋江张开护盾");

            // 2. 奇门借风（水火二将）：大招冷却缩短 20%
            var m2 = PoolMatch(HeroId.ShanTingGui, HeroId.WeiDingGuo);
            var s2 = m2.Player;
            Clear(s2);
            OpenAll(s2);
            Spell(s2, HeroId.ShanTingGui, 1);
            s2.RecomputeHeroes();
            float soloUlt = s2.UltMax(s2.Heroes[0]);
            Spell(s2, HeroId.WeiDingGuo, 3);
            s2.RecomputeHeroes();
            Assert.AreEqual(soloUlt * 0.8f, s2.UltMax(s2.Heroes[0]), 0.01f, "奇门借风缩短绝技冷却20%");

            // 3. 劫富犒军（十字坡夫妻）：斩头目额外得 3 炊饼
            var m3 = PoolMatch(HeroId.ZhangQingY, HeroId.SunErNiang);
            var s3 = m3.Player;
            Clear(s3);
            OpenAll(s3);
            Spell(s3, HeroId.ZhangQingY, 1);
            Spell(s3, HeroId.SunErNiang, 3);
            s3.RecomputeHeroes();
            Assert.IsTrue(s3.HasBondTrait(HeroId.ZhangQingY, BondTrait.BanditBuns));
        }

        [Test]
        public void NemesisDuelFiresOnceWhenBossEntersField()
        {
            var ch = Named("风雪山神庙");
            Assert.AreEqual(HeroId.LinChong, ch.Boss.Nemesis);
            var m = new Match(ch, 42);
            var s = m.Player;
            Clear(s);
            OpenAll(s);
            Spell(s, HeroId.LinChong, 2);
            s.RecomputeHeroes();
            s.Heroes[0].Cd = 0.8f;
            s.Heroes[0].UltCd = 10f;
            m.SpawnOn(s, EnemyKind.Boss, Tuning.SpawnCover + 0.5f);
            m.Events.Clear();
            s.Tick(0.02f);

            int duels = 0;
            string shout = "";
            foreach (var ev in m.Events)
                if (ev.Type == Ev.NemesisDuel) { duels++; shout = ev.Text; }
            Assert.AreEqual(1, duels, "宿命对决应触发一次");
            StringAssert.Contains("陆谦", shout);
            Assert.LessOrEqual(s.Heroes[0].UltCd, 5.1f, "宿命对决使绝技冷却减半");

            m.Events.Clear();
            s.Tick(0.1f);
            foreach (var ev in m.Events)
                Assert.AreNotEqual(Ev.NemesisDuel, ev.Type, "同一头目不重复刷屏");
        }

        [Test]
        public void HundredTwentyExpansionCovers72Main36BiosAnd12Campaigns()
        {
            Assert.AreEqual(72, ChapterDef.StoryCount, "一横：72回主线");
            Assert.AreEqual(36, ChapterDef.Bios.Length, "纵线一：36折好汉列传");
            Assert.AreEqual(12, ChapterDef.Campaigns.Length, "纵线二：12幕水泊名役");
            Assert.AreEqual(120, ChapterDef.GrandTotalCount, "总计百二十回立体章回");

            // 验证旧档 57 -> 72 映射严格递增且首尾精准
            Assert.AreEqual(57, ChapterDef.Legacy57To72.Length);
            Assert.AreEqual(0, ChapterDef.MigrateUnlocked57To72(0));
            Assert.AreEqual(72, ChapterDef.MigrateUnlocked57To72(57));
            for (int i = 1; i < ChapterDef.Legacy57To72.Length; i++)
                Assert.Greater(ChapterDef.Legacy57To72[i], ChapterDef.Legacy57To72[i - 1], "旧档映射序号须严格递增");

            // 验证 36 折好汉列传：池子精炼、克星能打、地图合法
            for (int i = 0; i < ChapterDef.Bios.Length; i++)
            {
                var b = ChapterDef.Bios[i];
                Assert.AreEqual(i, b.BioIndex);
                Assert.IsTrue(b.IsBio);
                Assert.That(b.Pool.Length, Is.InRange(2, 3), b.Name + " 列传应是小池专场");
                Assert.Contains(b.Boss.Nemesis, b.Pool, b.Name);
                Assert.IsFalse(HeroDef.Get(b.Boss.Nemesis).NoAttack, b.Name);
                Assert.Greater(new Board(b.Map).Path.Count, 10, b.Name);
            }

            // 验证 12 幕水泊名役：全部带战场天象规则且奖励兵器有效
            for (int i = 0; i < ChapterDef.Campaigns.Length; i++)
            {
                var c = ChapterDef.Campaigns[i];
                Assert.AreEqual(i, c.CampaignIndex);
                Assert.IsTrue(c.IsCampaign);
                Assert.AreNotEqual(BattleRule.None, c.Rule, c.Name + " 名役须有天象词缀");
                Assert.IsNotEmpty(c.RuleTitle);
                Assert.IsNotEmpty(c.RuleDesc);
                Assert.Contains(c.Boss.Nemesis, c.Pool, c.Name);
                Assert.IsFalse(HeroDef.Get(c.Boss.Nemesis).NoAttack, c.Name);
                var wp = HeroDef.Get(ChapterDef.CampaignMetas[i].RewardWeaponHero);
                Assert.IsNotEmpty(wp.Weapon, c.Name + " 首通奖励兵器不能为空");
                Assert.Greater(new Board(c.Map).Path.Count, 10, c.Name);
            }

            // 验证战场天象规则生效（如赤日炎炎开局+25炊饼，铁甲洪流长枪增伤）
            var sunMatch = new Match(ChapterDef.Campaigns[0], 11);
            Assert.AreEqual(Tuning.StartBuns + 25, sunMatch.Player.Buns, "赤日炎炎开局多25炊饼");

            var ironMatch = new Match(ChapterDef.Campaigns[7], 11);
            Assert.AreEqual(1.35f, ironMatch.Player.RuleHeroDamageMul(HeroDef.Get(HeroId.XuNing), false), 0.001f, "铁甲洪流枪系好汉+35%伤");

            // 验证每日一战带军司轮换加成
            var daily = ChapterDef.Daily(20261114);
            Assert.AreEqual(BattleRule.CorpsFocus, daily.Rule);
            Assert.AreNotEqual(CorpsKind.None, daily.Corps);
        }

        [Test]
        public void BioBuffsAndCampaignWeaponLookupWorkCorrectly()
        {
            // 1. 12 位列传主角都能反查组号、凝练定场诗与战场播报诗，其他好汉返回 -1
            for (int g = 0; g < ChapterDef.BioHeroes.Length; g++)
            {
                var ep = ChapterDef.BioHeroes[g];
                Assert.AreEqual(g, ChapterDef.BioGroupOf(ep.Hero));
                Assert.IsNotEmpty(ep.ShortPoem);
                Assert.IsNotEmpty(ep.Chant);

                // 三折按原著主线进度严格递进开启（首折=入伙当回，绝不提前剧透后期回目）
                int f0 = ChapterDef.Bios[g * 3].UnlockStoryIndex;
                int f1 = ChapterDef.Bios[g * 3 + 1].UnlockStoryIndex;
                int f2 = ChapterDef.Bios[g * 3 + 2].UnlockStoryIndex;
                Assert.AreEqual(ChapterDef.JoinChapter(ep.Hero), f0, ep.Hero + " 首折应在入伙当回即开启");
                Assert.Less(f0, f1, ep.Hero + " 第二折须晚于第一折");
                Assert.Less(f1, f2, ep.Hero + " 第三折须晚于第二折");
                Assert.Less(f2, ChapterDef.StoryCount);
            }
            Assert.AreEqual(-1, ChapterDef.BioGroupOf(HeroId.ShiQian));

            // 2. 列传数值克制不破平衡：前两折不加面板，三折圆满钤星宿金印仅象征性 +5% 威势，不缩减绝技冷却
            var loadout = new Loadout
            {
                BioTiers = new System.Collections.Generic.Dictionary<HeroId, int>
                {
                    [HeroId.LuZhiShen] = 2,
                    [HeroId.WuSong] = 3,
                }
            };
            var m = new Match(ChapterDef.All[16], 42, loadout);
            Assert.AreEqual(1.0f, m.Player.BioDamageMul(HeroId.LinChong), 0.001f);
            Assert.AreEqual(1.0f, m.Player.BioDamageMul(HeroId.LuZhiShen), 0.001f);
            Assert.AreEqual(1.0f, m.Player.BioUltCdMul(HeroId.LuZhiShen), 0.001f);
            Assert.AreEqual(1.05f, m.Player.BioDamageMul(HeroId.WuSong), 0.001f);
            Assert.AreEqual(1.0f, m.Player.BioUltCdMul(HeroId.WuSong), 0.001f);

            // 3. 12 幕水泊名役解锁时，奖励神兵的原主必然已在主线入伙，首通绝不落空
            for (int i = 0; i < ChapterDef.CampaignMetas.Length; i++)
            {
                var meta = ChapterDef.CampaignMetas[i];
                int joinAt = ChapterDef.JoinChapter(meta.RewardWeaponHero);
                Assert.GreaterOrEqual(joinAt, 0);
                Assert.LessOrEqual(joinAt, meta.UnlockStoryIndex, $"名役 {i} 解锁前原主须已入伙");
                Assert.AreEqual(i, ChapterDef.CampaignUnlockedByStory(meta.UnlockStoryIndex));
                Assert.IsNotEmpty(ChapterDef.CampaignWeaponBrief(i));
            }
            Assert.AreEqual(0, ChapterDef.CampaignForWeapon(HeroId.ShiJin));
            Assert.AreEqual(7, ChapterDef.CampaignForWeapon(HeroId.XuNing));

            // 4. 名役镇场神兵在未破阵开锋前不进主线随机掉落池；前期小池（如柴进庄）自动补凡器保底分母
            Assert.IsTrue(Weapons.IsSealedInCampaign(HeroId.LinChong, _ => false, 0), "未破风雪草料场前，丈八蛇矛封存于名役");
            Assert.IsFalse(Weapons.IsSealedInCampaign(HeroId.LinChong, cam => cam == 1, 0), "破阵开锋后，主线可掉丈八蛇矛升阶");
            Assert.IsFalse(Weapons.IsSealedInCampaign(HeroId.ChaiJin, _ => false, 0), "非名役神兵（丹书铁券）不受名役封存限制");

            var chaiJinPool = new List<HeroId> { HeroId.LinChong, HeroId.LuZhiShen, HeroId.ChaiJin };
            var earlyJoined = new List<HeroId>
            {
                HeroId.ShiJin, HeroId.ChenDa, HeroId.YangChun,
                HeroId.LuZhiShen, HeroId.LiZhong, HeroId.ZhouTong,
                HeroId.LinChong, HeroId.ChaiJin,
            };
            var dropPool = new List<HeroId>();
            Weapons.CollectStoryDropPool(
                new List<HeroId> { HeroId.LinChong, HeroId.ChaiJin },
                chaiJinPool,
                earlyJoined,
                id => earlyJoined.Contains(id),
                _ => false,
                _ => 0,
                dropPool);
            Assert.IsFalse(dropPool.Contains(HeroId.LinChong), "未开锋的丈八蛇矛不得混入普通掉落");
            Assert.IsFalse(dropPool.Contains(HeroId.LuZhiShen), "未开锋的水磨禅杖不得混入普通掉落");
            Assert.Contains(HeroId.ChaiJin, dropPool, "非名役神兵丹书铁券仍在候选内");
            Assert.GreaterOrEqual(dropPool.Count, 4, "柴进庄须补齐已入伙凡器保底分母，防止100%必出神兵");
            int totalW = 0;
            foreach (var hid in dropPool) totalW += Weapons.DropWeight(HeroDef.Get(hid).WGrade);
            Assert.GreaterOrEqual(totalW, 13, "神兵权重1应被凡器权重稀释，保住神兵稀有感");
        }

        [Test]
        public void ClubReward_CoinsStayInRangeAndRefreshNeverDrops()
        {
            ClubReward.CoinBounds(0, out int min0, out int max0);
            Assert.AreEqual(40, min0);
            Assert.AreEqual(70, max0);
            ClubReward.CoinBounds(10, out int min10, out int max10);
            Assert.AreEqual(50, min10);
            Assert.AreEqual(90, max10);
            ClubReward.CoinBounds(9999, out int minHi, out int maxHi);
            ClubReward.CoinBounds(ChapterDef.StoryCount, out int minCap, out int maxCap);
            Assert.AreEqual(minCap, minHi);
            Assert.AreEqual(maxCap, maxHi);

            ClubReward.Reseed(7);
            for (int i = 0; i < 40; i++)
            {
                int coins = ClubReward.RollCoins(0);
                Assert.GreaterOrEqual(coins, 40);
                Assert.LessOrEqual(coins, 70);
                Assert.AreEqual(0, coins % 5);
                Assert.AreEqual(0, ClubReward.RollStamina(4));
            }

            ClubReward.Reseed(3);
            int sawStamina = 0;
            for (int i = 0; i < 80; i++)
                if (ClubReward.RollStamina(5) == ClubReward.StaminaGrant) sawStamina++;
            Assert.Greater(sawStamina, 0);
            Assert.Less(sawStamina, 80);

            ClubReward.Improve(4, 40, 0, out int earlyCoins, out int earlyStam);
            Assert.Greater(earlyCoins, 40);
            Assert.AreEqual(0, earlyStam);
            ClubReward.Improve(5, 80, 0, out int cappedCoins, out int cappedStam);
            Assert.AreEqual(80, cappedCoins);
            Assert.AreEqual(ClubReward.StaminaGrant, cappedStam);
            ClubReward.Improve(5, 80, ClubReward.StaminaGrant, out int overCoins, out int overStam);
            Assert.AreEqual(85, overCoins);
            Assert.AreEqual(ClubReward.StaminaGrant, overStam);

            ClubReward.Reseed(11);
            for (int i = 0; i < 30; i++)
            {
                int coins = ClubReward.RollCoins(12);
                int stam = ClubReward.RollStamina(12);
                ClubReward.Improve(12, coins, stam, out int nextCoins, out int nextStam);
                Assert.GreaterOrEqual(nextCoins, coins);
                Assert.GreaterOrEqual(nextStam, stam);
                Assert.IsTrue(nextCoins > coins || nextStam > stam);
                ClubReward.Reroll(12, coins, stam, out int rolledCoins, out int rolledStam);
                Assert.Greater(rolledCoins, 0);
                Assert.AreEqual(0, rolledCoins % 5);
                Assert.IsTrue(rolledStam == 0 || rolledStam == ClubReward.StaminaGrant);
            }
        }

        [Test]
        public void GameClub_CumulativeChainAndDailyTasksHold()
        {
            var p = new ClubProgress();
            const string d1 = "20261129";
            const string d2 = "20261130";

            // 初始仅开放：入圈(0)、累计点赞1(1)、累计评论1(2)；后续累计档位与日常任务均受前置门控
            Assert.IsTrue(ClubReward.ShowBadge(p, d1));
            Assert.IsTrue(ClubReward.TaskUnlocked(p, 0));
            Assert.IsTrue(ClubReward.TaskUnlocked(p, 1));
            Assert.IsTrue(ClubReward.TaskUnlocked(p, 2));
            Assert.IsFalse(ClubReward.TaskUnlocked(p, 3));
            Assert.IsFalse(ClubReward.TaskUnlocked(p, 7));

            p.seen = 1;
            Assert.IsFalse(ClubReward.ShowBadge(p, d1));

            // 同步首日：入圈 + 点赞 2 + 评论 3 + 发帖 0
            Assert.IsTrue(ClubReward.SyncData(p, d1, true, 2, 3, 0));
            Assert.IsFalse(ClubReward.SyncData(p, d1, true, 2, 3, 0));
            Assert.AreEqual(1, p.joined);
            Assert.AreEqual(2, p.totalLikes);
            Assert.AreEqual(3, p.totalComments);
            Assert.IsTrue(ClubReward.ShowBadge(p, d1));

            // 未领取【加入微信游戏圈(0)】前，日常点赞(7)不可领；领取 0 后立即解锁并可领 7、8
            Assert.IsFalse(ClubReward.CanClaimTask(p, d1, 7));
            Assert.IsNotNull(ClubReward.MarkClaimed(p, d1, 0));
            Assert.IsTrue(ClubReward.TaskUnlocked(p, 7));
            Assert.IsTrue(ClubReward.CanClaimTask(p, d1, 7));
            Assert.IsNotNull(ClubReward.MarkClaimed(p, d1, 7));
            Assert.IsFalse(ClubReward.CanClaimTask(p, d1, 7));

            // 累计链：领完累计点赞1(1)后解锁累计点赞3(3)，当前累计 2/3 尚不可领
            Assert.IsFalse(ClubReward.CanClaimTask(p, d1, 3));
            Assert.IsNotNull(ClubReward.MarkClaimed(p, d1, 1));
            Assert.IsTrue(ClubReward.TaskUnlocked(p, 3));
            Assert.AreEqual(2, ClubReward.TaskValue(p, d1, 3));
            Assert.IsFalse(ClubReward.CanClaimTask(p, d1, 3));

            // 跨日：当日计数与日常已领掩码归零，累计计数与一次性已领保留
            ClubReward.EnsureDay(p, d2);
            Assert.AreEqual(0, p.dayLikes);
            Assert.AreEqual(2, p.totalLikes);
            Assert.IsFalse(ClubReward.TaskTaken(p, d2, 7));
            Assert.IsTrue(ClubReward.TaskTaken(p, d2, 0));

            // 次日新增点赞 3、评论 2、发帖 1 -> 累计点赞 5、累计评论 5，三级链与日常全部达标
            Assert.IsTrue(ClubReward.SyncData(p, d2, true, 3, 2, 1));
            Assert.AreEqual(5, p.totalLikes);
            Assert.AreEqual(5, p.totalComments);
            Assert.IsTrue(ClubReward.CanClaimTask(p, d2, 7));
            Assert.IsTrue(ClubReward.CanClaimTask(p, d2, 8));
            Assert.IsTrue(ClubReward.CanClaimTask(p, d2, 9));
            Assert.IsNotNull(ClubReward.MarkClaimed(p, d2, 3));
            Assert.IsNotNull(ClubReward.MarkClaimed(p, d2, 4));
            Assert.IsNotNull(ClubReward.MarkClaimed(p, d2, 2));
            Assert.IsNotNull(ClubReward.MarkClaimed(p, d2, 5));
            Assert.IsNotNull(ClubReward.MarkClaimed(p, d2, 6));
        }

        [Test]
        public void TimelyRainScalesWithRecruitCostAndGrantsHalfPriceWindow()
        {
            var m = NewMatch();
            var p = m.Player;
            p.RecruitCost = 24;
            p.Buns = 0;
            m.SpawnOn(p, EnemyKind.Zu, 1f);
            p.Enemies[0].Progress = 999f;
            m.Step(0.1f);

            Assert.AreEqual(2, p.Hearts);
            Assert.AreEqual(24, p.Buns, "及时雨补贴应不低于当前聚义费，确保掉心后必能翻盘补兵");
            Assert.Greater(p.RainDiscountT, 4f, "掉心应开启5秒半价聚义窗口");
            Assert.AreEqual(12, p.EffectiveRecruitCost, "半价窗口内聚义费减半");

            Clear(p);
            Assert.IsTrue(p.Recruit(), "半价窗口内应能直接聚义");
            Assert.AreEqual(12, p.Buns, "半价聚义只扣12炊饼，还剩12炊饼可继续周转");
            Assert.AreEqual(0f, p.RainDiscountT, 0.001f, "享受一次半价后窗口结束");
            Assert.AreEqual(24 + Tuning.CostStep, p.EffectiveRecruitCost);
        }

        [Test]
        public void OrphanCharMergingStacksAuraAndMaxHeroInfusionFillsUlt()
        {
            var m = PoolMatch(HeroId.WuSong);
            var p = m.Player;
            Clear(p);
            var at = FindRun(p, 3, new CellPos(1, 0));
            p.Board.Pieces[at.c, at.r] = Piece.Hero('武', 1);
            p.Camp[0] = Piece.Hero('武', 1);
            Assert.IsTrue(p.CampToCell(0, at.c, at.r), "孤字同字同阶可合成");
            Assert.AreEqual(2, p.Board.Pieces[at.c, at.r].Level);
            Assert.AreEqual(2, p.OrphanBoostersNear(at.c + 1, at.r), "二级孤字提供双层助威加速");

            // 成名至满级后再次灌注：瞬满绝技 + 犒赏3炊饼
            p.Board.Pieces[at.c, at.r] = Piece.Hero('武', UnitDef.MaxLevel);
            p.Board.Pieces[at.c + 1, at.r] = Piece.Hero('松', UnitDef.MaxLevel);
            p.RecomputeHeroes();
            Assert.AreEqual(UnitDef.MaxLevel, p.Heroes[0].Level);
            p.Heroes[0].UltCd = 9f;
            int beforeBuns = p.Buns;
            p.Camp[0] = Piece.Hero('武', 1);
            Assert.IsTrue(p.CampToCell(0, at.c, at.r));
            Assert.AreEqual(0f, p.Heroes[0].UltCd, 0.001f, "满级好汉灌注应瞬满绝技");
            Assert.AreEqual(beforeBuns + 3, p.Buns, "满级好汉灌注额外回馈3炊饼");
        }

        [Test]
        public void EliteBountyAndNewInteractiveItemsWork()
        {
            var m = NewMatch();
            m.Wave = 1;
            var p = m.Player;
            var r = m.Rival;
            Clear(p);
            Clear(r);

            // 同波捕头先登悬赏：先斩者得，后斩者同波不再重复领
            var sp = p.Board.Spawn;
            OpenAll(p);
            p.Board.Pieces[sp.c + 1, sp.r - 1] = Piece.Unit(UnitKind.Gong, 4);
            int pBuns = p.Buns;
            m.SpawnOn(p, EnemyKind.Bu, 0f);
            var pBu = p.Enemies[p.Enemies.Count - 1];
            pBu.Hp = 0.5f;
            pBu.Progress = Tuning.SpawnCover + 0.2f;
            m.Step(0.15f);
            bool sawBounty = false;
            foreach (var ev in m.Events) if (ev.Type == Ev.EliteBounty && ev.Side == 0) sawBounty = true;
            Assert.IsTrue(sawBounty, "我方先斩捕头应触发先登悬赏事件");
            Assert.GreaterOrEqual(p.Buns, pBuns + Tuning.EliteBountyBuns + 1, "我方先斩捕头应夺得先登悬赏炊饼");
            Assert.IsFalse(m.TryClaimEliteBounty(m.Wave), "同一波先登悬赏只能被夺取一次");

            // 梁山借粮：顺走宿敌炊饼 + 往对面投迷雾
            p.Items.JieLiang = 1;
            r.Buns = 20;
            int pBeforeSteal = p.Buns;
            Assert.IsTrue(p.UseJieLiang());
            Assert.AreEqual(14, r.Buns, "宿敌被借走6炊饼");
            Assert.AreEqual(pBeforeSteal + 6, p.Buns, "我方入账6炊饼");
            bool hasFog = false;
            for (int c = 0; c < Board.Cols; c++)
                for (int row = 0; row < Board.Rows; row++)
                    if (r.Board.Fog[c, row] > 0f) hasFog = true;
            Assert.IsTrue(hasFog, "宿敌棋盘被压上迷雾");

            // 擂鼓助威：敌我双方同享战鼓攻速，但仅己方好汉缩减绝技CD
            Clear(p);
            var at = FindRun(p, 2, new CellPos(1, 0));
            p.Board.Pieces[at.c, at.r] = Piece.Hero('史');
            p.Board.Pieces[at.c + 1, at.r] = Piece.Hero('进');
            p.RecomputeHeroes();
            p.Heroes[0].UltCd = 10f;
            p.Items.WarDrum = 1;
            Assert.IsTrue(p.UseWarDrum());
            Assert.Greater(p.WarDrumT, 7f);
            Assert.Greater(r.WarDrumT, 7f, "宿敌也同步进入战鼓狂热（双刃剑博弈）");
            Assert.Less(p.Heroes[0].UltCd, 7f, "己方好汉绝技额外大幅缩减冷却");
        }

        [Test]
        public void TraitorFleeAndWaterMarginEasterCombosTrigger()
        {
            var m = PoolMatch(HeroId.LinChong, HeroId.LuZhiShen, HeroId.WuSong, HeroId.WuDaLang, HeroId.WangYing, HeroId.HuSanNiang);
            var p = m.Player;
            Clear(p);
            m.Events.Clear();

            // 1. 鲁智深 + 林冲 同场结义彩蛋
            var r1 = FindRun(p, 3, new CellPos(1, 0));
            p.Board.Pieces[r1.c, r1.r] = Piece.Hero('鲁');
            p.Board.Pieces[r1.c + 1, r1.r] = Piece.Hero('智');
            p.Board.Pieces[r1.c + 2, r1.r] = Piece.Hero('深');
            var r2 = FindRun(p, 2, new CellPos(1, 0));
            p.Board.Pieces[r2.c, r2.r] = Piece.Hero('林');
            p.Board.Pieces[r2.c + 1, r2.r] = Piece.Hero('冲');
            p.RecomputeHeroes();
            bool sawLuLin = false;
            foreach (var ev in m.Events) if (ev.Type == Ev.EasterCombo && ev.Text.Contains("林教头")) sawLuLin = true;
            Assert.IsTrue(sawLuLin, "鲁智深与林冲同场应触发野猪林护友彩蛋");

            // 2. 奸臣高俅混入拼字：抱头鼠窜腾空两格 + 爆18炊饼买命钱 + 林冲绝技瞬满
            var r3 = FindRun(p, 2, new CellPos(1, 0));
            HeroInstance lin = null;
            foreach (var h in p.Heroes) if (h.Def.Id == HeroId.LinChong) lin = h;
            Assert.IsNotNull(lin);
            lin.UltCd = 9f;
            int bunsBefore = p.Buns;
            p.Board.Pieces[r3.c, r3.r] = Piece.Hero('高');
            p.Board.Pieces[r3.c + 1, r3.r] = Piece.Hero('俅');
            p.RecomputeHeroes();
            Assert.IsNull(p.Board.Pieces[r3.c, r3.r], "高俅鼠窜后应腾空格子");
            Assert.IsNull(p.Board.Pieces[r3.c + 1, r3.r], "高俅鼠窜后应腾空格子");
            Assert.AreEqual(bunsBefore + Tuning.TraitorBuns, p.Buns, "吓跑奸贼应爆出18炊饼买命钱");
            Assert.AreEqual(0f, lin.UltCd, 0.001f, "林冲见仇人高俅应怒火冲冠瞬满绝技");

            // 3. 武大郎 + 武松 兄弟同场：炊饼绝技额外加炊饼且武松暴起劈敌
            Clear(p);
            m.Events.Clear();
            var w1 = FindRun(p, 3, new CellPos(1, 0));
            p.Board.Pieces[w1.c, w1.r] = Piece.Hero('武');
            p.Board.Pieces[w1.c + 1, w1.r] = Piece.Hero('大');
            p.Board.Pieces[w1.c + 2, w1.r] = Piece.Hero('郎');
            var w2 = FindRun(p, 2, new CellPos(0, -1));
            p.Board.Pieces[w2.c, w2.r] = Piece.Hero('武');
            p.Board.Pieces[w2.c, w2.r - 1] = Piece.Hero('松');
            p.RecomputeHeroes();
            m.SpawnOn(p, EnemyKind.Bu, 0f);
            p.Enemies[0].Progress = Tuning.SpawnCover + 0.5f;
            float foeHpBefore = p.Enemies[0].Hp;
            foreach (var h in p.Heroes) if (h.Def.Id == HeroId.WuDaLang) h.UltCd = 0f;
            int bunsPreUlt = p.Buns;
            m.Step(0.05f);
            Assert.AreEqual(bunsPreUlt + HeroDef.Get(HeroId.WuDaLang).UltN + 2, p.Buns, "武松护兄应令武大郎炊饼额外+2");
            Assert.Less(p.Enemies[0].Hp, foeHpBefore, "武松护兄应顺势重劈场内恶敌");

            // 4. 王英 + 扈三娘 夫妻同场：套索绝技触发王英助威并为宋江加持护体
            Clear(p);
            m.Events.Clear();
            p.ShieldT = 0f;
            var h1 = FindRun(p, 3, new CellPos(1, 0));
            p.Board.Pieces[h1.c, h1.r] = Piece.Hero('扈');
            p.Board.Pieces[h1.c + 1, h1.r] = Piece.Hero('三');
            p.Board.Pieces[h1.c + 2, h1.r] = Piece.Hero('娘');
            var h2 = FindRun(p, 2, new CellPos(0, -1));
            p.Board.Pieces[h2.c, h2.r] = Piece.Hero('王');
            p.Board.Pieces[h2.c, h2.r - 1] = Piece.Hero('英');
            p.RecomputeHeroes();
            m.SpawnOn(p, EnemyKind.Bu, 0f);
            p.Enemies[0].Progress = Tuning.SpawnCover + 0.5f;
            foreach (var h in p.Heroes) if (h.Def.Id == HeroId.HuSanNiang) h.UltCd = 0f;
            m.Step(0.05f);
            Assert.Greater(p.ShieldT, 1f, "扈三娘红绵套索得王英助阵应为宋江提供护体");
        }

        [Test]
        public void SymmetricalCrossWallPressureWorksForBothSides()
        {
            var m = new Match(ChapterDef.All[10], 42);
            m.Wave = 3;
            var p = m.Player;
            var r = m.Rival;
            Clear(p);
            Clear(r);
            m.Events.Clear();

            // 1. 玩家合成 4 级兵 → 跨墙向宿敌投送「差」
            var a = FindRun(p, 2, new CellPos(1, 0));
            p.Board.Pieces[a.c, a.r] = Piece.Unit(UnitKind.Dao, 3);
            p.Board.Pieces[a.c + 1, a.r] = Piece.Unit(UnitKind.Dao, 3);
            int rivalEnemiesBefore = r.Enemies.Count;
            Assert.IsTrue(p.CellToCell(a.c, a.r, a.c + 1, a.r));
            Assert.AreEqual(rivalEnemiesBefore + 1, r.Enemies.Count, "我方合出四级兵应跨墙向宿敌投送奇兵");
            Assert.AreEqual(EnemyKind.Chai, r.Enemies[r.Enemies.Count - 1].Def.Kind);
            bool sawPlayerPressure = false;
            foreach (var ev in m.Events) if (ev.Type == Ev.Pressure && ev.Side == 0) sawPlayerPressure = true;
            Assert.IsTrue(sawPlayerPressure, "应发出我方跨墙施压事件");

            // 冷却期内连续合成不刷屏
            var b = FindRun(p, 2, new CellPos(1, 0));
            p.Board.Pieces[b.c, b.r] = Piece.Unit(UnitKind.Gong, 4);
            p.Board.Pieces[b.c + 1, b.r] = Piece.Unit(UnitKind.Gong, 4);
            Assert.IsTrue(p.CellToCell(b.c, b.r, b.c + 1, b.r));
            Assert.AreEqual(rivalEnemiesBefore + 1, r.Enemies.Count, "冷却期内连续合兵不应重复刷屏送怪");

            // 2. 宿敌对称合出 5 级兵 → 跨墙向玩家投送「甲」
            var ra = FindRun(r, 2, new CellPos(1, 0));
            r.Board.Pieces[ra.c, ra.r] = Piece.Unit(UnitKind.Qi, 4);
            r.Board.Pieces[ra.c + 1, ra.r] = Piece.Unit(UnitKind.Qi, 4);
            int playerEnemiesBefore = p.Enemies.Count;
            Assert.IsTrue(r.CellToCell(ra.c, ra.r, ra.c + 1, ra.r));
            Assert.AreEqual(playerEnemiesBefore + 1, p.Enemies.Count, "宿敌合出五级兵应对称向玩家投送重甲奇兵");
            Assert.AreEqual(EnemyKind.Jia, p.Enemies[p.Enemies.Count - 1].Def.Kind);

            // 3. 新手第 1 回（ch0）保护玩家不受宿敌跨墙奇袭
            var m0 = new Match(ChapterDef.All[0], 7);
            m0.Wave = 3;
            Clear(m0.Player);
            Clear(m0.Rival);
            var r0 = FindRun(m0.Rival, 2, new CellPos(1, 0));
            m0.Rival.Board.Pieces[r0.c, r0.r] = Piece.Unit(UnitKind.Dao, 3);
            m0.Rival.Board.Pieces[r0.c + 1, r0.r] = Piece.Unit(UnitKind.Dao, 3);
            int p0Before = m0.Player.Enemies.Count;
            m0.Rival.CellToCell(r0.c, r0.r, r0.c + 1, r0.r);
            Assert.AreEqual(p0Before, m0.Player.Enemies.Count, "第一回新手教学局宿敌不应对玩家跨墙偷袭");
        }

        [Test]
        public void DecreesAndRivalCounterDecreesWorkAndEscalate()
        {
            var m = new Match(ChapterDef.All[12], 123);
            m.AutoPauseOnDecree = true;
            // 推进到第 4 波触发军令三选一 + 宿敌同步反制
            float t = 0f;
            while (m.Wave < 4 && t < 180f && !m.Over)
            {
                m.Step(0.1f);
                m.Player.Hp = m.Player.MaxHp;
                m.Rival.Hp = m.Rival.MaxHp;
                t += 0.1f;
            }
            Assert.AreEqual(4, m.Wave, "应推进到第4波");
            Assert.IsTrue(m.HasPendingDecree, "第4波应弹出梁山军令三选一");
            Assert.AreEqual(3, m.PendingDecrees.Length, "每次应提供3条不重复军令");
            Assert.AreNotEqual(RivalDecreeId.None, m.PendingRivalDecree, "中后期回目宿敌应同步亮出反制军令");
            Assert.IsTrue(m.Hold, "开启 AutoPauseOnDecree 时弹窗期间应暂停模拟");

            // 重摇一次有效，第二次拒绝
            Assert.IsTrue(m.RerollDecrees());
            Assert.IsFalse(m.RerollDecrees(), "每轮军令最多重摇一次");

            var picked = m.PendingDecrees[1];
            var rivalPicked = m.PendingRivalDecree;
            Assert.IsTrue(m.PickDecree(1));
            Assert.IsFalse(m.HasPendingDecree);
            Assert.IsFalse(m.Hold, "选定军令后应立刻恢复战斗");
            Assert.IsTrue(m.Player.HasDecree(picked), "我方应激活所选军令");
            Assert.IsTrue(m.HasRivalDecree(rivalPicked), "宿敌反制军令应同步生效");

            // 验证全部 10 条军令的即时/持续效果可安全生效
            var m2 = new Match(ChapterDef.All[10], 77);
            Clear(m2.Player);
            var spot = FindRun(m2.Player, 2, new CellPos(1, 0));
            m2.Player.Board.Pieces[spot.c, spot.r] = Piece.Unit(UnitKind.Dao, 1);
            foreach (var def in DecreeDef.All) m2.Player.ApplyDecree(def.Id);
            Assert.AreEqual(DecreeDef.All.Length, m2.Player.Decrees.Count);
            Assert.GreaterOrEqual(m2.Player.Board.Pieces[spot.c, spot.r].Level, 2, "沙场点兵应立刻升级低阶兵");
        }

        [Test]
        public void WholeHeroMoveAndRearrangePreserveProgress()
        {
            var m = PoolMatch(HeroId.WuSong);
            var p = m.Player;
            Clear(p);
            OpenAll(p);

            var run = FindRun(p, 3, new CellPos(1, 0));
            p.Board.Pieces[run.c, run.r] = Piece.Hero('武', 2);
            p.Board.Pieces[run.c + 1, run.r] = Piece.Hero('松', 2);
            p.RecomputeHeroes();
            Assert.AreEqual(1, p.Heroes.Count);
            var h = p.Heroes[0];
            int origId = h.Id;
            h.Xp = 17.5f;
            h.UltCd = 2.5f;

            // 1. 整体右移一格（覆盖自身原位置）：好汉不断、ID/经验/绝技CD全保留
            Assert.IsTrue(p.TryMoveHero(h, 1, 0));
            Assert.AreEqual(1, p.Heroes.Count);
            Assert.AreEqual(origId, p.Heroes[0].Id, "整体平移不应重建好汉实例");
            Assert.AreEqual(17.5f, p.Heroes[0].Xp, 0.01f, "整体平移不应丢失经验");
            Assert.AreEqual(2.5f, p.Heroes[0].UltCd, 0.01f, "整体平移不应重置绝技蓄力");
            Assert.IsNull(p.Board.Pieces[run.c, run.r]);
            Assert.AreEqual('武', p.Board.Pieces[run.c + 1, run.r].Char);
            Assert.AreEqual('松', p.Board.Pieces[run.c + 2, run.r].Char);

            // 2. 拆开移入山寨再重新摆出：仍然继承上次累计的经验与绝技进度
            Assert.IsTrue(p.CellToCamp(run.c + 2, run.r, 0));
            Assert.AreEqual(0, p.Heroes.Count, "收回一字后应暂时拆散");
            Assert.IsTrue(p.CampToCell(0, run.c + 2, run.r));
            Assert.AreEqual(1, p.Heroes.Count, "重新摆回后应立刻成名");
            Assert.AreEqual(17.5f, p.Heroes[0].Xp, 0.01f, "拆开重排也应保留累计经验");
            Assert.AreEqual(2.5f, p.Heroes[0].UltCd, 0.01f, "拆开重排也应保留绝技蓄力进度");
        }

        [Test]
        public void GuestHeroPoolAndEarlyEndlessChallenge()
        {
            var ch = ChapterDef.All[10]; // 二龙山
            var built = ch.BuildPoolWithGuest(HeroId.WuSong);
            Assert.LessOrEqual(built.Length, 6, "带亲兵后卡池不得超限");
            Assert.Contains(HeroId.WuSong, built, "亲兵应编入我方卡池");
            Assert.Contains(ch.Boss.Nemesis, built, "本回克星必须保留");
            foreach (var j in ch.Joins) Assert.Contains(j, built, "本回入伙好汉必须保留");

            var loadout = new Loadout { GuestHero = (int)HeroId.WuSong };
            var m = new Match(ch, 55, loadout);
            bool playerHasWuSong = m.Player.Pool.Exists(h => h.Id == HeroId.WuSong);
            bool rivalHasWuSong = m.Rival.Pool.Exists(h => h.Id == HeroId.WuSong);
            Assert.IsTrue(playerHasWuSong, "玩家卡池应包含亲兵武松");
            Assert.IsFalse(rivalHasWuSong, "宿敌卡池应保持本回原貌，不复制玩家亲兵");

            // 聚义厅：第 2 阵起轮换天象，20 阵后持续递增难度
            var e1 = ChapterDef.Endless(1, new[] { HeroId.ShiJin, HeroId.LuZhiShen, HeroId.LinChong, HeroId.WuSong, HeroId.HuaRong }, 1);
            var e2 = ChapterDef.Endless(2, new[] { HeroId.ShiJin, HeroId.LuZhiShen, HeroId.LinChong, HeroId.WuSong, HeroId.HuaRong }, 1);
            var e20 = ChapterDef.Endless(20, new[] { HeroId.ShiJin, HeroId.LuZhiShen, HeroId.LinChong, HeroId.WuSong, HeroId.HuaRong }, 1);
            var e30 = ChapterDef.Endless(30, new[] { HeroId.ShiJin, HeroId.LuZhiShen, HeroId.LinChong, HeroId.WuSong, HeroId.HuaRong }, 1);
            Assert.AreNotEqual(BattleRule.None, e2.Rule, "聚义厅第2阵起应带轮换天象规则");
            Assert.Greater(e30.FoeHp, e20.FoeHp, "聚义厅超过20阵后仍应持续升压");
            Assert.Greater(e30.RivalIncome, e20.RivalIncome, "聚义厅超过20阵后宿敌经济仍应递增");
        }

        [Test]
        public void GrownPlayerWithDecreesAndGuestStillFacesChallenge()
        {
            // 验证核心平衡承诺：即便满配神兵 + 带亲兵 + 局内军令三选一，宿敌靠兵器天梯 + 跨墙施压 + 同步反制军令，仍不至于闭眼 100% 碾压！
            var maxed = new Loadout
            {
                GuestHero = (int)HeroId.WuSong,
                Rack = new List<int> { (int)HeroId.LinChong, (int)HeroId.WuSong, (int)HeroId.HuaRong, (int)HeroId.LuZhiShen, (int)HeroId.GuanSheng },
                RackLv = new List<int> { 5, 5, 5, 5, 5 },
            };
            int[] chapters = { 14, 27, 46, 71 };
            int wins = 0, total = 0;
            foreach (var ci in chapters)
            {
                for (int k = 0; k < 8; k++)
                {
                    uint seed = (uint)(ci * 997 + k * 53 + 17);
                    var m = new Match(ChapterDef.All[ci], seed, maxed);
                    var ai0 = new RivalAI(m.Player, 0.85f, seed + 1);
                    var ai1 = new RivalAI(m.Rival, m.Chapter.RivalSkill, seed + 2);
                    for (int step = 0; step < 3000 && !m.Over; step++)
                    {
                        if (m.HasPendingDecree) m.PickDecree(0);
                        ai0.Tick(0.1f);
                        ai1.Tick(0.1f);
                        m.Step(0.1f);
                    }
                    total++;
                    if (m.Over && m.Winner == 0) wins++;
                }
            }
            float rate = wins / (float)total;
            Assert.LessOrEqual(rate, 0.85f, $"满配+亲兵+军令胜率 {rate:P0} 过高：成长后仍须保留挑战度，不得闭眼碾压！");
            Assert.GreaterOrEqual(rate, 0.25f, $"满配+亲兵+军令胜率 {rate:P0} 过低：成长须有正反馈！");
        }

        [Test]
        public void LiveOpsSevenDayAndAdMilestonesRulesWork()
        {
            Assert.AreEqual(1, SevenDayRules.CurrentDay("20261205", "20261205"));
            Assert.AreEqual(3, SevenDayRules.CurrentDay("20261205", "20261207"));
            Assert.AreEqual(7, SevenDayRules.CurrentDay("20261201", "20261220"));

            int allMissionsMask = (1 << SevenDayRules.Missions.Length) - 1;
            Assert.GreaterOrEqual(SevenDayRules.TotalPoints(allMissionsMask), 150, "全部七日任务总积分须可达到 150 分终极大奖");

            Assert.AreEqual(0, AdMilestoneRules.ClaimableCount(0, 0));
            Assert.AreEqual(1, AdMilestoneRules.ClaimableCount(1, 0));
            Assert.AreEqual(2, AdMilestoneRules.ClaimableCount(3, 0));
            Assert.AreEqual(3, AdMilestoneRules.ClaimableCount(6, 0));
            Assert.AreEqual(4, AdMilestoneRules.ClaimableCount(10, 0));
            Assert.AreEqual(1, AdMilestoneRules.ClaimableCount(10, 0b0111));
        }

        [Test]
        public void LiveOpsOfflineAndBattlePassRulesWork()
        {
            Assert.AreEqual(0, OfflineRules.BaseCoins(300, 10), "不足 10 分钟不发离线粮饷");
            int oneHour = OfflineRules.BaseCoins(3600, 10);
            int twelveHours = OfflineRules.BaseCoins(3600 * 12, 10);
            int twentyHours = OfflineRules.BaseCoins(3600 * 20, 10);
            Assert.Greater(oneHour, 0);
            Assert.AreEqual(twelveHours, twentyHours, "离线粮饷须在 12 小时封顶");
            Assert.Greater(OfflineRules.AdCoins(3600 * 4, 10), OfflineRules.BaseCoins(3600 * 4, 10) * 2);
            Assert.IsFalse(OfflineRules.AdGrantsPen(3600 * 2));
            Assert.IsTrue(OfflineRules.AdGrantsPen(3600 * 4));

            var t0 = new System.DateTimeOffset(2026, 12, 5, 17, 0, 0, System.TimeSpan.FromHours(8));
            int s0 = BattlePassRules.SeasonId(t0);
            int s1 = BattlePassRules.SeasonId(t0.AddDays(14));
            Assert.AreEqual(s0 + 1, s1);
            Assert.That(BattlePassRules.DaysLeft(t0), Is.InRange(1, BattlePassRules.SeasonDays));
            Assert.AreEqual(5, BattlePassRules.LevelOf(550));
            Assert.AreEqual(BattlePassRules.MaxLevel, BattlePassRules.LevelOf(99999));
            Assert.AreEqual(3, BattlePassRules.ClaimableFreeCount(550, 0b00011));
        }

        [Test]
        public void LiveOpsWeekendBracketAndWeeklyThemeWork()
        {
            var friNoon = new System.DateTimeOffset(2026, 12, 4, 12, 0, 0, System.TimeSpan.FromHours(8));
            var friEve = new System.DateTimeOffset(2026, 12, 4, 19, 0, 0, System.TimeSpan.FromHours(8));
            var sat = new System.DateTimeOffset(2026, 12, 5, 16, 0, 0, System.TimeSpan.FromHours(8));
            Assert.IsFalse(WeekendBracketRules.IsWeekendPeak(friNoon));
            Assert.IsTrue(WeekendBracketRules.IsWeekendPeak(friEve));
            Assert.IsTrue(WeekendBracketRules.IsWeekendPeak(sat));

            int wkId = WeeklyThemeDef.WeekId(sat);
            var list = WeekendBracketRules.BuildBracket(wkId, 4, 650, "测试好汉", sat, out int myRank);
            Assert.AreEqual(WeekendBracketRules.GroupSize, list.Count);
            Assert.That(myRank, Is.InRange(1, WeekendBracketRules.GroupSize));
            Assert.IsTrue(list[myRank - 1].IsMe);
            for (int i = 1; i < list.Count; i++)
                Assert.GreaterOrEqual(list[i - 1].Score, list[i].Score, "20人冲阵榜须按分数降序排列");
        }

        [Test]
        public void DoubleDecreeAndRevengeBlessingLoadoutWork()
        {
            var lo = new Loadout { RevengeBuff = true, SevenDayBlessing = true, WeeklyTheme = 0 };
            var m0 = new Match(ChapterDef.All[0], 77, lo);
            // 开局 20 + 复仇30 + 祝福15 + 水泊周8 = 73，且自带 1 支萧让代笔
            Assert.AreEqual(Tuning.StartBuns + 30 + 15 + 8, m0.Player.Buns);
            Assert.AreEqual(1, m0.Player.Items.Pen);

            // 主线常规回（非速战回）在第 4 波弹出军令，测试「双令齐发」一次生效两条
            var m = new Match(ChapterDef.All[5], 88);
            m.Player.AddMaxHp(99);
            m.Rival.AddMaxHp(99);
            for (int i = 0; i < 1200 && !m.HasPendingDecree && !m.Over; i++) m.Step(0.1f);
            Assert.IsTrue(m.HasPendingDecree, "第4波应弹出军令三选一");
            Assert.IsTrue(m.PickTwoDecrees(0, 1));
            Assert.AreEqual(2, m.Player.Decrees.Count, "双令齐发应同时激活两条我军军令");
        }

        [Test]
        public void EndlessTiangangTrialEscalatesChallengeAndRewards()
        {
            var team = new[] { HeroId.ShiJin, HeroId.LuZhiShen, HeroId.LinChong, HeroId.WuSong, HeroId.HuaRong };
            var norm5 = ChapterDef.Endless(5, team, 19, false);
            var tg5 = ChapterDef.Endless(5, team, 19, true);
            Assert.IsFalse(norm5.TiangangTrial);
            Assert.IsTrue(tg5.TiangangTrial);
            Assert.Greater(tg5.FoeHp, norm5.FoeHp * 1.3f, "天罡试炼敌军血量须显著强化");
            Assert.Greater(tg5.RivalIncome, norm5.RivalIncome + 0.1f);
            Assert.AreEqual(1.5f, EndlessEscalationRules.CoinMultiplier(true), 0.001f);
            Assert.AreEqual(200, EndlessEscalationRules.WeekendScoreOnWin(true));

            // 验证第 5 阵常规与天罡试炼都在第 1 波亮出朝廷反制敕令
            var mNorm = new Match(norm5, 19);
            for (int i = 0; i < 200 && mNorm.Wave < 1; i++) mNorm.Step(0.1f);
            Assert.GreaterOrEqual(mNorm.RivalDecrees.Count, 1, "聚义厅第5阵第1波须自动亮出朝廷反制敕令");

            var mTg = new Match(tg5, 19);
            for (int i = 0; i < 200 && mTg.Wave < 1; i++) mTg.Step(0.1f);
            Assert.GreaterOrEqual(mTg.RivalDecrees.Count, 1, "天罡试炼第1波须自动亮出朝廷反制敕令");
        }
    }
}
