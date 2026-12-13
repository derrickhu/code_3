using System;
using System.Collections.Generic;

namespace Rescue.Sim
{
    public sealed class Match
    {
        public readonly ChapterDef Chapter;
        public readonly Side[] Sides = new Side[2];
        public readonly List<SimEvent> Events = new List<SimEvent>();

        public float Time;
        public int Wave;
        public bool Over;
        /// <summary>新手引导时冻结时间，玩家仍可操作。</summary>
        public bool Hold;
        public int Winner = -1;

        readonly Rng _waveRng;
        readonly List<EnemyKind> _queue = new List<EnemyKind>();
        int _qi;
        float _spawnT;
        float _interval;
        float _crowdScale = 1f;
        float _nextWaveT = Tuning.FirstWaveAt;
        int _nextEnemyId = 1;
        readonly HashSet<int> _eliteBountyWaves = new HashSet<int>();
        float _coopAllyGiftT = CoopRules.AllyAutoGiftInterval;

        /// <summary>局内「梁山军令三选一」当前待选列表（null 表示无待选）。</summary>
        public DecreeId[] PendingDecrees;
        /// <summary>宿敌与本轮军令同步亮出的反制军令（None 表示本回暂无反制）。</summary>
        public RivalDecreeId PendingRivalDecree;
        /// <summary>本局已激活的宿敌反制军令。</summary>
        public readonly List<RivalDecreeId> RivalDecrees = new List<RivalDecreeId>();
        public bool DecreeRerolled;
        /// <summary>真机/界面对局设为 true，弹出军令时自动暂停模拟；无界面单测保持 false 防阻塞。</summary>
        public bool AutoPauseOnDecree;

        public bool HasPendingDecree => PendingDecrees != null && PendingDecrees.Length > 0;
        public bool HasRivalDecree(RivalDecreeId id) => id != RivalDecreeId.None && RivalDecrees.Contains(id);

        /// <summary>同一波捕头的先登悬赏：两军谁先斩掉第一只捕头，谁独享赏钱。</summary>
        public bool TryClaimEliteBounty(int wave) => wave > 0 && _eliteBountyWaves.Add(wave);

        public Side Player => Sides[0];
        public Side Rival => Sides[1];

        public Match(ChapterDef chapter, uint seed, Loadout playerItems = null)
        {
            Chapter = chapter;
            _waveRng = new Rng(seed * 2654435761u + 17);
            Sides[0] = new Side(0, this, false, seed * 7 + 1, playerItems);
            Sides[1] = new Side(1, this, true, seed * 13 + 5, WeaponLadder.ForRival(chapter, WeaponLadder.Power(playerItems)));
            Sides[1].IncomeMul = chapter.RivalIncome;
            if (chapter.IsCoop)
            {
                // 结义共守模式：双人共享 6 颗心防线，上方义兄携带王牌名将并自动助阵
                Sides[0].MaxHp = Math.Max(Sides[0].MaxHp, CoopRules.SharedHearts);
                Sides[0].Hp = Sides[0].MaxHp;
                Sides[1].MaxHp = CoopRules.SharedHearts;
                Sides[1].Hp = CoopRules.SharedHearts;
                _nextWaveT = 7.5f;
            }
            else if (chapter.MaxWaves > 0) _nextWaveT = 8.5f;
        }

        public bool FinalWaveSpawned => Chapter.MaxWaves > 0 && Wave >= Chapter.MaxWaves && _qi >= _queue.Count;

        public float NextWaveIn => _qi < _queue.Count || (Chapter.MaxWaves > 0 && Wave >= Chapter.MaxWaves) ? 0 : Math.Max(0, _nextWaveT - Time);

        public void Step(float dt)
        {
            if (Over || Hold) return;
            Time += dt;

            bool canStartNext = Chapter.MaxWaves <= 0 || Wave < Chapter.MaxWaves;
            if (canStartNext && _qi >= _queue.Count && Time >= _nextWaveT) StartWave();
            if (_qi < _queue.Count)
            {
                _spawnT -= dt;
                if (_spawnT <= 0)
                {
                    var kind = _queue[_qi++];
                    foreach (var s in Sides) SpawnOn(s, kind, 0);
                    _spawnT = _interval;
                    if (_qi >= _queue.Count)
                        _nextWaveT = Time + (Chapter.MaxWaves > 0 ? 5.2f : Tuning.WaveGap(Wave));
                }
            }

            foreach (var s in Sides) s.Tick(dt);

            if (Chapter.IsCoop)
            {
                // 结义共守：上下双赛道共享梁山防线血量（取两者较低值同步），且义兄定期自动跨墙助饼
                int sharedHp = Math.Min(Player.Hp, Rival.Hp);
                if (sharedHp != Player.Hp) Player.Hp = sharedHp;
                if (sharedHp != Rival.Hp) Rival.Hp = sharedHp;
                _coopAllyGiftT -= dt;
                if (_coopAllyGiftT <= 0f && !Player.Dead)
                {
                    _coopAllyGiftT = CoopRules.AllyAutoGiftInterval;
                    Player.Buns += CoopRules.AllyAutoGiftBuns;
                    Events.Add(new SimEvent
                    {
                        Type = Ev.CoopGift,
                        Side = 1,
                        A = CoopRules.AllyAutoGiftBuns,
                        B = 0,
                        P = new V2(Board.Cols * 0.5f, Board.Rows * 0.5f),
                        Q = new V2(Board.Cols * 0.5f, Board.Rows * 0.5f),
                        Text = $"{Chapter.RivalName}跨墙送来 {CoopRules.AllyAutoGiftBuns} 炊饼！",
                    });
                }
                if (sharedHp <= 0)
                {
                    Over = true;
                    Winner = 1;
                    Events.Add(new SimEvent { Type = Ev.End, A = 1 });
                }
                else if (FinalWaveSpawned && !Player.HasAliveEnemy() && !Rival.HasAliveEnemy())
                {
                    Over = true;
                    Winner = 0;
                    Events.Add(new SimEvent { Type = Ev.End, A = 0 });
                }
                return;
            }

            bool p = Player.Dead, r = Rival.Dead;
            if (p || r)
            {
                Over = true;
                Winner = p && r ? (Player.Kills >= Rival.Kills ? 0 : 1) : p ? 1 : 0;
                Events.Add(new SimEvent { Type = Ev.End, A = Winner });
            }
            else if (FinalWaveSpawned && !Player.HasAliveEnemy())
            {
                Over = true;
                Winner = 0;
                Events.Add(new SimEvent { Type = Ev.End, A = 0 });
            }
        }

        void StartWave()
        {
            Wave++;
            _queue.Clear();
            _qi = 0;
            _spawnT = 0;
            _interval = Tuning.SpawnInterval(Wave);

            // 每波人少一点、单兵厚一点；后期人数封顶、单兵再变厚，总血量和收益不变，画面不至于糊成一片
            int crowd = Math.Min(6 + 3 * (Wave - 1) / 2, 33);
            int n = Math.Min(crowd, Tuning.MaxWaveCount);
            _crowdScale = (float)crowd / n;
            for (int i = 0; i < n; i++)
            {
                var k = EnemyKind.Zu;
                if (Chapter.Rule == BattleRule.IronCavalry && Wave >= 2 && _waveRng.Chance(0.32f)) k = EnemyKind.Jia;
                else if (Wave >= 3 && _waveRng.Chance(0.22f)) k = EnemyKind.Chai;
                else if (Wave >= 5 && _waveRng.Chance(0.22f)) k = EnemyKind.Jia;
                _queue.Add(k);
            }

            bool elite = Chapter.IsCoop ? (Wave >= 5 && Wave % 5 == 0)
                : Chapter.MaxWaves > 0 ? Wave == Chapter.MaxWaves - 1 : (Wave >= 6 && Wave % 3 == 0);
            if (elite)
            {
                int bu = Math.Max(1, Wave / 6);
                for (int i = 0; i < bu; i++) _queue.Insert(Math.Min(_queue.Count, (i + 1) * _queue.Count / (bu + 1)), EnemyKind.Bu);
            }
            bool boss = Chapter.IsCoop ? (Wave > 0 && Wave % 10 == 0)
                : Chapter.MaxWaves > 0 ? Wave == Chapter.MaxWaves : Wave % 8 == 0;
            if (boss) _queue.Add(EnemyKind.Boss);

            Events.Add(new SimEvent { Type = Ev.WaveStart, A = Wave, Side = -1 });
            if (elite) Events.Add(new SimEvent { Type = Ev.EliteWarn, A = Wave, Side = -1 });
            if (boss) Events.Add(new SimEvent { Type = Ev.BossSpawn, A = Wave, Side = -1, Text = Chapter.Boss.Name });
            if (HasRivalDecree(RivalDecreeId.CrossPressure) && !Player.Dead)
                SpawnOn(Player, EnemyKind.Jia, 0f);
            // 聚义厅升压保鲜：第5/10/15阵或「天罡试炼/炼狱天罡」第1波即亮出朝廷反制敕令，炼狱模式首波直接双敕令
            if (Chapter.IsEndless && Wave == 1 && (Chapter.Inferno || EndlessEscalationRules.OpeningRivalDecree(Chapter.Round, Chapter.TiangangTrial)))
            {
                TriggerEscalationRivalDecree();
                if (Chapter.Inferno) TriggerEscalationRivalDecree();
            }
            else if (Chapter.IsEndless && Chapter.TiangangTrial && Wave == 6)
                TriggerEscalationRivalDecree();
            bool offerWave = Chapter.IsCoop
                ? (Wave == 4 || Wave == 8 || Wave == 12 || Wave == 18 || Wave == 25 || Wave == 35)
                : (Chapter.MaxWaves == 0 && (Wave == 4 || Wave == 6 || Wave == 8 || (Chapter.IsEndless && Wave == 12)));
            if (!HasPendingDecree && offerWave)
                OpenDecreeOffer();
        }

        void TriggerEscalationRivalDecree()
        {
            var rPool = new List<RivalDecreeId>();
            for (int i = 1; i < RivalDecreeDef.All.Length; i++)
            {
                var rd = (RivalDecreeId)i;
                if (!RivalDecrees.Contains(rd)) rPool.Add(rd);
            }
            if (rPool.Count == 0) return;
            ApplyRivalDecree(rPool[_waveRng.Range(0, rPool.Count)]);
        }

        void OpenDecreeOffer()
        {
            var pool = new List<DecreeId>();
            foreach (var def in DecreeDef.All)
                if (!Player.HasDecree(def.Id)) pool.Add(def.Id);
            if (pool.Count == 0) return;
            int count = Math.Min(3, pool.Count);
            PendingDecrees = new DecreeId[count];
            int filled = 0;
            // 流派构筑保底倾向：若已选某流派 1–2 层尚未满 3 层质变，优先给 1 张同流派军令加速成型
            if (Player.DominantBuild(out var domPath, out int domTier) && domTier > 0 && domTier < 3)
            {
                var same = new List<DecreeId>();
                foreach (var id in pool)
                    if (DecreeDef.Get(id).Path == domPath) same.Add(id);
                if (same.Count > 0)
                {
                    var pick = same[_waveRng.Range(0, same.Count)];
                    PendingDecrees[filled++] = pick;
                    pool.Remove(pick);
                }
            }
            for (int i = filled; i < count; i++)
            {
                int ix = _waveRng.Range(0, pool.Count);
                PendingDecrees[i] = pool[ix];
                pool.RemoveAt(ix);
            }
            DecreeRerolled = false;

            PendingRivalDecree = RivalDecreeId.None;
            bool escalates = Chapter.Index >= 5 || Chapter.IsEndless || Chapter.IsCampaign || Chapter.IsBio || Chapter.IsDaily;
            if (escalates)
            {
                var rPool = new List<RivalDecreeId>();
                for (int i = 1; i < RivalDecreeDef.All.Length; i++)
                {
                    var rd = (RivalDecreeId)i;
                    if (!RivalDecrees.Contains(rd)) rPool.Add(rd);
                }
                if (rPool.Count > 0)
                    PendingRivalDecree = rPool[_waveRng.Range(0, rPool.Count)];
            }

            if (AutoPauseOnDecree) Hold = true;
            Events.Add(new SimEvent { Type = Ev.DecreeOffer, Side = 0, A = Wave, B = (int)PendingRivalDecree });
        }

        /// <summary>广告重摇当前三选一军令，每轮限一次。</summary>
        public bool RerollDecrees()
        {
            if (!HasPendingDecree || DecreeRerolled) return false;
            var current = new HashSet<DecreeId>(PendingDecrees);
            var fresh = new List<DecreeId>();
            var fallback = new List<DecreeId>();
            foreach (var def in DecreeDef.All)
            {
                if (Player.HasDecree(def.Id)) continue;
                if (!current.Contains(def.Id)) fresh.Add(def.Id);
                else fallback.Add(def.Id);
            }
            int count = Math.Min(3, fresh.Count + fallback.Count);
            if (count == 0) return false;
            var next = new DecreeId[count];
            for (int i = 0; i < count; i++)
            {
                var src = fresh.Count > 0 ? fresh : fallback;
                int ix = _waveRng.Range(0, src.Count);
                next[i] = src[ix];
                src.RemoveAt(ix);
            }
            PendingDecrees = next;
            DecreeRerolled = true;
            return true;
        }

        /// <summary>玩家选定一条梁山军令；若有宿敌反制军令则同步生效。</summary>
        public bool PickDecree(int choiceIndex)
        {
            if (!HasPendingDecree || choiceIndex < 0 || choiceIndex >= PendingDecrees.Length) return false;
            var chosen = PendingDecrees[choiceIndex];
            var rivalOrder = PendingRivalDecree;
            PendingDecrees = null;
            PendingRivalDecree = RivalDecreeId.None;
            DecreeRerolled = false;

            Player.ApplyDecree(chosen);
            if (rivalOrder != RivalDecreeId.None) ApplyRivalDecree(rivalOrder);
            if (AutoPauseOnDecree) Hold = false;
            return true;
        }

        /// <summary>看激励视频「双令齐发」：一次同时激活当前候选中的前两条军令，高燃爽感点位。</summary>
        public bool PickTwoDecrees(int indexA = 0, int indexB = 1)
        {
            if (!HasPendingDecree || PendingDecrees.Length < 2) return false;
            if (indexA < 0 || indexA >= PendingDecrees.Length || indexB < 0 || indexB >= PendingDecrees.Length || indexA == indexB) return false;
            var a = PendingDecrees[indexA];
            var b = PendingDecrees[indexB];
            var rivalOrder = PendingRivalDecree;
            PendingDecrees = null;
            PendingRivalDecree = RivalDecreeId.None;
            DecreeRerolled = false;

            Player.ApplyDecree(a);
            Player.ApplyDecree(b);
            if (rivalOrder != RivalDecreeId.None) ApplyRivalDecree(rivalOrder);
            if (AutoPauseOnDecree) Hold = false;
            return true;
        }

        void ApplyRivalDecree(RivalDecreeId rd)
        {
            if (rd == RivalDecreeId.None || RivalDecrees.Contains(rd)) return;
            RivalDecrees.Add(rd);
            if (rd == RivalDecreeId.RivalReinforce)
            {
                Rival.IncomeMul += 0.10f;
                Rival.TrySendPressure(EnemyKind.Jia, new V2(Board.Cols * 0.5f, Board.Rows * 0.5f), "宿敌奇兵突袭", true);
                Rival.TrySendPressure(EnemyKind.Chai, new V2(Board.Cols * 0.5f, Board.Rows * 0.5f), "宿敌奇兵突袭", true);
            }
            else if (rd == RivalDecreeId.BossFury)
            {
                foreach (var e in Player.Enemies)
                    if (!e.Dead && e.IsBig) { e.MaxHp *= 1.18f; e.Hp *= 1.18f; }
            }
            Events.Add(new SimEvent
            {
                Type = Ev.DecreePicked,
                Side = 1,
                A = (int)rd,
                Flag = 1,
                Text = RivalDecreeDef.Get(rd).Name,
            });
        }

        public Enemy SpawnOn(Side s, EnemyKind kind, float progress)
        {
            if (s.Dead) return null;
            var def = EnemyDef.Get(kind);
            float hp = Tuning.WaveHp(Math.Max(1, Wave)) * def.HpMul;
            bool grunt = kind == EnemyKind.Zu || kind == EnemyKind.Chai || kind == EnemyKind.Jia;
            float scale = grunt ? _crowdScale : 1f;
            hp *= scale;
            hp *= Chapter.FoeHp;
            if (!grunt && HasRivalDecree(RivalDecreeId.BossFury)) hp *= 1.18f;
            var e = new Enemy
            {
                Id = _nextEnemyId++,
                Def = def,
                Hp = hp,
                MaxHp = hp,
                RewardMul = Tuning.KillGold,
                // 人挤进同一波时单兵更厚，漏过去仍只扣这只兵自己的心。
                LeakDamage = def.LeakDamage,
                Progress = progress,
                Glyph = def.Glyph,
                SkillT = 3f,
            };
            if (kind == EnemyKind.Boss)
            {
                e.Boss = Chapter.Boss;
                e.Glyph = Chapter.Boss.Name;
            }
            s.AddEnemy(e);
            return e;
        }
    }
}
