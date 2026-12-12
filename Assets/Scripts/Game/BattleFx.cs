using System;
using System.Collections.Generic;
using Rescue.Sim;
using UnityEngine;

namespace Rescue
{
    /// <summary>局内攻击与受击表现：刀走弧、枪走直线、箭是一支直射的箭，其余兵器各按自己的出手来。</summary>
    public sealed partial class BattleView
    {
        sealed class Later
        {
            public float T;
            public Action A;
        }

        readonly List<Later> _later = new List<Later>();
        float _hitStop;

        static readonly Color Steel = Pal.Hex("F4F1E6");
        static readonly Color WaterDeep = Pal.Hex("2F6E9E");
        static readonly Color Fire = Pal.Hex("E8641E");
        static readonly Color FireCore = Pal.Hex("FFD24A");
        static readonly Color Ice = Pal.Hex("A9D8F0");
        static readonly Color Dust = Pal.Hex("A07850");

        void After(float t, Action a) => _later.Add(new Later { T = t, A = a });

        void TickLater(float dt)
        {
            for (int i = _later.Count - 1; i >= 0; i--)
            {
                if (i >= _later.Count) continue;
                var l = _later[i];
                l.T -= dt;
                if (l.T > 0) continue;
                _later.RemoveAt(i);
                l.A();
            }
        }

        /// <summary>重击顿帧：模拟停几十毫秒，打击感来自这一下停顿。</summary>
        void HitStop(float t) => _hitStop = Mathf.Max(_hitStop, t);

        static float Ang(Vector2 d) => Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        static float Rnd(float a, float b) => UnityEngine.Random.Range(a, b);

        EnemyView EnemyNear(Vector2 p, float maxD = 0.7f)
        {
            EnemyView best = null;
            float bd = maxD * maxD;
            foreach (var v in _enemies.Values)
            {
                if (v.Root == null) continue;
                float d = ((Vector2)v.Root.localPosition - p).sqrMagnitude;
                if (d < bd) { bd = d; best = v; }
            }
            return best;
        }

        void Kick(Vector2 at, Vector2 dir, float amount)
        {
            var v = EnemyNear(at);
            if (v != null) v.Kick(dir, amount);
        }

        IEnumerable<Vector2> EnemiesWithin(int side, V2 center, float r, int max = 99)
        {
            int n = 0;
            foreach (var e in M.Sides[side].Enemies)
            {
                if (e.Dead || e.InBrush || V2.Dist(e.Pos, center) > r) continue;
                yield return World(side, e.Pos);
                if (++n >= max) yield break;
            }
        }

        // ─────────────────────────── 笔触部件 ───────────────────────────

        /// <summary>一笔墨团：先猛地张开再慢慢淡掉。</summary>
        Fx Ink(string img, Color c, Vector2 pos, float size, float life, float rot, int order = 44, float from = 0.45f, float spin = 0f, float hold = 0.35f)
        {
            var fx = NewSpriteFx(Art.Img(img), c, pos, Vector2.one * size * from, order, life, (f, k) =>
            {
                float s = size * Mathf.Lerp(from, 1f, Tween.OutCubic(Mathf.Min(1f, k * 3f)));
                f.Go.transform.localScale = new Vector3(s, s, 1);
                if (spin != 0f) f.Go.transform.localRotation = Quaternion.Euler(0, 0, rot + spin * Tween.OutCubic(k));
                f.Sr.color = f.C.A(f.C.a * (k < hold ? 1f : 1f - (k - hold) / (1f - hold)));
            });
            fx.Go.transform.localRotation = Quaternion.Euler(0, 0, rot);
            return fx;
        }

        /// <summary>命中点：墨爆 + 商业级手绘星芒（大重击自动开启双 Pass）+ 速度线 + 墨点。</summary>
        void Impact(Vector2 pos, float size, Color ink, Color lines, int drops = 3)
        {
            if (size >= 1.15f)
            {
                NewDualFx("vfx_blade_burst", Color.white, lines, pos, Vector2.one * size * 1.18f, 45, 0.34f, (f, k) =>
                {
                    float s = size * 1.18f * Mathf.Lerp(0.38f, 1.14f, Tween.OutCubic(Mathf.Min(1f, k * 2.6f)));
                    f.Go.transform.localScale = Vector3.one * s;
                    f.Sr.color = Color.white.A(k < 0.35f ? 1f : 1f - (k - 0.35f) / 0.65f);
                }, 1.24f, 0.45f);
            }
            else Ink("fx_burst", ink, pos, size, 0.32f, Rnd(0, 360), 43, 0.35f);
            Ink("fx_lines", lines, pos, size * 1.25f, 0.2f, Rnd(0, 360), 45, 0.6f, 0f, 0.2f);
            if (drops > 0) InkDrops(pos, drops);
        }

        /// <summary>弯月刀光：大刀光与好汉斩击启用 2×2 手绘双 Pass 刀气，扫过 100° 后散掉。</summary>
        void Crescent(Vector2 pos, Vector2 dir, float size, Color ink, Color rim, bool mirror, float life = 0.24f, int order = 44)
        {
            float rot = Ang(dir);
            float sweep = mirror ? -1f : 1f;
            if (size >= 1.35f)
            {
                var coreC = Color.Lerp(Color.white, ink, 0.35f);
                var fx = NewDualFx("vfx_blade_slash", coreC, rim, pos, Vector2.one * size, order, life, (f, k) =>
                {
                    float e = Tween.OutCubic(k);
                    f.Go.transform.localRotation = Quaternion.Euler(0, 0, rot + sweep * Mathf.Lerp(42f, -38f, e));
                    float s = size * Mathf.Lerp(0.62f, 1.18f, e);
                    f.Go.transform.localScale = new Vector3(s, s * sweep, 1f);
                    f.Sr.color = coreC.A(k < 0.48f ? 1f : 1f - (k - 0.48f) / 0.52f);
                }, 1.22f, 0.46f);
                fx.Go.transform.localRotation = Quaternion.Euler(0, 0, rot + sweep * 42f);
                return;
            }
            float oldRot = rot - 180f;
            for (int layer = 0; layer < 2; layer++)
            {
                bool back = layer == 0;
                float sz = size * (back ? 1.1f : 1f);
                var c = back ? rim : ink;
                var fx = NewSpriteFx(Art.Img("fx_crescent"), c, pos, Vector2.one * sz, order + layer, life, (f, k) =>
                {
                    float e = Tween.OutCubic(k);
                    f.Go.transform.localRotation = Quaternion.Euler(0, 0, oldRot + sweep * Mathf.Lerp(55f, -45f, e));
                    float s = sz * Mathf.Lerp(0.65f, 1.12f, e);
                    f.Go.transform.localScale = new Vector3(s, s * sweep, 1);
                    f.Sr.color = f.C.A(f.C.a * (k < 0.45f ? 1f : 1f - (k - 0.45f) / 0.55f));
                });
                fx.Go.transform.localRotation = Quaternion.Euler(0, 0, oldRot + sweep * 55f);
            }
        }

        /// <summary>一道由粗到尖的笔锋（枪芒、刺击、水箭）。从 from 向 to 方向长出去；rimK 为 0 时只画一层细线。</summary>
        void Streak(Vector2 from, Vector2 to, float extra, float thick, Color ink, Color rim, float life = 0.22f, int order = 43, float rimK = 1.3f)
        {
            var d = to - from;
            var n = d.sqrMagnitude > 1e-4f ? d.normalized : Vector2.up;
            float len = d.magnitude + extra;
            float rot = Ang(n);
            const float aspect = 89f / 288f;
            for (int layer = rimK > 0f ? 0 : 1; layer < 2; layer++)
            {
                bool back = layer == 0;
                float th = thick * (back ? rimK : 1f);
                float ln = len * (back ? 1.04f : 1f);
                var c = back ? rim : ink;
                var fx = NewSpriteFx(Art.Img("fx_thrust"), c, from, new Vector2(0.01f, th / aspect), order + layer, life, (f, k) =>
                {
                    float g = Tween.OutCubic(Mathf.Min(1f, k * 4f));
                    float l = Mathf.Max(0.01f, ln * g);
                    f.Go.transform.localPosition = from + n * (l * 0.5f + (back ? -0.04f : 0f));
                    f.Go.transform.localScale = new Vector3(l, th / aspect * (1f - k * 0.6f), 1);
                    f.Sr.color = f.C.A(f.C.a * (k < 0.4f ? 1f : 1f - (k - 0.4f) / 0.6f));
                });
                fx.Go.transform.localRotation = Quaternion.Euler(0, 0, rot);
            }
        }

        /// <summary>
        /// 一支真箭：箭头朝前、平直飞过去，身后拖一条细光。size 是箭身长度。
        /// ink、rim 只染离弦的闪光和尾光，箭本身是木杆、铁簇、红羽。
        /// </summary>
        void InkArrow(Vector2 from, Vector2 to, Color ink, Color rim, float size, float flight, Action onHit)
        {
            var d = to - from;
            float dist = Mathf.Max(0.01f, d.magnitude);
            var n = d / dist;
            float drop = Mathf.Min(0.06f, dist * 0.01f);
            Vector2 At(float k) => Vector2.Lerp(from, to, k) + Vector2.down * drop * k * k;

            Ink("fx_lines", rim.A(0.9f), from, Mathf.Clamp(size * 0.55f, 0.28f, 0.6f), 0.09f, Ang(n), 45, 0.25f);

            float thick = Mathf.Clamp(0.012f + size * 0.005f, 0.014f, 0.026f);
            NewSpriteFx(Art.White, rim.A(0.4f), from, new Vector2(0.02f, thick), 41, flight, (f, k) =>
            {
                var head = At(k);
                var tail = At(Mathf.Max(0f, k - 0.1f));
                var seg = head - tail;
                f.Go.transform.localPosition = (head + tail) * 0.5f;
                f.Go.transform.localRotation = Quaternion.Euler(0, 0, Ang(seg.sqrMagnitude > 1e-6f ? seg : n));
                f.Go.transform.localScale = new Vector3(Mathf.Max(0.02f, seg.magnitude), thick, 1);
                f.Sr.color = f.C.A(f.C.a * (1f - k));
            });

            NewSpriteFx(Art.Img("fx_shaft"), Color.white, from, Vector2.one * size, 47, flight, (f, k) =>
            {
                var p = At(k);
                var prev = At(Mathf.Max(0f, k - 0.05f));
                var vel = p - prev;
                f.Go.transform.localPosition = p;
                f.Go.transform.localRotation = Quaternion.Euler(0, 0, Ang(vel.sqrMagnitude > 1e-6f ? vel : n));
                if (k >= 1f && f.F == 0f)
                {
                    f.F = 1f;
                    onHit?.Invoke();
                }
            });
        }

        /// <summary>箭簇扎进目标，尾羽轻颤一下再淡掉。size 与飞过来的那支一样长。</summary>
        void StuckArrow(Vector2 at, Vector2 dir, Color ink, float size)
        {
            var n = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector2.right;
            float rot = Ang(n);
            var p = at - n * size * 0.42f;
            NewSpriteFx(Art.Img("fx_shaft"), Color.white, p, Vector2.one * size, 36, 0.7f, (f, k) =>
            {
                f.Go.transform.localRotation = Quaternion.Euler(0, 0, rot + Mathf.Sin(k * 22f) * 3.5f * (1f - k));
                f.Sr.color = Color.white.A(k < 0.62f ? 1f : (1f - k) / 0.38f);
            });
        }

        /// <summary>好汉放箭：从胸口平直射向对方胸口，扎住。</summary>
        void ShootArrow(Vector2 from, Vector2 to, Vector2 n, float len, Color trail, bool mine)
        {
            var muzzle = from + n * 0.25f + Vector2.up * 0.18f;
            var chest = to + Vector2.up * 0.2f;
            InkArrow(muzzle, chest, Pal.Hex("8A1C1C"), trail, len, ArrowTime((chest - muzzle).magnitude), () =>
            {
                if (mine) Sfx.Play(Snd.ArrowHit, 0.35f);
                StuckArrow(chest, chest - muzzle, Pal.Hex("8A1C1C"), len);
                Ink("fx_lines", trail, chest, 0.38f, 0.1f, Ang(n), 46, 0.28f);
                Kick(to, n, 0.1f);
            });
        }

        /// <summary>刀从人身上砍到目标：刀光扫过去。</summary>
        void SlashTo(Vector2 from, Vector2 to, float size, Color ink, Color rim)
        {
            var d = to - from;
            var n = d.sqrMagnitude > 1e-4f ? d.normalized : Vector2.up;
            float sweep = n.x < 0f ? -1f : 1f;
            float rot = Ang(n) - 180f;
            var a = from + n * Mathf.Min(0.4f, d.magnitude * 0.28f);
            var b = to;
            const float life = 0.2f;
            for (int layer = 0; layer < 2; layer++)
            {
                bool back = layer == 0;
                float sz = size * (back ? 1.08f : 1f);
                var c = back ? rim : ink;
                NewSpriteFx(Art.Img("fx_crescent"), c, a, Vector2.one * sz * 0.7f, 44 + layer, life, (f, k) =>
                {
                    float e = Tween.OutCubic(k);
                    f.Go.transform.localPosition = Vector2.Lerp(a, b, e);
                    f.Go.transform.localRotation = Quaternion.Euler(0, 0, rot + sweep * Mathf.Lerp(70f, -50f, e));
                    float s = sz * Mathf.Lerp(0.6f, 1.05f, e);
                    f.Go.transform.localScale = new Vector3(s, s * sweep, 1);
                    f.Sr.color = f.C.A(f.C.a * (k < 0.55f ? 1f : 1f - (k - 0.55f) / 0.45f));
                });
            }
        }

        /// <summary>枪、叉、拳：一小截枪芒从人身上刺到目标，不拉成一道贯穿的光。</summary>
        void Poke(Vector2 from, Vector2 to, Color core, float thick)
        {
            var d = to - from;
            float dist = Mathf.Max(0.01f, d.magnitude);
            var n = d / dist;
            var start = from + n * 0.16f;
            var end = to + n * 0.08f;
            float flight = Mathf.Clamp(0.08f + dist * 0.02f, 0.1f, 0.18f);
            float len = Mathf.Clamp(dist * 0.38f, 0.28f, 0.7f) * Mathf.Clamp(thick / 0.05f, 0.7f, 1.2f);
            NewSpriteFx(Art.Img("fx_thrust"), Color.white, start, new Vector2(len, len), 45, flight, (f, k) =>
            {
                float e = Tween.OutCubic(Mathf.Min(1f, k));
                var head = Vector2.Lerp(start, end, e);
                f.Go.transform.localPosition = head - n * len * 0.5f;
                f.Go.transform.localRotation = Quaternion.Euler(0, 0, Ang(n));
                f.Go.transform.localScale = new Vector3(len, len, 1);
                float fade = k < 0.7f ? 1f : (1f - k) / 0.3f;
                f.Sr.color = Color.Lerp(core, Color.white, 0.45f).A(0.95f * fade);
            });
            After(flight, () => Ink("fx_lines", Color.white.A(0.9f), to, 0.32f, 0.1f, Ang(n), 46, 0.22f));
        }

        /// <summary>火球从人身上飞到目标，落地再炸开。</summary>
        void Flame(Vector2 from, Vector2 to, float size, Action onHit)
        {
            var d = to - from;
            float dist = Mathf.Max(0.01f, d.magnitude);
            var n = d / dist;
            float flight = Mathf.Clamp(0.14f + dist * 0.045f, 0.18f, 0.38f);
            NewSpriteFx(Art.Img("fx_fire"), Fire, from + n * 0.2f, Vector2.one * size * 0.35f, 45, flight, (f, k) =>
            {
                f.Go.transform.localPosition = Vector2.Lerp(from + n * 0.2f, to, k);
                f.Go.transform.localRotation = Quaternion.Euler(0, 0, Ang(n) - 90f);
                float s = size * Mathf.Lerp(0.32f, 0.7f, k);
                f.Go.transform.localScale = new Vector3(s, s * 1.2f, 1);
                if (k >= 1f && f.F == 0f)
                {
                    f.F = 1f;
                    onHit?.Invoke();
                }
            });
        }

        /// <summary>暗器、毒烟：抛一条弧，落到了再爆。</summary>
        void Lob(Vector2 from, Vector2 to, Color c, float size, Action onHit)
        {
            float dist = Mathf.Max(0.01f, (to - from).magnitude);
            float flight = Mathf.Clamp(0.16f + dist * 0.05f, 0.2f, 0.42f);
            float arc = Mathf.Min(0.55f, dist * 0.16f);
            NewSpriteFx(Art.Circle, c, from, Vector2.one * size, 45, flight, (f, k) =>
            {
                f.Go.transform.localPosition = Vector2.Lerp(from, to, k) + Vector2.up * Mathf.Sin(k * Mathf.PI) * arc;
                f.Go.transform.localScale = Vector3.one * size * Mathf.Lerp(1f, 0.65f, k);
                if (k >= 1f && f.F == 0f)
                {
                    f.F = 1f;
                    onHit?.Invoke();
                }
            });
        }

        static float HurlTime(float dist) => Mathf.Clamp(0.14f + dist * 0.045f, 0.16f, 0.42f);
        static float ArrowTime(float dist) => Mathf.Clamp(0.12f + dist * 0.05f, 0.16f, 0.34f);

        void DustPuff(Vector2 p, float size)
        {
            if (HeavyFxLoad) return;
            var fx = Ink("fx_dust", Dust.A(0.5f), p, size, 0.5f, Rnd(-20, 20), 30, 0.4f, 0f, 0.15f);
            var drift = new Vector2(Rnd(-0.15f, 0.15f), Rnd(0.1f, 0.25f));
            var step = fx.Step;
            fx.Step = (f, k) =>
            {
                step(f, k);
                f.Go.transform.localPosition = p + drift * k;
            };
        }

        /// <summary>红锦套索：从好汉甩出一条下垂的绳子，套圈在敌人身上收紧。</summary>
        void Lasso(Vector2 from, Vector2 to, Color c, float delay = 0f)
        {
            After(delay, () =>
            {
                var d = to - from;
                const int segs = 8;
                for (int i = 0; i < segs; i++)
                {
                    int idx = i;
                    NewSpriteFx(Art.White, c, from, new Vector2(0.01f, 0.07f), 44, 0.45f, (f, k) =>
                    {
                        float reach = Tween.OutCubic(Mathf.Min(1f, k * 3f));
                        float t0 = idx / (float)segs * reach, t1 = (idx + 1) / (float)segs * reach;
                        float sag = 0.35f * (1f - Mathf.Min(1f, k * 1.5f));
                        Vector2 P(float t) => from + d * t + Vector2.down * Mathf.Sin(t * Mathf.PI) * sag;
                        var a = P(t0);
                        var b = P(t1);
                        var seg = b - a;
                        f.Go.transform.localPosition = (a + b) * 0.5f;
                        f.Go.transform.localRotation = Quaternion.Euler(0, 0, Ang(seg));
                        f.Go.transform.localScale = new Vector3(seg.magnitude + 0.02f, 0.07f, 1);
                        f.Sr.color = c.A(k < 0.7f ? 1f : (1f - k) / 0.3f);
                    });
                }
                After(0.13f, () =>
                {
                    NewSpriteFx(Art.Img("fx_lasso"), c, to, Vector2.one * 0.9f, 45, 0.5f, (f, k) =>
                    {
                        float s = Mathf.Lerp(0.9f, 0.5f, Tween.OutCubic(Mathf.Min(1f, k * 2.5f)));
                        f.Go.transform.localScale = new Vector3(s, s * 0.7f, 1);
                        f.Go.transform.localRotation = Quaternion.Euler(0, 0, k * 90f);
                        f.Sr.color = c.A(k < 0.6f ? 1f : (1f - k) / 0.4f);
                    });
                    Ink("fx_lines", c.A(0.8f), to, 0.9f, 0.2f, Rnd(0, 360), 45, 0.6f);
                });
            });
        }

        /// <summary>水浪：从好汉处卷到目标，落下溅起水花。</summary>
        void WaveTo(Vector2 from, Vector2 to, float size, Action onHit)
        {
            var d = to - from;
            bool flip = d.x < 0;
            NewSpriteFx(Art.Img("fx_wave"), WaterDeep.A(0.9f), from, Vector2.one * size * 0.5f, 44, 0.26f, (f, k) =>
            {
                float e = Tween.OutCubic(k);
                f.Go.transform.localPosition = Vector2.Lerp(from, to, e) + Vector2.up * Mathf.Sin(k * Mathf.PI) * 0.2f;
                float s = size * Mathf.Lerp(0.5f, 1f, e);
                f.Go.transform.localScale = new Vector3(flip ? -s : s, s, 1);
                f.Sr.color = f.C.A(0.9f * (k < 0.75f ? 1f : (1f - k) / 0.25f));
                if (k >= 1f) onHit?.Invoke();
            });
        }

        void Splash(Vector2 at, float size)
        {
            Ink("fx_burst", WaterDeep.A(0.75f), at, size, 0.35f, Rnd(0, 360), 43, 0.3f);
            Ink("fx_enso", Ice.A(0.9f), at, size * 1.2f, 0.35f, Rnd(0, 360), 42, 0.3f, 120f);
            for (int i = 0; i < 6; i++)
            {
                var dir = new Vector2(Rnd(-0.7f, 0.7f), Rnd(0.4f, 1.0f));
                var fx = NewSpriteFx(Art.Circle, Pal.Hex("6FB4DD"), at, Vector2.one * Rnd(0.07f, 0.13f), 46, 0.45f, (f, k) =>
                {
                    f.Go.transform.localPosition = f.A + (f.B - f.A) * k + new Vector2(0, -k * k * 0.9f);
                    f.Sr.color = f.C.A(1f - k);
                });
                fx.A = at;
                fx.B = at + dir * 0.7f;
            }
        }

        /// <summary>重兵器砸地：裂纹 + 尘圈 + 震屏。</summary>
        void GroundSmash(Vector2 at, float size, Color crack, bool mine)
        {
            Ink("fx_crack", crack.A(0.85f), at, size, 0.55f, Rnd(0, 360), 31, 0.5f, 0f, 0.5f);
            Ring(at, size * 1.3f, Dust.A(0.8f), 0.35f, 44);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f + Rnd(-25, 25);
                var p = at + (Vector2)(Quaternion.Euler(0, 0, a) * Vector2.right) * size * 0.45f;
                DustPuff(p, Rnd(0.35f, 0.5f));
            }
            if (mine) { _shake = Mathf.Max(_shake, 0.45f); HitStop(0.05f); }
        }

        void FireBurst(Vector2 at, float size)
        {
            Ink("fx_fire", Fire.A(0.9f), at + Vector2.up * size * 0.15f, size, 0.45f, Rnd(-10, 10), 44, 0.3f, 0f, 0.3f);
            Ink("fx_fire", FireCore.A(0.95f), at + Vector2.up * size * 0.1f, size * 0.55f, 0.38f, Rnd(-10, 10), 45, 0.3f, 0f, 0.3f);
        }

        // ─────────────────────────── 小兵出手 ───────────────────────────

        /// <summary>高阶（4~5级）小兵出手时叠一笔苍劲书法真字残影（「刀」「枪」「弓」「骑」），呼应文字即兵器的水墨爽感。</summary>
        void BrushGlyphSlash(Vector2 from, Vector2 dir, UnitKind kind, int lv)
        {
            if (lv < 4 || LowFxLoad) return;
            string ch = UnitDef.Get(kind).Glyph.ToString();
            var col = lv >= 5 ? Pal.Hex("FFD54F") : Pal.GoldBright;
            var start = from + dir * 0.22f + Vector2.up * 0.16f;
            var end = from + dir * (kind == UnitKind.Gong ? 0.45f : 0.85f) + Vector2.up * 0.18f;
            var fx = new Fx { Life = 0.28f, C = col, A = start, B = end };
            fx.Tm = Gfx.Text(_fxRoot, ch, Fonts.Brush, lv >= 5 ? 0.68f : 0.56f, col, start, 49, TextAnchor.MiddleCenter, "glyphFx");
            fx.Go = fx.Tm.gameObject;
            var rim = Gfx.Text(fx.Go.transform, ch, Fonts.Brush, lv >= 5 ? 0.68f : 0.56f, Pal.RedDeep, new Vector2(0.025f, -0.025f), 48);
            rim.transform.localScale = Vector3.one;
            rim.characterSize = fx.Tm.characterSize / fx.Go.transform.localScale.x;
            fx.Step = (f, k) =>
            {
                float e = Tween.OutCubic(k);
                f.Go.transform.localPosition = Vector2.Lerp(f.A, f.B, e);
                float s = Mathf.Lerp(0.75f, 1.25f, e);
                f.Go.transform.localScale = Vector3.one * s;
                float a = k < 0.45f ? 0.92f : 0.92f * (1f - (k - 0.45f) / 0.55f);
                f.Tm.color = f.C.A(a);
                rim.color = Pal.RedDeep.A(a * 0.85f);
            };
            _fx.Add(fx);
        }

        void UnitAttackFx(SimEvent ev)
        {
            bool mine = ev.Side == 0;
            if (!mine && HeavyFxLoad) return;
            var from = World(ev.Side, ev.P);
            var to = World(ev.Side, ev.Q);
            var kind = (UnitKind)ev.B;
            var dir = to - from;
            var n = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector2.up;
            int lv = Mathf.Max(1, (int)ev.Val);
            float dist = dir.magnitude;
            bool figure = _pieces.TryGetValue(ev.A, out var pv);
            if (figure) pv.Attack(kind, n, dist);
            if (!mine && LowFxLoad) return;
            // 特效等兵的出手帧再出：刀落下、枪刺出、箭离弦、马撞上。
            float hit = figure ? PieceView.HitDelay(kind, lv) : 0f;
            if (mine && lv >= 4) After(hit, () => BrushGlyphSlash(from, n, kind, lv));
            var lvc = Pal.ForLevel(lv);
            var ink = Color.Lerp(Pal.Ink, lvc, 0.55f);
            var rim = lv >= 4 ? Color.Lerp(Pal.GoldBright, Color.white, 0.35f) : Steel;
            float grow = 1f + (lv - 1) * 0.07f;
            switch (kind)
            {
                case UnitKind.Dao:
                    // 刀从兵身上砍到人：刀光扫过，落到身上再溅一下。
                    After(hit, () =>
                    {
                        if (mine) Sfx.Play(Snd.Dao, 0.3f, 1.05f - lv * 0.03f);
                        SlashTo(from, to, 0.95f * grow, ink, rim);
                    });
                    After(hit + 0.08f, () =>
                    {
                        Impact(to, 0.4f * grow, Pal.Ink.A(0.65f), rim, 2);
                        Kick(to, n, 0.14f);
                    });
                    break;
                case UnitKind.Qiang:
                    // 一枪捅穿：细亮的枪芒直贯出去，路上的人都往后一顿。
                    After(hit, () =>
                    {
                        if (mine) Sfx.Play(Snd.Spear, 0.3f, 1.05f - lv * 0.03f);
                        Poke(from, to, rim, 0.05f * grow);
                    });
                    After(hit + 0.04f, () =>
                    {
                        foreach (var v in _enemies.Values)
                        {
                            var p = (Vector2)v.Root.localPosition;
                            var rel = p - from;
                            float along = Vector2.Dot(rel, n);
                            if (along < 0f || along > dist + 0.7f) continue;
                            if ((rel - n * along).sqrMagnitude < 0.16f) v.Kick(n, 0.12f);
                        }
                    });
                    break;
                case UnitKind.Gong:
                    // 拉满才放。箭平直射向胸口，扎住，不画成一团墨。
                    After(hit, () =>
                    {
                        if (mine) Sfx.Play(Snd.Bow, 0.28f);
                        var muzzle = from + n * 0.28f + Vector2.up * 0.2f;
                        var chest = to + Vector2.up * 0.22f;
                        float len = 0.78f * grow;
                        InkArrow(muzzle, chest, ink, rim, len, ArrowTime(dist), () =>
                        {
                            if (mine) Sfx.Play(Snd.ArrowHit, 0.28f);
                            StuckArrow(chest, chest - muzzle, ink, len);
                            Ink("fx_lines", rim, chest, 0.36f * grow, 0.1f, Ang(n), 46, 0.3f);
                            Kick(to, n, 0.1f);
                        });
                    });
                    break;
                case UnitKind.Qi:
                    // 马冲过去，一路扬尘，撞上才是一下重击。
                    if (mine) Sfx.Play(Snd.Horse, 0.32f);
                    for (int i = 1; i <= 3; i++)
                    {
                        float u = i / 4f;
                        var puff = Vector2.Lerp(from, to, u) + Vector2.down * 0.22f;
                        After(hit * u, () => DustPuff(puff, 0.34f));
                    }
                    After(hit, () =>
                    {
                        Impact(to, 0.46f * grow, Pal.Ink.A(0.7f), Steel, 2);
                        DustPuff(to + Vector2.down * 0.12f, 0.55f);
                        Ink("fx_lines", Steel.A(0.85f), to - n * 0.15f, 0.6f * grow, 0.14f, Ang(n), 45, 0.45f);
                        Kick(to, n, 0.3f);
                        if (mine) _shake = Mathf.Max(_shake, 0.18f);
                    });
                    break;
            }
        }

        // ─────────────────────────── 好汉出手 ───────────────────────────

        enum HeroSwing { Arc, Thrust, Loose, Hurl, Whip, Fist }

        /// <summary>普攻兵器：优先用这名好汉自己的兵器，没有兵器图时按出手样子挑。</summary>
        static string HeroWeaponSprite(HeroDef d)
        {
            string named = d.WKind switch
            {
                WeaponKind.Blade => "wp_blade",
                WeaponKind.Spear => "wp_spear",
                WeaponKind.Bow => "wp_bow",
                WeaponKind.Axe => "wp_axe",
                WeaponKind.Club => "wp_club",
                WeaponKind.Whip => "wp_whip",
                WeaponKind.Hammer => "wp_hammer",
                WeaponKind.Fork => "wp_fork",
                WeaponKind.Sword => "wp_sword",
                WeaponKind.Stone => "wp_stone",
                WeaponKind.Rope => "wp_rope",
                WeaponKind.Staff => "wp_staff",
                WeaponKind.Halberd => "wp_halberd",
                WeaponKind.Cannon => "wp_cannon",
                WeaponKind.Fist => "wp_fist",
                _ => null,
            };
            if (named != null) return named;
            return d.Look switch
            {
                Look.Spear => "wp_spear",
                Look.Bow => "wp_bow",
                Look.Axe => "wp_axe",
                Look.Staff => "wp_staff",
                Look.Whip => "wp_whip",
                Look.Hammer => "wp_hammer",
                Look.Fork => "wp_fork",
                Look.Sword => "wp_sword",
                Look.Dart => "wp_stone",
                Look.Lasso => "wp_rope",
                Look.Fist => "wp_fist",
                Look.Fire => "wp_cannon",
                _ => "wp_blade",
            };
        }

        /// <summary>带着别人的兵器时，普攻的样子跟着兵器走。空手仍用好汉自己的出手。</summary>
        static Look LookOfWeapon(WeaponKind kind, Look fallback) => kind switch
        {
            WeaponKind.Blade => Look.Dao,
            WeaponKind.Spear => Look.Spear,
            WeaponKind.Bow => Look.Bow,
            WeaponKind.Axe => Look.Axe,
            WeaponKind.Club => Look.Staff,
            WeaponKind.Whip => Look.Whip,
            WeaponKind.Hammer => Look.Hammer,
            WeaponKind.Fork => Look.Fork,
            WeaponKind.Sword => Look.Sword,
            WeaponKind.Stone => Look.Dart,
            WeaponKind.Rope => Look.Lasso,
            WeaponKind.Staff => Look.Staff,
            WeaponKind.Halberd => Look.Axe,
            WeaponKind.Cannon => Look.Fire,
            WeaponKind.Fist => Look.Fist,
            _ => fallback,
        };

        static HeroSwing SwingOf(HeroDef d)
        {
            switch (d.WKind)
            {
                case WeaponKind.Spear:
                case WeaponKind.Fork: return HeroSwing.Thrust;
                case WeaponKind.Bow:
                case WeaponKind.Cannon: return HeroSwing.Loose;
                case WeaponKind.Stone: return HeroSwing.Hurl;
                case WeaponKind.Whip: return HeroSwing.Whip;
                case WeaponKind.Rope: return HeroSwing.Whip;
                case WeaponKind.Fist: return HeroSwing.Fist;
                case WeaponKind.Relic:
                case WeaponKind.None:
                    return d.Look switch
                    {
                        Look.Spear or Look.Fork => HeroSwing.Thrust,
                        Look.Bow or Look.Fire => HeroSwing.Loose,
                        Look.Dart => HeroSwing.Hurl,
                        Look.Whip or Look.Lasso => HeroSwing.Whip,
                        Look.Fist => HeroSwing.Fist,
                        _ => HeroSwing.Arc,
                    };
                default: return HeroSwing.Arc;
            }
        }

        /// <summary>兵器从好汉身上挥到目标。图是斜着画的，减 45° 才对准出手方向。</summary>
        void ShowHeroWeapon(HeroDef d, Vector2 from, Vector2 to, Vector2 n)
        {
            if ((d.WKind == WeaponKind.Relic || d.WKind == WeaponKind.None) && d.Look == Look.Poison)
            {
                HurlWeapon("fx_dust", from, to, 0.55f);
                return;
            }
            string img = HeroWeaponSprite(d);
            switch (SwingOf(d))
            {
                case HeroSwing.Thrust: ThrustWeapon(img, from, to, n, 1.2f); break;
                case HeroSwing.Loose: LooseWeapon(img, from, to, n); break;
                case HeroSwing.Hurl: HurlWeapon(img, from, to, 0.6f, img == "wp_stone"); break;
                case HeroSwing.Whip: WhipWeapon(img, from, to, n); break;
                case HeroSwing.Fist: FistWeapon(img, from, to, n); break;
                default: ArcWeapon(img, from, to, n); break;
            }
        }

        const int WeaponOrder = 48;

        void ArcWeapon(string img, Vector2 from, Vector2 to, Vector2 n)
        {
            float ang = Mathf.Atan2(n.y, n.x) * Mathf.Rad2Deg;
            var start = from + n * 0.15f;
            var end = Vector2.Lerp(from, to, 0.7f);
            const float size = 1.05f;
            NewSpriteFx(Art.Img(img), Color.white, start, Vector2.one * size, WeaponOrder, 0.3f, (f, k) =>
            {
                float e = Tween.OutCubic(k);
                f.Go.transform.localPosition = Vector2.Lerp(start, end, e);
                f.Go.transform.localRotation = Quaternion.Euler(0, 0, ang - 45f + Mathf.Lerp(70f, -90f, e));
                f.Sr.color = Color.white.A(Mathf.Clamp01(Mathf.Min(k / 0.08f, (1f - k) / 0.28f)));
            });
        }

        void ThrustWeapon(string img, Vector2 from, Vector2 to, Vector2 n, float size)
        {
            float ang = Mathf.Atan2(n.y, n.x) * Mathf.Rad2Deg - 45f;
            var start = from + n * 0.1f;
            var end = to - n * Mathf.Min(0.35f, (to - from).magnitude * 0.25f);
            NewSpriteFx(Art.Img(img), Color.white, start, Vector2.one * size, WeaponOrder, 0.26f, (f, k) =>
            {
                float e = Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI);
                f.Go.transform.localPosition = Vector2.Lerp(start, end, e);
                f.Go.transform.localRotation = Quaternion.Euler(0, 0, ang);
                f.Sr.color = Color.white.A(Mathf.Clamp01(Mathf.Min(k / 0.08f, (1f - k) / 0.22f)));
            });
        }

        void LooseWeapon(string img, Vector2 from, Vector2 to, Vector2 n)
        {
            float ang = Mathf.Atan2(n.y, n.x) * Mathf.Rad2Deg - 45f;
            var at = from + n * 0.3f;
            const float size = 0.9f;
            NewSpriteFx(Art.Img(img), Color.white, at, Vector2.one * size, WeaponOrder, 0.3f, (f, k) =>
            {
                float draw = 1f - 0.22f * Mathf.Sin(Mathf.Min(1f, k * 1.8f) * Mathf.PI);
                f.Go.transform.localRotation = Quaternion.Euler(0, 0, ang);
                f.Go.transform.localScale = new Vector3(size * draw, size, 1);
                f.Sr.color = Color.white.A(Mathf.Clamp01(Mathf.Min(k / 0.08f, (1f - k) / 0.25f)));
            });
        }

        void HurlWeapon(string img, Vector2 from, Vector2 to, float size, bool tumble = true)
        {
            var d = to - from;
            var n = d.sqrMagnitude > 1e-4f ? d.normalized : Vector2.up;
            float life = HurlTime(d.magnitude);
            float arc = Mathf.Min(0.45f, d.magnitude * 0.1f);
            float ang = Mathf.Atan2(n.y, n.x) * Mathf.Rad2Deg - 45f;
            NewSpriteFx(Art.Img(img), Color.white, from, Vector2.one * size, WeaponOrder, life, (f, k) =>
            {
                f.Go.transform.localPosition = Vector2.Lerp(from, to, k) + Vector2.up * Mathf.Sin(k * Mathf.PI) * arc;
                f.Go.transform.localRotation = Quaternion.Euler(0, 0, tumble ? k * 360f : ang);
                f.Sr.color = Color.white.A(k < 0.85f ? 1f : (1f - k) / 0.15f);
            });
        }

        void WhipWeapon(string img, Vector2 from, Vector2 to, Vector2 n)
        {
            float ang = Mathf.Atan2(n.y, n.x) * Mathf.Rad2Deg - 45f;
            NewSpriteFx(Art.Img(img), Color.white, from + n * 0.25f, Vector2.one * 0.85f, WeaponOrder, 0.26f, (f, k) =>
            {
                f.Go.transform.localRotation = Quaternion.Euler(0, 0, ang + Mathf.Sin(k * Mathf.PI) * 35f);
                f.Sr.color = Color.white.A(Mathf.Clamp01(Mathf.Min(k / 0.08f, (1f - k) / 0.25f)));
            });
            Streak(from + n * 0.3f, to, 0.05f, 0.1f, Pal.Ink, Pal.GoldBright, 0.2f, WeaponOrder - 1);
        }

        void FistWeapon(string img, Vector2 from, Vector2 to, Vector2 n)
        {
            for (int i = 0; i < 2; i++)
            {
                var off = new Vector2(i == 0 ? -0.1f : 0.1f, 0f);
                After(i * 0.08f, () => HurlWeapon(img, from + n * 0.15f + off, to + off, 0.55f));
            }
        }

        void LungeHero(int heroId, Vector2 dir, HeroSwing swing = HeroSwing.Arc, bool crit = false)
        {
            foreach (var v in _pieces.Values)
                if (v.Hero != null && v.Hero.Id == heroId) v.Lunge(dir);
            if (_frames.TryGetValue(heroId, out var f)) f.Lunge(dir, swing, crit);
        }

        /// <summary>好汉普攻：兵器小小地挥一下，留给大招去出彩。</summary>
        void HeroAttackFx(SimEvent ev)
        {
            if (ev.Flag == 2) { SnipeShotFx(ev); return; }
            if (ev.Flag == 3) { VolleyShotFx(ev); return; }
            var from = World(ev.Side, ev.P);
            var to = World(ev.Side, ev.Q);
            var id = (HeroId)ev.B;
            var dir = to - from;
            var n = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector2.up;
            bool mine = ev.Side == 0;
            var hd = HeroDef.Get(id);
            var gear = M.Sides[ev.Side].GearOf(hd);
            var kit = gear ?? hd;
            var look = gear == null ? hd.Look : LookOfWeapon(gear.WKind, hd.Look);
            var gold = Pal.GoldBright;
            var glow = Color.Lerp(Pal.GoldBright, Color.white, 0.45f);
            // 画了这位好汉：人自己蓄力出手，兵器不再飞过去（暗器、飞石照样扔），特效等出手那一帧。
            bool figure = _frames.TryGetValue(ev.A, out var hf) && hf.HasArt;
            var swing = SwingOf(kit);
            float hit = figure ? FrameView.HitDelay : 0f;
            LungeHero(ev.A, n, swing, ev.Flag == 1);
            if (!figure) ShowHeroWeapon(kit, from, to, n);
            else if (swing == HeroSwing.Hurl) After(hit, () => ShowHeroWeapon(kit, from, to, n));
            if (hit > 0f) After(hit, Strike);
            else Strike();

            void Strike()
            {
                switch (look)
                {
                    case Look.Fist:
                        if (mine) Sfx.Play(Snd.Fist, 0.4f);
                        Poke(from, to - n * 0.15f, Pal.Ink.A(0.35f), 0.035f);
                        After(0.08f, () => { Impact(to, 0.42f, Pal.Ink.A(0.75f), gold, 1); Kick(to, n, 0.1f); });
                        break;
                    case Look.Dart:
                    {
                        if (kit.WKind == WeaponKind.Bow)
                        {
                            if (mine) Sfx.Play(Snd.Bow, 0.35f);
                            ShootArrow(from, to, n, 0.8f, gold, mine);
                            break;
                        }
                        if (mine) Sfx.Play(kit.WKind == WeaponKind.Stone ? Snd.Stone : Snd.Dart, 0.35f);
                        float fly = HurlTime(dir.magnitude);
                        After(fly, () =>
                        {
                            Impact(to, 0.4f, Pal.Ink.A(0.7f), glow, 1);
                            Kick(to, n, 0.08f);
                        });
                        break;
                    }
                    case Look.Spear:
                        if (mine) Sfx.Play(Snd.Spear, 0.42f, 0.9f);
                        Poke(from, to, glow, 0.055f);
                        After(0.05f, () => Kick(to, n, 0.12f));
                        break;
                    case Look.Axe:
                        if (mine) Sfx.Play(Snd.Axe, 0.4f);
                        SlashTo(from, to, 0.95f, Pal.Ink, glow);
                        After(0.08f, () =>
                        {
                            Impact(to, 0.48f, Pal.Ink.A(0.75f), gold, 2);
                            DustPuff(to + Vector2.down * 0.1f, 0.4f);
                            Kick(to, n, 0.12f);
                        });
                        break;
                    case Look.Bow:
                        if (mine) Sfx.Play(Snd.Bow, 0.4f);
                        ShootArrow(from, to, n, 0.92f, gold, mine);
                        break;
                    case Look.Fire:
                        if (mine) Sfx.Play(Snd.FireHit, 0.4f);
                        Flame(from, to, 0.7f, () => { FireBurst(to, 0.6f); Kick(to, n, 0.1f); });
                        break;
                    case Look.Water:
                    case Look.WaterFire:
                        if (mine) Sfx.Play(Snd.Water, 0.35f, look == Look.WaterFire ? 0.9f : 1f);
                        WaveTo(from, to, 0.85f, () =>
                        {
                            Splash(to, 0.55f);
                            if (look == Look.WaterFire) FireBurst(to, 0.4f);
                            Kick(to, n, 0.1f);
                        });
                        break;
                    case Look.Fork:
                        if (mine) Sfx.Play(Snd.Water, 0.3f, 1.15f);
                        Poke(from, to, Ice, 0.05f);
                        After(0.06f, () => { Splash(to, 0.45f); Kick(to, n, 0.08f); });
                        break;
                    case Look.Poison:
                        if (mine) Sfx.Play(Snd.Poison, 0.35f);
                        Lob(from + Vector2.up * 0.15f, to, Pal.Purple.A(0.9f), 0.22f, () =>
                        {
                            Impact(to, 0.4f, Pal.Purple.A(0.7f), Pal.Hex("F2C6B8"), 1);
                            Ink("fx_dust", Pal.Purple.A(0.45f), to, 0.6f, 0.5f, Rnd(0, 360), 30, 0.4f);
                        });
                        break;
                    case Look.Lasso:
                        if (mine) Sfx.Play(Snd.Lasso, 0.35f);
                        Lasso(from, to, Pal.Red);
                        After(0.15f, () => Kick(to, -n, 0.08f));
                        break;
                    case Look.Hammer:
                        if (mine) Sfx.Play(Snd.Hammer, 0.4f);
                        After(0.06f, () =>
                        {
                            GroundSmash(to, 0.85f, Pal.Ink, mine);
                            Kick(to, n, 0.16f);
                        });
                        break;
                    case Look.Whip:
                        if (mine) Sfx.Play(Snd.Whip, 0.4f);
                        Streak(from + n * 0.15f, to, 0.15f, 0.04f, Pal.Ink, Color.white, 0.12f, 45, 1.4f);
                        After(0.07f, () =>
                        {
                            Ink("fx_lines", Color.white, to, 0.45f, 0.1f, Ang(n), 46, 0.3f);
                            Kick(to, n, 0.1f);
                        });
                        break;
                    case Look.Staff:
                        if (mine) Sfx.Play(Snd.Smash, 0.4f);
                        SlashTo(from, to, 0.8f, Dust, Pal.Hex("E6D2A8"));
                        After(0.08f, () =>
                        {
                            DustPuff(to, 0.45f);
                            Kick(to, n, 0.12f);
                        });
                        break;
                    case Look.Sword:
                        if (mine) Sfx.Play(Snd.Sword, 0.38f);
                        SlashTo(from, to, 0.72f, Pal.Hex("2B3A55"), Color.white);
                        After(0.07f, () => Kick(to, n, 0.08f));
                        break;
                    case Look.Magic:
                        if (mine) Sfx.Play(Snd.UltMagic, 0.2f, 1.3f);
                        Streak(from + Vector2.up * 0.3f, to, 0.1f, 0.05f, Pal.Hex("C9B6FF"), Color.white, 0.16f, 46, 1.5f);
                        After(0.1f, () => Impact(to, 0.45f, Pal.Purple.A(0.65f), Pal.Hex("E6DAFF"), 1));
                        break;
                    default:
                        if (mine) Sfx.Play(Snd.Dao, 0.36f, 0.9f);
                        SlashTo(from, to, 0.85f, ev.Flag == 1 ? Pal.Red : Pal.Ink, glow);
                        After(0.08f, () => { Impact(to, 0.4f, Pal.Ink.A(0.7f), gold, 1); Kick(to, n, 0.1f); });
                        break;
                }
                After(LandTime(look, kit, from, to), () => HeroMark(to, n, ev.Flag == 1));
                if (ev.Flag == 1)
                {
                    After(0.06f, () => Impact(to, 0.8f, Pal.RedDeep.A(0.85f), gold, 3));
                    FloatText(to + new Vector2(0, 0.6f), "暴击！", Pal.Red, 0.32f, 0.6f);
                    if (mine) { HitStop(0.03f); Sfx.Play(Snd.Crit, 0.4f); }
                }
                if (mine && gear != null && UnityEngine.Random.value < 0.3f)
                    FloatText(from + new Vector2(0, 0.95f), "用" + GearBadge(gear), Ui.GradeColor(gear.WGrade), 0.3f, 0.7f);
                if (_frames.TryGetValue(ev.A, out var fv)) fv.Pulse();
            }
        }

        /// <summary>好汉每一下打中都带一圈金色墨环和金线，小兵没有，一眼分得出谁打的。</summary>
        void HeroMark(Vector2 at, Vector2 n, bool crit)
        {
            float s = crit ? 1.25f : 0.95f;
            Ink("fx_enso", Pal.GoldBright.A(0.9f), at, s, 0.34f, Rnd(0, 360), 46, 0.4f, 40f, 0.3f);
            Ink("fx_lines", Color.Lerp(Pal.GoldBright, Color.white, 0.4f), at, s * 1.1f, 0.22f, Ang(n), 47, 0.5f, 0f, 0.25f);
        }

        static float LandTime(Look look, HeroDef kit, Vector2 from, Vector2 to)
        {
            float dist = (to - from).magnitude;
            switch (look)
            {
                case Look.Bow: return ArrowTime(dist);
                case Look.Dart: return kit.WKind == WeaponKind.Bow ? ArrowTime(dist) : HurlTime(dist);
                case Look.Fire: return Mathf.Clamp(0.14f + dist * 0.045f, 0.18f, 0.38f);
                case Look.Poison: return Mathf.Clamp(0.16f + dist * 0.05f, 0.2f, 0.42f);
                case Look.Water:
                case Look.WaterFire: return 0.26f;
                case Look.Lasso: return 0.15f;
                default: return 0.07f;
            }
        }

        // ─────────────────────────── 截图验收 ───────────────────────────

        static readonly V2 ShowFrom = new V2(2.5f, 1.5f);
        static readonly V2 ShowTo = new V2(5.2f, 3.4f);

        public void ShowcaseUnit(UnitKind kind, int level) =>
            UnitAttackFx(new SimEvent { Type = Ev.Attack, Side = 0, A = -1, B = (int)kind, P = ShowFrom, Q = ShowTo, Val = level });

        public void ShowcaseHero(HeroId id, bool crit) =>
            HeroAttackFx(new SimEvent { Type = Ev.HeroAttack, Side = 0, A = -1, B = (int)id, P = ShowFrom, Q = ShowTo, Flag = crit ? 1 : 0 });

        public void ShowcaseUlt(HeroId id) =>
            Handle(new SimEvent { Type = Ev.Ult, Side = 0, A = -1, B = (int)id, P = new V2(4f, 3f), Val = 2.4f, Text = HeroDef.Get(id).Ult });

        // ─────────────────────────── 击杀 ───────────────────────────

        /// <summary>敌人被打飞：字被拍飞旋转淡出，地上留下一摊墨渍慢慢褪去（高波次缩短残影并免去对手半区抛尸防掉帧）。</summary>
        void KillFx(SimEvent ev)
        {
            var pos = World(ev.Side, ev.P);
            bool mine = ev.Side == 0;
            if (!mine && HeavyFxLoad) return;
            float size = ev.Flag == 2 ? 2.4f : ev.Flag == 1 ? 1.4f : 0.85f;
            Ink("fx_burst", Pal.Ink.A(0.8f), pos, size, 0.35f, Rnd(0, 360), 34, 0.3f);
            if (mine || !LowFxLoad) InkDrops(pos, ev.Flag > 0 ? 9 : 5);
            if (!HeavyFxLoad)
                Ink("fx_burst", Pal.Ink.A(0.22f), pos, size * 0.9f, LowFxLoad ? 0.85f : 2.6f, Rnd(0, 360), 11, 0.6f, 0f, 0.4f);

            if ((mine || !LowFxLoad) && _enemies.TryGetValue(ev.A, out var view) && view.Root != null)
            {
                var start = (Vector2)view.Root.localPosition;
                var dir = new Vector2(Rnd(-1f, 1f), Rnd(0.6f, 1.2f)).normalized;
                float spin = Rnd(360f, 720f) * (UnityEngine.Random.value < 0.5f ? -1 : 1);
                var red = view.Body != null ? Pal.Hex("FF6050") : Pal.Red;
                EnemyDouble(view, start, 1f, 47, 0.55f, (f, k) =>
                {
                    f.Go.transform.localPosition = f.A + dir * k * 1.6f + new Vector2(0, -k * k * 1.2f);
                    f.Go.transform.localRotation = Quaternion.Euler(0, 0, spin * k);
                    f.Go.transform.localScale = Vector3.one * (1f + k * 0.4f);
                    FxTint(f, Color.Lerp(f.C, red, Mathf.Min(1f, k * 3f)).A(1f - k * k));
                }, false);
            }
        }

        /// <summary>跨墙施压流星特效：红金/赤墨光球越过中墙飞向对面出兵口，落地爆开。</summary>
        void PressureFx(SimEvent ev)
        {
            var from = World(ev.Side, ev.P);
            var to = World(1 - ev.Side, ev.Q);
            bool mine = ev.Side == 0;
            var core = mine ? Pal.GoldBright : Pal.Red;
            var rim = mine ? Pal.Red : Pal.Hex("3B2050");
            float bend = (from.x <= 0f ? 1f : -1f) * 1.2f;
            var ctrl = (from + to) * 0.5f + new Vector2(bend, 0f);
            const float dur = 0.58f;
            Ring(from, 1.8f, core, 0.35f, 55);
            NewSpriteFx(Art.SoftDot, rim.A(0.75f), from, Vector2.one * 0.85f, 64, dur, (f, k) =>
            {
                float t = Tween.OutCubic(k);
                float u = 1f - t;
                var p = u * u * from + 2f * u * t * ctrl + t * t * to;
                f.Go.transform.localPosition = p;
                float s = Mathf.Lerp(0.65f, 1.15f, Mathf.Sin(k * Mathf.PI));
                f.Go.transform.localScale = Vector3.one * s;
            });
            NewSpriteFx(Art.Img("fx_fire"), core, from, Vector2.one * 0.55f, 65, dur, (f, k) =>
            {
                float t = Tween.OutCubic(k);
                float u = 1f - t;
                var p = u * u * from + 2f * u * t * ctrl + t * t * to;
                f.Go.transform.localPosition = p;
                f.Go.transform.localRotation = Quaternion.Euler(0, 0, k * 540f);
                if (k >= 1f && f.F == 0f)
                {
                    f.F = 1f;
                    Ring(to, 2.2f, core, 0.42f, 56);
                    Splat(to, 1.5f, rim.A(0.55f), 0.7f);
                    string tag = (EnemyKind)ev.A == EnemyKind.Jia ? "奇袭重甲！" : "奇袭急差！";
                    FloatText(to + Vector2.up * 0.55f, tag, mine ? Pal.Gold : Pal.Red, 0.32f, 1.1f);
                }
            });
        }

        /// <summary>v1.3.1 局内「聚义豪赌」四档爆奖特效：大吉顿帧金光爆散 + 返饼，小中吉清脆提示。</summary>
        void PlayGambleFx(SimEvent ev)
        {
            int slot = Mathf.Clamp(Mathf.RoundToInt(ev.P.x), 0, Tuning.CampSlots - 1);
            var at = CampWorld(slot);
            var textAt = new Vector2(Mathf.Clamp(at.x, -1.55f, 1.55f), at.y + 0.72f);
            if (ev.Flag >= GambleRules.TierJackpot)
            {
                HitStop(0.055f);
                _shake = Mathf.Max(_shake, 0.85f);
                Ring(at, 3.2f, Pal.GoldBright, 0.55f, 65);
                Ink("fx_burst", FireCore, at, 2.2f, 0.45f, Rnd(0, 360), 64, 0.3f);
                Ink("fx_lines", Pal.Red, at, 2.5f, 0.3f, Rnd(0, 360), 66, 0.45f);
                InkDrops(at, 8);
                if (ev.Val > 0f) BunFly(at, Mathf.RoundToInt(ev.Val));
                FloatText(textAt, $"{ev.Text} +{ev.Val:0}饼!", Pal.GoldBright, 0.35f, 1.35f);
                WallNotice(ev.B == 1 ? $"保底显灵！豪赌爆出 {ev.Text}" : $"手气逆天！豪赌爆出 {ev.Text}", 2.2f);
                Sfx.Play(Snd.Join, 0.92f);
            }
            else if (ev.Flag == GambleRules.TierMedium)
            {
                Ring(at, 2.2f, Pal.Hex("F6C46B"), 0.42f, 62);
                Ink("fx_burst", FireCore.A(0.8f), at, 1.4f, 0.32f, Rnd(0, 360), 63, 0.35f);
                FloatText(textAt, ev.Text, Pal.GoldBright, 0.32f, 1.1f);
                Sfx.Play(Snd.Merge, 0.9f, 1.15f);
            }
            else if (ev.Flag == GambleRules.TierSmall)
            {
                Ring(at, 1.5f, Ice, 0.35f, 60);
                FloatText(textAt, ev.Text, Pal.Paper, 0.28f, 0.95f);
                Sfx.Play(Snd.Merge, 0.7f);
            }
            else
            {
                Splat(at, 1.0f, Pal.InkSoft.A(0.45f), 0.45f);
                if (ev.Val > 0f) BunFly(at, Mathf.RoundToInt(ev.Val));
                FloatText(textAt, ev.Text, Pal.Paper.A(0.88f), 0.27f, 0.95f);
                Sfx.Play(Snd.Tap, 0.8f, 0.75f);
            }
        }

        /// <summary>v1.3.6 八组经典双将合体绝技 5 层手绘双通全屏演绎：起手法阵 → 双将共鸣 → 专属双 Pass 清屏 → 顿帧星芒 → 地面余韵。</summary>
        void PlayComboUltFx(SimEvent ev)
        {
            var combo = ComboDef.Get(ev.A);
            var posA = World(0, ev.P);
            var posB = World(0, ev.Q);
            var mid = (posA + posB) * 0.5f;
            var arenaCenter = new Vector2(0f, MyBottom + Board.Rows * 0.5f);
            var accent = Pal.Hex(combo.ColorHex);

            // Layer 1: 起手法阵 + 双将连携共鸣 + 重击顿帧震屏
            HitStop(0.085f);
            _shake = Mathf.Max(_shake, 1.35f);
            UltDim(0, Pal.Ink, 0.24f, 0.72f);
            string sealImg = (combo.Id == 3 || combo.Id == 7) ? "vfx_thunder_seal" : (combo.Id == 1 || combo.Id == 5) ? "vfx_frost_vortex" : "vfx_blade_seal";
            NewDualFx(sealImg, Color.white.A(0.9f), accent, arenaCenter, Vector2.one * 3.8f, 58, 0.85f, (f, k) =>
            {
                float s = Mathf.Lerp(1.6f, 4.4f, Tween.OutCubic(k));
                f.Go.transform.localScale = new Vector3(s, s * 0.64f, 1f);
                f.Go.transform.localRotation = Quaternion.Euler(0, 0, k * 75f);
                f.Sr.color = Color.white.A(0.88f * (k < 0.45f ? 1f : 1f - (k - 0.45f) / 0.55f));
            }, 1.22f, 0.45f);
            Streak(posA, posB, 0.3f, 0.18f, accent, Pal.GoldBright, 0.45f, 62);
            Ring(posA, 2.8f, Pal.GoldBright, 0.5f, 61);
            Ring(posB, 2.8f, accent, 0.5f, 61);
            Sfx.Play(Snd.Ult, 1.0f);
            Sfx.Play(Snd.Hero, 0.85f);

            // Layer 2-5: 按八组合体绝技定制 2×2 双 Pass 商业分镜
            switch (combo.Id)
            {
                case 0: // 少华龙蛇阵（史进+朱武）：双龙青金剑气横扫 + 返饼
                    DualBladeWave(arenaCenter + new Vector2(-2.2f, 0.4f), arenaCenter + new Vector2(2.6f, 0.4f), 3.6f, Pal.GoldBright, 0.44f);
                    DualBladeWave(arenaCenter + new Vector2(2.2f, -0.4f), arenaCenter + new Vector2(-2.6f, -0.4f), 3.6f, Pal.Hex("46C29E"), 0.44f);
                    BunFly(mid, 8);
                    for (int k = 0; k < 5; k++)
                    {
                        float delay = 0.06f * k;
                        var pt = arenaCenter + new Vector2(-2.2f + k * 1.1f, Mathf.Sin(k * 1.4f) * 1.1f);
                        After(delay, () => DualBurst("vfx_blade_burst", pt, 1.85f, Pal.GoldBright));
                    }
                    break;
                case 1: // 野猪林断风雪（鲁智深+林冲）：霜雪漩涡 + 6 道寒矛贯穿冰爆
                    Ring(posA, 6.8f, Pal.GoldBright, 0.6f, 61);
                    for (int k = 0; k < 6; k++)
                    {
                        float delay = 0.055f * k;
                        var from = posB + new Vector2(Rnd(-0.5f, 0.5f), Rnd(-0.3f, 0.3f));
                        var to = arenaCenter + new Vector2(-2.5f + k * 1.0f, Rnd(-1.3f, 1.3f));
                        After(delay, () => DualProjectile("vfx_frost_lance", from, to, 2.4f, 0.24f, Ice, () => DualBurst("vfx_frost_burst", to, 1.75f, Ice)));
                    }
                    break;
                case 2: // 血刃及时雨（武松+宋江）：十字血红巨型刀罡 + 宋江护盾回血 + 返 12 饼
                    Crescent(arenaCenter, new Vector2(1f, 0.65f), 4.6f, Pal.Red, Pal.GoldBright, false, 0.42f, 64);
                    Crescent(arenaCenter, new Vector2(-1f, 0.65f), 4.6f, Pal.Red, Pal.GoldBright, true, 0.42f, 64);
                    Ring(World(0, M.Player.Board.Goal.Center), 3.4f, Pal.Hex("4CC868"), 0.6f, 62);
                    BunFly(mid, 12);
                    After(0.12f, () => DualBurst("vfx_blade_burst", arenaCenter, 2.9f, Pal.Red));
                    break;
                case 3: // 五雷破天阵（吴用+公孙胜）：五道九天紫金手绘玄雷 + 横向电链
                {
                    var pts = new List<Vector2>(EnemiesWithin(0, new V2(Board.Cols * 0.5f, Board.Rows * 0.5f), 10f, 5));
                    if (pts.Count == 0) pts.Add(arenaCenter);
                    for (int i = 0; i < pts.Count; i++)
                    {
                        var tp = pts[i];
                        var prev = i > 0 ? pts[i - 1] : (Vector2?)null;
                        After(0.07f * i, () =>
                        {
                            DualThunderBolt(tp, 1.35f);
                            if (prev.HasValue) DualThunderArc(prev.Value, tp, 0.32f);
                        });
                    }
                    break;
                }
                case 4: // 霹雳铁斧狂岚（秦明+李逵）：全屏扩散熊熊烈火环 + 连环莲花焰爆 + 熔岩焦痕
                    Sfx.Play(Snd.UltFire, 0.9f);
                    DualFireRing(arenaCenter, 6.2f, 0.62f);
                    DualGroundResidue("vfx_fire_crack", arenaCenter, 4.2f, 1.15f);
                    for (int k = 0; k < 5; k++)
                    {
                        float a = k * 72f * Mathf.Deg2Rad;
                        var pt = arenaCenter + new Vector2(Mathf.Cos(a) * 1.9f, Mathf.Sin(a) * 1.15f);
                        After(0.06f * k, () => DualBurst("vfx_fire_burst", pt, 2.1f, FireCore));
                    }
                    break;
                case 5: // 神臂玉麟斩（花荣+卢俊义）：穿云冰矢齐射 + 强敌 2 道巨型霜雪贯心矛
                    Sfx.Play(Snd.Bow, 0.9f);
                    for (int k = 0; k < 7; k++)
                    {
                        var from = posA + new Vector2(0, Rnd(-0.35f, 0.35f));
                        var to = arenaCenter + new Vector2(-2.6f + k * 0.88f, Rnd(-1.4f, 1.4f));
                        After(0.045f * k, () => DualProjectile("vfx_frost_arrow", from, to, 1.85f, 0.22f, Ice, () => DualBurst("vfx_frost_burst", to, 1.45f, Ice)));
                    }
                    After(0.18f, () => DualProjectile("vfx_frost_lance", posB, arenaCenter + Vector2.up * 0.2f, 3.2f, 0.28f, Color.white, () => DualBurst("vfx_frost_burst", arenaCenter, 2.6f, Ice)));
                    break;
                case 6: // 青龙宝刀镇江山（关胜+杨志）：十字交叉巨型青龙刀罡扫过全阵 + 返 10 饼
                    DualBladeWave(arenaCenter + new Vector2(-3.2f, 0f), arenaCenter + new Vector2(3.2f, 0f), 4.2f, Pal.GoldBright, 0.46f);
                    After(0.09f, () => DualBladeWave(arenaCenter + new Vector2(0f, -2.0f), arenaCenter + new Vector2(0f, 2.2f), 3.8f, Pal.Red, 0.44f));
                    BunFly(mid, 10);
                    After(0.14f, () => DualBurst("vfx_blade_burst", arenaCenter, 2.7f, Pal.GoldBright));
                    break;
                default: // 7: 一丈神行奇袭（扈三娘+戴宗）：疾风双刃交叉斩 + 苍青狂风漩涡
                    Sfx.Play(Snd.UltWind, 0.85f);
                    for (int k = 0; k < 4; k++)
                    {
                        var pt = arenaCenter + new Vector2((k - 1.5f) * 1.4f, (k % 2 == 0 ? 0.5f : -0.5f));
                        After(0.06f * k, () =>
                        {
                            Crescent(pt, k % 2 == 0 ? Vector2.right : Vector2.left, 2.8f, Pal.Hex("B88CFF"), Pal.GoldBright, k % 2 == 1, 0.34f, 64);
                            DualBurst("vfx_thunder_burst", pt, 1.65f, Pal.Hex("B88CFF"));
                        });
                    }
                    break;
            }

            FloatText(arenaCenter + Vector2.up * 0.6f, $"合体 · {combo.Name}！", Pal.GoldBright, 0.44f, 1.5f);
            WallNotice($"合体绝技【{combo.Name}】威震全场！", 2.8f);
        }

        // ─────────────────────────── v1.3.6 双 Pass 商业级特效原语与四大流派质变演绎 ───────────────────────────

        void DualBurst(string img, Vector2 pos, float size, Color glow, int order = 60, float life = 0.38f)
        {
            NewDualFx(img, Color.white, glow, pos, Vector2.one * size, order, life, (f, k) =>
            {
                float s = size * Mathf.Lerp(0.32f, 1.18f, Tween.OutCubic(Mathf.Min(1f, k * 2.5f)));
                f.Go.transform.localScale = Vector3.one * s;
                f.Sr.color = Color.white.A(k < 0.38f ? 1f : 1f - (k - 0.38f) / 0.62f);
            }, 1.24f, 0.48f);
        }

        void DualProjectile(string img, Vector2 from, Vector2 to, float size, float flight, Color glow, Action onHit = null, int order = 58)
        {
            var d = to - from;
            var n = d.sqrMagnitude > 1e-4f ? d.normalized : Vector2.right;
            float rot = Ang(n);
            var fx = NewDualFx(img, Color.white, glow, from, Vector2.one * size, order, flight, (f, k) =>
            {
                float e = Tween.OutCubic(k);
                f.Go.transform.localPosition = Vector2.Lerp(from, to, e);
                f.Go.transform.localRotation = Quaternion.Euler(0, 0, rot);
                f.Go.transform.localScale = Vector3.one * size * Mathf.Lerp(0.82f, 1.08f, e);
                f.Sr.color = Color.white.A(k < 0.78f ? 1f : (1f - k) / 0.22f);
                if (k >= 1f && f.F == 0f)
                {
                    f.F = 1f;
                    onHit?.Invoke();
                }
            }, 1.24f, 0.46f);
            fx.Go.transform.localRotation = Quaternion.Euler(0, 0, rot);
        }

        void DualBladeWave(Vector2 from, Vector2 to, float size, Color glow, float life = 0.38f)
        {
            var d = to - from;
            var n = d.sqrMagnitude > 1e-4f ? d.normalized : Vector2.right;
            float rot = Ang(n);
            var fx = NewDualFx("vfx_blade_wave", Color.white, glow, from, Vector2.one * size, 62, life, (f, k) =>
            {
                float e = Tween.OutCubic(k);
                f.Go.transform.localPosition = Vector2.Lerp(from, to, e);
                f.Go.transform.localRotation = Quaternion.Euler(0, 0, rot);
                float s = size * Mathf.Lerp(0.55f, 1.22f, e);
                f.Go.transform.localScale = Vector3.one * s;
                f.Sr.color = Color.white.A(k < 0.55f ? 1f : 1f - (k - 0.55f) / 0.45f);
            }, 1.24f, 0.50f);
            fx.Go.transform.localRotation = Quaternion.Euler(0, 0, rot);
        }

        void DualThunderBolt(Vector2 at, float scale = 1f)
        {
            float h = 3.2f * scale;
            var center = at + Vector2.up * (h * 0.42f);
            NewDualFx("vfx_thunder_bolt", Color.white, Pal.Hex("B88CFF"), center, new Vector2(h * 0.72f, h), 63, 0.34f, (f, k) =>
            {
                float sx = h * 0.72f * (k < 0.25f ? Mathf.Lerp(1.35f, 1.0f, k / 0.25f) : Mathf.Lerp(1.0f, 0.55f, (k - 0.25f) / 0.75f));
                f.Go.transform.localScale = new Vector3(sx, h, 1f);
                f.Sr.color = Color.white.A(k < 0.4f ? 1f : 1f - (k - 0.4f) / 0.6f);
            }, 1.22f, 0.52f);
            DualBurst("vfx_thunder_burst", at, 1.65f * scale, Pal.Hex("B88CFF"), 64, 0.36f);
            Kick(at, Vector2.down, 0.22f * scale);
        }

        void DualThunderArc(Vector2 from, Vector2 to, float life = 0.28f)
        {
            var d = to - from;
            float dist = Mathf.Max(0.45f, d.magnitude);
            float rot = Ang(d);
            var mid = (from + to) * 0.5f;
            var fx = NewDualFx("vfx_thunder_arc", Color.white, Pal.Hex("A888FF"), mid, new Vector2(dist * 1.15f, Mathf.Clamp(dist * 0.48f, 0.6f, 1.35f)), 63, life, (f, k) =>
            {
                f.Sr.color = Color.white.A(k < 0.35f ? 1f : 1f - (k - 0.35f) / 0.65f);
            }, 1.20f, 0.50f);
            fx.Go.transform.localRotation = Quaternion.Euler(0, 0, rot);
        }

        void DualFireRing(Vector2 center, float diameter, float life = 0.48f)
        {
            NewDualFx("vfx_fire_ring", Color.white, FireCore, center, Vector2.one * diameter * 0.35f, 59, life, (f, k) =>
            {
                float e = Tween.OutCubic(k);
                float s = diameter * Mathf.Lerp(0.28f, 1.08f, e);
                f.Go.transform.localScale = new Vector3(s, s * 0.74f, 1f);
                f.Sr.color = Color.white.A(k < 0.42f ? 1f : 1f - (k - 0.42f) / 0.58f);
            }, 1.18f, 0.48f);
        }

        void DualGroundResidue(string img, Vector2 pos, float size, float life = 0.95f)
        {
            NewSpriteFx(Art.Img(img), Color.white.A(0.82f), pos, new Vector2(size, size * 0.74f), 31, life, (f, k) =>
            {
                f.Sr.color = Color.white.A(0.82f * (k < 0.55f ? 1f : 1f - (k - 0.55f) / 0.45f));
            });
        }

        /// <summary>v1.3.6 四大肉鸽流派 1/2/3 层肉眼质变特效演绎（玄雷链 / 醉火环 / 穿云冰矢 / 霸道刀罡）。</summary>
        void PlayBuildProcFx(SimEvent ev)
        {
            bool mine = ev.Side == 0;
            if (!mine && HeavyFxLoad) return;
            var path = (BuildPath)ev.A;
            int tier = Mathf.Clamp(ev.B, 1, 3);
            var from = World(ev.Side, ev.P);
            var to = World(ev.Side, ev.Q);

            switch (path)
            {
                case BuildPath.Thunder:
                {
                    if (mine) Sfx.Play(Snd.UltThunder, tier >= 3 ? 0.55f : 0.32f, tier >= 3 ? 1.05f : 1.2f);
                    DualThunderBolt(to, tier == 1 ? 0.78f : tier == 2 ? 0.98f : 1.24f);
                    if (tier >= 2)
                    {
                        var chain = new List<Vector2>(EnemiesWithin(ev.Side, ev.Q, 4.5f, tier >= 3 ? 5 : 3));
                        var prev = to;
                        for (int i = 0; i < chain.Count; i++)
                        {
                            if ((chain[i] - prev).sqrMagnitude < 0.08f) continue;
                            var a = prev;
                            var b = chain[i];
                            After(0.04f * i, () =>
                            {
                                DualThunderArc(a, b, 0.28f);
                                DualBurst("vfx_thunder_burst", b, tier >= 3 ? 1.35f : 1.0f, Pal.Hex("B88CFF"), 62, 0.30f);
                            });
                            prev = b;
                        }
                    }
                    if (tier >= 3)
                    {
                        // 3层天罡质变：脚下八卦雷阵法印展开
                        NewDualFx("vfx_thunder_seal", Color.white.A(0.85f), Pal.Hex("B88CFF"), to, Vector2.one * 2.4f, 41, 0.65f, (f, k) =>
                        {
                            float s = Mathf.Lerp(0.85f, 2.55f, Tween.OutCubic(k));
                            f.Go.transform.localScale = new Vector3(s, s * 0.66f, 1f);
                            f.Go.transform.localRotation = Quaternion.Euler(0, 0, k * 90f);
                            f.Sr.color = Color.white.A(0.85f * (k < 0.4f ? 1f : 1f - (k - 0.4f) / 0.6f));
                        }, 1.20f, 0.42f);
                        if (mine) _shake = Mathf.Max(_shake, 0.55f);
                    }
                    break;
                }
                case BuildPath.Blaze:
                {
                    if (mine) Sfx.Play(Snd.FireHit, tier >= 3 ? 0.52f : 0.30f, tier >= 3 ? 0.92f : 1.1f);
                    float r = Mathf.Max(1.0f, ev.Val);
                    if (tier == 1)
                    {
                        DualProjectile("vfx_fire_orb", from, to, 1.15f, 0.22f, FireCore, () => DualBurst("vfx_fire_burst", to, 1.35f, FireCore));
                    }
                    else if (tier == 2)
                    {
                        DualBurst("vfx_fire_burst", to, 1.85f, FireCore);
                        DualFireRing(to, r * 2.0f, 0.38f);
                    }
                    else
                    {
                        // 3层【烈火焚营】：全屏扩散熊熊火环 + 炽焰莲花爆 + 熔岩地裂焦痕
                        DualFireRing(to, r * 2.35f, 0.50f);
                        DualBurst("vfx_fire_burst", to, 2.45f, FireCore, 63, 0.44f);
                        DualGroundResidue("vfx_fire_crack", to, r * 1.35f, 0.90f);
                        if (mine) _shake = Mathf.Max(_shake, 0.50f);
                    }
                    break;
                }
                case BuildPath.Volley:
                {
                    if (mine) Sfx.Play(Snd.Bow, tier >= 3 ? 0.45f : 0.28f, 1.15f);
                    var dir = to - from;
                    var n = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector2.right;
                    var perp = new Vector2(-n.y, n.x);
                    int arrows = tier >= 3 ? 3 : 1;
                    for (int i = 0; i < arrows; i++)
                    {
                        float spread = arrows == 1 ? 0f : (i - 1) * 0.72f;
                        var end = to + perp * spread + n * (tier >= 2 ? 0.9f : 0.2f);
                        string spr = (tier >= 3 && i == 1) ? "vfx_frost_lance" : "vfx_frost_arrow";
                        float sz = (tier >= 3 && i == 1) ? 2.15f : (tier >= 2 ? 1.65f : 1.35f);
                        DualProjectile(spr, from, end, sz, 0.24f, Ice, () => DualBurst("vfx_frost_burst", end, tier >= 2 ? 1.45f : 1.0f, Ice));
                    }
                    if (tier >= 3)
                    {
                        NewDualFx("vfx_frost_vortex", Color.white.A(0.84f), Ice, to, Vector2.one * 2.2f, 43, 0.52f, (f, k) =>
                        {
                            float s = Mathf.Lerp(0.8f, 2.35f, Tween.OutCubic(k));
                            f.Go.transform.localScale = new Vector3(s, s * 0.72f, 1f);
                            f.Go.transform.localRotation = Quaternion.Euler(0, 0, -k * 160f);
                            f.Sr.color = Color.white.A(0.84f * (k < 0.45f ? 1f : 1f - (k - 0.45f) / 0.55f));
                        }, 1.20f, 0.42f);
                    }
                    break;
                }
                case BuildPath.Blade:
                {
                    if (mine) Sfx.Play(Snd.Dao, tier >= 3 ? 0.55f : 0.34f, tier >= 3 ? 0.88f : 1.08f);
                    var dir = to - from;
                    var n = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector2.right;
                    if (tier == 1)
                    {
                        Crescent(to, n, 1.85f, Pal.GoldBright, Pal.Red, false, 0.28f, 59);
                    }
                    else if (tier == 2)
                    {
                        DualBladeWave(from + n * 0.2f, to + n * 0.7f, 2.35f, Pal.GoldBright, 0.34f);
                        DualBurst("vfx_blade_burst", to, 1.65f, Pal.GoldBright);
                    }
                    else
                    {
                        // 3层【十步刀罡】：十字交叉双弧巨型金红剑气扫阵
                        DualBladeWave(from, to + n * 1.1f, 3.15f, Pal.GoldBright, 0.40f);
                        var cross = new Vector2(-n.y, n.x);
                        After(0.06f, () => DualBladeWave(to - cross * 1.4f, to + cross * 1.4f, 2.75f, Pal.Red, 0.36f));
                        DualBurst("vfx_blade_burst", to, 2.25f, Pal.GoldBright, 63, 0.40f);
                        if (mine) _shake = Mathf.Max(_shake, 0.52f);
                    }
                    break;
                }
            }
        }
    }
}
