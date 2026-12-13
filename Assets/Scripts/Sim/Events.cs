namespace Rescue.Sim
{
    public enum Ev
    {
        Recruit, Merge, HeroFormed, Attack, HeroAttack, Hit, Kill, Leak, Rain, Ult,
        WaveStart, BossSpawn, EliteWarn, Dig, Buns, ItemUsed, End, Dismiss,
        HeroLevel, Shovels, Rescue, Baozi, Bond, Heal, Steal,
        /// <summary>头目绝技落在某一处：B 是 BossSkill，P 是落点，Q 是头目所在，Val 是持续秒数或数量。</summary>
        BossHex,
        /// <summary>头目血量过半，狂暴。</summary>
        BossRage,
        /// <summary>好汉从兵器架领到兵器：A 是好汉实例，B 是兵器出自谁。</summary>
        GearUp,
        /// <summary>原著宿命对决：克星好汉在场撞见宿敌头目，战意爆发。A 是好汉实例，B 是 HeroId。</summary>
        NemesisDuel,
        /// <summary>重复好汉金字灌注场上同名好汉：升阶或充能绝技。A 是好汉实例，B 是 HeroId，Val 是新等级，Flag=1 表示满级充能绝技。</summary>
        HeroInfused,
        /// <summary>奸臣字牌拼出后抱头鼠窜，留下买命钱并腾空位。Val 是炊饼数，Text 是奸臣名。</summary>
        TraitorFlee,
        /// <summary>抢在宿敌之前斩杀本波首只捕头，夺得先登悬赏。Val 是赏饼数，Flag=1 表示顺带掉落方便铲。</summary>
        EliteBounty,
        /// <summary>水浒冤家/夫妻/义兄同场名场面彩蛋触发。</summary>
        EasterCombo,
        /// <summary>跨墙施压：合出高阶兵/凑出三字好汉/触发羁绊时，向对面赛道投送奇兵。A 是 EnemyKind，P 是起点，Q 是对方出兵口。</summary>
        Pressure,
        /// <summary>梁山军令三选一触发：A 是波次，B 是对手同步亮出的反制军令（RivalDecreeId，0=无）。</summary>
        DecreeOffer,
        /// <summary>梁山军令生效：A 是 DecreeId（我方）或 RivalDecreeId（Flag=1 宿敌反制），Text 是军令名。</summary>
        DecreePicked,
        /// <summary>v1.3.1 局内聚义豪赌：A=棋子Id，B=1表示触发3连保底，Flag=档位(0差一点/1小吉/2中吉/3大吉)，Val=返还炊饼，P.x=山寨槽位，Text=结果语。</summary>
        Gamble,
        /// <summary>v1.3.1 双将合体绝技：A=ComboDef.Id，B=主将HeroId，Flag=副将HeroId，P/Q=双将位置，Val=命中敌数，Text=合体绝技名。</summary>
        ComboUlt,
        /// <summary>v1.3.6 四大视觉质变肉鸽流派触发：A=(int)BuildPath，B=层数(1..3)，P=起点，Q=目标落点，Val=波及半径或目标数，Flag=1表示3层天罡质变爆发。</summary>
        BuildProc,
        /// <summary>v1.3.7 结义共守跨墙传饼/义兄回赠：A=传饼数，B=1表示回赠金字/0表示纯赠饼，Flag=回赠字符或槽位，P=起点，Q=终点，Text=提示语。</summary>
        CoopGift,
    }

    /// <summary>A 通常是棋子 / 敌人 / 好汉的 Id；P、Q 是所在半区自己的格子坐标。</summary>
    public struct SimEvent
    {
        public Ev Type;
        public int Side;
        public int A, B;
        public V2 P, Q;
        public float Val;
        public int Flag;
        public string Text;
    }
}
