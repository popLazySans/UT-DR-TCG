// LogView.cs — the play log (debug log): last 80 entries, coloured by log kind and marked
// by player. It is a drawer on the right edge that stays hidden until the LOG button is
// pressed; open, it lies in front of the card preview and hides it. The LOG button stays
// free and closes it again, and so does the drawer's own close button.
// The hierarchy is the LogDrawer object of the Game scene: this component sits on the
// always-active root, Panel is the box that slides and is hidden while closed. The LOG
// button is a separate object (LogButton). What the drawer covers is decided in the scene:
// its rectangle, and its place after CardPreview among the children of the Canvas.
using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class LogView : MonoBehaviour
    {
        public const int MaxEntries = 80;

        [Header("Drawer")]
        [Tooltip("The box that slides in from the right; hidden while the log is closed")]
        public RectTransform Panel;
        [Tooltip("The LOG button outside the drawer: opens the log, or closes it when it is open")]
        public Button ToggleButton;
        [Tooltip("The button inside the drawer that slides it shut")]
        public Button CloseButton;
        [Tooltip("Seconds the drawer takes to slide in or out (0 = no animation)")]
        public float SlideDuration = 0.18f;
        public bool OpenOnStart = false;

        [Header("Text")]
        public ScrollRect Scroll;
        public TextMeshProUGUI Text;

        public bool IsOpen { get; private set; }

        private bool _init;
        private Vector2 _openPosition;
        private Coroutine _slide;

        private void Awake() => Init();

        // Where the panel sits in the scene is its open position; closed, it is one panel width further right.
        private void Init()
        {
            if (_init) return;
            _init = true;
            _openPosition = Panel.anchoredPosition;
            ToggleButton.onClick.AddListener(Toggle);
            CloseButton.onClick.AddListener(Close);
            SetOpen(OpenOnStart, true);
        }

        public void Toggle() => SetOpen(!IsOpen, false);
        public void Open() => SetOpen(true, false);
        public void Close() => SetOpen(false, false);

        public void SetOpen(bool open, bool instant)
        {
            Init();
            IsOpen = open;
            if (_slide != null) { StopCoroutine(_slide); _slide = null; }
            Vector2 closedPosition = _openPosition + new Vector2(Panel.rect.width + 40f, 0f);
            if (open && !Panel.gameObject.activeSelf)
            {
                Panel.anchoredPosition = closedPosition;
                Panel.gameObject.SetActive(true);
                ScrollToEnd();
            }
            if (instant || SlideDuration <= 0f || !isActiveAndEnabled || !Panel.gameObject.activeSelf)
            {
                Panel.anchoredPosition = open ? _openPosition : closedPosition;
                Panel.gameObject.SetActive(open);
                return;
            }
            _slide = StartCoroutine(Slide(open ? _openPosition : closedPosition, open));
        }

        private IEnumerator Slide(Vector2 target, bool open)
        {
            Vector2 start = Panel.anchoredPosition;
            float t = 0f;
            while (t < SlideDuration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / SlideDuration);
                k = 1f - (1f - k) * (1f - k) * (1f - k);   // ease out
                Panel.anchoredPosition = Vector2.LerpUnclamped(start, target, k);
                yield return null;
            }
            Panel.anchoredPosition = target;
            if (!open) Panel.gameObject.SetActive(false);
            _slide = null;
        }

        private static string Tag(Color c) => "<color=#" + ColorUtility.ToHtmlStringRGB(c) + ">";

        private static string Styled(LogEntry l)
        {
            string marker = l.Player == 0 ? Tag(UiTheme.Me) + "▌</color>" : l.Player == 1 ? Tag(UiTheme.Bot) + "▌</color>" : " ";
            string msg = l.Msg.Replace("<", "‹").Replace(">", "›");
            switch (l.Kind)
            {
                case LogKind.Turn: return "\n" + marker + Tag(UiTheme.Dt) + "<b>" + msg + "</b></color>";
                case LogKind.Damage: return marker + Tag(UiTheme.Warn) + msg + "</color>";
                case LogKind.Kill: return marker + Tag(UiTheme.Soul) + "<b>" + msg + "</b></color>";
                case LogKind.Boss: return marker + Tag(UiTheme.Dt) + msg + "</color>";
                case LogKind.Heal: return marker + Tag(UiTheme.Good) + msg + "</color>";
                case LogKind.Over: return marker + Tag(UiTheme.Soul) + "<b>" + msg + "</b></color>";
                case LogKind.Field: return marker + Tag(UiTheme.FieldLog) + msg + "</color>";
                case LogKind.Soul: return marker + Tag(UiTheme.Pink) + msg + "</color>";   // a Soul skill other than a walk or a shot
                case LogKind.Keyword: return marker + Tag(UiTheme.Pink) + msg + "</color>";   // a keyword at work: Show off, Killed, a trap, a state
                case LogKind.Shop: return marker + Tag(UiTheme.Gold) + msg + "</color>";      // G for a kill, a new shop, an item bought or dropped
                default: return marker + msg;
            }
        }

        public void Render(GameState st)
        {
            Init();
            var sb = new StringBuilder();
            int start = Mathf.Max(0, st.Log.Count - MaxEntries);
            for (int i = start; i < st.Log.Count; i++)
            {
                if (sb.Length > 0) sb.Append("\n");
                sb.Append(Styled(st.Log[i]));
            }
            Text.text = sb.ToString();
            if (Panel.gameObject.activeSelf) ScrollToEnd();
        }

        private void ScrollToEnd()
        {
            Canvas.ForceUpdateCanvases();
            Scroll.verticalNormalizedPosition = 0f;
        }
    }
}
