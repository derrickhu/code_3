using System.Collections.Generic;
using Rescue.Sim;
using UnityEngine;

namespace Rescue
{
    /// <summary>
    /// 丝滑拖拽与「棋子 ↔ 目标石板」世界空间强绑定引导模块：
    /// 1. 引导态同步高亮源棋子（脉动金环）+ 目标石板（鎏金虚线框+落点标签）+ 弧形流动金光轨迹，
    ///    玩家按住拖拽时落点高亮依然常亮并随距离靠近加速脉冲，真正把「人」与「位置」连为一体；
    /// 2. 动态柔抬 DragLift + 0.09 瞬响应起拖 + 52/s 贴手跟帧 + 智能磁吸落点（边缘/草边不误弹回）；
    /// 3. 引导态轻点备战区棋子一键飞入目标格，普通对局双击备战区棋子一键最优上阵。
    /// </summary>
    public sealed partial class BattleView
    {
        // 世界空间引导高亮（源棋子光环 + 目标石板框/标签 + 弧形流光点）
        bool _guideActive;
        bool _guideIsDrag;
        bool _guideAllowSingleTap;
        Vector2 _guideFrom;
        Vector2 _guideTo;
        int _guideTargetC = -1;
        int _guideTargetR = -1;
        string _guideLabel = "";

        SpriteRenderer _guideFromGlow, _guideFromRing;
        SpriteRenderer _guideToGlow, _guideToTile, _guideToFill, _guideToPill;
        TextMesh _guideToText;
        readonly List<SpriteRenderer> _guideDots = new List<SpriteRenderer>();

        // 丝滑拖拽动态抬升 & 双击快速上阵
        float _dragTime;
        int _lastTapPieceId = -1;
        float _lastTapAt = -99f;
        bool _tapDeployHintShown;

        float CurrentDragLift => Mathf.Lerp(0.06f, 0.46f, Tween.OutCubic(Mathf.Clamp01(_dragTime / 0.085f)));

        Vector2 SmoothDragAim(Vector2 finger) => finger + new Vector2(0f, CurrentDragLift);

        public void SetTutorialGuide(bool active, Vector2 fromWorld, Vector2 toWorld, bool isDrag, string targetLabel, bool allowSingleTapDeploy)
        {
            _guideActive = active;
            _guideIsDrag = isDrag;
            _guideAllowSingleTap = active && allowSingleTapDeploy;
            _guideFrom = fromWorld;
            _guideTo = toWorld;
            _guideLabel = targetLabel ?? "";
            if (active && isDrag && TryMyCell(toWorld, out int tc, out int tr))
            {
                _guideTargetC = tc;
                _guideTargetR = tr;
            }
            else
            {
                _guideTargetC = _guideTargetR = -1;
            }
            if (!active) HideTutorialGuideVisuals();
        }

        public void ClearTutorialGuide()
        {
            _guideActive = false;
            _guideIsDrag = false;
            _guideAllowSingleTap = false;
            _guideTargetC = _guideTargetR = -1;
            _guideLabel = "";
            HideTutorialGuideVisuals();
        }

        void EnsureGuideVisuals()
        {
            if (_guideFromRing != null || _root == null) return;
            _guideFromGlow = Gfx.Sprite(_root, Art.SoftDot, Pal.GoldBright.A(0f), Vector2.zero, Vector2.one * 1.45f, 44, "guideFromGlow");
            _guideFromRing = Gfx.Sprite(_root, Art.Ring, Pal.GoldBright.A(0f), Vector2.zero, Vector2.one * 1.15f, 68, "guideFromRing");

            _guideToGlow = Gfx.Sprite(_root, Art.SoftDot, Pal.GoldBright.A(0f), Vector2.zero, Vector2.one * 1.55f, 12, "guideToGlow");
            _guideToFill = Gfx.Sprite(_root, Art.White, Pal.GoldBright.A(0f), Vector2.zero, Vector2.one * 0.94f, 13, "guideToFill");
            _guideToTile = Gfx.Sprite(_root, Art.Dashed, Pal.GoldBright.A(0f), Vector2.zero, Vector2.one * 1.04f, 71, "guideToTile");
            _guideToPill = Gfx.Sprite(_root, Art.Rounded, Pal.Hex("23150C").A(0f), Vector2.zero, new Vector2(1.75f, 0.42f), 74, "guideToPill");
            _guideToPill.drawMode = SpriteDrawMode.Sliced;
            _guideToPill.transform.localScale = Vector3.one;
            _guideToText = Gfx.Text(_root, "", Fonts.Kai, 0.24f, Pal.Hex("FFF2B2"), Vector2.zero, 75);
        }

        void HideTutorialGuideVisuals()
        {
            if (_guideFromGlow != null) _guideFromGlow.enabled = false;
            if (_guideFromRing != null) _guideFromRing.enabled = false;
            if (_guideToGlow != null) _guideToGlow.enabled = false;
            if (_guideToFill != null) _guideToFill.enabled = false;
            if (_guideToTile != null) _guideToTile.enabled = false;
            if (_guideToPill != null) _guideToPill.enabled = false;
            if (_guideToText != null) _guideToText.text = "";
            for (int i = 0; i < _guideDots.Count; i++)
                if (_guideDots[i] != null) _guideDots[i].enabled = false;
        }

        void TickTutorialGuide(float dt)
        {
            if (!_guideActive || Paused || M == null || M.Over)
            {
                HideTutorialGuideVisuals();
                return;
            }
            EnsureGuideVisuals();
            if (_guideFromRing == null) return;

            float t = Time.unscaledTime;
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 7.2f);
            bool draggingNow = _drag != null && _dragMoved;

            // 1. 源棋子 / 目标按钮高亮：未开始拖动时紧紧锁住“要动的人”
            bool showFrom = !draggingNow;
            _guideFromGlow.enabled = showFrom;
            _guideFromRing.enabled = showFrom;
            if (showFrom)
            {
                _guideFromGlow.transform.localPosition = _guideFrom;
                _guideFromGlow.transform.localScale = Vector3.one * Mathf.Lerp(1.25f, 1.62f, pulse);
                _guideFromGlow.color = Pal.GoldBright.A(Mathf.Lerp(0.28f, 0.62f, pulse));

                float ringPhase = Mathf.Repeat(t * 1.15f, 1f);
                _guideFromRing.transform.localPosition = _guideFrom;
                _guideFromRing.transform.localScale = Vector3.one * Mathf.Lerp(0.88f, 1.38f, Tween.OutCubic(ringPhase));
                _guideFromRing.color = Pal.Hex("FFF4AE").A((1f - ringPhase) * 0.92f);
            }

            if (!_guideIsDrag)
            {
                _guideToGlow.enabled = false;
                _guideToFill.enabled = false;
                _guideToTile.enabled = false;
                _guideToPill.enabled = false;
                _guideToText.text = "";
                for (int i = 0; i < _guideDots.Count; i++) _guideDots[i].enabled = false;
                return;
            }

            // 2. 目标石板高亮：即使已经抓起棋子也常亮，靠近目标格时脉冲放大给足落点确认感
            float nearBoost = 0f;
            if (draggingNow)
            {
                float dist = ((Vector2)_drag.Root.localPosition - _guideTo).magnitude;
                nearBoost = Mathf.Clamp01(1f - dist / 2.2f);
            }
            float tilePulse = 0.5f + 0.5f * Mathf.Sin(t * (draggingNow ? 10.5f : 6.8f));

            _guideToGlow.enabled = true;
            _guideToGlow.transform.localPosition = _guideTo;
            _guideToGlow.transform.localScale = Vector3.one * Mathf.Lerp(1.38f, 1.78f + nearBoost * 0.25f, tilePulse);
            _guideToGlow.color = Pal.GoldBright.A(Mathf.Lerp(0.32f, 0.68f, tilePulse) + nearBoost * 0.22f);

            _guideToFill.enabled = true;
            _guideToFill.transform.localPosition = _guideTo;
            _guideToFill.color = Pal.GoldBright.A(Mathf.Lerp(0.18f, 0.36f, tilePulse) + nearBoost * 0.22f);

            _guideToTile.enabled = true;
            _guideToTile.transform.localPosition = _guideTo;
            _guideToTile.transform.localScale = Vector3.one * (Mathf.Lerp(0.96f, 1.08f, tilePulse) + nearBoost * 0.06f);
            _guideToTile.color = Color.Lerp(Pal.GoldBright, Pal.Hex("FFF7C2"), tilePulse).A(0.95f);

            bool hasLbl = !string.IsNullOrEmpty(_guideLabel);
            _guideToPill.enabled = hasLbl;
            if (hasLbl)
            {
                float lblY = _guideTo.y + (_guideTargetR >= Board.Rows - 1 ? -0.68f : 0.72f);
                var pillPos = new Vector2(Mathf.Clamp(_guideTo.x, -3.05f, 3.05f), lblY);
                float w = Mathf.Max(1.55f, _guideLabel.Length * 0.28f + 0.42f);
                _guideToPill.transform.localPosition = pillPos;
                _guideToPill.size = new Vector2(w, 0.42f);
                _guideToPill.color = Pal.Hex("24140B").A(0.90f);
                _guideToText.transform.localPosition = pillPos + new Vector2(0f, 0.01f);
                if (_guideToText.text != _guideLabel) _guideToText.text = _guideLabel;
                _guideToText.color = Color.Lerp(Pal.Hex("FFE699"), Color.white, tilePulse * 0.35f);
            }
            else
            {
                if (!string.IsNullOrEmpty(_guideToText.text)) _guideToText.text = "";
            }

            // 3. 弧形流动金光轨迹：把「源棋子/手中棋子」和「目标石板」直接连起来
            var start = draggingNow ? (Vector2)_drag.Root.localPosition : _guideFrom;
            var end = _guideTo;
            var delta = end - start;
            float len = delta.magnitude;
            if (len < 0.38f)
            {
                for (int i = 0; i < _guideDots.Count; i++) _guideDots[i].enabled = false;
                return;
            }
            var dir = delta / len;
            var perp = new Vector2(-dir.y, dir.x);
            float bend = Mathf.Clamp(len * 0.14f, 0.18f, 0.52f) * (start.x <= end.x ? 1f : -1f);
            var ctrl = (start + end) * 0.5f + perp * bend;

            const int dotCount = 8;
            while (_guideDots.Count < dotCount)
                _guideDots.Add(Gfx.Sprite(_root, Art.Circle, Pal.GoldBright, Vector2.zero, Vector2.one * 0.14f, 72, "guideTrailDot"));

            float flow = Mathf.Repeat(t * 0.95f, 1f);
            for (int i = 0; i < _guideDots.Count; i++)
            {
                var dot = _guideDots[i];
                if (i >= dotCount) { dot.enabled = false; continue; }
                dot.enabled = true;
                float u = Mathf.Repeat((i / (float)dotCount) + flow, 1f);
                float inv = 1f - u;
                Vector2 pos = inv * inv * start + 2f * inv * u * ctrl + u * u * end;
                float env = Mathf.Sin(u * Mathf.PI);
                float sc = Mathf.Lerp(0.08f, 0.19f, env) * (0.85f + 0.35f * u);
                dot.transform.localPosition = pos;
                dot.transform.localScale = Vector3.one * sc;
                dot.color = Color.Lerp(Pal.GoldBright, Pal.Hex("FFF9D6"), u).A(0.95f * env);
            }
        }

        bool CanDropOnCell(Piece piece, int c, int r)
        {
            var p = M.Player;
            var b = p.Board;
            if (!Board.InBounds(c, r)) return false;
            if (piece.Type == PieceType.Shovel) return b.Diggable(c, r);
            if (!b.Placeable(c, r)) return false;
            var t = b.Pieces[c, r];
            if (t == null) return true;
            if (ReferenceEquals(t, piece)) return false;
            if (p.CanInfuseHero(piece, c, r)) return true;
            if (Side.CanMerge(piece, t)) return true;
            if (_drag != null && _drag.Hero != null && _dragCamp < 0)
                return p.CanMoveHero(_drag.Hero, c - _dragCell.c, r - _dragCell.r);
            // 普通换位（场上或山寨与非英雄小兵互换）
            if (p.HeroAt(c, r) == null && piece.Type != PieceType.Stove) return true;
            return false;
        }

        int DropPriority(Piece piece, int c, int r, Dictionary<CellPos, string> nameTargets)
        {
            var p = M.Player;
            var b = p.Board;
            if (_guideActive && _guideIsDrag && c == _guideTargetC && r == _guideTargetR) return 500;
            if (nameTargets != null && nameTargets.ContainsKey(new CellPos(c, r))) return 400;
            if (p.CanInfuseHero(piece, c, r)) return 350;
            if (Side.CanMerge(piece, b.Pieces[c, r])) return 300;
            if (piece.Type == PieceType.Shovel && b.Diggable(c, r)) return 260;
            if (b.Pieces[c, r] == null) return 200;
            return 100;
        }

        /// <summary>
        /// 智能磁吸落点解析：
        /// 1) 精确命中合法格直接落该格；
        /// 2) 引导态距离目标石板 ≤1.45 格自动精准吸附，杜绝新手拖歪弹回；
        /// 3) 常规战斗在合法格边缘 ≤0.78 格内自动吸附最近最高价值合法格（拼将 > 升星 > 合成 > 空位）。
        /// </summary>
        bool ResolveDropCell(Piece piece, Vector2 rawAim, out int bestC, out int bestR, out bool snapped)
        {
            bestC = bestR = -1;
            snapped = false;
            if (piece == null || M == null) return false;

            var nameTargets = piece.Type == PieceType.HeroChar ? NameTargets(piece.Char) : null;

            // 1) 引导态优先磁吸到目标石板（半径 1.45 格，手抖也能 100% 稳稳拼成好汉）
            if (_guideActive && _guideIsDrag && _guideTargetC >= 0 && CanDropOnCell(piece, _guideTargetC, _guideTargetR))
            {
                var gc = CellWorld(0, _guideTargetC, _guideTargetR);
                if ((rawAim - gc).magnitude <= 1.45f)
                {
                    bestC = _guideTargetC;
                    bestR = _guideTargetR;
                    snapped = !(TryMyCell(rawAim, out int ec, out int er) && ec == bestC && er == bestR);
                    return true;
                }
            }

            // 2) 精确落在合法格上
            if (TryMyCell(rawAim, out int exactC, out int exactR) && CanDropOnCell(piece, exactC, exactR))
            {
                bestC = exactC;
                bestR = exactR;
                return true;
            }

            // 3) 边缘磁吸：离最近合法格 ≤ 0.78 格时自动吸附
            const float maxRadius = 0.78f;
            float bestScore = float.NegativeInfinity;
            for (int c = 0; c < Board.Cols; c++)
                for (int r = 0; r < Board.Rows; r++)
                {
                    if (!CanDropOnCell(piece, c, r)) continue;
                    float dist = (rawAim - CellWorld(0, c, r)).magnitude;
                    if (dist > maxRadius) continue;
                    float score = DropPriority(piece, c, r, nameTargets) - dist * 160f;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestC = c;
                        bestR = r;
                    }
                }
            if (bestC >= 0)
            {
                snapped = true;
                return true;
            }
            return false;
        }

        bool FindBestAutoCell(Piece piece, out int bestC, out int bestR)
        {
            bestC = bestR = -1;
            if (piece == null || M == null) return false;
            var p = M.Player;
            var b = p.Board;

            // 1) 引导指定格绝对优先
            if (_guideActive && _guideIsDrag && _guideTargetC >= 0 && CanDropOnCell(piece, _guideTargetC, _guideTargetR))
            {
                bestC = _guideTargetC;
                bestR = _guideTargetR;
                return true;
            }

            var nameTargets = piece.Type == PieceType.HeroChar ? NameTargets(piece.Char) : null;
            int bestPrio = -1;
            int bestRowPref = -1;

            for (int r = Board.Rows - 1; r >= 0; r--)
                for (int c = 0; c < Board.Cols; c++)
                {
                    if (!CanDropOnCell(piece, c, r)) continue;
                    // 自动上阵不做无意义的换位覆盖（除非能拼名/充能/合成）
                    var occ = b.Pieces[c, r];
                    bool isName = nameTargets != null && nameTargets.ContainsKey(new CellPos(c, r));
                    bool isInfuse = p.CanInfuseHero(piece, c, r);
                    bool isMerge = Side.CanMerge(piece, occ);
                    if (occ != null && !isName && !isInfuse && !isMerge) continue;

                    int prio = isName ? 400 : isInfuse ? 350 : isMerge ? 300 : piece.Type == PieceType.Shovel ? 250 : 200;
                    // 优先靠上排路边且居中，方便后续右邻拼好汉
                    int posBonus = r * 10 + (c >= 1 && c <= Board.Cols - 2 ? 4 : 0);
                    if (piece.Type == PieceType.HeroChar && c + 1 < Board.Cols && b.Placeable(c + 1, r) && b.Pieces[c + 1, r] == null)
                        posBonus += 25;
                    if (prio > bestPrio || (prio == bestPrio && posBonus > bestRowPref))
                    {
                        bestPrio = prio;
                        bestRowPref = posBonus;
                        bestC = c;
                        bestR = r;
                    }
                }
            return bestC >= 0;
        }

        /// <summary>轻点/双击备战区棋子一键飞落上阵，彻底消除“只会点不会拖导致 0 击杀”的流失断崖。</summary>
        bool TryTapDeployCamp(int campSlot, PieceView v)
        {
            if (campSlot < 0 || v == null || M == null) return false;
            var p = M.Player;
            if (campSlot >= p.Camp.Length || p.Camp[campSlot] == null) return false;
            if (!FindBestAutoCell(v.Piece, out int tc, out int tr)) return false;
            if (!p.CampToCell(campSlot, tc, tr)) return false;

            Sfx.Play(Snd.Place, 0.85f);
            var dest = CellWorld(0, tc, tr);
            Ring(dest, 1.05f, Pal.GoldBright, 0.36f, 48);
            v.Punch(0.24f);
            OnPlaced?.Invoke();
            if (!_tapDeployHintShown)
            {
                _tapDeployHintShown = true;
                Tip(dest + Vector2.up * 0.95f, "已快速上阵 · 拖动可任意摆位");
            }
            return true;
        }

        /// <summary>L1 鲁提辖护航兜底：若玩家血量告急时棋盘仍为空，直接把备战区棋子自动上阵。</summary>
        public int AutoDeployCampForSafety(int maxCount = 2)
        {
            if (M == null) return 0;
            var p = M.Player;
            int placed = 0;
            // 先尝试把山寨里的好汉金字/兵丁自动摆上棋盘
            for (int pass = 0; pass < 2 && placed < maxCount; pass++)
            {
                for (int i = 0; i < p.Camp.Length && placed < maxCount; i++)
                {
                    var piece = p.Camp[i];
                    if (piece == null) continue;
                    if (pass == 0 && piece.Type != PieceType.HeroChar) continue;
                    if (piece.Type == PieceType.Shovel) continue;
                    if (!FindBestAutoCell(piece, out int c, out int r)) continue;
                    if (p.CampToCell(i, c, r))
                    {
                        Ring(CellWorld(0, c, r), 1.15f, Pal.GoldBright, 0.4f, 48);
                        placed++;
                    }
                }
            }
            if (placed > 0) OnPlaced?.Invoke();
            return placed;
        }
    }
}
