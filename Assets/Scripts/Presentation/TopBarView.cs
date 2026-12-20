// TopBarView.cs — brand, status pills (turn, phase, the bot's D and hand size) and the
// header buttons (deck builder, rules, restart). The hierarchy is the TopBar object of the Game scene.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class TopBarView : MonoBehaviour
    {
        [Header("Status pills")]
        public TextMeshProUGUI TurnText;
        public TextMeshProUGUI PhaseText;
        public Image PhaseBorder;
        [Tooltip("What the player may know about the bot: its D and how many cards it holds")]
        public TextMeshProUGUI BotText;

        [Header("Buttons")]
        [Tooltip("Opens the deck builder (the scene named in the Game object's \"Deck Builder Scene\")")]
        public Button DeckButton;
        public Button RulesButton;
        public Button RestartButton;

        public event Action DeckClicked;
        public event Action RulesClicked;
        public event Action RestartClicked;

        private void Awake()
        {
            DeckButton.onClick.AddListener(() => DeckClicked?.Invoke());
            RulesButton.onClick.AddListener(() => RulesClicked?.Invoke());
            RestartButton.onClick.AddListener(() => RestartClicked?.Invoke());
        }

        private static string PhaseName(Phase p)
        {
            switch (p)
            {
                case Phase.Draw: return "Draw phase";
                case Phase.Act: return "Act phase";
                case Phase.Fight: return "Fight phase";
                case Phase.Over: return "จบเกม";
                default: return p.ToString();
            }
        }

        public void Render(GameState st, int botIdx)
        {
            TurnText.text = "เทิร์น " + st.TurnNumber + " · รอบ " + st.Round;
            var p = st.Players[st.Current];
            bool over = st.Winner.HasValue;
            PhaseText.text = over ? "จบเกม" : p.Name + ": " + PhaseName(st.Phase);
            bool botTurn = st.Current == botIdx && !over;
            PhaseText.color = botTurn ? UiTheme.Bot : UiTheme.Dt;
            PhaseBorder.color = botTurn ? UiTheme.Bot : UiTheme.Dt;
            var bot = st.Players[botIdx];
            BotText.text = bot.Name + " · D " + bot.D + "/" + bot.MaxD + " · มือ " + bot.Hand.Count + " ใบ";
        }
    }
}
