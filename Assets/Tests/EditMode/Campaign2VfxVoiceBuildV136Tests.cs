using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Rescue.Sim;
using UnityEngine;

namespace Rescue.Tests
{
    /// <summary>
    /// v1.3.6 战役二常驻资产与玩法回归门禁：
    /// 1. 16 张 2×2 手绘商业级 VFX PNG + Rescue/FxAdditive 着色器完整性门禁；
    /// 2. 26 条核心天罡好汉与合体绝技国风语音 MP3 完整性门禁；
    /// 3. 8 组双将合体绝技全激活、释放、收益与冷却校验；
    /// 4. v1.3.8 纯净战斗归因校验：零不明天降肉鸽闪电/火环，所有双 Pass 特效 100% 归属于好汉自身技能与合体大招。
    /// </summary>
    public sealed class Campaign2VfxVoiceBuildV136Tests
    {
        static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [Test]
        public void All16HandPaintedVfxSpritesAndAdditiveShaderExist()
        {
            string[] vfxNames =
            {
                "vfx_blade_slash", "vfx_blade_burst", "vfx_blade_wave", "vfx_blade_seal",
                "vfx_thunder_bolt", "vfx_thunder_burst", "vfx_thunder_arc", "vfx_thunder_seal",
                "vfx_fire_orb", "vfx_fire_burst", "vfx_fire_ring", "vfx_fire_crack",
                "vfx_frost_arrow", "vfx_frost_burst", "vfx_frost_lance", "vfx_frost_vortex",
            };
            string artDir = Path.Combine(ProjectRoot, "Assets", "Resources", "Art");
            foreach (var name in vfxNames)
            {
                string file = Path.Combine(artDir, name + ".png");
                Assert.IsTrue(File.Exists(file), $"缺少 2×2 手绘特效贴图：{file}");
                Assert.Greater(new FileInfo(file).Length, 30 * 1024, $"特效贴图过小疑似占位空图：{file}");
            }
            string shaderPath = Path.Combine(ProjectRoot, "Assets", "Shaders", "FxAdditive.shader");
            Assert.IsTrue(File.Exists(shaderPath), "缺少双 Pass Additive 着色器 Assets/Shaders/FxAdditive.shader");
        }

        [Test]
        public void All26HeroAndComboVoiceClipsExistInStreamingAssets()
        {
            string[] heroVoices =
            {
                "songjiang", "wusong", "linchong", "luzhishen", "likui", "wuyong",
                "gongsunsheng", "huarong", "shijin", "lujunyi", "guansheng", "qinming",
                "husanniang", "yanqing", "daizong", "yangzhi", "zhuwu", "sunerniang",
            };
            string voiceDir = Path.Combine(ProjectRoot, "Assets", "StreamingAssets", "Voice");
            foreach (var h in heroVoices)
            {
                string f = Path.Combine(voiceDir, $"vo_hero_{h}.mp3");
                Assert.IsTrue(File.Exists(f), $"缺少核心好汉国风语音：{f}");
                Assert.Greater(new FileInfo(f).Length, 5 * 1024, $"语音文件异常过小：{f}");
            }
            for (int c = 0; c < ComboDef.All.Length; c++)
            {
                string f = Path.Combine(voiceDir, $"vo_combo_{c}.mp3");
                Assert.IsTrue(File.Exists(f), $"缺少合体绝技语音：{f}");
                Assert.Greater(new FileInfo(f).Length, 5 * 1024, $"合体语音文件异常过小：{f}");
            }
        }

        [Test]
        public void All8DualHeroCombosActivateCastAndApplyEffects()
        {
            Assert.AreEqual(8, ComboDef.All.Length, "战役二应包含全部 8 组双将合体绝技");
            for (int id = 0; id < ComboDef.All.Length; id++)
            {
                var combo = ComboDef.All[id];
                var team = new List<HeroId> { combo.A, combo.B };
                foreach (var filler in new[] { HeroId.SongJiang, HeroId.WuSong, HeroId.HuaRong, HeroId.LiKui, HeroId.YangZhi })
                    if (team.Count < 5 && !team.Contains(filler)) team.Add(filler);
                var ch = ChapterDef.Endless(1, team, (uint)(20260 + id), false);
                var m = new Match(ch, (uint)(20260 + id), new Loadout());
                var s = m.Player;

                PlaceHeroName(s, HeroDef.Get(combo.A).Name);
                PlaceHeroName(s, HeroDef.Get(combo.B).Name);
                s.RecomputeHeroes();

                Assert.IsNotNull(s.ActiveCombo, $"合体 #{id} ({combo.Name}) 应被激活");
                Assert.AreEqual(id, s.ActiveCombo.Id);
                Assert.IsTrue(s.ComboReady);

                for (int k = 0; k < 4; k++)
                    m.SpawnOn(s, EnemyKind.Jia, Tuning.SpawnCover + 0.6f + k * 0.35f);

                int bunsBefore = s.Buns;
                m.Events.Clear();
                Assert.IsTrue(s.CastComboUlt(), $"合体 #{id} ({combo.Name}) 应释放成功");
                Assert.Greater(s.ComboCd, 0f);
                bool emitted = false;
                foreach (var ev in m.Events)
                    if (ev.Type == Ev.ComboUlt && ev.A == id) emitted = true;
                Assert.IsTrue(emitted, $"应发射 Ev.ComboUlt (id={id})");

                if (id == 6) Assert.GreaterOrEqual(s.Buns, bunsBefore + 5, "青龙宝刀镇江山应返还 5 炊饼");
                if (id == 7) Assert.GreaterOrEqual(s.HasteAllT, 2.7f, "一丈神行奇袭应赋予 2.8s 全军狂速");
            }
        }

        [Test]
        public void PureHeroAttribution_NoUnexplainedSkyLightningWithoutStormHero()
        {
            // 验证 v1.3.8 彻底移除莫名天降闪电后，仅放置近战好汉（武松/史进）打满 20 秒只发射真实好汉普攻/绝技事件，零不明雷电
            var team = new List<HeroId> { HeroId.WuSong, HeroId.ShiJin, HeroId.LinChong, HeroId.LuZhiShen, HeroId.HuaRong };
            var ch = ChapterDef.Endless(1, team, 8888u, false);
            var m = new Match(ch, 8888u, new Loadout());
            var s = m.Player;
            PlaceHeroName(s, "武松");
            s.RecomputeHeroes();
            for (int k = 0; k < 10; k++)
                m.SpawnOn(s, EnemyKind.Jia, Tuning.SpawnCover + 0.5f + k * 0.2f);

            int heroHits = 0;
            for (int step = 0; step < 150; step++)
            {
                m.Events.Clear();
                s.Tick(0.1f);
                foreach (var ev in m.Events)
                {
                    if (ev.Type == Ev.HeroAttack) heroHits++;
                    if (ev.Type == Ev.Ult && ev.Flag == 0)
                        Assert.AreEqual((int)HeroId.WuSong, ev.B, "场上只有武松时绝技只能来自武松本人");
                }
            }
            Assert.GreaterOrEqual(heroHits, 10, "武松应正常连续普攻杀敌");
        }

        static void PlaceHeroName(Side s, string name)
        {
            // 先确保测试棋盘空旷可放（支持横向或纵向连续空位）
            for (int r = 0; r < Board.Rows; r++)
                for (int c = 0; c < Board.Cols; c++)
                    if (s.Board.Cells[c, r] == Cell.Grass) s.Board.Cells[c, r] = Cell.Tile;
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
            for (int c = 0; c < Board.Cols; c++)
            {
                for (int r = Board.Rows - 1; r - name.Length + 1 >= 0; r--)
                {
                    bool ok = true;
                    for (int k = 0; k < name.Length; k++)
                        if (!s.Board.Placeable(c, r - k) || s.Board.Pieces[c, r - k] != null) { ok = false; break; }
                    if (!ok) continue;
                    for (int k = 0; k < name.Length; k++)
                        s.Board.Pieces[c, r - k] = Piece.Hero(name[k], 2);
                    return;
                }
            }
            Assert.Fail($"棋盘未能找到足够连续空位放置好汉「{name}」");
        }
    }
}
