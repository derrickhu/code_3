using System;
using System.Collections.Generic;

namespace Rescue.Sim
{
    public sealed class Enemy
    {
        public int Id;
        public EnemyDef Def;
        public BossDef Boss;
        public string Glyph;
        public float Hp, MaxHp;
        public float Progress;
        public V2 Pos;
        public float StunT, HasteT, SkillT;
        /// <summary>头目：轮到第几门绝技、是否已狂暴、冲阵剩余秒数。</summary>
        public int SkillIx;
        public bool Enraged;
        public float DashT;
        public float RewardMul = 1f;
        public int LeakDamage;
        public bool Dead;
        /// <summary>被钩镰枪绊住，剩余秒数。期间走得慢。</summary>
        public float SlowT;
        /// <summary>已经挨过祖传宝刀的头一下。</summary>
        public bool Cut;

        public bool IsBig => Def.Kind == EnemyKind.Bu || Def.Kind == EnemyKind.Boss;
        /// <summary>还在出兵口草堆里，没走到看得见的路上。</summary>
        public bool InBrush => Progress < Tuning.SpawnCover;
    }

    /// <summary>十字坡酒店买来的道具，带进下一局。</summary>
    public sealed class Loadout
    {
        public bool Gang;
        public bool Flag;
        public bool Marsh;
        public bool Stele;
        public int MengHan;
        public int TianShu;
        public int Baozi;
        public bool Xuming;
        public int Shovels;
        public int Fu;
        public int Trap;
        /// <summary>萧让代笔：拖到孤字上定向招来配对好汉字，拖到普通小兵上当场点化为所缺配对字。</summary>
        public int Pen;
        /// <summary>梁山借粮：顺走宿敌炊饼并在其阵地布下迷雾。</summary>
        public int JieLiang;
        /// <summary>擂鼓助威（双向博弈）：敌我双方全场攻速同涨，我方好汉额外缩减绝技冷却。</summary>
        public int WarDrum;
        public bool Far;
        /// <summary>十字坡灶：开局摆一张灶，慢慢出炊饼。</summary>
        public bool Stove;
        /// <summary>招贤酒：聚义时好汉字更常出现。</summary>
        public bool Wine;
        /// <summary>兵器架，按顺序发：值是兵器出自谁。局里凑出好汉时自动领一件。</summary>
        public List<int> Rack;
        /// <summary>和 Rack 对齐，每件兵器的阶数。</summary>
        public List<int> RackLv;
        /// <summary>已通晓好汉列传折数（1~3）：三折圆满解锁星宿金印与定场诗，仅赋予 +5% 纪念性威势，不破坏平衡。</summary>
        public Dictionary<HeroId, int> BioTiers;
        /// <summary>主线「亲兵点将位」：带入 1 名已入伙好汉进入主线我方卡池（-1 表示不带）。</summary>
        public int GuestHero = -1;
        /// <summary>保星复仇借兵 Buff（由战败看广告保星赋予，下局开局自带 +30 炊饼与 1 支萧让代笔）。</summary>
        public bool RevengeBuff;
        /// <summary>七日聚义终奖永久祝福（开局多 15 炊饼）。</summary>
        public bool SevenDayBlessing;
        /// <summary>本周全服主题周序号（0..3，见 WeeklyThemeDef）。</summary>
        public int WeeklyTheme = -1;
        /// <summary>v1.3.0 永久镇寨宝物等级（itemId -> 1..10；缺省按布尔开关折算 1 级，100% 向后兼容）。</summary>
        public Dictionary<int, int> RelicLevels;
        /// <summary>v1.3.0 好汉升星等级（HeroId -> 1..5；缺省 1★）。</summary>
        public Dictionary<HeroId, int> HeroStars;
        /// <summary>v1.3.2 好友裂变「借义兄助战」：本局额外注入卡池并携 2 级金将首字开局的义兄（-1 表示无）。</summary>
        public int AssistHero = -1;
        public int AssistStar = SocialAssistRules.MinAssistStar;
        public string AssistOwner = "";
        /// <summary>v1.3.7 兵器铸魂双词条（weaponHeroId -> [slot0, slot1]）。</summary>
        public Dictionary<int, int[]> WeaponSouls;

        public int RelicLv(int itemId, bool ownedFlag)
        {
            if (!ownedFlag) return 0;
            if (RelicLevels != null && RelicLevels.TryGetValue(itemId, out int lv) && lv > 0)
                return MetaGrowth.ClampRelicLv(lv);
            return 1;
        }

        public int HeroStar(HeroId id)
        {
            int st = 1;
            if (HeroStars != null && HeroStars.TryGetValue(id, out int saved) && saved > 1)
                st = MetaGrowth.ClampStar(saved);
            if (AssistHero >= 0 && (int)id == AssistHero)
                st = Math.Max(st, SocialAssistRules.ClampAssistStar(AssistStar));
            return st;
        }
    }

    public sealed class Side
    {
        public readonly int Index;
        public readonly Match M;
        public readonly Board Board;
        public readonly bool Mirrored;
        public readonly Piece[] Camp = new Piece[Tuning.CampSlots];
        public readonly List<Enemy> Enemies = new List<Enemy>();
        public List<HeroInstance> Heroes = new List<HeroInstance>();
        public readonly HashSet<HeroId> FormedEver = new HashSet<HeroId>();
        public readonly List<HeroDef> Pool = new List<HeroDef>();
        public readonly Loadout Items;

        public int Buns = Tuning.StartBuns;
        public int RecruitCost = Tuning.StartCost;
        public int Recruits;
        public int MaxHp = Tuning.MaxHp;
        public int Hp = Tuning.MaxHp;
        public int Kills;
        /// <summary>山寨塞不下的铲子先存着，有空位自动补进去。</summary>
        public int ShovelStock;
        public bool RescueUsed;
        /// <summary>第一回新手引导对局：前两手聚义保底发成对的「史进」「朱武」与同级刀兵，手把手教会凑好汉与合兵。</summary>
        public bool TutorialScript;
        public float ShieldT;
        HeroInstance _curHero;
        public int Rains;
        /// <summary>击杀收入倍率：对手难度的主要旋钮。</summary>
        public float IncomeMul = 1f;
        float _incomeAcc;
        public float EnemySlowT;
        /// <summary>头目妖雨：全场出手变慢。</summary>
        public float RainT;
        readonly List<float> _graves = new List<float>();
        public float HasteAllT;
        public float ItemHasteT;
        /// <summary>擂鼓助威：双向战鼓生效剩余秒数。</summary>
        public float WarDrumT;
        /// <summary>及时雨触发后的聚义半价窗口剩余秒数（五秒内下一次聚义半价）。</summary>
        public float RainDiscountT;
        /// <summary>主动道具各自的冷却，转完才能再放一次。</summary>
        public float MengCd, BaoziCd, ShuCd, FuCd, TrapCd, PenCd, JieLiangCd, WarDrumCd;
        float _steleCd;
        float _pressureCd;
        bool _traitorDealt;
        bool _luLinTriggered;
        /// <summary>v1.3.1 局内聚义豪赌：连未大吉保底计数与累计次数。</summary>
        public int GambleFailStreak;
        public int GamblesTotal;
        /// <summary>v1.3.1 双将合体绝技：当前冷却与累计释放次数（首次双将同场即刻满能量就绪）。</summary>
        public float ComboCd;
        public int CombosCast;
        /// <summary>v1.3.7 结义共守跨墙传饼冷却与累计赠饼次数。</summary>
        public float CoopGiftCd;
        public int CoopGiftsSent;

        /// <summary>本局已选中的「梁山军令」。</summary>
        public readonly List<DecreeId> Decrees = new List<DecreeId>();
        public bool HasDecree(DecreeId d) => Decrees.Contains(d);
        int _decreeKillAcc;
        int _thunderAcc, _blazeAcc, _volleyAcc, _bladeAcc;
        float _blazeBurstCd;
        bool _inBuildProc;

        /// <summary>v1.3.6 某条肉鸽流派当前叠加层数（上限 3 层触发天罡质变）。</summary>
        public int BuildTier(BuildPath path)
        {
            int n = 0;
            for (int i = 0; i < Decrees.Count; i++)
                if (DecreeDef.Get(Decrees[i]).Path == path) n++;
            return n > 3 ? 3 : n;
        }

        /// <summary>查询当前我方层数最高的肉鸽流派（层数>0时返回 true）。</summary>
        public bool DominantBuild(out BuildPath path, out int tier)
        {
            path = BuildPath.Thunder;
            tier = 0;
            for (int i = 0; i < 4; i++)
            {
                var p = (BuildPath)i;
                int t = BuildTier(p);
                if (t > tier) { tier = t; path = p; }
            }
            return tier > 0;
        }
        readonly HashSet<HeroId> _pressureHeroes = new HashSet<HeroId>();
        readonly Dictionary<HeroId, (float xp, float ultCd)> _heroProgress = new Dictionary<HeroId, (float, float)>();

        readonly Rng _rng;
        readonly Dictionary<int, float> _unitCd = new Dictionary<int, float>();
        readonly List<KeyValuePair<char, float>> _charWeights = new List<KeyValuePair<char, float>>();
        float[,] _aura = NewAura();
        int[,] _orphanCount = new int[Board.Cols, Board.Rows];
        float _teamCd = 1f;
        int _sinceGold;
        readonly List<HeroInstance> _bunsHeroes = new List<HeroInstance>();
        readonly Dictionary<HeroId, float> _bondDmg = new Dictionary<HeroId, float>();
        readonly Dictionary<HeroId, HashSet<BondTrait>> _bondTraits = new Dictionary<HeroId, HashSet<BondTrait>>();
        readonly Dictionary<HeroId, int> _bondKillAcc = new Dictionary<HeroId, int>();
        int _ruleKillAcc;
        readonly HashSet<HeroId> _dueledNemesis = new HashSet<HeroId>();
        readonly Dictionary<HeroId, float> _duelHaste = new Dictionary<HeroId, float>();
        /// <summary>谁领了兵器架上的第几件。</summary>
        readonly Dictionary<HeroId, int> _wear = new Dictionary<HeroId, int>();
        /// <summary>当前凑齐的羁绊。</summary>
        public readonly List<Bond> ActiveBonds = new List<Bond>();
        public readonly HashSet<string> BondsEver = new HashSet<string>();
        public float RallyT;

        static float[,] NewAura()
        {
            var a = new float[Board.Cols, Board.Rows];
            for (int c = 0; c < Board.Cols; c++)
                for (int r = 0; r < Board.Rows; r++) a[c, r] = 1f;
            return a;
        }

        public bool Dead => Hp <= 0;
        public int Hearts => (Hp + Tuning.HeartHp - 1) / Tuning.HeartHp;

        public Side(int index, Match m, bool mirrored, uint seed, Loadout items)
        {
            Index = index;
            M = m;
            Mirrored = mirrored;
            Items = items ?? new Loadout();
            Board = new Board(m.Chapter.Map);
            _rng = new Rng(seed);
            HeroId[] rawPool = m.Chapter.Pool;
            if (index == 0 && !m.Chapter.IsEndless && !m.Chapter.IsBio && !m.Chapter.IsCampaign && !m.Chapter.IsDaily
                && Items.GuestHero >= 0 && Items.GuestHero < HeroDef.All.Length)
                rawPool = m.Chapter.BuildPoolWithGuest((HeroId)Items.GuestHero);
            foreach (var id in rawPool) Pool.Add(HeroDef.Get(id));

            HeroDef assistDef = null;
            if (index == 0 && SocialAssistRules.IsValidBorrowHero(Items.AssistHero))
            {
                assistDef = HeroDef.Get((HeroId)Items.AssistHero);
                bool inPool = false;
                for (int i = 0; i < Pool.Count; i++)
                    if (Pool[i].Id == assistDef.Id) { inPool = true; break; }
                if (!inPool) Pool.Add(assistDef);
            }

            var weights = new Dictionary<char, float>();
            foreach (var h in Pool)
                foreach (var ch in h.Name)
                {
                    weights.TryGetValue(ch, out var w);
                    weights[ch] = w + (h.Hidden ? 0.3f : 1f);
                }
            foreach (var kv in weights) _charWeights.Add(kv);
            _charWeights.Sort((a, b) => a.Key.CompareTo(b.Key));

            if (Items.Gang) Buns += MetaGrowth.GangBuns(Items.RelicLv(0, Items.Gang));
            if (Items.RevengeBuff) { Buns += 30; Items.Pen += 1; }
            if (Items.SevenDayBlessing) Buns += 15;
            if (assistDef != null) Buns += SocialAssistRules.AssistStartBuns;
            if (index == 0 && Items.WeeklyTheme == 0) Buns += 8;
            if (m.Chapter.Rule == BattleRule.ScorchingSun) Buns += 25;
            if (Items.Xuming) AddMaxHp(MetaGrowth.XumingHearts(Items.RelicLv(7, Items.Xuming)));
            ShovelStock = Items.Shovels > 0 ? Math.Max(Items.Shovels, MetaGrowth.ShovelCount(Items.RelicLv(8, true))) : 0;
            FillShovels();
            if (assistDef != null)
            {
                for (int i = 0; i < Camp.Length; i++)
                {
                    if (Camp[i] == null)
                    {
                        Camp[i] = Piece.Hero(assistDef.Name[0], SocialAssistRules.AssistStartCharLevel);
                        break;
                    }
                }
            }
            _stovePending = Items.Stove;
            PlaceStove();
        }

        // ───────────── 十字坡灶 ─────────────

        bool _stovePending;
        float _stoveT;
        /// <summary>这一局灶已经出了多少炊饼。记在山寨上，不记在灶上，挪灶不会重新计数。</summary>
        public int StoveMade;

        public static int StoveCapAt(int level) => Tuning.StoveCap[Math.Max(1, Math.Min(Tuning.StoveMaxLevel, level)) - 1];

        /// <summary>灶落在离官兵路最远的空地上。没有空地就等有了再摆。</summary>
        void PlaceStove()
        {
            if (!_stovePending) return;
            int best = int.MaxValue, bc = -1, br = -1;
            for (int r = 0; r < Board.Rows; r++)
                for (int c = 0; c < Board.Cols; c++)
                {
                    if (!Board.Placeable(c, r) || Board.Pieces[c, r] != null) continue;
                    int near = 0;
                    for (int dc = -1; dc <= 1; dc++)
                        for (int dr = -1; dr <= 1; dr++)
                            if (Board.InBounds(c + dc, r + dr) && Board.Cells[c + dc, r + dr] == Cell.Path) near++;
                    if (near < best) { best = near; bc = c; br = r; }
                }
            if (bc < 0) return;
            _stovePending = false;
            Board.Pieces[bc, br] = Piece.Stove();
        }

        public bool FindStove(out int sc, out int sr)
        {
            for (int c = 0; c < Board.Cols; c++)
                for (int r = 0; r < Board.Rows; r++)
                    if (Board.Pieces[c, r] != null && Board.Pieces[c, r].Type == PieceType.Stove) { sc = c; sr = r; return true; }
            sc = sr = -1;
            return false;
        }

        void TickStove(float dt)
        {
            if (_stovePending) PlaceStove();
            if (!FindStove(out int c, out int r)) return;
            var p = Board.Pieces[c, r];
            int lv = Math.Max(1, Math.Min(Tuning.StoveMaxLevel, p.Level));
            int cap = (int)Math.Round(StoveCapAt(lv) * MetaGrowth.StoveCapMul(Items.RelicLv(12, Items.Stove)));
            if (StoveMade >= cap || Disabled(p, c, r)) return;
            _stoveT += dt;
            float gap = Tuning.StoveGap[lv - 1];
            if (_stoveT < gap) return;
            _stoveT -= gap;
            int n = Math.Min(Tuning.StoveYield[lv - 1], cap - StoveMade);
            StoveMade += n;
            Buns += n;
            Emit(new SimEvent { Type = Ev.Buns, Val = n, P = new CellPos(c, r).Center, A = p.Id, Flag = 2 });
        }

        public int MaxHearts => (MaxHp + Tuning.HeartHp - 1) / Tuning.HeartHp;

        public void AddMaxHp(int n)
        {
            MaxHp += n;
            Hp += n;
        }

        /// <summary>危急：官兵快摸到宋江，或者只剩最后一颗心。只用来换紧张的曲子。</summary>
        public bool InDanger
        {
            get
            {
                if (Dead || M.Over) return false;
                if (Hearts <= 1) return true;
                return AtTheGate;
            }
        }

        /// <summary>有官兵沿路快走到宋江跟前。「危」字和救命广告都看这个。柴进庄这类图路口就在宋江头顶，直线很近，但要绕完整条路，不能按直线算。</summary>
        public bool AtTheGate
        {
            get
            {
                if (Dead || M.Over) return false;
                foreach (var e in Enemies)
                    if (!e.Dead && !e.InBrush && Board.PathLength - e.Progress < Tuning.GateRange) return true;
                return false;
            }
        }

        public void GrantShovels(int n)
        {
            ShovelStock += n;
            FillShovels();
            Emit(new SimEvent { Type = Ev.Shovels, Val = n });
        }

        void FillShovels()
        {
            for (int i = 0; i < Camp.Length && ShovelStock > 0; i++)
                if (Camp[i] == null) { Camp[i] = Piece.Shovel(); ShovelStock--; }
        }

        bool HasShovel()
        {
            if (ShovelStock > 0) return true;
            foreach (var p in Camp) if (p != null && p.Type == PieceType.Shovel) return true;
            return false;
        }

        public bool HasAliveEnemy()
        {
            foreach (var e in Enemies) if (!e.Dead) return true;
            return false;
        }

        /// <summary>请公孙胜作法：场上官兵推回路口定住片刻、宋江金光护体、补炊饼并助至多两员在场兵丁升一阶，确保翻盘。一局一次。</summary>
        public bool Rescue()
        {
            if (RescueUsed || Dead || M.Over) return false;
            RescueUsed = true;
            var alive = new List<Enemy>();
            foreach (var e in Enemies) if (!e.Dead) alive.Add(e);
            alive.Sort((a, b) => a.Progress.CompareTo(b.Progress));
            float front = Tuning.SpawnCover + 0.05f;
            float limit = Math.Max(front, Board.PathLength - 1.5f);
            float cursor = front;
            foreach (var e in alive)
            {
                float dest = Math.Min(cursor, limit);
                if (e.Progress > dest)
                {
                    e.Progress = dest;
                    e.Pos = Board.PosAt(e.Progress);
                    e.HasteT = 0f;
                }
                e.StunT = Math.Max(e.StunT, 1.3f);
                cursor += 0.32f;
            }
            ShieldT = Math.Max(ShieldT, 4f);
            Buns += 12;
            PromoteUnitsOnBoard(2);
            Emit(new SimEvent { Type = Ev.Rescue, P = Board.Goal.Center, Val = alive.Count });
            return true;
        }

        int PromoteUnitsOnBoard(int maxCount)
        {
            var units = new List<(Piece p, CellPos pos)>();
            for (int c = 0; c < Board.Cols; c++)
                for (int r = 0; r < Board.Rows; r++)
                {
                    var p = Board.Pieces[c, r];
                    if (p != null && p.Type == PieceType.Unit && p.Level < UnitDef.MaxLevel)
                        units.Add((p, new CellPos(c, r)));
                }
            units.Sort((a, b) => a.p.Level.CompareTo(b.p.Level));
            int promoted = 0;
            for (int i = 0; i < units.Count && i < maxCount; i++)
            {
                units[i].p.Level++;
                promoted++;
                Emit(new SimEvent { Type = Ev.Merge, A = units[i].p.Id, Val = units[i].p.Level, P = units[i].pos.Center });
            }
            return promoted;
        }

        /// <summary>应用一条局内「梁山军令」，处理即时收益并记录持续加成。</summary>
        public void ApplyDecree(DecreeId d)
        {
            if (Decrees.Contains(d)) return;
            Decrees.Add(d);
            switch (d)
            {
                case DecreeId.GoldLuck:
                    Buns += 10;
                    break;
                case DecreeId.KillBounty:
                    Buns += 8;
                    break;
                case DecreeId.RainFavor:
                    if (Board.AnyDiggable()) GrantShovels(1);
                    else Buns += 12;
                    break;
                case DecreeId.PromoteUnits:
                {
                    int got = PromoteUnitsOnBoard(2);
                    if (got < 2) Buns += (2 - got) * 6;
                    break;
                }
            }
            int tier = BuildTier(DecreeDef.Get(d).Path);
            Emit(new SimEvent { Type = Ev.DecreePicked, A = (int)d, B = tier, Flag = 0, Val = (int)DecreeDef.Get(d).Path, Text = DecreeDef.Get(d).Name });
        }

        /// <summary>对称跨墙施压：向对面半区投送奇兵，打破单机塔防孤立感，也让中后期宿敌形成持续压迫。</summary>
        public bool TrySendPressure(EnemyKind kind, V2 fromPos, string reason, bool bypassCd = false)
        {
            if (M.Chapter.IsCoop) return false; // 结义共守模式上下同心，绝不向友军派怪
            var other = M.Sides[1 - Index];
            if (other == null || other.Dead || M.Over) return false;
            if (!bypassCd)
            {
                if (M.Wave < 2) return false;
                bool ch0Story = M.Chapter.Index == 0 && !M.Chapter.IsDaily && !M.Chapter.IsEndless && !M.Chapter.IsBio && !M.Chapter.IsCampaign;
                if (Index == 1 && ch0Story) return false;
                if (_pressureCd > 0f) return false;
                _pressureCd = Tuning.PressureCd;
            }
            var raider = M.SpawnOn(other, kind, 0f);
            if (raider == null) return false;
            raider.Hp = raider.MaxHp *= Tuning.PressureHpMul;
            Emit(new SimEvent
            {
                Type = Ev.Pressure,
                A = (int)kind,
                B = raider.Id,
                P = fromPos,
                Q = other.Board.Spawn.Center,
                Text = reason,
            });
            return true;
        }

        /// <summary>孙二娘的包子：五成五回一颗心，四成五吃坏肚子掉一颗心（不会因此丧命）。</summary>
        public bool UseBaozi()
        {
            if (Items.Baozi <= 0 || BaoziCd > 0f || M.Over || Dead) return false;
            Items.Baozi--;
            BaoziCd = Tuning.CdBaozi;
            bool good = _rng.Chance(0.55f);
            int before = Hp;
            Hp = good ? Math.Min(MaxHp, Hp + Tuning.HeartHp) : Math.Max(1, Hp - Tuning.HeartHp);
            Emit(new SimEvent { Type = Ev.Baozi, Flag = good ? 1 : 0, Val = Hp - before, P = Board.Goal.Center });
            return true;
        }

        // ───────────── 玩家 / AI 操作 ─────────────

        public int EmptyCampSlots
        {
            get { int n = 0; foreach (var p in Camp) if (p == null) n++; return n; }
        }

        public int EffectiveRecruitCost => RainDiscountT > 0f ? (RecruitCost + 1) / 2 : RecruitCost;

        public bool CanPay => !Dead && !M.Over && Buns >= EffectiveRecruitCost;

        /// <summary>对手补空位用。山寨里还有字时不能按，避免把没摆出去的棋子扔掉。</summary>
        public bool CanRecruit => CanPay && EmptyCampSlots > 0;

        /// <summary>对手：只填空位，已有的字留着。</summary>
        public bool Recruit() => Recruit(false);

        /// <summary>玩家点聚义：整排丢掉重抽。每一格单独随机，不沿用原来的字，也不按场上的兵配对。</summary>
        public bool RefreshCamp() => Recruit(true);

        /// <summary>v1.3.1 局内「聚义豪赌」：固定 15 炊饼赌单张极品（大吉直出缺字/2级金字+返5饼，3连未大吉必触发硬保底大吉）。</summary>
        public bool CanGamble => !Dead && !M.Over && Buns >= GambleRules.Cost && EmptyCampSlots > 0;
        public bool GamblePityReady => GambleFailStreak >= GambleRules.PityFails;

        public bool GambleRecruit()
        {
            if (!CanGamble) return false;
            int slot = -1;
            for (int i = 0; i < Camp.Length; i++)
                if (Camp[i] == null) { slot = i; break; }
            if (slot < 0) return false;

            Buns -= GambleRules.Cost;
            GamblesTotal++;

            bool hitPity = GambleFailStreak >= GambleRules.PityFails;
            float roll = _rng.Next01();
            int tier = (hitPity || roll < 0.15f) ? GambleRules.TierJackpot
                : roll < 0.40f ? GambleRules.TierMedium
                : roll < 0.75f ? GambleRules.TierSmall
                : GambleRules.TierMiss;

            Piece spawned;
            int rebate = 0;
            string label;
            if (tier == GambleRules.TierJackpot)
            {
                GambleFailStreak = 0;
                char hc = TryPickNeededHeroChar(out var need) ? need : RollChar();
                spawned = Piece.Hero(hc, 2);
                rebate = GambleRules.JackpotRebate;
                Buns += rebate;
                label = hitPity ? $"保底大吉·2级「{hc}」" : $"大吉爆将·2级「{hc}」";
            }
            else if (tier == GambleRules.TierMedium)
            {
                GambleFailStreak++;
                if (_rng.Chance(0.65f))
                {
                    char hc = TryPickNeededHeroChar(out var need) ? need : RollChar();
                    spawned = Piece.Hero(hc, 1);
                    label = $"中吉·金字「{hc}」";
                }
                else
                {
                    var k = (UnitKind)_rng.Range(0, 4);
                    spawned = Piece.Unit(k, 3);
                    label = $"中吉·3级{UnitDef.Get(k).Glyph}";
                }
            }
            else if (tier == GambleRules.TierSmall)
            {
                GambleFailStreak++;
                var k = TryPickPairKind(out var pk) ? pk : (UnitKind)_rng.Range(0, 4);
                spawned = Piece.Unit(k, 2);
                label = $"小吉·2级{UnitDef.Get(k).Glyph}";
            }
            else
            {
                GambleFailStreak++;
                var k = (UnitKind)_rng.Range(0, 4);
                spawned = Piece.Unit(k, 1);
                rebate = GambleRules.MissRebate;
                Buns += rebate;
                label = $"差一点·返{rebate}炊饼";
            }

            Camp[slot] = spawned;
            Emit(new SimEvent
            {
                Type = Ev.Gamble,
                A = spawned.Id,
                B = hitPity ? 1 : 0,
                Flag = tier,
                Val = rebate,
                P = new V2(slot, 0),
                Text = label,
            });
            return true;
        }

        /// <summary>v1.3.2 激励视频直通豪赌大吉：免耗 15 炊饼，精准狙击缺字 2 级金将字 + 返 5 炊饼，不占常规保底进度。</summary>
        public bool CanGambleJackpotFree => !Dead && !M.Over && EmptyCampSlots > 0;

        public bool GambleJackpotFree()
        {
            if (!CanGambleJackpotFree) return false;
            int slot = -1;
            for (int i = 0; i < Camp.Length; i++)
                if (Camp[i] == null) { slot = i; break; }
            if (slot < 0) return false;

            GamblesTotal++;
            GambleFailStreak = 0;
            char hc = TryPickNeededHeroChar(out var need) ? need : RollChar();
            var spawned = Piece.Hero(hc, 2);
            int rebate = GambleRules.JackpotRebate;
            Buns += rebate;
            Camp[slot] = spawned;
            Emit(new SimEvent
            {
                Type = Ev.Gamble,
                A = spawned.Id,
                B = 2,
                Flag = GambleRules.TierJackpot,
                Val = rebate,
                P = new V2(slot, 0),
                Text = $"直通大吉·2级「{hc}」",
            });
            return true;
        }

        /// <summary>智能补字：扫描当前已持有 N-1（或至少 1 字）且尚未成名的好汉，精准狙击所缺金字。</summary>
        bool TryPickNeededHeroChar(out char missingChar)
        {
            missingChar = '\0';
            var held = new HashSet<char>();
            foreach (var q in Camp) if (q != null && q.Type == PieceType.HeroChar) held.Add(q.Char);
            var formedIds = new HashSet<HeroId>();
            foreach (var h in Heroes) formedIds.Add(h.Def.Id);
            for (int c = 0; c < Board.Cols; c++)
                for (int r = 0; r < Board.Rows; r++)
                {
                    var q = Board.Pieces[c, r];
                    if (q != null && q.Type == PieceType.HeroChar && HeroAt(c, r) == null) held.Add(q.Char);
                }
            if (held.Count == 0) return false;

            int bestScore = -1;
            var bestChars = new List<char>();
            foreach (var hd in Pool)
            {
                if (hd == null || string.IsNullOrEmpty(hd.Name) || formedIds.Contains(hd.Id)) continue;
                int matched = 0;
                char miss = '\0';
                for (int i = 0; i < hd.Name.Length; i++)
                {
                    if (held.Contains(hd.Name[i])) matched++;
                    else if (miss == '\0') miss = hd.Name[i];
                }
                if (matched <= 0 || miss == '\0') continue;
                int score = (hd.Name.Length - matched == 1 ? 100 : 20) + (M.Chapter.Boss != null && hd.Id == M.Chapter.Boss.Nemesis ? 40 : 0);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestChars.Clear();
                    bestChars.Add(miss);
                }
                else if (score == bestScore) bestChars.Add(miss);
            }
            if (bestChars.Count == 0) return false;
            missingChar = bestChars[_rng.Range(0, bestChars.Count)];
            return true;
        }

        /// <summary>v1.3.1 双将合体绝技查询与手动释放。</summary>
        public ComboDef ActiveCombo => ComboDef.FindActive(Heroes);
        public bool ComboReady => !Dead && !M.Over && ActiveCombo != null && ComboCd <= 0f;

        public bool HasVisibleEnemy()
        {
            for (int i = 0; i < Enemies.Count; i++)
                if (!Enemies[i].Dead && !Enemies[i].InBrush) return true;
            return false;
        }

        public bool CastComboUlt()
        {
            if (!ComboReady || !HasVisibleEnemy()) return false;
            var combo = ActiveCombo;
            var hA = FindHeroOnField(combo.A);
            var hB = FindHeroOnField(combo.B);
            if (hA == null || hB == null) return false;

            float dmgA = HeroDamage(hA, AffixOf(hA.Def));
            float dmgB = HeroDamage(hB, AffixOf(hB.Def));
            float power = Math.Max(dmgA, dmgB);
            int hits = 0;

            switch (combo.Id)
            {
                case 0: // 少华龙蛇阵（史进+朱武）
                    foreach (var e in new List<Enemy>(Enemies))
                    {
                        if (e.Dead || e.InBrush) continue;
                        Hit(e, power * 5.2f, hA.Def, true);
                        hits++;
                    }
                    HasteAllT = Math.Max(HasteAllT, 3.5f);
                    Buns += 8;
                    break;
                case 1: // 野猪林断风雪（鲁智深+林冲）
                    foreach (var e in new List<Enemy>(Enemies))
                    {
                        if (e.Dead || e.InBrush) continue;
                        float mult = e.Boss != null ? 8.4f : 6.0f;
                        Hit(e, power * mult, hB.Def, true);
                        if (!e.Dead)
                        {
                            if (!e.IsBig) Knock(e, 1.4f);
                            e.StunT = Math.Max(e.StunT, e.Boss != null ? 0.8f : 2.4f);
                            if (e.Boss != null) e.SlowT = Math.Max(e.SlowT, 3.0f);
                        }
                        hits++;
                    }
                    break;
                case 2: // 血刃及时雨（武松+宋江）
                    foreach (var e in new List<Enemy>(Enemies))
                    {
                        if (e.Dead || e.InBrush) continue;
                        Hit(e, power * 5.8f, hA.Def, true);
                        hits++;
                    }
                    if (Hp < MaxHp) Hp = Math.Min(MaxHp, Hp + Tuning.HeartHp);
                    else ShieldT = Math.Max(ShieldT, 4.0f);
                    Buns += 12;
                    break;
                case 3: // 五雷破天阵（吴用+公孙胜）
                {
                    var sorted = new List<Enemy>();
                    foreach (var e in Enemies) if (!e.Dead && !e.InBrush) sorted.Add(e);
                    sorted.Sort((x, y) => y.Hp.CompareTo(x.Hp));
                    int strikes = Math.Min(5, sorted.Count);
                    for (int i = 0; i < strikes; i++)
                    {
                        var t = sorted[i];
                        if (t.Dead) continue;
                        Hit(t, power * 7.5f, hB.Def, true);
                        Splash(t, 1.6f, power * 2.5f, hA.Def);
                        hits++;
                    }
                    EnemySlowT = Math.Max(EnemySlowT, 3.0f);
                    break;
                }
                case 4: // 霹雳铁斧狂岚（秦明+李逵）：全屏炽焰双斧狂扫 + 火环引爆
                    foreach (var e in new List<Enemy>(Enemies))
                    {
                        if (e.Dead || e.InBrush) continue;
                        Hit(e, power * 6.4f, hA.Def, true);
                        if (!e.Dead)
                        {
                            Splash(e, 1.4f, power * 1.6f, hB.Def);
                            if (!e.IsBig) Knock(e, 0.9f);
                        }
                        hits++;
                    }
                    break;
                case 5: // 神臂玉麟斩（花荣+卢俊义）：全屏万箭齐射 + 头目/强敌 9 倍贯心狙杀冰封
                {
                    var sorted = new List<Enemy>();
                    foreach (var e in Enemies) if (!e.Dead && !e.InBrush) sorted.Add(e);
                    sorted.Sort((x, y) => y.Hp.CompareTo(x.Hp));
                    for (int i = 0; i < sorted.Count; i++)
                    {
                        var t = sorted[i];
                        if (t.Dead) continue;
                        float mult = i < 2 ? 9.0f : 4.2f;
                        Hit(t, power * mult, i == 0 ? hB.Def : hA.Def, true);
                        if (!t.Dead) t.SlowT = Math.Max(t.SlowT, 2.8f);
                        hits++;
                    }
                    break;
                }
                case 6: // 青龙宝刀镇江山（关胜+杨志）：十字刀罡破甲清道 + 返 10 炊饼
                    foreach (var e in new List<Enemy>(Enemies))
                    {
                        if (e.Dead || e.InBrush) continue;
                        Hit(e, power * 6.2f, hA.Def, true);
                        if (!e.Dead && !e.IsBig) Knock(e, 1.1f);
                        hits++;
                    }
                    Buns += 10;
                    break;
                case 7: // 一丈神行奇袭（扈三娘+戴宗）：疾风双刃连斩 + 全军狂速 4.5s + 跨墙奇兵
                    foreach (var e in new List<Enemy>(Enemies))
                    {
                        if (e.Dead || e.InBrush) continue;
                        Hit(e, power * 5.0f, hA.Def, true);
                        hits++;
                    }
                    HasteAllT = Math.Max(HasteAllT, 4.5f);
                    TrySendPressure(EnemyKind.Chai, hB.Pos, "一丈神行奇袭", true);
                    break;
            }

            ComboCd = combo.Cooldown;
            CombosCast++;
            var mid = (hA.Pos + hB.Pos) * 0.5f;
            TrySendPressure(EnemyKind.Jia, mid, combo.Name + "合体震阵");
            Emit(new SimEvent
            {
                Type = Ev.ComboUlt,
                A = combo.Id,
                B = (int)combo.A,
                Flag = (int)combo.B,
                P = hA.Pos,
                Q = hB.Pos,
                Val = hits,
                Text = combo.Name,
            });
            return true;
        }

        public static readonly (string Name, string Title, HeroId Nemesis)[] Traitors =
        {
            ("高俅", "太尉高俅", HeroId.LinChong),
            ("陆谦", "狗贼陆谦", HeroId.LinChong),
            ("西门", "西门大官人", HeroId.WuSong),
            ("蔡京", "太师蔡京", HeroId.SongJiang),
        };

        bool Recruit(bool replaceAll)
        {
            if (replaceAll ? !CanPay : !CanRecruit) return false;
            int paid = EffectiveRecruitCost;
            bool discounted = RainDiscountT > 0f;
            Buns -= paid;
            if (discounted) RainDiscountT = 0f;
            if (replaceAll)
            {
                for (int i = 0; i < Camp.Length; i++)
                {
                    if (Camp[i] != null && Camp[i].Type == PieceType.Shovel) ShovelStock++;
                    Camp[i] = null;
                }
            }
            else FillShovels();
            if (TutorialScript && Index == 0 && Recruits == 0 && Pool.Exists(h => h.Id == HeroId.ShiJin))
            {
                Camp[0] = Piece.Hero('史');
                Camp[1] = Piece.Hero('进');
                Camp[2] = Piece.Unit(UnitKind.Dao);
                Camp[3] = Piece.Unit(UnitKind.Dao);
                Camp[4] = Piece.Unit(UnitKind.Gong);
            }
            else if (TutorialScript && Index == 0 && Recruits == 1 && Pool.Exists(h => h.Id == HeroId.ZhuWu) && !FormedEver.Contains(HeroId.ZhuWu))
            {
                Camp[0] = Piece.Hero('朱');
                Camp[1] = Piece.Hero('武');
                for (int i = 2; i < Camp.Length; i++) Camp[i] = Roll(true);
            }
            else
            {
                for (int i = 0; i < Camp.Length; i++)
                {
                    if (!replaceAll && Camp[i] != null) continue;
                    Camp[i] = Roll(!replaceAll);
                }
                // 第 2 波起，玩家整排刷新有小概率撞见成对混入山寨的奸臣字牌（拼出即吓跑爆买命钱，绝不单张卡手）
                if (replaceAll && Index == 0 && !TutorialScript && M.Wave >= 2 && !_traitorDealt && _rng.Chance(0.08f))
                {
                    _traitorDealt = true;
                    var tr = Traitors[_rng.Range(0, Traitors.Length)];
                    Camp[Camp.Length - 2] = Piece.Hero(tr.Name[0]);
                    Camp[Camp.Length - 1] = Piece.Hero(tr.Name[1]);
                }
            }
            Recruits++;
            RecruitCost += Tuning.CostStep;
            Emit(new SimEvent { Type = Ev.Recruit, Val = paid, Flag = discounted ? 1 : 0 });
            return true;
        }

        /// <param name="pair">为真时倾向刷出能和现有一级兵合成的兵种。整排重抽时为假，每格互不影响。</param>
        Piece Roll(bool pair)
        {
            bool gold = _sinceGold >= Tuning.GoldPity;
            if (!gold && Board.AnyDiggable() && _rng.Chance(Tuning.ShovelChance * (EmptyCells() == 0 ? 2f : 1f))) return Piece.Shovel();
            float goldOdds = (Items.Wine ? MetaGrowth.WineCharChance(Items.RelicLv(13, Items.Wine)) : Tuning.HeroCharChance) + (HasDecree(DecreeId.GoldLuck) ? 0.10f : 0f);
            if (gold || _rng.Chance(goldOdds))
            {
                _sinceGold = 0;
                return Piece.Hero(RollChar());
            }
            _sinceGold++;
            if (pair && _rng.Chance(Tuning.PairBias) && TryPickPairKind(out var kind)) return Piece.Unit(kind);
            return Piece.Unit((UnitKind)_rng.Range(0, 4));
        }

        /// <summary>偏向给出能和现有 1 级兵配对的兵种，避免山寨堵死。</summary>
        bool TryPickPairKind(out UnitKind kind)
        {
            var picked = default(UnitKind);
            int n = 0;
            void Consider(Piece p)
            {
                if (p == null || p.Type != PieceType.Unit || p.Level != 1) return;
                n++;
                if (_rng.Range(0, n) == 0) picked = p.Kind;
            }
            foreach (var p in Camp) Consider(p);
            foreach (var p in Board.Pieces) Consider(p);
            kind = picked;
            return n > 0;
        }

        public int EmptyCells()
        {
            int n = 0;
            for (int c = 0; c < Board.Cols; c++)
                for (int r = 0; r < Board.Rows; r++)
                    if (Board.Placeable(c, r) && Board.Pieces[c, r] == null) n++;
            return n;
        }

        public static int DismissRefund(Piece p) => p == null || p.Type == PieceType.Shovel ? 1 : 2 * p.Level;

        /// <summary>遣散：把字拖到聚义按钮上，返还少量炊饼。</summary>
        public bool DismissCamp(int slot)
        {
            var p = Camp[slot];
            if (p == null || M.Over) return false;
            Camp[slot] = null;
            Refund(p, new V2(-1, -1));
            FillShovels();
            return true;
        }

        public bool DismissCell(int c, int r)
        {
            if (M.Over || !Board.InBounds(c, r)) return false;
            var p = Board.Pieces[c, r];
            if (p == null || p.Type == PieceType.Stove) return false;
            Board.Pieces[c, r] = null;
            Refund(p, new CellPos(c, r).Center);
            RecomputeHeroes();
            return true;
        }

        void Refund(Piece p, V2 at)
        {
            int n = DismissRefund(p);
            Buns += n;
            Emit(new SimEvent { Type = Ev.Dismiss, A = p.Id, Val = n, P = at });
        }

        char RollChar()
        {
            float total = 0;
            foreach (var kv in _charWeights) total += kv.Value;
            float x = _rng.Next01() * total;
            foreach (var kv in _charWeights)
            {
                x -= kv.Value;
                if (x <= 0) return kv.Key;
            }
            return _charWeights[_charWeights.Count - 1].Key;
        }

        public static bool CanMerge(Piece a, Piece b)
        {
            if (a == null || b == null || ReferenceEquals(a, b)) return false;
            if (a.Level != b.Level || a.Level >= UnitDef.MaxLevel) return false;
            if (a.Type == PieceType.Unit && b.Type == PieceType.Unit) return a.Kind == b.Kind;
            if (a.Type == PieceType.HeroChar && b.Type == PieceType.HeroChar) return a.Char == b.Char;
            return false;
        }

        /// <summary>把重复抽到的好汉金字拖到场上已成名好汉对应的同字上：直接灌注升阶或瞬满绝技，绝不卡手。</summary>
        public bool CanInfuseHero(Piece incoming, int c, int r)
        {
            if (incoming == null || incoming.Type != PieceType.HeroChar || !Board.InBounds(c, r)) return false;
            var t = Board.Pieces[c, r];
            if (t == null || ReferenceEquals(incoming, t) || t.Type != PieceType.HeroChar || t.Char != incoming.Char) return false;
            return HeroAt(c, r) != null;
        }

        void InfuseHeroAt(Piece incoming, int c, int r)
        {
            var h = HeroAt(c, r);
            if (h == null) return;
            if (h.Level < UnitDef.MaxLevel)
            {
                if (incoming.Level >= h.Level)
                {
                    int next = h.Level + 1;
                    foreach (var pc in h.Pieces) pc.Level = Math.Max(pc.Level, next);
                    h.Level = next;
                    h.Xp = 0f;
                    if (h.UltCd < 100f) h.UltCd *= 0.5f;
                    Emit(new SimEvent { Type = Ev.HeroInfused, A = h.Id, B = (int)h.Def.Id, Val = next, P = h.Pos, Text = h.Def.Name, Flag = 0 });
                }
                else
                {
                    float addXp = HeroInstance.XpNeed(h.Level) * 0.65f * incoming.Level;
                    int beforeLv = h.Level;
                    GainXp(h, addXp);
                    if (h.UltCd < 100f) h.UltCd *= 0.5f;
                    Emit(new SimEvent
                    {
                        Type = Ev.HeroInfused,
                        A = h.Id,
                        B = (int)h.Def.Id,
                        Val = h.Level,
                        P = h.Pos,
                        Text = h.Def.Name,
                        Flag = h.Level > beforeLv ? 0 : 2,
                    });
                }
            }
            else
            {
                h.UltCd = 0f;
                Buns += 3;
                Emit(new SimEvent { Type = Ev.HeroInfused, A = h.Id, B = (int)h.Def.Id, Val = h.Level, P = h.Pos, Text = h.Def.Name, Flag = 1 });
            }
        }

        public bool CampToCell(int slot, int c, int r)
        {
            var p = Camp[slot];
            if (p == null || M.Over) return false;
            if (p.Type == PieceType.Shovel)
            {
                if (!Board.Dig(c, r)) return false;
                Camp[slot] = null;
                FillShovels();
                Emit(new SimEvent { Type = Ev.Dig, P = new CellPos(c, r).Center, Flag = Board.Cells[c, r] == Cell.Water ? 1 : 0 });
                return true;
            }
            if (!Board.Placeable(c, r)) return false;
            var t = Board.Pieces[c, r];
            if (t != null && t.Type == PieceType.Stove) return false;
            if (t == null)
            {
                Board.Pieces[c, r] = p;
                Camp[slot] = null;
            }
            else if (CanInfuseHero(p, c, r))
            {
                Camp[slot] = null;
                InfuseHeroAt(p, c, r);
            }
            else if (CanMerge(p, t))
            {
                Camp[slot] = null;
                MergeInto(t, new CellPos(c, r).Center);
            }
            else
            {
                Board.Pieces[c, r] = p;
                Camp[slot] = t;
            }
            if (Camp[slot] == null) FillShovels();
            RecomputeHeroes();
            return true;
        }

        public bool CellToCell(int c1, int r1, int c2, int r2)
        {
            if (M.Over || !Board.InBounds(c1, r1) || (c1 == c2 && r1 == r2)) return false;
            var p = Board.Pieces[c1, r1];
            if (p == null) return false;
            if (!Board.Placeable(c2, r2)) return false;
            var t = Board.Pieces[c2, r2];
            if (t == null)
            {
                Board.Pieces[c2, r2] = p;
                Board.Pieces[c1, r1] = null;
            }
            else if (CanInfuseHero(p, c2, r2))
            {
                Board.Pieces[c1, r1] = null;
                InfuseHeroAt(p, c2, r2);
            }
            else if (CanMerge(p, t))
            {
                Board.Pieces[c1, r1] = null;
                MergeInto(t, new CellPos(c2, r2).Center);
            }
            else
            {
                Board.Pieces[c2, r2] = p;
                Board.Pieces[c1, r1] = t;
            }
            RecomputeHeroes();
            return true;
        }

        /// <summary>判断已成名好汉能否整体平移 (dc, dr)：所有目标格须可落子，且为空或属于该好汉自身格子。</summary>
        public bool CanMoveHero(HeroInstance h, int dc, int dr)
        {
            if (h == null || M.Over || (dc == 0 && dr == 0) || !Heroes.Contains(h)) return false;
            for (int i = 0; i < h.Cells.Length; i++)
            {
                int nc = h.Cells[i].c + dc, nr = h.Cells[i].r + dr;
                if (!Board.Placeable(nc, nr)) return false;
                var occ = Board.Pieces[nc, nr];
                if (occ == null) continue;
                bool own = false;
                for (int j = 0; j < h.Pieces.Length; j++)
                    if (ReferenceEquals(occ, h.Pieces[j])) { own = true; break; }
                if (!own) return false;
            }
            return true;
        }

        /// <summary>将已成名好汉整体平移到相邻/空旷区域，不拆散、不丢经验与绝技蓄力。</summary>
        public bool TryMoveHero(HeroInstance h, int dc, int dr)
        {
            if (!CanMoveHero(h, dc, dr)) return false;
            var dest = new CellPos[h.Cells.Length];
            for (int i = 0; i < h.Cells.Length; i++)
            {
                Board.Pieces[h.Cells[i].c, h.Cells[i].r] = null;
                dest[i] = new CellPos(h.Cells[i].c + dc, h.Cells[i].r + dr);
            }
            for (int i = 0; i < dest.Length; i++)
                Board.Pieces[dest[i].c, dest[i].r] = h.Pieces[i];
            h.Cells = dest;
            RecomputeHeroes();
            return true;
        }

        public bool CellToCamp(int c, int r, int slot)
        {
            if (M.Over || !Board.InBounds(c, r)) return false;
            var p = Board.Pieces[c, r];
            if (p == null || p.Type == PieceType.Stove) return false;
            var t = Camp[slot];
            if (t == null)
            {
                Camp[slot] = p;
                Board.Pieces[c, r] = null;
            }
            else if (CanMerge(p, t))
            {
                Board.Pieces[c, r] = null;
                MergeInto(t, new V2(-1, -1));
            }
            else
            {
                if (t.Type == PieceType.Shovel) return false;
                Camp[slot] = p;
                Board.Pieces[c, r] = t;
            }
            RecomputeHeroes();
            return true;
        }

        public bool CampToCamp(int a, int b)
        {
            if (a == b || Camp[a] == null) return false;
            if (CanMerge(Camp[a], Camp[b]))
            {
                var t = Camp[b];
                Camp[a] = null;
                MergeInto(t, new V2(-1, -1));
                return true;
            }
            var tmp = Camp[b];
            Camp[b] = Camp[a];
            Camp[a] = tmp;
            return true;
        }

        void MergeInto(Piece target, V2 at)
        {
            target.Level++;
            Emit(new SimEvent { Type = Ev.Merge, A = target.Id, Val = target.Level, P = at });
            if (target.Type == PieceType.Unit && target.Level >= 4)
            {
                int bonus = target.Level >= UnitDef.MaxLevel ? 4 : 2;
                Buns += bonus;
                var src = at.x < 0 ? new V2(Board.Cols * 0.5f, 0.5f) : at;
                Emit(new SimEvent { Type = Ev.Buns, Val = bonus, P = src, Flag = 3 });
                TrySendPressure(target.Level >= UnitDef.MaxLevel ? EnemyKind.Jia : EnemyKind.Chai, src,
                    target.Level >= UnitDef.MaxLevel ? "五阶精兵跨墙施压" : "四阶强兵跨墙施压");
            }
        }

        public bool UseFu()
        {
            if (Items.Fu <= 0 || FuCd > 0f || M.Over) return false;
            Items.Fu--;
            FuCd = Tuning.CdFu;
            ItemHasteT = 12f;
            Emit(new SimEvent { Type = Ev.ItemUsed, Text = "攻速符", Flag = 3 });
            return true;
        }

        /// <summary>梁山借粮：从宿敌锅里顺走最多 6 个炊饼（保底入账 4 个），并在宿敌棋盘压下 4 秒迷雾干扰其出手。</summary>
        public bool UseJieLiang()
        {
            if (Items.JieLiang <= 0 || JieLiangCd > 0f || M.Over || Dead) return false;
            Items.JieLiang--;
            JieLiangCd = Tuning.CdJieLiang;
            var other = M.Sides[1 - Index];
            int stolen = other != null ? Math.Min(other.Buns, 6) : 0;
            if (other != null && stolen > 0) other.Buns -= stolen;
            int gain = Math.Max(4, stolen);
            Buns += gain;
            if (other != null)
            {
                int bc = 0, br = 0, best = -1;
                for (int c = 0; c <= Board.Cols - 2; c++)
                    for (int r = 0; r <= Board.Rows - 2; r++)
                    {
                        int n = 0;
                        for (int dc = 0; dc < 2; dc++)
                            for (int dr = 0; dr < 2; dr++)
                                if (other.Board.Open(c + dc, r + dr)) n += other.Board.Pieces[c + dc, r + dr] != null ? 3 : 1;
                        if (n > best) { best = n; bc = c; br = r; }
                    }
                for (int dc = 0; dc < 2; dc++)
                    for (int dr = 0; dr < 2; dr++)
                        other.Board.Fog[bc + dc, br + dr] = Math.Max(other.Board.Fog[bc + dc, br + dr], 4f);
            }
            Emit(new SimEvent { Type = Ev.ItemUsed, Text = "梁山借粮", Val = gain, P = new V2(Board.Cols * 0.5f, Board.Rows * 0.5f), Flag = 6 });
            return true;
        }

        /// <summary>擂鼓助威（双向双刃剑）：敌我双方全场兵马同时攻速暴涨 8 秒，但我方在场好汉立刻缩减 35% 绝技冷却。</summary>
        public bool UseWarDrum()
        {
            if (Items.WarDrum <= 0 || WarDrumCd > 0f || M.Over || Dead) return false;
            Items.WarDrum--;
            WarDrumCd = Tuning.CdWarDrum;
            foreach (var side in M.Sides)
                if (side != null && !side.Dead) side.WarDrumT = Math.Max(side.WarDrumT, 8f);
            foreach (var h in Heroes)
                if (h.UltCd < 100f) h.UltCd *= 0.65f;
            Emit(new SimEvent { Type = Ev.ItemUsed, Text = "擂鼓助威", Val = 8f, P = new V2(Board.Cols * 0.5f, Board.Rows * 0.5f), Flag = 7 });
            return true;
        }

        /// <summary>这名好汉身上的兵器。空手时返回 null。品级、特性、图都读这件兵器，不读人自己的成名兵器。</summary>
        public HeroDef GearOf(HeroDef wearer)
        {
            int i = RackSlotOf(wearer);
            return i < 0 ? null : HeroDef.Get((HeroId)Items.Rack[i]);
        }

        int RackSlotOf(HeroDef wearer)
        {
            if (wearer == null || Items.Rack == null || !_wear.TryGetValue(wearer.Id, out var i)) return -1;
            return i >= 0 && i < Items.Rack.Count ? i : -1;
        }

        public int GearRank(HeroDef wearer)
        {
            int i = RackSlotOf(wearer);
            if (i < 0 || Items.RackLv == null || i >= Items.RackLv.Count || Items.RackLv[i] <= 0) return 1;
            int lv = Items.RackLv[i];
            return lv > 5 ? 5 : lv;
        }

        /// <summary>
        /// 兵器架按顺序发兵器：场上空手的好汉领架上第一件空着的；原主凑出来，自己那件一定归他，原来拿着的人改领下一件。
        /// 拆掉的人把兵器放回架上，空手的人接着领。不出手的好汉只领自己那件。
        /// </summary>
        void AssignGear(HashSet<int> before)
        {
            if (Items.Rack == null || Items.Rack.Count == 0) { _wear.Clear(); return; }
            var on = new HashSet<HeroId>();
            foreach (var h in Heroes) on.Add(h.Def.Id);
            var gone = new List<HeroId>();
            foreach (var kv in _wear) if (!on.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var id in gone) _wear.Remove(id);

            var taken = new HashSet<int>(_wear.Values);
            var waiting = new List<HeroDef>();
            foreach (var h in Heroes)
            {
                var d = h.Def;
                if (_wear.ContainsKey(d.Id)) continue;
                int own = Items.Rack.IndexOf((int)d.Id);
                if (own >= 0)
                {
                    HeroId? holder = null;
                    foreach (var kv in _wear) if (kv.Value == own) { holder = kv.Key; break; }
                    if (holder is HeroId other)
                    {
                        _wear.Remove(other);
                        waiting.Add(HeroDef.Get(other));
                    }
                    _wear[d.Id] = own;
                    taken.Add(own);
                    if (!before.Contains(h.Id)) EmitGear(h, own);
                    continue;
                }
                if (!d.NoAttack && !waiting.Contains(d)) waiting.Add(d);
            }
            foreach (var d in waiting)
            {
                int slot = -1;
                for (int i = 0; i < Items.Rack.Count; i++) if (!taken.Contains(i)) { slot = i; break; }
                if (slot < 0) break;
                _wear[d.Id] = slot;
                taken.Add(slot);
                foreach (var h in Heroes) if (h.Def == d) { EmitGear(h, slot); break; }
            }
        }

        void EmitGear(HeroInstance h, int slot)
        {
            var w = HeroDef.Get((HeroId)Items.Rack[slot]);
            Emit(new SimEvent { Type = Ev.GearUp, A = h.Id, B = (int)w.Id, P = h.Pos, Text = h.Def.Name + "领" + w.Weapon });
        }

        public bool Armed(HeroDef def) => GearOf(def) != null;

        /// <summary>纸签和射程圈用的射程，含兵器加的那一截。</summary>
        public float ShownRange(HeroDef def)
        {
            if (def == null || def.NoAttack) return 0f;
            float range = def.RangeWith(Items.Far);
            if (range < 50f)
            {
                range += AffixOf(def).Range;
                if (M.Chapter.Rule == BattleRule.Labyrinth && (def.Look == Look.Bow || def.Look == Look.Dart || def.WKind == WeaponKind.Bow || def.WKind == WeaponKind.Stone))
                    range *= 1.25f;
            }
            return range;
        }

        float WeaponMul(HeroDef wearer)
        {
            var w = GearOf(wearer);
            if (w == null) return 1f;
            return HeroDef.ArmedMul(GearRank(wearer), w.WGrade) * (w.Id == wearer.Id ? Weapons.OwnerMul : 1f);
        }

        public float GearMul(HeroDef wearer) => WeaponMul(wearer);

        /// <summary>v1.3.7 双人结义共守：花 12 炊饼跨墙传粮助义兄，义兄获 18 饼+双方 5 秒狂速，并立刻回赠我方 1 枚听牌急需金字！</summary>
        public bool CanSendCoopGift => M.Chapter.IsCoop && !Dead && !M.Over && CoopGiftCd <= 0f && Buns >= CoopRules.GiftCostBuns && EmptyCampSlots > 0;

        public bool SendCoopBuns()
        {
            if (!CanSendCoopGift) return false;
            var ally = M.Sides[1 - Index];
            if (ally == null || ally.Dead) return false;
            Buns -= CoopRules.GiftCostBuns;
            ally.Buns += CoopRules.GiftAllyBuns;
            HasteAllT = Math.Max(HasteAllT, CoopRules.GiftHasteSec);
            ally.HasteAllT = Math.Max(ally.HasteAllT, CoopRules.GiftHasteSec);
            CoopGiftCd = CoopRules.GiftCooldown;
            CoopGiftsSent++;

            int slot = -1;
            for (int i = 0; i < Camp.Length; i++) if (Camp[i] == null) { slot = i; break; }
            int backType = 0;
            int backFlag = 0;
            string msg;
            if (slot >= 0)
            {
                if (TryPickNeededHeroChar(out char missChar))
                {
                    Camp[slot] = Piece.Hero(missChar, 2);
                    backType = 1;
                    backFlag = missChar;
                    msg = $"跨墙传饼！义兄回赠 2 级金字「{missChar}」+ 全军狂速！";
                }
                else
                {
                    var pickHero = Pool.Count > 0 ? Pool[_rng.Range(0, Pool.Count)] : HeroDef.Get(HeroId.WuSong);
                    char ch = pickHero.Name[0];
                    Camp[slot] = Piece.Hero(ch, 2);
                    backType = 1;
                    backFlag = ch;
                    msg = $"跨墙传饼！义兄回赠 2 级金字「{ch}」+ 全军狂速！";
                }
            }
            else msg = "跨墙传饼成功！双方全军狂速 5 秒！";

            Emit(new SimEvent
            {
                Type = Ev.CoopGift,
                A = CoopRules.GiftAllyBuns,
                B = backType,
                Flag = backFlag,
                P = new V2(Board.Cols * 0.5f, Board.Rows - 0.5f),
                Q = new V2(Board.Cols * 0.5f, 0.5f),
                Text = msg,
            });
            return true;
        }

        WeaponAffix AffixOf(HeroDef wearer)
        {
            var w = GearOf(wearer);
            if (w == null) return WeaponAffix.Bare;
            var aff = Weapons.Affix(w, wearer);
            if (Items != null && Items.WeaponSouls != null && Items.WeaponSouls.TryGetValue((int)w.Id, out var souls) && souls != null && souls.Length >= 2)
                WeaponForgeRules.ApplySouls(ref aff, souls[0], souls[1], out _);
            return aff;
        }

        float WeaponSoulBossMul(HeroDef wearer)
        {
            var w = GearOf(wearer);
            if (w == null || Items == null || Items.WeaponSouls == null) return 1f;
            if (!Items.WeaponSouls.TryGetValue((int)w.Id, out var souls) || souls == null || souls.Length < 2) return 1f;
            var dummy = WeaponAffix.Bare;
            WeaponForgeRules.ApplySouls(ref dummy, souls[0], souls[1], out float bossMul);
            return bossMul;
        }

        /// <summary>战场词缀/演武军令对这名好汉的伤害倍率。</summary>
        public float RuleHeroDamageMul(HeroDef def, bool onWater)
        {
            if (def == null) return 1f;
            return M.Chapter.Rule switch
            {
                BattleRule.IronCavalry when def.WKind == WeaponKind.Spear || def.WKind == WeaponKind.Whip || def.WKind == WeaponKind.Halberd => 1.35f,
                BattleRule.FloodedMarsh when onWater || ChapterDef.InCorps(def, CorpsKind.Navy) => 1.35f,
                BattleRule.Blizzard when def.WKind == WeaponKind.Blade || def.WKind == WeaponKind.Axe || def.WKind == WeaponKind.Staff || def.WKind == WeaponKind.Fist || def.WKind == WeaponKind.Club => 1.35f,
                BattleRule.CorpsFocus when ChapterDef.InCorps(def, M.Chapter.Corps) => 1.25f,
                _ => 1f,
            };
        }

        /// <summary>普攻 / 大招共用的伤害：等级、水上、兵器、羁绊、列传本命强化、好汉星阶、战场规则。</summary>
        float HeroDamage(HeroInstance h, in WeaponAffix aff)
        {
            var def = h.Def;
            int star = Items != null ? Items.HeroStar(def.Id) : 1;
            float dmg = def.DamageAt(h.Level) * WeaponMul(def) * aff.Dmg * BioDamageMul(def.Id) * MetaGrowth.StarDamageMul(star);
            if (h.OnWater) dmg *= def.WaterBonus * aff.Water;
            else if (def.WaterBonus > 1f && HasBondTrait(def.Id, BondTrait.WaveWater))
                dmg *= 1f + (def.WaterBonus - 1f) * 0.4f;
            if (_bondDmg.TryGetValue(def.Id, out var b)) dmg *= 1f + b;
            if (def.Id == HeroId.HuSanNiang && FindHeroOnField(HeroId.WangYing) != null) dmg *= 1.25f;
            if (HasDecree(DecreeId.HeroHaste)) dmg *= 1.10f;
            dmg *= RuleHeroDamageMul(def, h.OnWater);
            return dmg;
        }

        public HeroInstance FindHeroOnField(HeroId id)
        {
            foreach (var h in Heroes) if (h.Def.Id == id) return h;
            return null;
        }

        public int BioTier(HeroId id) =>
            Items?.BioTiers != null && Items.BioTiers.TryGetValue(id, out int t) ? Math.Min(3, Math.Max(0, t)) : 0;

        public float BioDamageMul(HeroId id) => 1f + ChapterDef.BioDamageBonus(BioTier(id));

        public float BioUltCdMul(HeroId id) => ChapterDef.BioUltCdMul(BioTier(id));

        public float BondBonus(HeroId id) => _bondDmg.TryGetValue(id, out var b) ? b : 0f;

        public bool HasBondTrait(HeroId id, BondTrait t) =>
            _bondTraits.TryGetValue(id, out var set) && set != null && set.Contains(t);

        public int OrphanBoostersNear(int c, int r) =>
            Board.InBounds(c, r) ? _orphanCount[c, r] : 0;

        public bool UseMengHan()
        {
            if (Items.MengHan <= 0 || MengCd > 0f || M.Over) return false;
            Items.MengHan--;
            MengCd = Tuning.CdMeng;
            foreach (var e in Enemies) e.StunT = Math.Max(e.StunT, 3f);
            Emit(new SimEvent { Type = Ev.ItemUsed, Text = "蒙汗药" });
            return true;
        }

        /// <summary>陷阱：官兵跌回去，一时爬不上来。头目跌得近一些。</summary>
        public bool UseTrap()
        {
            if (Items.Trap <= 0 || TrapCd > 0f || M.Over) return false;
            Items.Trap--;
            TrapCd = Tuning.CdTrap;
            foreach (var e in Enemies)
            {
                if (e.Dead) continue;
                Knock(e, e.IsBig ? 0.9f : 1.8f);
                e.StunT = Math.Max(e.StunT, e.IsBig ? 1.2f : 1.8f);
            }
            Emit(new SimEvent { Type = Ev.ItemUsed, Text = "陷阱", Flag = 4 });
            return true;
        }

        /// <summary>天书能不能落在这一格：没满级的兵，或者没到三级的灶。</summary>
        public bool ShuTarget(int c, int r)
        {
            if (!Board.InBounds(c, r)) return false;
            var p = Board.Pieces[c, r];
            if (p == null) return false;
            if (p.Type == PieceType.Unit) return p.Level < UnitDef.MaxLevel;
            if (p.Type == PieceType.Stove) return p.Level < Tuning.StoveMaxLevel;
            return false;
        }

        /// <summary>天书拖到哪一格就升哪一格。落空不消耗，也不进冷却。</summary>
        public bool UseTianShu(int c, int r)
        {
            if (Items.TianShu <= 0 || ShuCd > 0f || M.Over) return false;
            if (!ShuTarget(c, r)) return false;
            Items.TianShu--;
            ShuCd = Tuning.CdShu;
            MergeInto(Board.Pieces[c, r], new CellPos(c, r).Center);
            RecomputeHeroes();
            Emit(new SimEvent { Type = Ev.ItemUsed, Text = "天书" });
            return true;
        }

        // ───────────── 萧让代笔（反卡单字核心道具） ─────────────

        /// <summary>萧让代笔可落点：场上尚未成名的孤字，或任意普通小兵。</summary>
        public bool PenTarget(int c, int r)
        {
            if (!Board.InBounds(c, r)) return false;
            var p = Board.Pieces[c, r];
            if (p == null) return false;
            if (p.Type == PieceType.Unit) return true;
            if (p.Type == PieceType.HeroChar && HeroAt(c, r) == null)
                return ResolveOrphanPartner(c, r, out _, out _, out _);
            return false;
        }

        /// <summary>预览萧让代笔落在 (c,r) 会写出哪个字、凑哪位好汉。</summary>
        public bool PreviewPen(int c, int r, out char written, out HeroDef hero, out bool isUnitConvert)
        {
            written = '\0';
            hero = null;
            isUnitConvert = false;
            if (!Board.InBounds(c, r)) return false;
            var p = Board.Pieces[c, r];
            if (p == null) return false;
            if (p.Type == PieceType.HeroChar && HeroAt(c, r) == null)
                return ResolveOrphanPartner(c, r, out written, out hero, out _);
            if (p.Type == PieceType.Unit)
            {
                isUnitConvert = true;
                return ResolveUnitConvertChar(c, r, out written, out hero);
            }
            return false;
        }

        /// <summary>使用萧让代笔：点孤字则补齐配对字（紧邻有空直接落笔成将，否则入山寨）；点小兵则原地点化为急需金字（保留兵等级）。</summary>
        public bool UsePen(int c, int r)
        {
            if (Items.Pen <= 0 || PenCd > 0f || M.Over) return false;
            if (!Board.InBounds(c, r)) return false;
            var p = Board.Pieces[c, r];
            if (p == null) return false;

            if (p.Type == PieceType.HeroChar && HeroAt(c, r) == null)
            {
                if (!ResolveOrphanPartner(c, r, out char need, out var hero, out var adjEmpty)) return false;
                var made = Piece.Hero(need, p.Level);
                V2 fxAt;
                if (adjEmpty is CellPos spot)
                {
                    Board.Pieces[spot.c, spot.r] = made;
                    fxAt = spot.Center;
                }
                else if (!TryPutIntoCampOrReplaceWeakUnit(made))
                {
                    return false;
                }
                else fxAt = new CellPos(c, r).Center;

                Items.Pen--;
                PenCd = Tuning.CdPen;
                RecomputeHeroes();
                Emit(new SimEvent { Type = Ev.ItemUsed, Text = "萧让代笔", P = fxAt, Flag = 5 });
                return true;
            }

            if (p.Type == PieceType.Unit)
            {
                if (!ResolveUnitConvertChar(c, r, out char need, out _)) return false;
                Board.Pieces[c, r] = Piece.Hero(need, p.Level);
                Items.Pen--;
                PenCd = Tuning.CdPen;
                RecomputeHeroes();
                Emit(new SimEvent { Type = Ev.ItemUsed, Text = "萧让代笔", P = new CellPos(c, r).Center, Flag = 5 });
                return true;
            }

            return false;
        }

        bool TryPutIntoCampOrReplaceWeakUnit(Piece piece)
        {
            for (int i = 0; i < Camp.Length; i++)
                if (Camp[i] == null) { Camp[i] = piece; return true; }
            int worst = -1, worstLv = int.MaxValue;
            for (int i = 0; i < Camp.Length; i++)
            {
                var q = Camp[i];
                if (q != null && q.Type == PieceType.Unit && q.Level < worstLv)
                {
                    worstLv = q.Level;
                    worst = i;
                }
            }
            if (worst >= 0) { Camp[worst] = piece; return true; }
            return false;
        }

        List<HeroDef> OrderedCandidates()
        {
            var defs = new List<HeroDef>();
            var nem = M?.Chapter?.Boss?.Nemesis;
            foreach (var h in Pool) if (!h.Hidden) defs.Add(h);
            foreach (var h in Pool) if (h.Hidden) defs.Add(h);
            defs.Sort((a, b) =>
            {
                bool an = nem.HasValue && a.Id == nem.Value;
                bool bn = nem.HasValue && b.Id == nem.Value;
                if (an != bn) return bn.CompareTo(an);
                if (a.Hidden != b.Hidden) return a.Hidden.CompareTo(b.Hidden);
                return a.Rank.CompareTo(b.Rank);
            });
            return defs;
        }

        /// <summary>为 (c,r) 处的孤字挑出最该补的那一字，以及若紧邻有可直连成名的空格则一并返回。</summary>
        bool ResolveOrphanPartner(int c, int r, out char need, out HeroDef pickedHero, out CellPos? directSpot)
        {
            need = '\0';
            pickedHero = null;
            directSpot = null;
            var p = Board.Pieces[c, r];
            if (p == null || p.Type != PieceType.HeroChar) return false;
            NameMatcher.ReadDirs(Mirrored, out var dh, out var dv);
            var dirs = new[] { dh, dv };
            var defs = OrderedCandidates();

            int bestScore = -1;
            foreach (var def in defs)
            {
                int ix = def.Name.IndexOf(p.Char);
                if (ix < 0 || def.Name.Length < 2) continue;
                foreach (var d in dirs)
                {
                    int startC = c - d.c * ix, startR = r - d.r * ix;
                    int have = 0;
                    char missing = '\0';
                    CellPos? emptyCell = null;
                    bool blocked = false;
                    for (int k = 0; k < def.Name.Length; k++)
                    {
                        int cc = startC + d.c * k, rr = startR + d.r * k;
                        if (!Board.InBounds(cc, rr)) { blocked = true; break; }
                        var q = Board.Pieces[cc, rr];
                        if (q != null && q.Type == PieceType.HeroChar && q.Char == def.Name[k] && HeroAt(cc, rr) == null)
                        {
                            have++;
                            continue;
                        }
                        if (Board.Placeable(cc, rr) && q == null)
                        {
                            if (missing == '\0') { missing = def.Name[k]; emptyCell = new CellPos(cc, rr); }
                            continue;
                        }
                        blocked = true;
                        break;
                    }
                    if (!blocked && missing != '\0')
                    {
                        int score = 100 + have * 30 + (M?.Chapter?.Boss != null && def.Id == M.Chapter.Boss.Nemesis ? 15 : 0);
                        if (score > bestScore)
                        {
                            bestScore = score;
                            need = missing;
                            pickedHero = def;
                            directSpot = emptyCell;
                        }
                    }
                }

                // 兜底：哪怕周围格子暂时满了，只要山寨能装，也按名字挑它还没齐的另一字
                if (bestScore < 0)
                {
                    var owned = CountLooseChars();
                    char fallback = '\0';
                    for (int k = 0; k < def.Name.Length; k++)
                    {
                        if (k == ix) continue;
                        if (!owned.Contains(def.Name[k])) { fallback = def.Name[k]; break; }
                        if (fallback == '\0') fallback = def.Name[k];
                    }
                    if (fallback != '\0')
                    {
                        need = fallback;
                        pickedHero = def;
                        bestScore = 10;
                    }
                }
            }
            return pickedHero != null && need != '\0';
        }

        /// <summary>把 (c,r) 处的小兵点化成金字：若紧挨孤字能直接拼出好汉则优先写那一字；否则补场上/山寨孤字的缺字；都没有就写克星首字。</summary>
        bool ResolveUnitConvertChar(int c, int r, out char need, out HeroDef pickedHero)
        {
            need = '\0';
            pickedHero = null;
            NameMatcher.ReadDirs(Mirrored, out var dh, out var dv);
            var dirs = new[] { dh, dv };
            var defs = OrderedCandidates();

            // 1. 最高优先：如果把 (c,r) 改成某个字，当场就能和紧邻孤字连成好汉！
            int bestScore = -1;
            foreach (var def in defs)
            {
                for (int k = 0; k < def.Name.Length; k++)
                {
                    foreach (var d in dirs)
                    {
                        int startC = c - d.c * k, startR = r - d.r * k;
                        int have = 0;
                        bool allMatch = true;
                        for (int i = 0; i < def.Name.Length; i++)
                        {
                            int cc = startC + d.c * i, rr = startR + d.r * i;
                            if (!Board.InBounds(cc, rr)) { allMatch = false; break; }
                            if (i == k) continue;
                            var q = Board.Pieces[cc, rr];
                            if (q != null && q.Type == PieceType.HeroChar && q.Char == def.Name[i] && HeroAt(cc, rr) == null)
                                have++;
                            else allMatch = false;
                        }
                        if (have > 0)
                        {
                            int score = (allMatch ? 200 : 80) + have * 25 + (M?.Chapter?.Boss != null && def.Id == M.Chapter.Boss.Nemesis ? 15 : 0);
                            if (score > bestScore)
                            {
                                bestScore = score;
                                need = def.Name[k];
                                pickedHero = def;
                            }
                        }
                    }
                }
            }
            if (bestScore >= 0) return true;

            // 2. 次优先：场上或山寨有孤字，补它缺的配对字
            for (int bc = 0; bc < Board.Cols; bc++)
                for (int br = 0; br < Board.Rows; br++)
                {
                    var q = Board.Pieces[bc, br];
                    if (q != null && q.Type == PieceType.HeroChar && HeroAt(bc, br) == null &&
                        ResolveOrphanPartner(bc, br, out need, out pickedHero, out _))
                        return true;
                }
            foreach (var q in Camp)
            {
                if (q == null || q.Type != PieceType.HeroChar) continue;
                foreach (var def in defs)
                {
                    int ix = def.Name.IndexOf(q.Char);
                    if (ix < 0 || def.Name.Length < 2) continue;
                    need = def.Name[ix == 0 ? 1 : 0];
                    pickedHero = def;
                    return true;
                }
            }

            // 3. 全场无孤字：直接点化为本回首选克星好汉的第一字
            if (defs.Count > 0)
            {
                pickedHero = defs[0];
                need = pickedHero.Name[0];
                return true;
            }
            return false;
        }

        HashSet<char> CountLooseChars()
        {
            var set = new HashSet<char>();
            for (int c = 0; c < Board.Cols; c++)
                for (int r = 0; r < Board.Rows; r++)
                {
                    var q = Board.Pieces[c, r];
                    if (q != null && q.Type == PieceType.HeroChar && HeroAt(c, r) == null) set.Add(q.Char);
                }
            foreach (var q in Camp)
                if (q != null && q.Type == PieceType.HeroChar) set.Add(q.Char);
            return set;
        }

        // ───────────── 好汉识别 ─────────────

        void CheckTraitors()
        {
            NameMatcher.ReadDirs(Mirrored, out var dh, out var dv);
            var dirs = new[] { dh, dv };
            for (int r = Board.Rows - 1; r >= 0; r--)
                for (int c = 0; c < Board.Cols; c++)
                {
                    var p0 = Board.Pieces[c, r];
                    if (p0 == null || p0.Type != PieceType.HeroChar) continue;
                    foreach (var d in dirs)
                    {
                        int c1 = c + d.c, r1 = r + d.r;
                        if (!Board.InBounds(c1, r1)) continue;
                        var p1 = Board.Pieces[c1, r1];
                        if (p1 == null || p1.Type != PieceType.HeroChar) continue;
                        foreach (var tr in Traitors)
                        {
                            if (p0.Char != tr.Name[0] || p1.Char != tr.Name[1]) continue;
                            Board.Pieces[c, r] = null;
                            Board.Pieces[c1, r1] = null;
                            var center = (new CellPos(c, r).Center + new CellPos(c1, r1).Center) * 0.5f;
                            int gift = Tuning.TraitorBuns;
                            Buns += gift;
                            var avenger = FindHeroOnField(tr.Nemesis) ?? LeadHero;
                            if (avenger != null)
                            {
                                avenger.UltCd = 0f;
                                float smite = Tuning.WaveHp(Math.Max(1, M.Wave)) * 3.5f;
                                int hitCount = 0;
                                foreach (var e in Enemies)
                                {
                                    if (e.Dead || e.InBrush) continue;
                                    Hit(e, smite, avenger.Def, true);
                                    if (++hitCount >= 3) break;
                                }
                            }
                            Emit(new SimEvent
                            {
                                Type = Ev.TraitorFlee,
                                Val = gift,
                                P = center,
                                B = avenger != null ? (int)avenger.Def.Id : -1,
                                Text = tr.Title,
                            });
                            break;
                        }
                        if (Board.Pieces[c, r] == null) break;
                    }
                }
        }

        public void RecomputeHeroes()
        {
            CheckTraitors();
            var prevList = Heroes;
            var before = new HashSet<int>();
            foreach (var h in prevList) before.Add(h.Id);
            Heroes = NameMatcher.Match(Board, Pool, Mirrored, prevList);
            var after = new HashSet<int>();
            foreach (var h in Heroes) after.Add(h.Id);
            foreach (var oldH in prevList)
                if (!after.Contains(oldH.Id))
                    _heroProgress[oldH.Def.Id] = (oldH.Xp, oldH.UltCd);
            AssignGear(before);

            _aura = NewAura();
            _orphanCount = new int[Board.Cols, Board.Rows];
            _teamCd = 1f;
            _bunsHeroes.Clear();
            var teamSeen = new HashSet<HeroId>();
            var inHero = new bool[Board.Cols, Board.Rows];
            foreach (var h in Heroes)
            {
                var d = h.Def;
                foreach (var cell in h.Cells)
                    if (Board.InBounds(cell.c, cell.r)) inHero[cell.c, cell.r] = true;
                if (!before.Contains(h.Id))
                {
                    if (_heroProgress.TryGetValue(d.Id, out var saved))
                    {
                        if (h.Level < UnitDef.MaxLevel)
                            h.Xp = Math.Min(saved.xp, HeroInstance.XpNeed(h.Level) - 0.01f);
                        h.UltCd = Math.Min(saved.ultCd, UltMax(h));
                        _heroProgress.Remove(d.Id);
                    }
                    bool firstTime = FormedEver.Add(d.Id);
                    if (firstTime && Index == 0 && Items.WeeklyTheme == 2) Buns += 4;
                    int star = Items != null ? Items.HeroStar(d.Id) : 1;
                    if (firstTime && MetaGrowth.HasFastFirstUlt(star))
                    {
                        h.UltCd = Math.Min(h.UltCd, UltMax(h) * 0.70f);
                    }
                    if (firstTime && MetaGrowth.HasMasterSummonBurst(star))
                    {
                        Buns += MetaGrowth.MasterSummonBuns;
                        EnemySlowT = Math.Max(EnemySlowT, MetaGrowth.MasterSummonSlowSec);
                        Emit(new SimEvent { Type = Ev.Buns, Val = MetaGrowth.MasterSummonBuns, P = h.Pos, A = h.Id, Flag = 1 });
                    }
                    Emit(new SimEvent { Type = Ev.HeroFormed, A = h.Id, B = (int)d.Id, P = h.Pos, Flag = firstTime ? 0 : 1, Text = d.Name });
                    if (d.Name.Length >= 3 && _pressureHeroes.Add(d.Id))
                        TrySendPressure(EnemyKind.Jia, h.Pos, d.Name + "出阵施压");
                }
                if (d.TeamCd < 1f && teamSeen.Add(d.Id)) _teamCd *= d.TeamCd;
                if (d.KillBuns > 0) _bunsHeroes.Add(h);
                if (d.Aura < 1f)
                    foreach (var cell in h.Cells)
                        for (int dc = -1; dc <= 1; dc++)
                            for (int dr = -1; dr <= 1; dr++)
                                if (Board.InBounds(cell.c + dc, cell.r + dr))
                                    _aura[cell.c + dc, cell.r + dr] = Math.Min(_aura[cell.c + dc, cell.r + dr], d.Aura);
            }

            // 孤字助威光环：未成名的举牌义士鼓舞周围八格友军（高阶孤字鼓舞更强，叠乘保底0.85；选「义士同心」军令后效果翻倍）
            for (int c = 0; c < Board.Cols; c++)
                for (int r = 0; r < Board.Rows; r++)
                {
                    var p = Board.Pieces[c, r];
                    if (p == null || p.Type != PieceType.HeroChar || inHero[c, r]) continue;
                    int stacks = Math.Max(1, p.Level);
                    for (int dc = -1; dc <= 1; dc++)
                        for (int dr = -1; dr <= 1; dr++)
                        {
                            if (dc == 0 && dr == 0) continue;
                            int nc = c + dc, nr = r + dr;
                            if (!Board.InBounds(nc, nr)) continue;
                            _orphanCount[nc, nr] += stacks;
                        }
                }
            float orphanBase = HasDecree(DecreeId.OrphanBoost) ? 0.88f : Tuning.OrphanAura;
            float orphanFloor = HasDecree(DecreeId.OrphanBoost) ? 0.76f : Tuning.OrphanAuraFloor;
            for (int c = 0; c < Board.Cols; c++)
                for (int r = 0; r < Board.Rows; r++)
                {
                    int oc = _orphanCount[c, r];
                    if (oc <= 0) continue;
                    float orphanMul = Math.Max(orphanFloor, (float)Math.Pow(orphanBase, oc));
                    _aura[c, r] = Math.Min(_aura[c, r], orphanMul);
                }

            RecomputeBonds();
            if (!_luLinTriggered)
            {
                var lu = FindHeroOnField(HeroId.LuZhiShen);
                var lin = FindHeroOnField(HeroId.LinChong);
                if (lu != null && lin != null)
                {
                    _luLinTriggered = true;
                    foreach (var e in Enemies)
                    {
                        if (e.Dead || e.InBrush) continue;
                        if (!e.IsBig) Knock(e, 1.0f);
                        e.StunT = Math.Max(e.StunT, 1.2f);
                    }
                    int shovelGift = Board.AnyDiggable() ? 1 : 0;
                    if (shovelGift > 0) GrantShovels(1);
                    Emit(new SimEvent
                    {
                        Type = Ev.EasterCombo,
                        A = lu.Id,
                        B = (int)HeroId.LuZhiShen,
                        P = lu.Pos,
                        Val = shovelGift,
                        Flag = 1,
                        Text = "洒家护定林教头！",
                    });
                }
            }
        }

        void RecomputeBonds()
        {
            var on = new HashSet<HeroId>();
            foreach (var h in Heroes) on.Add(h.Def.Id);
            _bondDmg.Clear();
            _bondTraits.Clear();
            ActiveBonds.Clear();
            foreach (var b in Bond.All)
            {
                int n = 0;
                foreach (var id in b.Members) if (on.Contains(id)) n++;
                if (n < b.Need) continue;
                ActiveBonds.Add(b);
                foreach (var id in b.Members)
                {
                    if (!on.Contains(id)) continue;
                    _bondDmg.TryGetValue(id, out var v);
                    _bondDmg[id] = v + b.Dmg;
                    if (!_bondTraits.TryGetValue(id, out var set))
                        _bondTraits[id] = set = new HashSet<BondTrait>();
                    set.Add(b.Trait);
                }
                if (BondsEver.Add(b.Name))
                {
                    if (b.Trait == BondTrait.SwornGuard) ShieldT = Math.Max(ShieldT, 2.5f);
                    var at = new V2();
                    foreach (var h in Heroes) if (Array.IndexOf(b.Members, h.Def.Id) >= 0) { at = h.Pos; break; }
                    Emit(new SimEvent { Type = Ev.Bond, P = at, Val = b.Dmg, Flag = (int)b.Trait, Text = b.Name });
                    TrySendPressure(EnemyKind.Jia, at, b.Name + "羁绊压阵");
                }
            }
        }

        public HeroInstance HeroAt(int c, int r)
        {
            foreach (var h in Heroes)
                foreach (var cell in h.Cells)
                    if (cell.c == c && cell.r == r) return h;
            return null;
        }

        // ───────────── 战斗 ─────────────

        public void AddEnemy(Enemy e)
        {
            e.Pos = Board.PosAt(e.Progress);
            Enemies.Add(e);
        }

        public void Tick(float dt)
        {
            if (Dead) return;
            EnemySlowT = Math.Max(0, EnemySlowT - dt);
            _blazeBurstCd = Math.Max(0, _blazeBurstCd - dt);
            CoopGiftCd = Math.Max(0, CoopGiftCd - dt);
            HasteAllT = Math.Max(0, HasteAllT - dt);
            ItemHasteT = Math.Max(0, ItemHasteT - dt);
            WarDrumT = Math.Max(0, WarDrumT - dt);
            RainDiscountT = Math.Max(0, RainDiscountT - dt);
            MengCd = Math.Max(0, MengCd - dt);
            BaoziCd = Math.Max(0, BaoziCd - dt);
            ShuCd = Math.Max(0, ShuCd - dt);
            FuCd = Math.Max(0, FuCd - dt);
            TrapCd = Math.Max(0, TrapCd - dt);
            PenCd = Math.Max(0, PenCd - dt);
            JieLiangCd = Math.Max(0, JieLiangCd - dt);
            WarDrumCd = Math.Max(0, WarDrumCd - dt);
            if (ActiveCombo != null) ComboCd = Math.Max(0f, ComboCd - dt);
            if (_duelHaste.Count > 0)
            {
                var keys = new List<HeroId>(_duelHaste.Keys);
                foreach (var k in keys)
                {
                    float left = _duelHaste[k] - dt;
                    if (left <= 0f) _duelHaste.Remove(k);
                    else _duelHaste[k] = left;
                }
            }
            RallyT = Math.Max(0, RallyT - dt);
            _steleCd = Math.Max(0, _steleCd - dt);
            _pressureCd = Math.Max(0, _pressureCd - dt);
            ShieldT = Math.Max(0, ShieldT - dt);
            RainT = Math.Max(0, RainT - dt);
            for (int c = 0; c < Board.Cols; c++)
                for (int r = 0; r < Board.Rows; r++)
                {
                    Board.Fog[c, r] = Math.Max(0, Board.Fog[c, r] - dt);
                    Board.Seal[c, r] = Math.Max(0, Board.Seal[c, r] - dt);
                    var p = Board.Pieces[c, r];
                    if (p != null && p.StunT > 0) p.StunT = Math.Max(0, p.StunT - dt);
                }
            foreach (var p in Camp) if (p != null && p.StunT > 0) p.StunT = Math.Max(0, p.StunT - dt);

            MoveEnemies(dt);
            if (Dead) return;
            CheckNemesisDuel();
            TickBosses(dt);
            TickUnits(dt);
            TickHeroes(dt);
            TickStove(dt);
            TickStele();
            Enemies.RemoveAll(e => e.Dead);
        }

        void MoveEnemies(float dt)
        {
            float ruleMul = M.Chapter.Rule == BattleRule.ScorchingSun ? 1.15f : M.Chapter.Rule == BattleRule.FloodedMarsh ? 0.85f : 1f;
            if (M.HasRivalDecree(RivalDecreeId.SwiftMarch)) ruleMul *= 1.12f;
            float globalMul = (EnemySlowT > 0 ? 0.5f : 1f) * (Items.Marsh ? MetaGrowth.MarshSpeedMul(Items.RelicLv(2, Items.Marsh)) : 1f) * ruleMul;
            foreach (var e in Enemies)
            {
                if (e.Dead) continue;
                e.HasteT = Math.Max(0, e.HasteT - dt);
                e.SlowT = Math.Max(0, e.SlowT - dt);
                if (e.StunT > 0) { e.StunT -= dt; continue; }
                float spd = e.Def.Speed * globalMul * (e.HasteT > 0 ? 1.65f : 1f) * (e.Enraged ? 1.3f : 1f) * (e.SlowT > 0 ? Weapons.HookSlowMul : 1f);
                if (e.DashT > 0) { e.DashT -= dt; spd = Math.Max(spd, 2.8f); }
                e.Progress += spd * dt;
                if (e.Progress >= Board.PathLength)
                {
                    e.Dead = true;
                    Leak(e);
                    if (Dead) return;
                    continue;
                }
                e.Pos = Board.PosAt(e.Progress);
            }
        }

        void Leak(Enemy e)
        {
            if (ShieldT > 0)
            {
                Emit(new SimEvent { Type = Ev.Leak, A = e.Id, Val = 0, P = e.Pos, Flag = 1 });
                return;
            }
            int heartsBefore = Hearts;
            Hp = Math.Max(0, Hp - e.LeakDamage);
            Emit(new SimEvent { Type = Ev.Leak, A = e.Id, Val = e.LeakDamage, P = e.Pos });
            int lost = heartsBefore - Hearts;
            if (!Dead && lost > 0)
            {
                int perHeart = Math.Max(Tuning.RainBuns, RecruitCost);
                int gift = perHeart * lost;
                Buns += gift;
                Rains++;
                RainDiscountT = HasDecree(DecreeId.RainFavor) ? 8f : Tuning.RainDiscountWindow;
                Emit(new SimEvent { Type = Ev.Rain, Val = gift, Flag = EffectiveRecruitCost, P = Board.Goal.Center });
            }
        }

        void CheckNemesisDuel()
        {
            if (Heroes.Count == 0 || Enemies.Count == 0) return;
            foreach (var e in Enemies)
            {
                if (e.Boss == null || e.Dead || e.InBrush) continue;
                var nem = e.Boss.Nemesis;
                if (_dueledNemesis.Contains(nem)) continue;
                foreach (var h in Heroes)
                {
                    if (h.Def.Id != nem) continue;
                    _dueledNemesis.Add(nem);
                    _duelHaste[nem] = Tuning.NemesisDuelT;
                    h.Cd = 0f;
                    if (h.UltCd < 100f) h.UltCd *= 0.5f;
                    Emit(new SimEvent
                    {
                        Type = Ev.NemesisDuel,
                        A = h.Id,
                        B = (int)nem,
                        P = h.Pos,
                        Q = e.Pos,
                        Val = Tuning.NemesisDuelT,
                        Text = e.Boss.DuelShout(),
                    });
                    break;
                }
            }
        }

        void TickBosses(float dt)
        {
            for (int i = 0; i < Enemies.Count; i++)
            {
                var e = Enemies[i];
                if (e.Boss == null || e.Dead || e.InBrush) continue;
                if (!e.Enraged && e.Hp <= e.MaxHp * 0.5f)
                {
                    e.Enraged = true;
                    e.SkillT = Math.Min(e.SkillT, 0.4f);
                    Emit(new SimEvent { Type = Ev.BossRage, A = e.Id, P = e.Pos, Text = e.Boss.Name });
                }
                if (e.StunT > 0) continue;
                e.SkillT -= dt;
                if (e.SkillT > 0) continue;
                var skills = e.Boss.Skills;
                var skill = skills[e.SkillIx % skills.Length];
                e.SkillIx++;
                e.SkillT = CastBoss(e, skill) * (e.Enraged ? 0.75f : 1f);
            }
        }

        /// <summary>放一门绝技，返回下一次要等几秒。</summary>
        float CastBoss(Enemy e, BossSkill skill)
        {
            string shout = e.Boss.Name + "：";
            float cd, radius = 2.4f;
            switch (skill)
            {
                case BossSkill.Summon:
                    cd = 5.5f;
                    shout += "来人！";
                    for (int k = 0; k < 3; k++)
                    {
                        var s = M.SpawnOn(this, EnemyKind.Zu, Math.Max(0, e.Progress - 0.4f * (k + 1)));
                        if (s != null) Hex(e, skill, s.Pos, 0f);
                    }
                    break;
                case BossSkill.Haste:
                    cd = 4.5f;
                    shout += "快！快！";
                    radius = 3.4f;
                    foreach (var o in Enemies)
                        if (!o.Dead && V2.Dist(o.Pos, e.Pos) < 3.4f) o.HasteT = 3.2f;
                    break;
                case BossSkill.Daze:
                {
                    cd = 7f;
                    shout += "定！";
                    var list = new List<KeyValuePair<CellPos, Piece>>();
                    for (int c = 0; c < Board.Cols; c++)
                        for (int r = 0; r < Board.Rows; r++)
                        {
                            var p = Board.Pieces[c, r];
                            if (p != null && p.Type != PieceType.Shovel && p.StunT <= 0) list.Add(new KeyValuePair<CellPos, Piece>(new CellPos(c, r), p));
                        }
                    list.Sort((a, b) => b.Value.Level != a.Value.Level ? b.Value.Level.CompareTo(a.Value.Level) : a.Value.Id.CompareTo(b.Value.Id));
                    for (int k = 0; k < list.Count && k < 3; k++)
                    {
                        list[k].Value.StunT = 3f;
                        Hex(e, skill, list[k].Key.Center, 3f, list[k].Value.Id);
                    }
                    break;
                }
                case BossSkill.Fog:
                {
                    cd = 9f;
                    shout += "天昏地暗！";
                    int bc = 0, br = 0, best = -1;
                    for (int c = 0; c <= Board.Cols - 3; c++)
                        for (int r = 0; r <= Board.Rows - 2; r++)
                        {
                            int n = 0;
                            for (int dc = 0; dc < 3; dc++)
                                for (int dr = 0; dr < 2; dr++)
                                    if (Board.Open(c + dc, r + dr)) n += Board.Pieces[c + dc, r + dr] != null ? 3 : 1;
                            n = n * 8 + _rng.Range(0, 8);
                            if (n > best) { best = n; bc = c; br = r; }
                        }
                    for (int dc = 0; dc < 3; dc++)
                        for (int dr = 0; dr < 2; dr++)
                            Board.Fog[bc + dc, br + dr] = Math.Max(Board.Fog[bc + dc, br + dr], 5.5f);
                    Hex(e, skill, new V2(bc + 1.5f, br + 1f), 5.5f);
                    break;
                }
                case BossSkill.Seal:
                {
                    cd = 8f;
                    shout += "此处封了！";
                    var empty = new List<CellPos>();
                    var full = new List<CellPos>();
                    for (int c = 0; c < Board.Cols; c++)
                        for (int r = 0; r < Board.Rows; r++)
                        {
                            if (!Board.Open(c, r) || Board.Seal[c, r] > 0) continue;
                            (Board.Pieces[c, r] == null ? empty : full).Add(new CellPos(c, r));
                        }
                    for (int k = 0; k < 3; k++)
                    {
                        var from = empty.Count > 0 && (k < 2 || full.Count == 0) ? empty : full;
                        if (from.Count == 0) break;
                        int ix = _rng.Range(0, from.Count);
                        var cp = from[ix];
                        from.RemoveAt(ix);
                        Board.Seal[cp.c, cp.r] = 7f;
                        Hex(e, skill, cp.Center, 7f);
                    }
                    break;
                }
                case BossSkill.Rain:
                    cd = 8f;
                    shout += "风来！雨来！";
                    RainT = Math.Max(RainT, 4f);
                    radius = 99f;
                    Hex(e, skill, new V2(Board.Cols * 0.5f, Board.Rows * 0.5f), 4f);
                    break;
                case BossSkill.Charge:
                    cd = 6.5f;
                    shout += "冲啊！";
                    e.DashT = 0.5f;
                    foreach (var o in Enemies)
                        if (!o.Dead && !ReferenceEquals(o, e) && V2.Dist(o.Pos, e.Pos) < 1.6f) o.HasteT = Math.Max(o.HasteT, 1.5f);
                    break;
                case BossSkill.Crush:
                {
                    cd = 9f;
                    shout += "砸！";
                    Piece best = null;
                    var at = new CellPos();
                    for (int c = 0; c < Board.Cols; c++)
                        for (int r = 0; r < Board.Rows; r++)
                        {
                            var p = Board.Pieces[c, r];
                            if (p == null || p.Type != PieceType.Unit || p.Level < 2) continue;
                            if (best == null || p.Level > best.Level) { best = p; at = new CellPos(c, r); }
                        }
                    if (best != null)
                    {
                        best.Level--;
                        best.StunT = Math.Max(best.StunT, 1.5f);
                        Hex(e, skill, at.Center, best.Level, best.Id);
                    }
                    break;
                }
                case BossSkill.Steal:
                {
                    cd = 7f;
                    shout += "钱拿来！";
                    int n = Math.Min(Buns, 3 + Buns / 5);
                    Buns -= n;
                    Hex(e, skill, e.Pos, n);
                    break;
                }
                case BossSkill.Devour:
                {
                    cd = 6f;
                    shout += "吃了你！";
                    int eaten = 0;
                    foreach (var o in Enemies)
                    {
                        if (eaten >= 3) break;
                        if (o.Dead || o.IsBig || o.InBrush || V2.Dist(o.Pos, e.Pos) > 1.8f) continue;
                        o.Dead = true;
                        eaten++;
                        Hex(e, skill, o.Pos, 0f, o.Id);
                    }
                    float heal = e.MaxHp * (0.03f + 0.07f * eaten);
                    e.Hp = Math.Min(e.MaxHp, e.Hp + heal);
                    Hex(e, skill, e.Pos, heal, e.Id);
                    break;
                }
                case BossSkill.Revive:
                {
                    cd = 8f;
                    shout += "起来！";
                    int n = 0;
                    for (int k = _graves.Count - 1; k >= 0 && n < 4; k--, n++)
                    {
                        var s = M.SpawnOn(this, EnemyKind.Zu, _graves[k]);
                        if (s == null) break;
                        s.Hp = s.MaxHp *= 0.6f;
                        Hex(e, skill, s.Pos, 0f, s.Id);
                    }
                    _graves.Clear();
                    for (; n < 2; n++)
                    {
                        var s = M.SpawnOn(this, EnemyKind.Zu, Math.Max(0, e.Progress - 0.5f * (n + 1)));
                        if (s != null) Hex(e, skill, s.Pos, 0f, s.Id);
                    }
                    break;
                }
                default:
                    cd = 6f;
                    shout += "铁布衫！";
                    radius = 1.6f;
                    break;
            }
            Emit(new SimEvent { Type = Ev.Ult, A = e.Id, B = (int)skill, P = e.Pos, Val = radius, Text = shout, Flag = 1 });
            return cd;
        }

        void Hex(Enemy boss, BossSkill skill, V2 at, float val, int target = 0) =>
            Emit(new SimEvent { Type = Ev.BossHex, A = boss.Id, B = (int)skill, P = at, Q = boss.Pos, Val = val, Flag = target });

        /// <summary>被定身，或者站在封条上：这一刻不出手。</summary>
        bool Disabled(Piece p, int c, int r) => p.StunT > 0 || Board.Seal[c, r] > 0;

        bool Disabled(HeroInstance h)
        {
            for (int i = 0; i < h.Cells.Length; i++)
                if (Disabled(h.Pieces[i], h.Cells[i].c, h.Cells[i].r)) return true;
            return false;
        }

        float CdMul(int c, int r)
        {
            float m = 1f;
            m *= _teamCd;
            m *= _aura[c, r];
            if (HasteAllT > 0) m *= 0.5f;
            if (RallyT > 0) m *= 0.75f;
            if (ItemHasteT > 0) m *= 0.71f;
            if (WarDrumT > 0) m *= 0.69f;
            if (RainT > 0) m *= 1.5f;
            if (Board.Fog[c, r] > 0) m *= 1.8f;
            if (Index == 1 && M.HasRivalDecree(RivalDecreeId.CrossPressure)) m *= 0.88f;
            return m;
        }

        void TickUnits(float dt)
        {
            for (int c = 0; c < Board.Cols; c++)
            {
                for (int r = 0; r < Board.Rows; r++)
                {
                    var p = Board.Pieces[c, r];
                    if (p == null || p.Type != PieceType.Unit || Disabled(p, c, r)) continue;
                    _unitCd.TryGetValue(p.Id, out var cd);
                    cd -= dt;
                    if (cd > 0) { _unitCd[p.Id] = cd; continue; }
                    var def = UnitDef.Get(p.Kind);
                    var pos = new CellPos(c, r).Center;
                    float range = def.RangeWith(Items.Far) * (M.Chapter.Rule == BattleRule.Labyrinth && p.Kind == UnitKind.Gong ? 1.25f : 1f);
                    if (p.Kind == UnitKind.Gong && HasDecree(DecreeId.BowVolley)) range += 0.5f;
                    var target = FindTarget(pos, range, false);
                    if (target == null) { _unitCd[p.Id] = 0; continue; }
                    float unitCd = def.CooldownAt(p.Level) * CdMul(c, r);
                    if (p.Kind == UnitKind.Gong && HasDecree(DecreeId.BowVolley)) unitCd *= 0.82f;
                    _unitCd[p.Id] = unitCd;
                    float dmg = def.DamageAt(p.Level) * (M.Chapter.Rule == BattleRule.IronCavalry && p.Kind == UnitKind.Qiang ? 1.35f : 1f);
                    if (Items.Far && (p.Kind == UnitKind.Gong || p.Kind == UnitKind.Qiang))
                        dmg *= MetaGrowth.FarRangedDmgMul(Items.RelicLv(10, Items.Far));
                    bool unitCrit = false;
                    if (p.Kind == UnitKind.Dao && HasDecree(DecreeId.DaoCrit))
                    {
                        dmg *= 1.15f;
                        if (_rng.Chance(0.25f)) { dmg *= 1.8f; unitCrit = true; }
                    }
                    else if (p.Kind == UnitKind.Qiang && HasDecree(DecreeId.SpearPierce)) dmg *= 1.18f;
                    else if (p.Kind == UnitKind.Qi && HasDecree(DecreeId.QiCharge)) dmg *= 1.18f;
                    Emit(new SimEvent { Type = Ev.Attack, A = p.Id, B = (int)p.Kind, P = pos, Q = target.Pos, Val = p.Level });

                    int pierce = def.Pierce + (p.Kind == UnitKind.Qiang && HasDecree(DecreeId.SpearPierce) ? 1 : 0);
                    if (pierce > 1) PierceLine(pos, target.Pos, range, pierce, dmg, null);
                    else
                    {
                        Hit(target, dmg, null, unitCrit);
                        if (def.Splash > 0) Splash(target, def.Splash, dmg * 0.5f, null);
                        float knock = def.Knockback * (p.Kind == UnitKind.Qi && HasDecree(DecreeId.QiCharge) ? 2f : 1f);
                        if (knock > 0 && !target.IsBig) Knock(target, knock);
                    }
                    // v1.3.6 四大视觉质变流派触发（小兵普攻侧）
                    if (p.Kind == UnitKind.Dao && unitCrit && BuildTier(BuildPath.Blaze) > 0)
                        TriggerBlazeProc(pos, target, dmg, null);
                    if ((p.Kind == UnitKind.Gong || p.Kind == UnitKind.Qiang) && BuildTier(BuildPath.Volley) > 0)
                        MaybeTriggerVolleyProc(pos, target, dmg, null);
                    if (p.Kind == UnitKind.Qi && BuildTier(BuildPath.Blade) > 0)
                        MaybeTriggerBladeProc(pos, target, dmg, null);
                }
            }
        }

        /// <summary>开着时，带头好汉的大招不自己放，等玩家点技能钮。</summary>
        public bool ManualUlt;

        /// <summary>带头好汉：等级最高，同级看名字字数，再同就是先凑出来的。</summary>
        public HeroInstance LeadHero
        {
            get
            {
                HeroInstance best = null;
                foreach (var h in Heroes)
                {
                    if (best == null) { best = h; continue; }
                    if (h.Level != best.Level) { if (h.Level > best.Level) best = h; continue; }
                    if (h.Def.Name.Length != best.Def.Name.Length) { if (h.Def.Name.Length > best.Def.Name.Length) best = h; continue; }
                    if (h.Id < best.Id) best = h;
                }
                return best;
            }
        }

        public bool LeadUltReady
        {
            get { var h = LeadHero; return h != null && h.UltCd <= 0; }
        }

        /// <summary>这名好汉大招转满一圈要多久。兵器、奇门羁绊、列传圆满、好汉星阶与梁山军令会把这一圈缩短。</summary>
        public float UltMax(HeroInstance h) =>
            h.Def.UltCooldown * AffixOf(h.Def).UltCd * (HasBondTrait(h.Def.Id, BondTrait.MysticUlt) ? 0.8f : 1f) * BioUltCdMul(h.Def.Id) * MetaGrowth.StarUltCdMul(Items != null ? Items.HeroStar(h.Def.Id) : 1) * (HasDecree(DecreeId.HeroHaste) ? 0.8f : 1f);

        /// <summary>玩家点技能钮放带头好汉的大招。没有目标时不进冷却。</summary>
        public bool CastLeadUlt()
        {
            if (Dead || M.Over) return false;
            var h = LeadHero;
            if (h == null || h.UltCd > 0 || Disabled(h)) return false;
            _curHero = h;
            var aff = AffixOf(h.Def);
            bool ok = TryUlt(h, h.Pos, aff);
            _curHero = null;
            if (ok) h.UltCd = UltMax(h);
            return ok;
        }

        void TickHeroes(float dt)
        {
            var lead = ManualUlt ? LeadHero : null;
            foreach (var h in Heroes)
            {
                var def = h.Def;
                h.Cd -= dt;
                h.UltCd -= dt;
                var pos = h.Pos;
                _curHero = h;
                var aff = AffixOf(def);
                if (Disabled(h)) continue;

                if (h != lead && h.UltCd <= 0 && TryUlt(h, pos, aff))
                {
                    h.UltCd = UltMax(h);
                    if (BuildTier(BuildPath.Thunder) >= 3) TriggerThunderProc(pos, FindTarget(pos, 99f, true), HeroDamage(h, aff) * 0.9f, def, true);
                }

                if (def.NoAttack) GainXp(h, dt * 0.35f);
                if (def.NoAttack || h.Cd > 0) continue;
                float range = ShownRange(def);
                var target = FindTarget(pos, range, def.PreferBig);
                if (target == null) { h.Cd = 0; continue; }
                var move = Weapons.MoveOf(GearOf(def));
                float bondCd = HasBondTrait(def.Id, BondTrait.SwornGuard) ? 0.85f : 1f;
                float duelCd = _duelHaste.ContainsKey(def.Id) ? Tuning.NemesisDuelCd : 1f;
                float ruleCd = M.Chapter.Rule == BattleRule.ScorchingSun && (def.Look == Look.Poison || def.Look == Look.Magic) ? 0.8f : 1f;
                h.Cd = def.CooldownAt(h.Level) * CdMul(h.Cells[0].c, h.Cells[0].r) * aff.Cd * bondCd * duelCd * ruleCd * (move == WeaponMove.WideAxe ? Weapons.AxeCdMul : 1f);
                float dmg = HeroDamage(h, aff);
                int crit = 0;
                float critChance = def.CritChance + aff.Crit + (HasBondTrait(def.Id, BondTrait.PierceCrit) ? 0.12f : 0f);
                if (critChance > 0 && _rng.Chance(critChance)) { dmg *= def.CritMul; crit = 1; }
                if (move == WeaponMove.FarBow) dmg *= 1f + FarBowBonus(V2.Dist(pos, target.Pos));
                Emit(new SimEvent { Type = Ev.HeroAttack, A = h.Id, B = (int)def.Id, P = pos, Q = target.Pos, Flag = crit });

                int pierce = def.Pierce + (def.Pierce > 1 ? aff.Pierce : 0);
                if (pierce > 1)
                {
                    var hits = PierceLine(pos, target.Pos, range, pierce, dmg, def);
                    if (move == WeaponMove.Snake)
                        foreach (var e in hits) if (!e.IsBig) e.StunT = Math.Max(e.StunT, Weapons.SnakeStun);
                }
                else
                {
                    if (move == WeaponMove.FirstCut && !target.Cut) { target.Cut = true; dmg *= Weapons.FirstCutMul; }
                    Hit(target, dmg, def, crit == 1);
                    float splash = def.Splash + aff.Splash;
                    if (move == WeaponMove.WideAxe) splash = Math.Max(splash, 0.6f) * Weapons.AxeSplashMul;
                    if (splash > 0) Splash(target, splash, dmg * 0.6f, def);
                    if (move == WeaponMove.Snake && !target.IsBig) target.StunT = Math.Max(target.StunT, Weapons.SnakeStun);
                }
                if (move == WeaponMove.Hook && target.Boss == null) target.SlowT = Math.Max(target.SlowT, Weapons.HookSlowT);
                if (h.OnWater && HasBondTrait(def.Id, BondTrait.WaveWater) && target.Boss == null)
                    target.SlowT = Math.Max(target.SlowT, 1.2f);
                float stun = def.HitStun + aff.Stun;
                if (stun > 0) target.StunT = Math.Max(target.StunT, stun);
                float knock = def.HitKnock + aff.Knock;
                if (move == WeaponMove.StaffKnock) knock = Math.Max(knock, Weapons.StaffKnock);
                if (knock > 0 && !target.IsBig) Knock(target, knock);
                GainXp(h, 0.2f);
                // v1.3.6 四大视觉质变流派触发（好汉普攻侧）
                if (BuildTier(BuildPath.Thunder) > 0) MaybeTriggerThunderProc(pos, target, dmg, def);
                if (BuildTier(BuildPath.Blaze) > 0 && (crit == 1 || def.Range <= 2.3f)) MaybeTriggerBlazeHeroProc(pos, target, dmg, def, crit == 1);
                if (BuildTier(BuildPath.Volley) > 0 && def.Range > 2.3f) MaybeTriggerVolleyProc(pos, target, dmg, def);
                if (BuildTier(BuildPath.Blade) > 0) MaybeTriggerBladeProc(pos, target, dmg, def);
            }
            _curHero = null;
        }

        void MaybeTriggerThunderProc(V2 from, Enemy target, float baseDmg, HeroDef src)
        {
            int tier = BuildTier(BuildPath.Thunder);
            if (tier <= 0 || target == null || _inBuildProc) return;
            _thunderAcc++;
            int need = tier >= 3 ? 3 : 4;
            if (_thunderAcc < need) return;
            _thunderAcc = 0;
            TriggerThunderProc(from, target, baseDmg, src, false);
        }

        void TriggerThunderProc(V2 from, Enemy primary, float baseDmg, HeroDef src, bool fromUlt)
        {
            int tier = BuildTier(BuildPath.Thunder);
            if (tier <= 0 || primary == null || _inBuildProc) return;
            _inBuildProc = true;
            try
            {
                float mul = (tier == 1 ? 0.85f : tier == 2 ? 1.05f : 1.25f) * (HasDecree(DecreeId.ThunderChain) ? 1.35f : 1f);
                int maxTargets = tier == 1 ? 1 : tier == 2 ? 3 : 5;
                var hits = new List<Enemy>();
                if (!primary.Dead && !primary.InBrush) hits.Add(primary);
                if (maxTargets > 1)
                {
                    var near = new List<Enemy>();
                    foreach (var e in Enemies)
                        if (!e.Dead && !e.InBrush && e != primary) near.Add(e);
                    near.Sort((a, b) => V2.Dist(a.Pos, primary.Pos).CompareTo(V2.Dist(b.Pos, primary.Pos)));
                    for (int i = 0; i < near.Count && hits.Count < maxTargets; i++)
                        hits.Add(near[i]);
                }
                for (int i = 0; i < hits.Count; i++)
                {
                    var e = hits[i];
                    if (e.Dead) continue;
                    Hit(e, baseDmg * mul * (i == 0 ? 1f : 0.72f), src, tier >= 3 && i == 0);
                    if (!e.Dead && (tier >= 2 || HasDecree(DecreeId.ThunderChain)))
                        e.SlowT = Math.Max(e.SlowT, tier >= 3 ? 2.0f : 1.2f);
                }
                Emit(new SimEvent
                {
                    Type = Ev.BuildProc,
                    A = (int)BuildPath.Thunder,
                    B = tier,
                    P = from,
                    Q = primary.Pos,
                    Val = hits.Count,
                    Flag = (tier >= 3 || fromUlt) ? 1 : 0,
                });
            }
            finally { _inBuildProc = false; }
        }

        void MaybeTriggerBlazeHeroProc(V2 from, Enemy target, float baseDmg, HeroDef src, bool crit)
        {
            int tier = BuildTier(BuildPath.Blaze);
            if (tier <= 0 || target == null || _inBuildProc) return;
            if (!crit)
            {
                _blazeAcc++;
                if (_blazeAcc < (tier >= 3 ? 2 : 3)) return;
                _blazeAcc = 0;
            }
            TriggerBlazeProc(from, target, baseDmg, src);
        }

        void TriggerBlazeProc(V2 from, Enemy target, float baseDmg, HeroDef src)
        {
            int tier = BuildTier(BuildPath.Blaze);
            if (tier <= 0 || target == null || _inBuildProc || _blazeBurstCd > 0f) return;
            _inBuildProc = true;
            _blazeBurstCd = tier >= 3 ? 0.24f : 0.30f;
            try
            {
                float radius = (tier == 1 ? 1.0f : tier == 2 ? 1.45f : 2.3f) * (HasDecree(DecreeId.BlazeRing) ? 1.35f : 1f);
                float mul = (tier == 1 ? 0.55f : tier == 2 ? 0.78f : 1.08f) * (HasDecree(DecreeId.BlazeRing) ? 1.30f : 1f);
                var center = target.Pos;
                foreach (var e in new List<Enemy>(Enemies))
                {
                    if (e.Dead || e.InBrush || V2.Dist(e.Pos, center) > radius) continue;
                    Hit(e, baseDmg * mul, src, tier >= 3);
                }
                Emit(new SimEvent
                {
                    Type = Ev.BuildProc,
                    A = (int)BuildPath.Blaze,
                    B = tier,
                    P = from,
                    Q = center,
                    Val = radius,
                    Flag = tier >= 3 ? 1 : 0,
                });
            }
            finally { _inBuildProc = false; }
        }

        void MaybeTriggerVolleyProc(V2 from, Enemy target, float baseDmg, HeroDef src)
        {
            int tier = BuildTier(BuildPath.Volley);
            if (tier <= 0 || target == null || _inBuildProc) return;
            _volleyAcc++;
            int need = tier >= 3 ? 2 : 3;
            if (_volleyAcc < need) return;
            _volleyAcc = 0;
            _inBuildProc = true;
            try
            {
                float mul = (tier == 1 ? 0.65f : tier == 2 ? 0.82f : 0.95f) * (HasDecree(DecreeId.FrostVolley) ? 1.30f : 1f);
                int pierce = tier == 1 ? 1 : tier == 2 ? 3 : 4;
                var hits = PierceLine(from, target.Pos, 4.5f, pierce, baseDmg * mul, src);
                if (tier >= 2 || HasDecree(DecreeId.FrostVolley))
                {
                    foreach (var e in hits)
                        if (!e.Dead) e.SlowT = Math.Max(e.SlowT, HasDecree(DecreeId.FrostVolley) ? 1.6f : 1.1f);
                }
                if (tier >= 3)
                {
                    // 3层质变：追加 2 支扇形侧翼穿云冰矢扫射邻近敌军
                    int extra = 0;
                    foreach (var e in new List<Enemy>(Enemies))
                    {
                        if (e.Dead || e.InBrush || e == target || V2.Dist(e.Pos, target.Pos) > 2.4f) continue;
                        Hit(e, baseDmg * mul * 0.85f, src, false);
                        if (!e.Dead) e.SlowT = Math.Max(e.SlowT, 1.5f);
                        if (++extra >= 2) break;
                    }
                }
                Emit(new SimEvent
                {
                    Type = Ev.BuildProc,
                    A = (int)BuildPath.Volley,
                    B = tier,
                    P = from,
                    Q = target.Pos,
                    Val = tier >= 3 ? 3f : pierce,
                    Flag = tier >= 3 ? 1 : 0,
                });
            }
            finally { _inBuildProc = false; }
        }

        void MaybeTriggerBladeProc(V2 from, Enemy target, float baseDmg, HeroDef src)
        {
            int tier = BuildTier(BuildPath.Blade);
            if (tier <= 0 || target == null || _inBuildProc) return;
            _bladeAcc++;
            int need = tier >= 3 ? 3 : 4;
            if (_bladeAcc < need) return;
            _bladeAcc = 0;
            _inBuildProc = true;
            try
            {
                float radius = tier == 1 ? 1.25f : tier == 2 ? 1.75f : 2.35f;
                float mul = (tier == 1 ? 0.72f : tier == 2 ? 0.95f : 1.25f) * (HasDecree(DecreeId.BladeTempest) ? 1.35f : 1f);
                var center = target.Pos;
                // 十步刀罡传 src 或非 null 英雄来源实现无视护甲破甲斩击
                var armorIgnoreSrc = HasDecree(DecreeId.BladeTempest) ? (src ?? HeroDef.Get(HeroId.GuanSheng)) : src;
                foreach (var e in new List<Enemy>(Enemies))
                {
                    if (e.Dead || e.InBrush || V2.Dist(e.Pos, center) > radius) continue;
                    Hit(e, baseDmg * mul, armorIgnoreSrc, tier >= 3);
                    if (!e.Dead && tier >= 2 && !e.IsBig) Knock(e, tier >= 3 ? 0.55f : 0.32f);
                }
                Emit(new SimEvent
                {
                    Type = Ev.BuildProc,
                    A = (int)BuildPath.Blade,
                    B = tier,
                    P = from,
                    Q = center,
                    Val = radius,
                    Flag = tier >= 3 ? 1 : 0,
                });
            }
            finally { _inBuildProc = false; }
        }

        /// <summary>好汉打仗涨经验，攒满后名字里每个字都升一级（最高五级）。</summary>
        void GainXp(HeroInstance h, float xp)
        {
            if (h.Level >= UnitDef.MaxLevel) return;
            h.Xp += xp;
            if (h.Xp < HeroInstance.XpNeed(h.Level)) return;
            h.Xp = 0;
            int next = h.Level + 1;
            foreach (var p in h.Pieces) p.Level = Math.Max(p.Level, next);
            h.Level = next;
            Emit(new SimEvent { Type = Ev.HeroLevel, A = h.Id, B = (int)h.Def.Id, Val = next, P = h.Pos, Text = h.Def.Name });
        }

        bool TryUlt(HeroInstance h, V2 pos, in WeaponAffix aff)
        {
            var def = h.Def;
            float dmg = HeroDamage(h, aff) * aff.UltMul;
            bool any = Enemies.Count > 0;
            float radius = 0;
            switch (def.UltKind)
            {
                case UltKind.Buns:
                {
                    int gain = def.UltN;
                    if (def.Id == HeroId.WuDaLang)
                    {
                        var bro = FindHeroOnField(HeroId.WuSong);
                        if (bro != null)
                        {
                            gain += 2;
                            var t = FindTarget(bro.Pos, 99f, true);
                            if (t != null)
                            {
                                Emit(new SimEvent { Type = Ev.HeroAttack, A = bro.Id, B = (int)HeroId.WuSong, P = bro.Pos, Q = t.Pos, Flag = 1 });
                                Hit(t, HeroDamage(bro, AffixOf(bro.Def)) * 2.5f, bro.Def, true);
                            }
                            Emit(new SimEvent
                            {
                                Type = Ev.EasterCombo,
                                A = bro.Id,
                                B = (int)HeroId.WuSong,
                                P = bro.Pos,
                                Val = 2,
                                Flag = 2,
                                Text = "哥哥莫怕！",
                            });
                        }
                    }
                    Buns += gain;
                    Emit(new SimEvent { Type = Ev.Buns, Val = gain, P = pos });
                    if (def.Hidden) return true;
                    radius = 0.6f;
                    break;
                }
                case UltKind.SlowAll:
                    if (!any) return false;
                    EnemySlowT = Math.Max(EnemySlowT, def.UltT);
                    radius = 99;
                    break;
                case UltKind.HasteAll:
                    if (!any) return false;
                    HasteAllT = Math.Max(HasteAllT, def.UltT);
                    radius = 99;
                    break;
                case UltKind.Combo:
                {
                    if (FindTarget(pos, def.UltR, false) == null) return false;
                    for (int i = 0; i < def.UltN; i++)
                    {
                        var t = FindTarget(pos, def.UltR, false);
                        if (t == null) break;
                        Hit(t, dmg * def.UltMul, def);
                    }
                    radius = def.UltR;
                    break;
                }
                case UltKind.Area:
                    radius = def.UltR;
                    if (!AreaAny(pos, radius)) return false;
                    foreach (var e in InRange(pos, radius))
                    {
                        if (def.UltStun > 0) e.StunT = Math.Max(e.StunT, def.UltStun);
                        if (def.UltKnock > 0 && !e.IsBig) Knock(e, def.UltKnock);
                        if (def.UltMul > 0) Hit(e, dmg * def.UltMul, def);
                    }
                    break;
                case UltKind.Snipe:
                {
                    Enemy best = null;
                    foreach (var e in Enemies) if (!e.Dead && !e.InBrush && (best == null || e.Hp > best.Hp)) best = e;
                    if (best == null) return false;
                    Emit(new SimEvent { Type = Ev.HeroAttack, A = h.Id, B = (int)def.Id, P = pos, Q = best.Pos, Flag = 2 });
                    Hit(best, dmg * def.UltMul, def, true);
                    foreach (var e in InRange(pos, 99f)) if (e != best) Hit(e, dmg * 2f, def);
                    radius = 99f;
                    break;
                }
                case UltKind.Throw:
                {
                    Enemy best = null;
                    foreach (var e in InRange(pos, def.UltR)) if (best == null || e.MaxHp > best.MaxHp) best = e;
                    if (best == null) return false;
                    Knock(best, def.UltKnock);
                    Hit(best, dmg * def.UltMul, def, true);
                    radius = 1f;
                    break;
                }
                case UltKind.Blast:
                {
                    Enemy center = null;
                    int bestN = 0;
                    foreach (var e in InRange(pos, 4f))
                    {
                        int n = 0;
                        foreach (var o in Enemies) if (!o.Dead && !o.InBrush && V2.Dist(o.Pos, e.Pos) < def.UltR) n++;
                        if (n > bestN) { bestN = n; center = e; }
                    }
                    if (center == null) return false;
                    pos = center.Pos;
                    radius = def.UltR;
                    foreach (var e in InRange(pos, radius))
                    {
                        if (def.UltStun > 0) e.StunT = Math.Max(e.StunT, def.UltStun);
                        Hit(e, dmg * def.UltMul, def);
                    }
                    break;
                }
                case UltKind.Pin:
                {
                    var t = FindTarget(pos, Math.Min(def.Range, 50f) + 0.5f, def.PreferBig);
                    if (t == null) return false;
                    t.StunT = Math.Max(t.StunT, def.UltStun);
                    Hit(t, dmg * def.UltMul, def, true);
                    pos = t.Pos;
                    radius = 1f;
                    break;
                }
                case UltKind.Lasso:
                {
                    var list = InRange(pos, def.UltR);
                    if (list.Count == 0) return false;
                    list.Sort((a, b) => b.Progress.CompareTo(a.Progress));
                    for (int i = 0; i < list.Count && i < def.UltN; i++)
                    {
                        list[i].StunT = Math.Max(list[i].StunT, def.UltStun);
                        Hit(list[i], dmg * def.UltMul, def);
                    }
                    if (def.Id == HeroId.HuSanNiang)
                    {
                        var hub = FindHeroOnField(HeroId.WangYing);
                        if (hub != null)
                        {
                            hub.Cd = 0f;
                            ShieldT = Math.Max(ShieldT, 1.5f);
                            Emit(new SimEvent
                            {
                                Type = Ev.EasterCombo,
                                A = hub.Id,
                                B = (int)HeroId.WangYing,
                                P = hub.Pos,
                                Flag = 3,
                                Text = "娘子威武！",
                            });
                        }
                    }
                    radius = def.UltR;
                    break;
                }
                case UltKind.Shovel:
                    if (Board.AnyDiggable() && !HasShovel())
                    {
                        GrantShovels(1);
                        radius = 0.5f;
                        break;
                    }
                    radius = def.UltR;
                    if (!AreaAny(pos, radius)) return false;
                    foreach (var e in InRange(pos, radius)) Hit(e, dmg * def.UltMul, def);
                    break;
                case UltKind.Volley:
                {
                    float r = def.Range >= 50f ? 99f : Math.Max(def.Range, 2f) + 1f;
                    var list = InRange(pos, r);
                    if (list.Count == 0) return false;
                    list.Sort((a, b) => b.Progress.CompareTo(a.Progress));
                    for (int i = 0; i < def.UltN; i++)
                    {
                        var t = list[i % list.Count];
                        Emit(new SimEvent { Type = Ev.HeroAttack, A = h.Id, B = (int)def.Id, P = pos, Q = t.Pos, Flag = 3 });
                        Hit(t, dmg * def.UltMul, def);
                    }
                    radius = r;
                    break;
                }
                case UltKind.Storm:
                    if (!AreaAny(pos, 99f)) return false;
                    foreach (var e in InRange(pos, 99f))
                    {
                        if (def.UltStun > 0) e.StunT = Math.Max(e.StunT, def.UltStun);
                        Hit(e, dmg * def.UltMul, def);
                    }
                    radius = 99;
                    break;
                case UltKind.Heal:
                {
                    if (Hp >= MaxHp) return false;
                    int before = Hp;
                    Hp = Math.Min(MaxHp, Hp + def.UltN);
                    Emit(new SimEvent { Type = Ev.Heal, Val = Hp - before, P = Board.Goal.Center, A = h.Id, B = (int)def.Id });
                    radius = 0.8f;
                    break;
                }
                case UltKind.Rally:
                    if (!any) return false;
                    ShieldT = Math.Max(ShieldT, def.UltT);
                    RallyT = Math.Max(RallyT, def.UltT);
                    radius = 99;
                    break;
                case UltKind.Shield:
                    if (!any) return false;
                    ShieldT = Math.Max(ShieldT, def.UltT);
                    radius = 0.8f;
                    pos = Board.Goal.Center;
                    break;
                case UltKind.Upgrade:
                {
                    Piece best = null;
                    for (int c = 0; c < Board.Cols; c++)
                        for (int r = 0; r < Board.Rows; r++)
                        {
                            var p = Board.Pieces[c, r];
                            if (p == null || p.Type != PieceType.Unit || p.Level >= UnitDef.MaxLevel) continue;
                            if (best == null || p.Level < best.Level) { best = p; pos = new CellPos(c, r).Center; }
                        }
                    if (best == null) return false;
                    MergeInto(best, pos);
                    radius = 0.6f;
                    break;
                }
                case UltKind.Steal:
                {
                    var other = M.Sides[1 - Index];
                    int n = other == null ? 0 : Math.Min(def.UltN, other.Buns);
                    if (n <= 0) return false;
                    other.Buns -= n;
                    Buns += n;
                    Emit(new SimEvent { Type = Ev.Steal, Val = n, P = pos, A = h.Id, B = (int)def.Id });
                    radius = 0.6f;
                    break;
                }
                default:
                    return false;
            }
            Emit(new SimEvent { Type = Ev.Ult, A = h.Id, B = (int)def.Id, P = pos, Val = radius, Text = def.Ult });
            return true;
        }

        void TickStele()
        {
            if (!Items.Stele || _steleCd > 0) return;
            var goal = Board.Goal.Center;
            foreach (var e in Enemies)
            {
                if (e.Dead || V2.Dist(e.Pos, goal) > 1.8f) continue;
                int steleLv = Items.RelicLv(3, Items.Stele);
                _steleCd = MetaGrowth.SteleCooldown(steleLv);
                var at = e.Pos;
                float steleMul = MetaGrowth.SteleDamageMul(steleLv);
                foreach (var o in InRange(at, 1.1f)) Hit(o, Tuning.WaveHp(M.Wave) * 12f * steleMul, null);
                Emit(new SimEvent { Type = Ev.ItemUsed, Text = "石碣天降", P = at, Flag = 1 });
                return;
            }
        }

        Enemy FindTarget(V2 pos, float range, bool preferBig)
        {
            Enemy best = null;
            float bestScore = float.MinValue;
            foreach (var e in Enemies)
            {
                if (e.Dead || e.InBrush || V2.Dist(pos, e.Pos) > range) continue;
                float s = e.Progress + (preferBig && e.IsBig ? 1000f : 0f);
                if (s > bestScore) { bestScore = s; best = e; }
            }
            return best;
        }

        bool AreaAny(V2 pos, float r)
        {
            foreach (var e in Enemies) if (!e.Dead && !e.InBrush && V2.Dist(pos, e.Pos) <= r) return true;
            return false;
        }

        List<Enemy> InRange(V2 pos, float r)
        {
            var list = new List<Enemy>();
            foreach (var e in Enemies) if (!e.Dead && !e.InBrush && V2.Dist(pos, e.Pos) <= r) list.Add(e);
            return list;
        }

        public static float FarBowBonus(float dist) => Math.Min(Weapons.FarBowCap, Math.Max(0f, dist) * Weapons.FarBowPerCell);

        List<Enemy> PierceLine(V2 from, V2 to, float range, int count, float dmg, HeroDef src)
        {
            var hit = new List<Enemy>();
            var dir = (to - from).Norm;
            var hits = new List<KeyValuePair<float, Enemy>>();
            foreach (var e in Enemies)
            {
                if (e.Dead || e.InBrush) continue;
                var d = e.Pos - from;
                float along = V2.Dot(d, dir);
                if (along < -0.2f || along > range + 0.4f) continue;
                var perp = d - dir * along;
                if (perp.Len > 0.42f) continue;
                hits.Add(new KeyValuePair<float, Enemy>(along, e));
            }
            hits.Sort((a, b) => a.Key.CompareTo(b.Key));
            for (int i = 0; i < hits.Count && i < count; i++)
            {
                hit.Add(hits[i].Value);
                Hit(hits[i].Value, dmg, src);
            }
            return hit;
        }

        void Splash(Enemy center, float radius, float dmg, HeroDef src)
        {
            foreach (var e in Enemies)
                if (!e.Dead && !e.InBrush && !ReferenceEquals(e, center) && V2.Dist(e.Pos, center.Pos) <= radius) Hit(e, dmg, src);
        }

        void Knock(Enemy e, float dist)
        {
            e.Progress = Math.Max(0, e.Progress - dist);
            e.Pos = Board.PosAt(e.Progress);
        }

        void Hit(Enemy e, float dmg, HeroDef src, bool crit = false)
        {
            if (e.Dead || e.InBrush) return;
            if (Items.Flag) dmg *= MetaGrowth.FlagDamageMul(Items.RelicLv(1, Items.Flag));
            int flag = crit ? 1 : 0;
            if (e.Boss != null)
            {
                if (src != null && src.Id == e.Boss.Nemesis) { dmg *= Tuning.BossNemesisMul; flag = 2; }
                else if (e.Boss.Has(BossSkill.Resist))
                {
                    dmg *= 0.5f;
                    if (flag == 0) flag = 3;
                }
            }
            if (e.Def.Armor > 0 && src == null) dmg *= 1f - e.Def.Armor;
            if (M.HasRivalDecree(RivalDecreeId.IronArmor) && src == null) dmg *= 0.88f;
            if (src != null && (e.Def.Armor > 0 || e.Boss != null) && HasBondTrait(src.Id, BondTrait.PierceCrit))
                dmg *= 1.10f;
            if (src != null && (e.Boss != null || e.IsBig))
                dmg *= WeaponSoulBossMul(src);
            e.Hp -= dmg;
            Emit(new SimEvent { Type = Ev.Hit, A = e.Id, B = src != null ? 1 : 0, Val = dmg, Flag = flag, P = e.Pos });
            if (e.Hp > 0) return;

            e.Dead = true;
            if (!e.IsBig)
            {
                _graves.Add(e.Progress);
                if (_graves.Count > 8) _graves.RemoveAt(0);
            }
            float raw = e.Def.Reward * e.RewardMul;
            foreach (var bh in _bunsHeroes)
                if (V2.Dist(bh.Pos, e.Pos) <= bh.Def.KillBuns) { raw += 1; break; }
            if (M.Chapter.Rule == BattleRule.Labyrinth)
            {
                _ruleKillAcc++;
                if (_ruleKillAcc >= 5)
                {
                    _ruleKillAcc = 0;
                    Buns += 1;
                    Emit(new SimEvent { Type = Ev.Buns, Val = 1, P = e.Pos });
                }
            }
            if (HasDecree(DecreeId.KillBounty))
            {
                _decreeKillAcc++;
                if (_decreeKillAcc >= 6)
                {
                    _decreeKillAcc = 0;
                    Buns += 1;
                    Emit(new SimEvent { Type = Ev.Buns, Val = 1, P = e.Pos });
                }
            }
            if (src != null && HasBondTrait(src.Id, BondTrait.BanditBuns))
            {
                if (e.Boss != null)
                {
                    Buns += 3;
                    Emit(new SimEvent { Type = Ev.Buns, Val = 3, P = e.Pos });
                }
                else
                {
                    _bondKillAcc.TryGetValue(src.Id, out int kc);
                    kc++;
                    if (kc >= 5)
                    {
                        kc = 0;
                        Buns += 1;
                        Emit(new SimEvent { Type = Ev.Buns, Val = 1, P = e.Pos });
                    }
                    _bondKillAcc[src.Id] = kc;
                }
            }
            _incomeAcc += raw * IncomeMul;
            int reward = (int)_incomeAcc;
            _incomeAcc -= reward;
            Buns += reward;
            Kills++;
            if (_curHero != null) GainXp(_curHero, e.Boss != null ? 15f : e.IsBig ? 5f : 1f);
            Emit(new SimEvent { Type = Ev.Kill, A = e.Id, Val = reward, P = e.Pos, Flag = e.Boss != null ? 2 : e.IsBig ? 1 : 0 });
            // 烈火流 2-3 层：击杀敌军触发炽焰殉爆（全屏火环连环引爆）
            if (!_inBuildProc && BuildTier(BuildPath.Blaze) >= 2 && _blazeBurstCd <= 0f)
                TriggerBlazeProc(e.Pos, e, Math.Max(dmg * 0.85f, Tuning.WaveHp(Math.Max(1, M.Wave)) * 0.28f), src);
            if (e.Def.Kind == EnemyKind.Bu && M.TryClaimEliteBounty(M.Wave))
            {
                Buns += Tuning.EliteBountyBuns;
                int bonusShovel = 0;
                if (Board.AnyDiggable() && !HasShovel() && _rng.Chance(0.4f))
                {
                    GrantShovels(1);
                    bonusShovel = 1;
                }
                Emit(new SimEvent { Type = Ev.EliteBounty, Val = Tuning.EliteBountyBuns, P = e.Pos, Flag = bonusShovel });
            }
        }

        void Emit(SimEvent ev)
        {
            ev.Side = Index;
            M.Events.Add(ev);
        }
    }
}
