// CellView.cs — one of the 30 board cells: zone background, coordinate label, highlight
// frames, attack-line bar, the unit tile inside it, the blink of a target under the pointer
// (timed by GameFeelConfig), the tags of the states a Soul skill leaves on a unit, and the
// flash / floating-number effects played after an action.
// The hierarchy is Assets/Prefabs/UI/Cell.prefab; the 30 instances sit under
// Board/Grid in the Game scene and differ only in Row/Col (and the overrides that
// follow from them: name, coordinate label, zone colour).
using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UTCG.Core;

namespace UTCG.Presentation
{
    /// <summary>What a cell is marked with after GameController.ComputeHighlights().</summary>
    public struct CellStyle
    {
        public bool Place, Move, Target, Line, AtkTarget, Selected, Selectable, Threat;
        /// <summary>The unit the card on show is aimed at: yellow frame, no blink.</summary>
        public bool Aim;
        /// <summary>A target the player can choose now (a card's or an attack's): yellow frame, blinks while the pointer is on it.</summary>
        public bool Choice;
        /// <summary>A target is being chosen and this cell cannot be chosen: faint grey frame.</summary>
        public bool NoChoice;
        /// <summary>Picked for the purple Soul's skill (the cell to walk to, the unit to keep from moving): white frame.</summary>
        public bool Picked;
    }

    /// <summary>
    /// The states of the unit on a cell (GameEngine.IsRooted, IsSilenced, IsAnchored, ShieldOf),
    /// from a Soul skill, a card effect or a keyword of its card, and whether its card has Swift.
    /// </summary>
    public struct UnitMarks
    {
        public bool Rooted, Anchored;
        public int Shield;
        /// <summary>May not use its skill (Silence; with Rooted: Stun).</summary>
        public bool Silenced;
        /// <summary>Its card has Swift: no "NEW" on it in the turn it is summoned, it can attack.</summary>
        public bool Swift;
        /// <summary>Atk and NoAttack are filled in (BoardView does); without it the tile shows the ATK of the unit's card.</summary>
        public bool LiveAtk;
        /// <summary>The ATK the unit attacks with right now (GameEngine.EffectiveAtk).</summary>
        public int Atk;
        /// <summary>Its card does not let it attack right now (GameEngine.AttackRestriction): the ATK is grey.</summary>
        public bool NoAttack;
    }

    public sealed class CellView : MonoBehaviour
    {
        [Header("Board position (set per instance)")]
        public int Row;
        public int Col;

        [Header("Cell")]
        public Image Background;
        public Button Button;
        public HoverArea Hover;
        public GameObject AttackLine;
        public UiFrame Highlight;
        public UiFrame Threat;
        [Tooltip("White plate over the whole cell, under the frames: a target under the pointer turns white with it and fades back")]
        public Image TargetFlash;

        [Header("Unit tile")]
        public GameObject UnitRoot;
        public Image UnitBorder;
        public Image UnitFill;
        [Tooltip("Shows the Art sprite of the unit's card, or for a Soul the picture of its colour (Soul Library)")]
        public Image ArtImage;
        public TextMeshProUGUI AtkText;
        public TextMeshProUGUI HpText;
        [Tooltip("The tag on the corner of the tile, shown while Badge Text says something (NEW, ✓)")]
        public GameObject BadgeRoot;
        public TextMeshProUGUI BadgeText;
        [Tooltip("The tag that marks a boss")]
        public GameObject BossBadge;

        [Header("States a Soul skill leaves on the unit")]
        [Tooltip("The tag shown while the unit may not move (purple Soul, Root), may not use its skill (Silence) or both (Stun); its text says which")]
        public GameObject RootedRoot;
        [Tooltip("The tag shown while a Soul has a shield or holds its position (green Soul); Guard Text says which")]
        public GameObject GuardRoot;
        public TextMeshProUGUI GuardText;

        // How a target blinks and the colours of the target frames: GameFeelConfig on the "Game" object.
        [Header("Frames")]
        [Tooltip("Thickness of the frame around a cell that can be chosen, and of the threat frame")]
        public float FrameWidth = 4f;
        [Tooltip("Thickness of the frame around the selected cell and around an attack target")]
        public float StrongFrameWidth = 6f;

        [Header("Effects")]
        [Tooltip("Spawned as a child of the cell for the floating -3 / +2 numbers")]
        public TextMeshProUGUI FloatTextPrefab;
        [Tooltip("How far the floating number travels upwards")]
        public float FloatRise = 32f;
        [Tooltip("How far below the first one a second floating text of the same moment starts")]
        public float FloatStep = 32f;

        /// <summary>(row, col) of the clicked cell.</summary>
        public event Action<int, int> Clicked;

        private bool _init;
        private TextMeshProUGUI _rootedLabel;   // the text of the Rooted tag, looked up when it first has to say something else
        private Color _backgroundColor;
        private Color _unitFillColor;
        private Coroutine _flash;

        // The blink of a target the player can choose: only while the pointer is on it, the
        // whole tile turns white (Blink Fade In), stays (Blink Hold), fades back (Blink Fade Out)
        // and rests (Blink Rest), over and over. When the pointer leaves, or the cell stops being
        // a choice, the white fades out from wherever it is instead of vanishing.
        private enum BlinkStage { Rise, Hold, Fall, Rest }
        private GameFeelConfig _feel;
        private bool _canBlink;
        private BlinkStage _stage;
        private float _white;        // 0 = plain tile .. 1 = as white as Blink White allows; eased when drawn
        private float _stageTime;    // seconds spent in Hold / Rest

        /// <summary>A target the player can choose now: yellow frame, blinks while the pointer is on it.</summary>
        public bool IsChoice => _canBlink;
        /// <summary>Is the tile washed white right now (turning white, white, or fading back)?</summary>
        public bool IsBlinking => TargetFlash.enabled;
        /// <summary>How far the tile has turned white, 0..1 (times Blink White gives the plate's opacity).</summary>
        public float BlinkLevel => Mathf.SmoothStep(0f, 1f, _white);

        private void Awake() => Init();

        // The clock is the unscaled one: a target still answers the pointer while the game is paused.
        private void Update()
        {
            bool on = _canBlink && _feel != null && Hover.IsInside;
            if (!on && _white <= 0f)
            {
                _stage = BlinkStage.Rise;   // the next blink starts by turning white
                if (TargetFlash.enabled) ShowPlate();
                return;
            }
            float dt = Time.unscaledDeltaTime;
            if (!on)
            {
                _white = Toward(_white, 0f, dt, _feel != null ? _feel.BlinkFadeOut : 0f);
                _stage = BlinkStage.Rise;
            }
            else
            {
                switch (_stage)
                {
                    case BlinkStage.Rise:
                        _white = Toward(_white, 1f, dt, _feel.BlinkFadeIn);
                        if (_white >= 1f) { _stage = BlinkStage.Hold; _stageTime = 0f; }
                        break;
                    case BlinkStage.Hold:
                        _stageTime += dt;
                        if (_stageTime >= _feel.BlinkHold) _stage = BlinkStage.Fall;
                        break;
                    case BlinkStage.Fall:
                        _white = Toward(_white, 0f, dt, _feel.BlinkFadeOut);
                        if (_white <= 0f) { _stage = BlinkStage.Rest; _stageTime = 0f; }
                        break;
                    case BlinkStage.Rest:
                        _stageTime += dt;
                        if (_stageTime >= _feel.BlinkRest) _stage = BlinkStage.Rise;
                        break;
                }
            }
            ShowPlate();
        }

        // linear progress towards goal over the given seconds (0 seconds = at once)
        private static float Toward(float value, float goal, float dt, float seconds)
        {
            return seconds > 0f ? Mathf.MoveTowards(value, goal, dt / seconds) : goal;
        }

        // The white plate over the whole tile, eased so it starts and ends gently.
        private void ShowPlate()
        {
            Color c = _feel != null ? _feel.BlinkColor : UiTheme.Target;
            float alpha = c.a * (_feel != null ? _feel.BlinkWhite : 0f) * BlinkLevel;
            TargetFlash.color = UiTheme.WithAlpha(c, alpha);
            TargetFlash.enabled = alpha > 0.001f;
        }

        // The colours authored in the scene are the resting colours: a flash returns to them.
        private void Init()
        {
            if (_init) return;
            _init = true;
            _backgroundColor = Background.color;
            _unitFillColor = UnitFill.color;
            Button.onClick.AddListener(() => Clicked?.Invoke(Row, Col));
        }

        /// <param name="art">The still picture of the unit's card, or the picture of a Soul's colour; null shows none (not used for an empty cell)</param>
        /// <param name="artAnimation">the sprite sheet of the unit's card, when it has one: the picture on the tile moves</param>
        /// <param name="feel">blink and frame settings (GameFeelConfig); without it nothing blinks and the frames take the theme's colours</param>
        /// <param name="marks">the temporary states of the unit</param>
        public void Render(Unit u, Sprite art, CellStyle st, int currentPlayer, int turnNumber, GameFeelConfig feel, UnitMarks marks = default, FrameAnimation artAnimation = null)
        {
            Init();
            StopFlash();
            _feel = feel;
            Color fc = UiTheme.Good; float fw = FrameWidth; bool fv = false;
            // while a target is being chosen, what cannot be chosen: a faint grey frame
            if (st.NoChoice && feel != null) { fc = feel.NoChoiceFrame; fw = feel.NoChoiceFrameWidth; fv = true; }
            if (st.Place) { fc = UiTheme.Good; fw = FrameWidth; fv = true; }
            if (st.Move) { fc = UiTheme.Dt; fw = FrameWidth; fv = true; }
            // what a card or an attack can hit, and what the card on show is aimed at: a yellow frame;
            // the selected unit: a steady white frame
            Color choice = feel != null ? feel.ChoiceFrame : UiTheme.Dt;
            if (st.Target || st.Aim) { fc = choice; fw = FrameWidth; fv = true; }
            if (st.AtkTarget) { fc = choice; fw = StrongFrameWidth; fv = true; }
            if (st.Selected || st.Picked) { fc = UiTheme.Text; fw = StrongFrameWidth; fv = true; }
            Highlight.Set(fc, fw, fv);
            // only a target that can be chosen blinks, and only under the pointer (see Update)
            _canBlink = st.Choice && !st.Selected && !st.Picked;
            ShowPlate();
            Threat.Set(UiTheme.WithAlpha(UiTheme.Soul, 0.8f), FrameWidth, st.Threat);
            AttackLine.SetActive(st.Line);
            Background.color = _backgroundColor;

            // the status plates are not part of the unit tile (they lie over the frames): an empty cell hides them itself
            if (u == null) { UnitRoot.SetActive(false); RootedRoot.SetActive(false); GuardRoot.SetActive(false); return; }
            UnitRoot.SetActive(true);
            UnitBorder.color = u.Owner == 0 ? UiTheme.Me : UiTheme.Bot;
            UnitFill.color = _unitFillColor;
            // one tag for the three states that hold a unit back: ตรึง (Root), ใบ้ (Silence), มึน (Stun = both)
            bool held = marks.Rooted || marks.Silenced;
            RootedRoot.SetActive(held);
            if (held)
            {
                if (_rootedLabel == null) _rootedLabel = RootedRoot.GetComponentInChildren<TextMeshProUGUI>(true);
                if (_rootedLabel != null)
                    _rootedLabel.text = marks.Rooted && marks.Silenced ? KeywordText.StunnedTag : marks.Rooted ? SoulText.RootedTag : KeywordText.SilencedTag;
            }
            bool guarded = marks.Shield > 0 || marks.Anchored;
            GuardRoot.SetActive(guarded);
            if (guarded) GuardText.text = marks.Shield > 0 ? SoulText.ShieldTag + marks.Shield : SoulText.AnchoredTag;
            if (u.IsSoul)
            {
                // dark tile, owner-coloured border, the heart of its colour, HP in the owner's colour
                CardArt.Show(ArtImage, art);   // no picture set: HP only
                AtkText.gameObject.SetActive(false);
                HpText.text = u.Hp.ToString(); HpText.color = u.Owner == 0 ? UiTheme.Me : UiTheme.Bot;
                SetBadge("", UiTheme.Muted); BossBadge.SetActive(false);
                return;
            }
            // The tile has no room for the unit's name: the card preview shows it while the
            // pointer is on the cell or the unit is selected.
            CardArt.Show(ArtImage, art, artAnimation);   // a card without art leaves the space empty
            // the ATK of this moment: green above what the card says, red below, grey while the unit may not attack
            int atk = marks.LiveAtk ? marks.Atk : u.Atk;
            AtkText.gameObject.SetActive(true); AtkText.text = "⚔" + atk;
            AtkText.color = UiTheme.AtkColor(atk, u.Atk, marks.LiveAtk && marks.NoAttack);
            HpText.text = "♥" + u.Hp; HpText.color = u.Hp < u.MaxHp ? UiTheme.Soul : UiTheme.Good;
            bool sick = u.SummonedTurn == turnNumber && !marks.Swift;   // a unit with Swift is ready in the turn it comes in
            if (sick) SetBadge("NEW", UiTheme.Dt);
            else if (u.Acted && u.Owner == currentPlayer) SetBadge("✓", UiTheme.Muted);
            else SetBadge("", UiTheme.Muted);
            BossBadge.SetActive(u.Kind == UnitKind.Boss);
        }

        private void SetBadge(string text, Color color)
        {
            BadgeText.text = text;
            BadgeText.color = color;
            BadgeRoot.SetActive(text.Length > 0);
        }

        // ---------- effects ----------
        public void Flash(Color color, float duration, bool cellBackground)
        {
            Init();
            StopFlash();
            if (!gameObject.activeInHierarchy) return;
            bool onBackground = cellBackground || !UnitRoot.activeSelf;
            _flash = StartCoroutine(FlashRoutine(onBackground ? Background : UnitFill, onBackground ? _backgroundColor : _unitFillColor, color, duration));
        }

        private void StopFlash()
        {
            if (_flash != null) { StopCoroutine(_flash); _flash = null; }
        }

        private IEnumerator FlashRoutine(Image img, Color baseColor, Color color, float duration)
        {
            float t = 0;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.Sin(Mathf.Clamp01(t / duration) * Mathf.PI);
                img.color = Color.Lerp(baseColor, color, k);
                yield return null;
            }
            img.color = baseColor;
            _flash = null;
        }

        /// <summary>The floating "-3" / "+2" number over a cell, or a word ("วาร์ป").</summary>
        /// <param name="slot">0 for the first text of this moment on the cell, 1 for the second, which starts lower, ...</param>
        /// <param name="ifTooWide">shown instead when the text is wider than the box of the floating text (a long name: the cells beside this one would cover its ends); null = the text as it is</param>
        public void ShowFloat(string text, Color color, float duration = 0.9f, int slot = 0, string ifTooWide = null)
        {
            if (!gameObject.activeInHierarchy || FloatTextPrefab == null) return;
            var t = Instantiate(FloatTextPrefab, transform);
            t.text = text;
            if (ifTooWide != null && t.GetPreferredValues(text).x > t.rectTransform.rect.width + 0.5f) t.text = ifTooWide;
            t.color = color;
            if (slot > 0) t.rectTransform.anchoredPosition += new Vector2(0f, -FloatStep * slot);
            StartCoroutine(FloatRoutine(t, duration));
        }

        private IEnumerator FloatRoutine(TextMeshProUGUI t, float duration)
        {
            float time = 0;
            var rt = t.rectTransform;
            var start = rt.anchoredPosition;
            var c = t.color;
            while (time < duration && t != null)
            {
                time += Time.deltaTime;
                float k = Mathf.Clamp01(time / duration);
                rt.anchoredPosition = start + new Vector2(0, FloatRise * k);
                t.color = new Color(c.r, c.g, c.b, 1f - k);
                yield return null;
            }
            if (t != null) Destroy(t.gameObject);
        }
    }
}
