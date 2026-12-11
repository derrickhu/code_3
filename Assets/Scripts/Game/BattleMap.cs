using System.Collections.Generic;
using Rescue.Sim;
using UnityEngine;

namespace Rescue
{
    /// <summary>棋盘环境：草丛花石点缀、路边卵石、水面涟漪荷叶、出兵口战旗、飘落花瓣和云影。</summary>
    public sealed partial class BattleView
    {
        sealed class Sway
        {
            public Transform T;
            public float Phase, Amp, Speed;
            public Vector3 BaseScale;
            public bool Stretch;
        }

        sealed class Drifter
        {
            public SpriteRenderer Sr;
            public Vector2 Pos, Vel;
            public float Spin, Phase, Size;
        }

        readonly List<Sway> _sways = new List<Sway>();
        readonly List<Drifter> _drifters = new List<Drifter>();
        readonly List<Drifter> _clouds = new List<Drifter>();

        static uint CellHash(int side, int c, int r, int salt)
        {
            uint h = (uint)(side * 7919 + c * 104729 + r * 1299709 + salt * 15485863);
            h ^= h >> 13;
            h *= 0x5bd1e995;
            h ^= h >> 15;
            return h;
        }

        static float Hash01(int side, int c, int r, int salt) => (CellHash(side, c, r, salt) & 0xffff) / 65535f;

        void AddSway(Transform t, float amp, float speed, bool stretch = false)
        {
            _sways.Add(new Sway { T = t, Phase = Random.Range(0f, 6.28f), Amp = amp, Speed = speed, BaseScale = t.localScale, Stretch = stretch });
        }

        /// <summary>按格子类型撒点缀；用格子坐标做种子，每局同一张图摆放一致。v1.2.8 压低草地高频杂讯，让前景角色更跳出。</summary>
        void Decorate(Transform t, int side, Cell kind, int c, int r)
        {
            switch (kind)
            {
                case Cell.Grass:
                case Cell.Marsh:
                {
                    float roll = Hash01(side, c, r, 1);
                    var corner = new Vector2(Hash01(side, c, r, 2) < 0.5f ? -0.3f : 0.3f, Hash01(side, c, r, 3) < 0.5f ? -0.3f : 0.28f);
                    if (roll < 0.22f)
                    {
                        var g = Gfx.Sprite(t, Art.Img("map_grass"), Pal.Hex("DDECE2"), corner, Vector2.one * (0.28f + Hash01(side, c, r, 4) * 0.1f), 9, "tuft");
                        AddSway(g.transform, 5f, 1.5f);
                    }
                    else if (roll < 0.30f)
                    {
                        var f = Gfx.Sprite(t, Art.Img("map_flowers"), Color.white.A(0.92f), corner, Vector2.one * 0.30f, 9, "flower");
                        AddSway(f.transform, 4f, 1.3f);
                    }
                    else if (roll < 0.35f)
                        Gfx.Sprite(t, Art.Img("map_pebbles"), Pal.Hex("D8DED8"), corner, Vector2.one * 0.24f, 9, "pebble");
                    else if (roll < 0.38f)
                        Gfx.Sprite(t, Art.Img("map_stump"), Pal.Hex("E6DDD0"), corner, Vector2.one * 0.34f, 9, "stump");
                    if (kind == Cell.Marsh && Hash01(side, c, r, 5) < 0.52f)
                    {
                        var reed = Gfx.Sprite(t, Art.Img("map_reeds"), Pal.Hex("D2E6DC"), -corner * 0.9f, Vector2.one * 0.40f, 9, "reed");
                        AddSway(reed.transform, 6f, 1.2f);
                    }
                    break;
                }
                case Cell.Water:
                    if (Hash01(side, c, r, 6) < 0.42f)
                    {
                        var p = new Vector2(Hash01(side, c, r, 7) - 0.5f, Hash01(side, c, r, 8) - 0.5f) * 0.48f;
                        var lotus = Gfx.Sprite(t, Art.Img("map_lotus"), Color.white, p, Vector2.one * 0.34f, 10, "lotus");
                        AddSway(lotus.transform, 4f, 0.8f);
                    }
                    break;
                case Cell.Rock:
                    Gfx.Sprite(t, Art.Img("map_boulder"), Color.white, new Vector2(0, 0.04f), Vector2.one * 0.86f, 10, "boulder");
                    break;
            }
        }

        /// <summary>v1.2.8 立体石坎路沿（替代旧版灰圆点串）：外侧冷青赛璐璐投影 + 中层暖砂石沿 + 内侧细亮棱，干净利落。</summary>
        void PathCurb(Transform t, Vector2 delta)
        {
            bool vertical = Mathf.Abs(delta.x) > 0.01f;
            float rot = vertical ? 90f : 0f;
            // 草地侧冷青接地投影（微偏外侧，拉开官道立体层差）
            var sh = Gfx.Sprite(t, Art.White, Pal.Hex("243B34").A(0.32f), delta * 1.03f, new Vector2(1.04f, 0.11f), 9);
            sh.transform.localRotation = Quaternion.Euler(0, 0, rot);
            // 暖砂岩路沿石坎
            var curb = Gfx.Sprite(t, Art.White, Pal.Hex("A68B64").A(0.92f), delta * 0.95f, new Vector2(1.02f, 0.075f), 10);
            curb.transform.localRotation = Quaternion.Euler(0, 0, rot);
            // 路沿内侧浅玉高光棱
            var hi = Gfx.Sprite(t, Art.White, Pal.Hex("F2E7CF").A(0.62f), delta * 0.89f, new Vector2(1.0f, 0.032f), 10);
            hi.transform.localRotation = Quaternion.Euler(0, 0, rot);
        }

        /// <summary>出兵口：草丛后插一面迎风飘的官军战旗。</summary>
        void BuildSpawn(Transform parent, Vector2 sp)
        {
            var pole = new GameObject("banner").transform;
            pole.SetParent(parent, false);
            pole.localPosition = sp + new Vector2(0.28f, 0.42f);
            var flag = Gfx.Sprite(pole, Art.Img("map_banner"), Color.white, new Vector2(0.18f, 0f), Vector2.one * 0.62f, 12);
            Gfx.Text(flag.transform, "官", Fonts.Brush, 0.46f, Pal.Paper, new Vector2(0.1f, 0.06f), 13);
            AddSway(flag.transform, 5f, 3.2f, true);
            Gfx.Sprite(parent, Art.Img("bush"), Color.white, sp + new Vector2(0, 0.05f), Vector2.one * 1.2f, 13, "spawn");
        }

        /// <summary>城墙上插几面旗，两端摆木桶栅栏。</summary>
        void DecorateWall(float wallY, float wallH)
        {
            float h = Mathf.Min(0.62f, wallH * 0.85f);
            for (int i = 0; i < 2; i++)
            {
                var flag = Gfx.Sprite(_frameRoot, Art.Img("map_banner"), Color.white, new Vector2(i == 0 ? -2.75f : 2.75f, wallY + 0.02f), Vector2.one * h, 11, "wallflag");
                AddSway(flag.transform, 5f, 2.6f, true);
            }
            Gfx.Sprite(_frameRoot, Art.Img("map_barrel"), Color.white, new Vector2(Left + 0.32f, wallY + 0.02f), Vector2.one * 0.42f, 11);
            Gfx.Sprite(_frameRoot, Art.Img("map_fence"), Color.white, new Vector2(-Left - 0.42f, wallY + 0.02f), Vector2.one * 0.55f, 11);
        }

        void BuildAmbient()
        {
            for (int i = 0; i < 9; i++)
            {
                var d = new Drifter { Size = Random.Range(0.13f, 0.2f) };
                d.Sr = Gfx.Sprite(_root, Art.Img(i % 3 == 0 ? "map_leaf" : "map_petal"), Color.white.A(0.9f), Vector2.zero, Vector2.one * d.Size, 38, "drift");
                Respawn(d, true);
                _drifters.Add(d);
            }
            for (int i = 0; i < 2; i++)
            {
                var d = new Drifter { Size = Random.Range(3.5f, 5f) };
                d.Sr = Gfx.Sprite(_root, Art.SoftDot, new Color(0.1f, 0.12f, 0.1f, 0.09f), Vector2.zero, new Vector2(d.Size * 1.6f, d.Size), 12, "cloud");
                d.Pos = new Vector2(Random.Range(-6f, 6f), MyBottom + 2f + i * 6f);
                d.Vel = new Vector2(Random.Range(0.18f, 0.3f), 0);
                _clouds.Add(d);
            }
        }

        void Respawn(Drifter d, bool anywhere)
        {
            float top = OppBottom + Board.Rows;
            d.Pos = anywhere
                ? new Vector2(Random.Range(Left, -Left), Random.Range(MyBottom, top))
                : new Vector2(Random.Range(Left - 1f, -Left - 2f), top + Random.Range(0.2f, 1.2f));
            d.Vel = new Vector2(Random.Range(0.25f, 0.55f), -Random.Range(0.35f, 0.6f));
            d.Spin = Random.Range(-90f, 90f);
            d.Phase = Random.Range(0f, 6.28f);
        }

        void TickMap(float dt)
        {
            float time = Time.time;
            for (int i = _sways.Count - 1; i >= 0; i--)
            {
                var s = _sways[i];
                if (s.T == null) { _sways.RemoveAt(i); continue; }
                float w = Mathf.Sin(time * s.Speed + s.Phase);
                if (s.Stretch)
                {
                    s.T.localScale = new Vector3(s.BaseScale.x * (1f + w * 0.07f), s.BaseScale.y * (1f - w * 0.03f), 1);
                    s.T.localRotation = Quaternion.Euler(0, 0, w * s.Amp * 0.4f);
                }
                else s.T.localRotation = Quaternion.Euler(0, 0, w * s.Amp);
            }
            if (Paused) return;
            float bottom = MyBottom - 0.5f;
            foreach (var d in _drifters)
            {
                d.Pos += (d.Vel + new Vector2(Mathf.Sin(time * 1.3f + d.Phase) * 0.3f, 0)) * dt;
                if (d.Pos.y < bottom || d.Pos.x > -Left + 0.8f) Respawn(d, false);
                var t = d.Sr.transform;
                t.localPosition = d.Pos;
                t.localRotation = Quaternion.Euler(0, 0, time * d.Spin + d.Phase * 57f);
                float flip = Mathf.Sin(time * 2.2f + d.Phase);
                t.localScale = new Vector3(d.Size * (0.35f + 0.65f * Mathf.Abs(flip)), d.Size, 1);
            }
            foreach (var d in _clouds)
            {
                d.Pos += d.Vel * dt;
                if (d.Pos.x > 9f) d.Pos.x = -9f;
                d.Sr.transform.localPosition = d.Pos;
            }
        }
    }
}
