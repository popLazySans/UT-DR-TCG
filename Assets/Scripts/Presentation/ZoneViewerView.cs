// ZoneViewerView.cs — every card of one zone, shown in front of the board (the ZoneViewer
// object of the Game scene): the Killed zone or the Actived zone of a player, or the Field
// zone. GameController opens it when a zone is clicked and fills it again after every action,
// so it follows the game while it is open. The cards are instances of CardPrefab (the card as
// in the hand) in a grid that scrolls once there are more than fit; the pointer on one shows
// it in full in the card preview. It is closed by its own button, by a second click on the
// zone, or by the player's next move.
// This component sits on the always-active root; Panel is the box that is shown and hidden
// (saved hidden). What the viewer covers is decided in the scene: its rectangle (the board's)
// and its place after the board among the children of the Canvas.
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UTCG.Presentation
{
    public sealed class ZoneViewerView : MonoBehaviour
    {
        [Tooltip("The box with title, close button and cards; hidden while no zone is being looked at")]
        public GameObject Panel;
        [Tooltip("Frame of the box: the colour of the side the zone belongs to (white for the Field zone)")]
        public Image Border;
        [Tooltip("Which zone, in that side's colour")]
        public TextMeshProUGUI TitleText;
        [Tooltip("How many cards, and the order they are shown in")]
        public TextMeshProUGUI SubText;
        public Button CloseButton;
        public ScrollRect Scroll;
        [Tooltip("Parent of the spawned cards (the grid inside the scroll view)")]
        public RectTransform Content;
        [Tooltip("Shown while the zone has no card")]
        public TextMeshProUGUI EmptyText;
        [Tooltip("The card as in the hand (Assets/Prefabs/UI/Card.prefab)")]
        public CardView CardPrefab;

        /// <summary>The close button was pressed.</summary>
        public event Action CloseClicked;
        /// <summary>The pointer came onto or left a card.</summary>
        public event Action HoverChanged;

        private readonly List<CardView> _pool = new List<CardView>();
        private readonly List<ZoneCard> _shown = new List<ZoneCard>();
        private bool _init;

        public bool IsOpen => Panel.activeSelf;
        /// <summary>The cards shown, in order.</summary>
        public IReadOnlyList<ZoneCard> Shown => _shown;

        private void Awake() => Init();

        private void Init()
        {
            if (_init) return;
            _init = true;
            CloseButton.onClick.AddListener(() => CloseClicked?.Invoke());
        }

        /// <summary>The card the pointer is on, or null.</summary>
        public ZoneCard HoveredCard
        {
            get
            {
                if (!IsOpen) return null;
                for (int i = 0; i < _pool.Count && i < _shown.Count; i++)
                    if (_pool[i] != null && _pool[i].Hover.IsInside) return _shown[i];
                return null;
            }
        }

        /// <summary>The spawned card that shows the i-th card, or null.</summary>
        public CardView ViewAt(int index)
        {
            return index >= 0 && index < _shown.Count && index < _pool.Count ? _pool[index] : null;
        }

        /// <param name="side">colour of the frame and the title</param>
        /// <param name="rewind">start at the top again: another zone than before</param>
        public void Show(string title, string sub, Color side, IList<ZoneCard> cards, bool rewind)
        {
            Init();
            Border.color = side;
            TitleText.text = title;
            TitleText.color = side;
            SubText.text = sub;
            Panel.SetActive(true);

            while (_pool.Count < cards.Count)
            {
                var spawned = Instantiate(CardPrefab, Content);
                spawned.Hover.Changed += inside => HoverChanged?.Invoke();
                _pool.Add(spawned);
            }
            _shown.Clear();
            for (int i = 0; i < _pool.Count; i++)
            {
                var view = _pool[i];
                if (i >= cards.Count) { view.gameObject.SetActive(false); continue; }
                var zc = cards[i];
                _shown.Add(zc);
                view.gameObject.SetActive(true);
                view.transform.SetSiblingIndex(i);
                // a card to look at: never dimmed, never lifted, a click does nothing
                view.Render(zc.Card, false, true, null);
                if (zc.Marked) view.Border.Set(UiTheme.Dt, view.BorderWidth, true);
            }
            EmptyText.gameObject.SetActive(cards.Count == 0);
            if (rewind)
            {
                Canvas.ForceUpdateCanvases();
                Scroll.verticalNormalizedPosition = 1f;
            }
        }

        public void Hide()
        {
            Panel.SetActive(false);
            _shown.Clear();
        }
    }
}
