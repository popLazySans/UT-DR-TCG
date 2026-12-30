// BoardView.cs — the 5x6 grid of CellViews: redraws them from the state and plays the
// effects of the last action. The cells are prefab instances under Board/Grid in the
// Game scene; the board finds them by their Row/Col, so they can be restyled, reordered
// or re-parented in the editor as long as every (row, col) exists once.
using System;
using System.Collections.Generic;
using UnityEngine;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class BoardView : MonoBehaviour
    {
        /// <summary>(row, col) of the clicked cell.</summary>
        public event Action<int, int> CellClicked;
        /// <summary>The pointer came onto or left a cell.</summary>
        public event Action HoverChanged;

        private readonly CellView[,] _cells = new CellView[GameState.Rows, GameState.Cols];
        private bool _init;

        private void Awake() => Init();

        private void Init()
        {
            if (_init) return;
            _init = true;
            foreach (var cell in GetComponentsInChildren<CellView>(true))
            {
                if (cell.Row < 0 || cell.Row >= GameState.Rows || cell.Col < 0 || cell.Col >= GameState.Cols)
                {
                    Debug.LogWarning("BoardView: " + cell.name + " has Row/Col outside the board, ignored", cell);
                    continue;
                }
                if (_cells[cell.Row, cell.Col] != null)
                {
                    Debug.LogWarning("BoardView: " + cell.name + " duplicates the Row/Col of " + _cells[cell.Row, cell.Col].name + ", ignored", cell);
                    continue;
                }
                _cells[cell.Row, cell.Col] = cell;
                cell.Clicked += OnCellClicked;
                cell.Hover.Changed += inside => HoverChanged?.Invoke();
            }
            for (int r = 0; r < GameState.Rows; r++)
                for (int c = 0; c < GameState.Cols; c++)
                    if (_cells[r, c] == null)
                        Debug.LogError("BoardView: no CellView with Row " + r + " / Col " + c + " (" + GameEngine.CellName(r, c) + ") under " + name, this);
        }

        private void OnCellClicked(int r, int c) => CellClicked?.Invoke(r, c);

        public CellView Cell(int r, int c)
        {
            Init();
            return _cells[r, c];
        }

        /// <summary>The cell the pointer is on, if any.</summary>
        public bool TryGetHoveredCell(out int row, out int col)
        {
            Init();
            for (int r = 0; r < GameState.Rows; r++)
                for (int c = 0; c < GameState.Cols; c++)
                    if (_cells[r, c] != null && _cells[r, c].Hover.IsInside) { row = r; col = c; return true; }
            row = -1; col = -1;
            return false;
        }

        /// <summary>Redraws every cell from the state and the highlight sets.</summary>
        /// <param name="feel">how targets blink and the colours of the target frames</param>
        /// <param name="souls">the pictures of the Souls; null shows every Soul without one</param>
        public void Render(GameState st, Highlights h, int me, bool soulThreatened, GameFeelConfig feel, SoulLibrary souls = null)
        {
            Init();
            var mySoul = st.SoulOf(me);
            for (int r = 0; r < GameState.Rows; r++)
                for (int c = 0; c < GameState.Cols; c++)
                {
                    var cell = _cells[r, c];
                    if (cell == null) continue;
                    int k = Highlights.Key(r, c);
                    bool place = h.Place.Contains(k), move = h.Move.Contains(k), target = h.Target.Contains(k);
                    bool atk = h.AtkTarget == k || h.AtkTargets.Contains(k), selected = h.Selected == k, alsoHit = h.AlsoHit.Contains(k);
                    var style = new CellStyle
                    {
                        Place = place,
                        Move = move,
                        Target = target,
                        Line = h.Line.Contains(k),
                        AtkTarget = atk,
                        Selected = selected,
                        Selectable = h.Selectable.Contains(k) || st.Board[r, c] != 0,
                        Threat = soulThreatened && mySoul.Row == r && mySoul.Col == c,
                        Aim = h.Aim == k || alsoHit,
                        Picked = h.Picked.Contains(k),
                        // while a target is being chosen: what can be chosen blinks under the pointer,
                        // every cell that cannot be chosen gets the faint frame
                        Choice = h.Choosing && (target || atk),
                        NoChoice = h.Choosing && !(place || move || target || atk || selected || alsoHit),
                    };
                    var unit = st.UnitAt(r, c);
                    Sprite art = null;
                    FrameAnimation artAnimation = null;   // a unit whose card has a sprite sheet moves on its tile
                    var marks = new UnitMarks();
                    if (unit != null)
                    {
                        if (unit.IsSoul) art = souls != null ? souls.ArtOf(unit.SoulColor) : null;
                        else
                        {
                            var card = st.Cards[unit.Cid];
                            art = card.StillArt;
                            if (card.HasArtAnimation) artAnimation = card.artAnimation;
                        }
                        marks.Rooted = GameEngine.IsRooted(st, unit);
                        marks.Silenced = GameEngine.IsSilenced(st, unit);
                        marks.Swift = GameEngine.HasKeyword(st, unit, CardKeyword.Swift);
                        marks.LiveAtk = true;
                        marks.Atk = GameEngine.EffectiveAtk(st, unit);
                        marks.NoAttack = GameEngine.AttackRestriction(st, unit) != null;
                        marks.Anchored = GameEngine.IsAnchored(st, unit);
                        marks.Shield = GameEngine.ShieldOf(st, unit);
                    }
                    cell.Render(unit, art, style, st.Current, st.TurnNumber, feel, marks, artAnimation);
                }
        }

        /// <summary>
        /// Flashes and floating numbers / words for the events of the last action. The caller clears
        /// the list afterwards. Several texts on one cell in the same moment stand under each other.
        /// </summary>
        public void PlayEvents(List<GameEvent> events)
        {
            Init();
            _floats.Clear();
            foreach (var ev in events)
            {
                // these say nothing on a cell of their own: the shot is followed by the Damage of its
                // hit, a thrown-away card is seen in the hand and the log, a trap lies on no cell, and
                // the shop (a new one, an item bought or thrown away) is seen on the SHOP block and the bag
                if (ev.Type == GameEventType.SoulShoot || ev.Type == GameEventType.Discard
                    || ev.Type == GameEventType.TrapSet || ev.Type == GameEventType.TrapSprung
                    || ev.Type == GameEventType.ShopStocked || ev.Type == GameEventType.Bought || ev.Type == GameEventType.ItemDropped
                    || ev.Type == GameEventType.ShopSlotAdded || ev.Type == GameEventType.ItemGained) continue;
                var cell = _cells[ev.R, ev.C];
                if (cell == null) continue;
                switch (ev.Type)
                {
                    case GameEventType.Damage:
                        cell.Flash(UiTheme.FlashDmg, 0.6f, false);
                        if (ev.Amount != 0) Float(cell, "-" + ev.Amount, UiTheme.Soul);
                        break;
                    case GameEventType.Heal:
                        cell.Flash(UiTheme.FlashHeal, 0.6f, false);
                        if (ev.Amount != 0) Float(cell, "+" + ev.Amount, UiTheme.Good);
                        break;
                    case GameEventType.Kill:
                    case GameEventType.Summon:
                        cell.Flash(UiTheme.FlashCell, 0.65f, true);
                        break;
                    case GameEventType.HpPaid:   // cyan Soul: HP given up, on the cell it stood on
                        cell.Flash(UiTheme.FlashDmg, 0.6f, false);
                        if (ev.Amount != 0) Float(cell, "-" + ev.Amount, UiTheme.Soul);
                        break;
                    case GameEventType.Teleport:   // cyan Soul: where it left and where it landed
                        var from = _cells[ev.FromR, ev.FromC];
                        if (from != null) from.Flash(UiTheme.FlashCell, 0.65f, true);
                        cell.Flash(UiTheme.FlashCell, 0.65f, true);
                        Float(cell, TeleportText, UiTheme.Text);   // white: the word lies on the Soul's own picture
                        break;
                    case GameEventType.Rooted:   // purple Soul: this unit may not move
                        cell.Flash(UiTheme.FlashCell, 0.65f, false);
                        Float(cell, RootedText, UiTheme.OfSoul(SoulColor.Purple));
                        break;
                    case GameEventType.Silenced:   // Silence, Stun: this unit may not use its skill
                        cell.Flash(UiTheme.FlashCell, 0.65f, false);
                        Float(cell, SilencedText, UiTheme.OfSoul(SoulColor.Purple));
                        break;
                    case GameEventType.KeywordTrigger:   // "Show off" where the unit came in, "Killed" where it died
                        var keyword = KeywordDefinition.Get(ev.Keyword);
                        if (keyword != null) Float(cell, keyword.Name, UiTheme.Emphasis);
                        break;
                    case GameEventType.Buff:   // Show off: what the unit got
                        cell.Flash(UiTheme.FlashHeal, 0.6f, false);
                        Float(cell, CardEffectText.Buff(ev.BuffAtk, ev.BuffHp), UiTheme.Good);
                        break;
                    case GameEventType.FieldTrigger:   // the Field card acts on the unit that came in, or on the Soul whose turn begins: its name; the Damage / Heal follows
                        if (!string.IsNullOrEmpty(ev.Name)) Float(cell, ev.Name, UiTheme.Text, FieldText);   // a name too long for the cell ("Toriel's Home"): the word "Field"
                        break;
                    case GameEventType.ReturnToDeck:   // Killed: the card went back into its owner's deck, said where the unit died
                        Float(cell, ReturnToDeckText, UiTheme.Text);
                        break;
                    case GameEventType.Gold:   // the item shop: the G the killer got for it, where the unit died
                        if (ev.Amount > 0) Float(cell, GoldText(ev.Amount), UiTheme.Gold);
                        break;
                    case GameEventType.Shield:   // green Soul: raised (Amount) or hit (Absorbed)
                        if (ev.Absorbed > 0) Float(cell, AbsorbedText + " " + ev.Absorbed, UiTheme.OfSoul(SoulColor.Green));
                        else if (ev.Amount > 0)
                        {
                            cell.Flash(UiTheme.FlashHeal, 0.6f, false);
                            Float(cell, SoulText.ShieldTag + " " + ev.Amount, UiTheme.OfSoul(SoulColor.Green));
                        }
                        break;
                    case GameEventType.Retarget:   // Wrong switch: the target it left blinks, the word stands on the one it hit instead
                        var was = _cells[ev.FromR, ev.FromC];
                        if (was != null) was.Flash(UiTheme.FlashCell, 0.65f, false);
                        cell.Flash(UiTheme.FlashCell, 0.65f, true);
                        Float(cell, RetargetText, UiTheme.OfSoul(SoulColor.Yellow));
                        break;
                    case GameEventType.ReturnToHand:   // Not now: the unit left the board for its owner's hand, said where it stood
                        cell.Flash(UiTheme.FlashCell, 0.65f, true);
                        Float(cell, ReturnToHandText, UiTheme.Text);
                        break;
                    case GameEventType.MoveRedirected:   // Trap hole: the cell it ends up on instead of the one it picked; the Move follows
                        var meant = _cells[ev.FromR, ev.FromC];
                        if (meant != null) meant.Flash(UiTheme.FlashCell, 0.65f, false);
                        Float(cell, RedirectedText, UiTheme.OfSoul(SoulColor.Cyan));
                        break;
                    case GameEventType.DamageCancelled:   // Protect from killing: the hit came to nothing; the Heal to full follows
                        cell.Flash(UiTheme.FlashHeal, 0.6f, false);
                        Float(cell, CancelledText, UiTheme.Good);
                        break;
                }
            }
        }

        [Header("Words that float over a cell after a Soul skill")]
        public string TeleportText = "วาร์ป";
        [Tooltip("Over a cell the current Field card acts on, when the name of that card is too long for the cell")]
        public string FieldText = "Field";
        public string RootedText = "ห้ามเดิน";
        public string SilencedText = "ห้ามสกิล";
        public string AbsorbedText = "กัน";
        [Tooltip("Over the cell a monster died on, when its Killed effect puts its card back into the deck")]
        public string ReturnToDeckText = "กลับเด็ค";
        [Tooltip("Shown over the cell a unit left for its owner's hand (Return To Hand: Not now)")]
        public string ReturnToHandText = "กลับมือ";
        [Tooltip("Shown over the cell a unit ends up on when a trap sent its move elsewhere (Move Randomly: Trap hole)")]
        public string RedirectedText = "สุ่มช่อง";
        [Tooltip("Over the unit a trap (Wrong switch) turned an attack or a skill onto instead of the one it was aimed at")]
        public string RetargetText = "เปลี่ยนเป้า";
        [Tooltip("Over the unit a trap (Protect from killing) kept from a hit")]
        public string CancelledText = "ยกเลิก";

        /// <summary>Over the cell an enemy monster died on (Rules.ItemShop): "+1 G", the G its killer got.</summary>
        public static string GoldText(int gold) => "+" + ItemText.Gold(gold);

        // how many texts each cell has been given in this PlayEvents call
        private readonly Dictionary<CellView, int> _floats = new Dictionary<CellView, int>();

        private void Float(CellView cell, string text, Color color, string ifTooWide = null)
        {
            _floats.TryGetValue(cell, out int slot);
            _floats[cell] = slot + 1;
            cell.ShowFloat(text, color, 0.9f, slot, ifTooWide);
        }
    }
}
