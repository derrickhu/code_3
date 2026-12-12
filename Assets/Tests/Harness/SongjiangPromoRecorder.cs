#if STUDIO_TEST_HARNESS
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Rescue;
using Rescue.Sim;
using Unity.Collections;
using UnityEngine;

namespace Songjiang.TestHarness
{
    /// <summary>
    /// 《营救宋江》实机 1080x1920 @ 30fps 离线录屏与同步音效采集器（零正式包侵入，仅在 -promo-out 命令行启动）：
    /// - core_summon  : 核心玩法全过程（点击聚义 → 棋盘排字「史+进」当场化将九纹龙史进 → 「朱+武」激活【少华龙蛇阵】→ 豪赌聚义大吉 → 满屏合体绝技清场）
    /// - thunder_ult  : 高密实战反转（重甲官兵+头目压境 → 3层玄雷+双将【少华龙蛇阵】满屏手绘雷火清屏 → 续拼第三名好汉与AI实战连合）
    /// - tavern_battle: 「忠义酒馆」十连聚义2×5红金天罡开牌仪式 → 切入第3回多好汉群战大招收割
    /// </summary>
    public sealed class SongjiangPromoRecorder : MonoBehaviour
    {
        public const int Fps = 30;

        string _outDir;
        string _scene;
        float _seconds = 18f;
        int _frame;
        bool _recording;
        int _channels = 2;
        readonly List<float> _audio = new List<float>(1 << 20);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoAttachIfPromoMode()
        {
            string outDir = GetArg("-promo-out");
            if (string.IsNullOrEmpty(outDir)) return;
            var go = new GameObject("SongjiangPromoRecorder");
            DontDestroyOnLoad(go);
            var r = go.AddComponent<SongjiangPromoRecorder>();
            r._outDir = outDir;
            r._scene = GetArg("-promo-scene") ?? "core_summon";
            if (float.TryParse(GetArg("-promo-seconds"), out float sec) && sec >= 6f)
                r._seconds = sec;
        }

        static string GetArg(string flag)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == flag) return args[i + 1];
            return null;
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(_outDir);
            Application.runInBackground = true;
            Gm.Force = false;
            Sfx.Music = false;
            Save.Volatile = true;

            for (int i = 0; i < 60 && GameFlow.AuditInstance == null; i++)
                yield return null;

            var packs = Art.BattlePacks();
            ArtPack.Ensure(packs);
            float deadline = Time.unscaledTime + 10f;
            while (Time.unscaledTime < deadline)
            {
                bool ready = true;
                foreach (var p in packs)
                    if (!ArtPack.Ready(p)) { ready = false; break; }
                if (ready) break;
                yield return null;
            }
            for (int i = 0; i < 6; i++) yield return null;

            SeedRichState();

            _channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
            Time.captureFramerate = Fps;
            AudioRenderer.Start();
            _recording = true;
            StartCoroutine(CaptureLoop());

            if (_scene == "thunder_ult")
                yield return RunThunderUlt();
            else if (_scene == "tavern_battle")
                yield return RunTavernBattle();
            else
                yield return RunCoreSummon();

            FinishAndQuit();
        }

        static void SeedRichState()
        {
            Gm.Force = false;
            Save.Volatile = true;
            Save.Wipe();
            Save.D.tutorial = ~0;
            Save.D.coins = 1280;
            Save.D.stars = 3;
            Save.D.tier = 8;
            Save.D.region = "山东";
            Save.D.battles = 16;
            Save.D.wins = 14;
            Save.SkipStory(ChapterDef.StoryCount);
            foreach (var id in Save.D.joined)
                if (!Save.D.heroes.Contains(id)) Save.D.heroes.Add(id);
            Save.D.weapons.AddRange(new[]
            {
                (int)HeroId.WuSong, (int)HeroId.LinChong, (int)HeroId.LiKui,
                (int)HeroId.LuZhiShen, (int)HeroId.HuaRong
            });
            Save.D.rack.Add((int)HeroId.WuSong);
            Save.D.rack.Add((int)HeroId.LinChong);
            ShopItem.All[0].Give();
            ShopItem.All[1].Give();
            ShopItem.All[2].Give();
            ShopItem.All[12].Give();
            Save.UpgradeRelic(1, out _);
            Save.UpgradeRelic(1, out _);
            Save.AddHeroShards(HeroId.ShiJin, 20, false);
            Save.AddHeroShards(HeroId.LuZhiShen, 24, false);
            Save.UpgradeHeroStar(HeroId.ShiJin, out _);
            Save.D.tavernTickets = 3;
            PlayerPrefs.SetInt("rescue_l2_shortcut_tip", 1);
        }

        static BattleScreen OpenCleanBattle(int chapter, float speed = 1.25f)
        {
            var b = GameFlow.AuditInstance.AuditOpenBattle(chapter);
            b.ShotPlay();
            b.StopAuto();
            b.M.Hold = false;
            b.M.AutoPauseOnDecree = false;
            b.View.InputEnabled = false;
            b.View.Speed = speed;
            return b;
        }

        static bool FindAdjacentEmptyPair(Side s, out int c0, out int r0, out int c1, out int r1)
        {
            for (int r = 1; r < Board.Rows; r++)
                for (int c = 0; c + 1 < Board.Cols; c++)
                    if (s.Board.Placeable(c, r) && s.Board.Placeable(c + 1, r)
                        && s.Board.Pieces[c, r] == null && s.Board.Pieces[c + 1, r] == null)
                    {
                        c0 = c; r0 = r; c1 = c + 1; r1 = r;
                        return true;
                    }
            for (int r = 0; r < Board.Rows; r++)
                for (int c = 0; c + 1 < Board.Cols; c++)
                    if (s.Board.Placeable(c, r) && s.Board.Placeable(c + 1, r)
                        && s.Board.Pieces[c, r] == null && s.Board.Pieces[c + 1, r] == null)
                    {
                        c0 = c; r0 = r; c1 = c + 1; r1 = r;
                        return true;
                    }
            c0 = r0 = c1 = r1 = -1;
            return false;
        }

        static void PlaceUnitFrontline(Side s, UnitKind kind, int level)
        {
            for (int r = Board.Rows - 1; r >= 0; r--)
                for (int c = 0; c < Board.Cols; c++)
                    if (s.Board.Placeable(c, r) && s.Board.Pieces[c, r] == null)
                    {
                        s.Board.Pieces[c, r] = Piece.Unit(kind, level);
                        return;
                    }
        }

        static bool PlaceHeroCharViaCamp(Side s, char ch, int level, int c, int r)
        {
            int slot = 0;
            for (int i = 0; i < s.Camp.Length; i++)
                if (s.Camp[i] == null) { slot = i; break; }
            s.Camp[slot] = Piece.Hero(ch, level);
            return s.CampToCell(slot, c, r);
        }

        static void SpawnWave(BattleScreen b, int zu, int jia, int bu, bool boss = false)
        {
            var s = b.M.Player;
            float baseP = Tuning.SpawnCover + 0.35f;
            int n = 0;
            for (int i = 0; i < zu; i++, n++)
                b.M.SpawnOn(s, EnemyKind.Zu, baseP + n * 0.28f);
            for (int i = 0; i < jia; i++, n++)
                b.M.SpawnOn(s, EnemyKind.Jia, baseP + n * 0.36f);
            for (int i = 0; i < bu; i++, n++)
                b.M.SpawnOn(s, EnemyKind.Bu, baseP + n * 0.42f);
            if (boss)
                b.M.SpawnOn(s, EnemyKind.Boss, Tuning.SpawnCover + 0.7f);
        }

        static void KeepAlive(BattleScreen b)
        {
            if (b != null && b.M != null && !b.M.Over)
            {
                if (b.M.Player.Hp < 2) b.M.Player.Hp = 3;
                if (b.M.Rival.Hp < 3) b.M.Rival.Hp = 3;
                if (b.M.Player.Buns < 30) b.M.Player.Buns = 60;
            }
        }

        IEnumerator WaitBattleSec(BattleScreen b, float sec, RivalAI ai = null)
        {
            int frames = Mathf.Max(1, Mathf.RoundToInt(sec * Fps));
            for (int i = 0; i < frames; i++)
            {
                KeepAlive(b);
                if (ai != null && b != null && !b.M.Over && !b.M.Hold)
                    ai.Tick((1f / Fps) * b.View.Speed);
                yield return null;
            }
        }

        // ─── Take 1: 核心玩法全过程（聚义招兵 → 排字成将史进+朱武 → 豪赌大吉 → 少华龙蛇阵清场）───
        IEnumerator RunCoreSummon()
        {
            var b = OpenCleanBattle(0, 1.25f);
            var s = b.M.Player;
            s.Buns = 128;

            // 开局已有前排精兵迎战官兵，同时棋盘上留着半个金字「史」等待凑将
            PlaceUnitFrontline(s, UnitKind.Dao, 2);
            PlaceUnitFrontline(s, UnitKind.Gong, 2);
            PlaceUnitFrontline(s, UnitKind.Qiang, 2);
            FindAdjacentEmptyPair(s, out int sc0, out int sr0, out int sc1, out int sr1);
            if (sc0 >= 0) s.Board.Pieces[sc0, sr0] = Piece.Hero('史', 2);
            s.RecomputeHeroes();
            SpawnWave(b, 5, 3, 1, false);
            yield return WaitBattleSec(b, 0.8f);

            // 0.8s: 真实点击「聚义」，汉字棋子跳进营地
            s.Recruit();
            yield return WaitBattleSec(b, 0.8f);

            // 1.6s: 把「进」字落到「史」旁 → 当场金光炸裂化将「九纹龙史进」上阵！
            if (sc1 >= 0) PlaceHeroCharViaCamp(s, '进', 2, sc1, sr1);
            SpawnWave(b, 4, 3, 1, false);
            yield return WaitBattleSec(b, 2.0f);

            // 3.6s: 再点聚义，依次落「朱」「武」→ 当场凑齐「神机军师朱武」并激活【少华龙蛇阵】！
            s.Recruit();
            FindAdjacentEmptyPair(s, out int zc0, out int zr0, out int zc1, out int zr1);
            if (zc0 >= 0) PlaceHeroCharViaCamp(s, '朱', 2, zc0, zr0);
            yield return WaitBattleSec(b, 0.9f);
            if (zc1 >= 0) PlaceHeroCharViaCamp(s, '武', 2, zc1, zr1);
            s.ApplyDecree(DecreeId.HeroHaste);
            s.ApplyDecree(DecreeId.ThunderChain);
            SpawnWave(b, 5, 5, 2, false);
            yield return WaitBattleSec(b, 1.8f);

            // 6.3s: 豪赌聚义红金「必出大吉」爆发！
            s.GambleFailStreak = GambleRules.PityFails;
            s.GambleRecruit();
            yield return WaitBattleSec(b, 1.6f);

            // 7.9s: 官兵重甲压境 + 满屏5层【少华龙蛇阵】双将合体绝技清场！
            SpawnWave(b, 4, 5, 2, true);
            yield return WaitBattleSec(b, 0.9f);
            s.ComboCd = 0f;
            s.CastComboUlt();
            yield return WaitBattleSec(b, 2.6f);

            // 11.4s–18.0s: 开启高手AI实时自动招兵/二合/放字/续战头目
            var ai = new RivalAI(s, 0.94f, 701u);
            SpawnWave(b, 5, 4, 2, false);
            yield return WaitBattleSec(b, 3.0f, ai);
            if (s.ActiveCombo != null)
            {
                s.ComboCd = 0f;
                s.CastComboUlt();
            }
            yield return WaitBattleSec(b, 3.6f, ai);
        }

        // ─── Take 2: 危急反转 + 3层玄雷 + 双将合体绝技 + 3好汉齐发 ───
        IEnumerator RunThunderUlt()
        {
            var b = OpenCleanBattle(1, 1.25f);
            var s = b.M.Player;
            s.Buns = 160;
            s.ApplyDecree(DecreeId.HeroHaste);
            s.ApplyDecree(DecreeId.OrphanBoost);
            s.ApplyDecree(DecreeId.ThunderChain);

            // 先放「史进」+「朱武」确保石地格子不被小兵占满，必定激活【少华龙蛇阵】！
            string[] duo = { "史进", "朱武" };
            for (int k = 0; k < duo.Length; k++)
            {
                if (FindAdjacentEmptyPair(s, out int c0, out int r0, out int c1, out int r1))
                {
                    s.Board.Pieces[c0, r0] = Piece.Hero(duo[k][0], 3);
                    s.Board.Pieces[c1, r1] = Piece.Hero(duo[k][1], 3);
                }
            }
            PlaceUnitFrontline(s, UnitKind.Dao, 3);
            PlaceUnitFrontline(s, UnitKind.Gong, 3);
            PlaceUnitFrontline(s, UnitKind.Qiang, 3);
            s.RecomputeHeroes();

            // 开场即重甲大军+头目逼近，满屏刀光箭雨
            SpawnWave(b, 6, 6, 3, true);
            yield return WaitBattleSec(b, 1.4f);

            // 1.4s: 第一波【少华龙蛇阵】+ 玄雷全屏炸裂！
            s.ComboCd = 0f;
            s.CastComboUlt();
            yield return WaitBattleSec(b, 2.8f);

            // 4.2s: 豪赌聚义必出大吉 + 现场再拼出第3名池中好汉！
            s.GambleFailStreak = GambleRules.PityFails;
            s.GambleRecruit();
            yield return WaitBattleSec(b, 0.8f);
            HeroDef third = null;
            foreach (var h in s.Pool)
            {
                if (h.Name.Length == 2 && h.Name != "史进" && h.Name != "朱武") { third = h; break; }
            }
            if (third != null && FindAdjacentEmptyPair(s, out int tc0, out int tr0, out int tc1, out int tr1))
            {
                PlaceHeroCharViaCamp(s, third.Name[0], 3, tc0, tr0);
                yield return WaitBattleSec(b, 0.55f);
                PlaceHeroCharViaCamp(s, third.Name[1], 3, tc1, tr1);
            }
            SpawnWave(b, 6, 6, 3, false);
            var ai = new RivalAI(s, 0.94f, 709u);
            yield return WaitBattleSec(b, 3.6f, ai);

            // 9.2s: 第二波满屏玄雷+合体绝技收割！
            SpawnWave(b, 5, 5, 2, true);
            yield return WaitBattleSec(b, 1.2f, ai);
            s.ComboCd = 0f;
            s.CastComboUlt();
            yield return WaitBattleSec(b, 6.6f, ai);
        }

        // ─── Take 3: 「忠义酒馆」十连聚义开牌仪式 → 切入第3回多将混战 ───
        IEnumerator RunTavernBattle()
        {
            var h = GameFlow.AuditInstance.AuditOpenHome();
            h.ShowShopTab(2);
            for (int i = 0; i < Mathf.RoundToInt(0.9f * Fps); i++) yield return null;

            // 0.9s: 触发真实 2x5 错峰红金天罡十连开牌仪式！
            h.DebugSpin();
            for (int i = 0; i < Mathf.RoundToInt(5.0f * Fps); i++) yield return null;

            // 5.9s: 无缝切入第3回实战（先摆「史进」+「朱武」双将+玄雷+满屏大招）
            var b = OpenCleanBattle(2, 1.25f);
            var s = b.M.Player;
            s.Buns = 160;
            s.ApplyDecree(DecreeId.HeroHaste);
            s.ApplyDecree(DecreeId.ThunderChain);

            string[] duo = { "史进", "朱武" };
            for (int k = 0; k < duo.Length; k++)
            {
                if (FindAdjacentEmptyPair(s, out int c0, out int r0, out int c1, out int r1))
                {
                    s.Board.Pieces[c0, r0] = Piece.Hero(duo[k][0], 3);
                    s.Board.Pieces[c1, r1] = Piece.Hero(duo[k][1], 3);
                }
            }
            PlaceUnitFrontline(s, UnitKind.Dao, 3);
            PlaceUnitFrontline(s, UnitKind.Gong, 3);
            PlaceUnitFrontline(s, UnitKind.Qi, 3);
            s.RecomputeHeroes();
            SpawnWave(b, 6, 5, 2, true);
            var ai = new RivalAI(s, 0.94f, 719u);
            yield return WaitBattleSec(b, 2.0f, ai);

            s.ComboCd = 0f;
            s.CastComboUlt();
            yield return WaitBattleSec(b, 3.2f, ai);

            s.GambleFailStreak = GambleRules.PityFails;
            s.GambleRecruit();
            SpawnWave(b, 6, 5, 2, false);
            yield return WaitBattleSec(b, 6.2f, ai);
        }

        IEnumerator CaptureLoop()
        {
            var eof = new WaitForEndOfFrame();
            while (_recording)
            {
                yield return eof;
                if (!_recording) break;
                GrabFrame();
            }
        }

        void GrabFrame()
        {
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (_frame == 0)
                File.WriteAllText(Path.Combine(_outDir, "size.txt"), tex.width + "x" + tex.height);
            File.WriteAllBytes(Path.Combine(_outDir, $"f{_frame:D5}.jpg"), tex.EncodeToJPG(93));
            Destroy(tex);
            _frame++;

            int n = AudioRenderer.GetSampleCountForCaptureFrame();
            if (n <= 0) return;
            var buf = new NativeArray<float>(n * _channels, Allocator.Temp);
            if (AudioRenderer.Render(buf))
                for (int i = 0; i < buf.Length; i++) _audio.Add(buf[i]);
            buf.Dispose();
        }

        void FinishAndQuit()
        {
            if (!_recording) return;
            _recording = false;
            AudioRenderer.Stop();
            WriteWav(Path.Combine(_outDir, "audio.wav"), _audio, _channels, AudioSettings.outputSampleRate);
            File.WriteAllText(Path.Combine(_outDir, "done.txt"), _frame + " frames @" + Fps);
            Application.Quit(0);
        }

        static void WriteWav(string path, List<float> samples, int channels, int rate)
        {
            using (var fs = new FileStream(path, FileMode.Create))
            using (var w = new BinaryWriter(fs))
            {
                int bytes = samples.Count * 2;
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + bytes);
                w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16);
                w.Write((short)1);
                w.Write((short)channels);
                w.Write(rate);
                w.Write(rate * channels * 2);
                w.Write((short)(channels * 2));
                w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                w.Write(bytes);
                for (int i = 0; i < samples.Count; i++)
                    w.Write((short)Mathf.Clamp(Mathf.RoundToInt(samples[i] * 32767f), -32768, 32767));
            }
        }
    }
}
#endif
