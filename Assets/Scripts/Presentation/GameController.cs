// GameController.cs — owns the GameState, the selection state machine (hand → place/target,
// unit → move/attack, boss → place), the bot driver with a delay, and Render(), which
// redraws every view from the state after each action and then plays state.Events.
//
// The UI itself is authored in Assets/Scenes/Game.unity (plus the prefabs in
// Assets/Prefabs/UI): this component sits on the scene's "Game" object, gets its
// views through the Inspector references below and starts the first game in Start().
// The cards come from assets too: "Cards" is the Card Library asset (Assets/Cards), and
// every new game is played with what its CardDefinition assets say at that moment.
// The player plays the deck picked in the deck builder (DeckChoice.Chosen, the "เด็ค" button
// of the top bar opens it), or the starter deck when none is picked; the bot always plays
// the starter deck.
// Each side has a Soul of one of five colours (SoulDefinition). The player's is the Soul the
// picked deck names, or Starter Soul with the starter deck; the bot's is Bot Soul (one colour,
// or another one each game). The deck builder can replace both for as long as the game runs
// (DeckChoice). The pictures of the Souls come from the Soul Library asset ("Souls").
//
// How the player acts: draw by clicking one of their decks (bottom left), play by clicking
// a hand card and then a cell, move/attack by clicking a unit and then a cell, use the Soul's
// skill with the buttons of the Soul bar (over the D, bottom right), and move the turn on with
// the phase button (bottom right).
// The cards that have left the game lie in zones that can be looked into: the Killed zone and
// the Actived zone of each side are piles beside the board, the Field zone (Field deck and
// current Field card) is on the left. The pointer resting on one says how many cards it holds;
// a click shows every card of it in the zone viewer, in front of the board. A second click on
// the zone, the viewer's own button or the player's next move puts the viewer away.
//
// A card either side uses does not take effect at once: it is announced (GameEngine.Announce:
// out of the hand, cost paid), stays on show in the PlayedCard view with its target or cell
// marked on the board, and only then resolves (GameEngine.Resolve). How long a card stays on
// show is set in the GameFeelConfig next to this component (Bot Card Show Time / My Card Show
// Time); the player's own card also ends its show with the player's next click.
//
// Keywords (CardKeyword.cs) the player meets here: a card with Fast can be used in the Fight
// phase as well; a monster or boss with Show off whose effect needs a target takes two clicks,
// the cell and then the target; a trap is put down face down (the bot's is shown without its
// face) and comes up on show again, face up, when it takes effect as the other side's turn begins.
//
// Set 1 (CardEffect.cs): a monster whose Show off is a Choose one (Moldessa) asks which effect
// to take in a box, after the cell is picked and before the card is used; the box can be
// cancelled. A unit shows the ATK it has right now, and one that may not attack right now
// (Migospel alone) can still be moved: the hint says why it does not attack.
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UTCG.AI;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class GameController : MonoBehaviour
    {
        public const int ME = 0;
        public const int BOT_IDX = 1;
        public const int BotStepCap = 80;
        public static readonly string[] Names = { "คุณ", "บอท" };

        [Tooltip("Seconds between bot actions")]
        public float BotDelay = 0.65f;
        [Tooltip("0 = random seed each game")]
        public uint Seed = 0;

        [Header("Timings and looks")]
        [Tooltip("How long a used card stays on show, how a target blinks, the target frames (the Game Feel Config on this object)")]
        public GameFeelConfig Feel;

        [Header("Card data")]
        [Tooltip("The card assets the game is played with (Assets/Cards/Card Library.asset)")]
        public CardLibrary Cards;
        [Tooltip("The deck both sides play when no deck of their own is chosen (the bot always plays it). " +
                 "Test 1 = the test deck of card set 1, Mock = the deck of the mock cards the game started with")]
        public StarterDeckKind StarterDeck = StarterDeckKind.Test1;

        [Header("Souls")]
        [Tooltip("The pictures of the five Souls (Assets/Souls/Soul Library.asset). Empty = every Soul is shown without a picture, and a warning says so when a game starts")]
        [OptionalReference] public SoulLibrary Souls;
        [Tooltip("The Soul the player has while playing the starter deck (a deck made in the deck builder names its own). " +
                 "A choice made in the deck builder replaces this until the game is closed")]
        public SoulColor StarterSoul = SoulColor.Red;
        [Tooltip("The Soul of the bot: one colour, or Random for another one each game (with a fixed Seed the colour is fixed too). " +
                 "A choice made in the deck builder replaces this until the game is closed")]
        public SoulPick BotSoul = SoulPick.Random;

        [Header("Deck builder")]
        [Tooltip("Name of the deck builder scene, opened by the \"เด็ค\" button of the top bar. It has to be in the scene list of " +
                 "File > Build Profiles (the editor adds Assets/Scenes/DeckBuilder.unity there by itself)")]
        public string DeckBuilderScene = "DeckBuilder";

        [Header("Views (objects of the Game scene)")]
        public TopBarView TopBar;
        public PlayerDecksView DecksBot;
        public PlayerDecksView DecksMe;
        public FieldView Field;
        public BoardView Board;
        [Tooltip("The Killed zone and the Actived zone of each side, the piles beside the board: " +
                 "the pointer on one says how many cards it holds, a click shows them")]
        public ZonePileView KilledBot;
        public ZonePileView ActivedBot;
        public ZonePileView KilledMe;
        public ZonePileView ActivedMe;
        [Tooltip("Every card of the zone that was clicked, in front of the board")]
        public ZoneViewerView ZoneViewer;
        public CardPreviewView Preview;
        [Tooltip("The card that is being used, on show until it takes effect")]
        public PlayedCardView PlayedCard;
        [Tooltip("The line between the board and the hand that says what to do next")]
        public TextMeshProUGUI HintText;
        public HandView Hand;
        [Tooltip("The player's Soul and the buttons of its skill, over the D")]
        public SoulBarView SoulBar;
        public TurnPanelView TurnPanel;
        public LogView Log;
        public OverlayView Overlay;

        public GameState State { get; private set; }
        public Selection Sel => _sel;
        public bool BotBusy => _botBusy;

        /// <summary>
        /// The purple Soul's skill takes three choices: the hand card to throw away, then a cell to
        /// walk to and / or a unit to keep from moving, then "ยืนยัน". Nothing is done until then.
        /// </summary>
        public enum SoulStep { None, PickCard, PickAim }
        /// <summary>Where the player is in putting the purple Soul's skill together.</summary>
        public SoulStep SoulSkillStep => _soulStep;

        /// <summary>The zone the zone viewer shows right now; None while it is closed.</summary>
        public ZoneKind OpenZone => _zone;
        /// <summary>The player that zone belongs to (ZoneText.NoPlayer for the Field zone).</summary>
        public int OpenZonePlayer => _zonePlayer;

        private SoulStep _soulStep;
        private int _soulDiscard;            // iid of the hand card to throw away
        private (int r, int c)? _soulWalk;   // the cell picked to walk to
        private int _soulDeny;               // uid of the unit picked to be kept from moving, 0 = none

        private Selection _sel = Selection.None;
        private string _hint = "";
        private bool _hintErr;
        private Coroutine _botTimer;
        private Coroutine _myShow;   // runs while a card of the player's is on show
        private bool _botBusy;
        private int _botSteps;
        private bool _rulesOpen;
        private bool _choiceOpen;   // the box of a Choose one is on show
        private BotPlayer _bot;
        private ZoneKind _zone;           // the zone the viewer shows; None = closed
        private int _zonePlayer;          // whose it is (ZoneText.NoPlayer for the Field zone)
        private bool _zoneRewind;         // another zone than before: the viewer starts at its top
        private ZonePileView[] _piles;
        // traps that have just taken effect (TrapSprung events): on show face up, one after the other
        private readonly System.Collections.Generic.List<GameEvent> _sprung = new System.Collections.Generic.List<GameEvent>();
        private GameEvent _shownTrap;     // the one on show right now
        private Coroutine _trapShow;

        // ---------- setup ----------
        private void Start()
        {
            if (!HasAllViews())
            {
                Debug.LogError("GameController: a view reference is missing. Assign every field under \"Views\" in the Inspector, " +
                    "or restore the default UI with the menu UTCG > Rebuild UI In Scene.", this);
                enabled = false;
                return;
            }
            if (Feel == null)
            {
                Debug.LogError("GameController: \"Feel\" is empty. Assign the Game Feel Config component (on the \"Game\" object) to it, " +
                    "or let the menu UTCG > Rebuild UI In Scene add one.", this);
                enabled = false;
                return;
            }
            if (!HasUsableCards())
            {
                enabled = false;
                return;
            }
            WarnAboutEmptyPictures();
            TopBar.DeckClicked += OpenDeckBuilder;
            TopBar.RulesClicked += ShowRules;
            TopBar.RestartClicked += NewGame;
            DecksMe.DrawClicked += OnDeck;
            DecksMe.BossClicked += OnBossZone;
            Board.CellClicked += OnCell;
            SoulBar.Clicked += OnSoulButton;
            TurnPanel.PhaseClicked += OnPhaseButton;
            Hand.HoverChanged += RenderPreview;
            Board.HoverChanged += RenderPreview;
            DecksMe.BossHoverChanged += RenderPreview;
            DecksBot.BossHoverChanged += RenderPreview;
            Field.CardHoverChanged += RenderPreview;
            foreach (var pile in Piles) pile.Clicked += OnZonePile;
            Field.ZoneClicked += () => ToggleZone(ZoneKind.Field, ZoneText.NoPlayer);
            ZoneViewer.CloseClicked += CloseZone;
            ZoneViewer.HoverChanged += RenderPreview;
            NewGame();
        }

        private bool HasAllViews()
        {
            return TopBar != null && DecksBot != null && DecksMe != null && Field != null && Board != null && Preview != null && PlayedCard != null
                && KilledBot != null && ActivedBot != null && KilledMe != null && ActivedMe != null && ZoneViewer != null
                && HintText != null && Hand != null && SoulBar != null && TurnPanel != null && Log != null && Overlay != null;
        }

        /// <summary>
        /// A Soul without a picture is allowed (the game shows none), but said once, so that it is
        /// not mistaken for a bug. Returns whether a warning was written.
        /// </summary>
        public bool WarnAboutEmptyPictures()
        {
            if (Souls == null)
            {
                Debug.LogWarning("GameController: \"Souls\" is empty, so every Soul is shown without a picture. Assign the Soul Library asset " +
                    "(Assets/Souls) to it, or let the menu UTCG > Rebuild UI In Scene do that.", this);
                return true;
            }
            var without = Souls.WithoutArt();
            if (without.Count == 0) return false;
            var names = new System.Collections.Generic.List<string>();
            foreach (var colour in without) names.Add(SoulDefinition.Get(colour).Id);
            Debug.LogWarning("GameController: the Soul Library \"" + Souls.name + "\" has no picture for: " + string.Join(", ", names) +
                ". A Soul of that colour is shown without one. Select the asset and assign a sprite to give it one.", Souls);
            return true;
        }

        /// <summary>The picture of the Soul of this colour, from the Soul Library; null when there is none.</summary>
        public Sprite SoulArtOf(SoulColor colour) => Souls != null ? Souls.ArtOf(colour) : null;

        // A game cannot start on a card list with a hole, a repeated Card ID or a deck that names
        // a card nobody has: say which, instead of failing somewhere inside the engine.
        private bool HasUsableCards()
        {
            if (Cards == null)
            {
                Debug.LogError("GameController: no card data. Assign the Card Library asset (Assets/Cards) to \"Cards\" in the Inspector; " +
                    "the menu UTCG > Create Missing Card Assets makes the starter cards and the library.", this);
                return false;
            }
            var problems = Cards.FindProblems(DeckList.Create(StarterDeckNow));
            if (problems.Count == 0) return true;
            Debug.LogError("GameController: the card data in \"" + Cards.name + "\" cannot be played with:\n  - " + string.Join("\n  - ", problems), Cards);
            return false;
        }

        /// <summary>The starter deck of the next game: Starter Deck, unless DeckChoice.StarterDeck names another.</summary>
        public StarterDeckKind StarterDeckNow => DeckChoice.StarterDeck ?? StarterDeck;

        /// <summary>
        /// Starts a game on the card assets. The game holds the assets themselves, not copies: a card
        /// edited in the Inspector during Play mode is shown and played with its new values at once
        /// (a unit already on the board keeps the name, ATK and HP it was summoned with).
        /// </summary>
        public void NewGame()
        {
            if (_botTimer != null) { StopCoroutine(_botTimer); _botTimer = null; }
            if (_myShow != null) { StopCoroutine(_myShow); _myShow = null; }
            if (_trapShow != null) { StopCoroutine(_trapShow); _trapShow = null; }
            _sprung.Clear(); _shownTrap = null;
            _botBusy = false; _botSteps = 0;
            var options = new GameOptions { Names = Names, Seed = Seed == 0 ? (uint?)null : Seed, Cards = Cards.CreateDatabase(), Decks = DeckList.Create(StarterDeckNow) };
            string deckNote = MyDeck(out var myDeck, out var mySoul);
            if (myDeck != null) options.PlayerDecks = new[] { myDeck, null };   // the bot plays the starter deck
            var botSoul = PickBotSoul();
            options.Souls = new[] { mySoul, botSoul };
            State = GameEngine.CreateGame(options);
            int at = Mathf.Min(1, State.Log.Count);
            State.Log.Insert(at, new LogEntry
            {
                Turn = State.TurnNumber, Player = -1, Kind = LogKind.Soul,
                Msg = SoulDefinition.Get(mySoul).Name + "ของ" + Names[ME] + " · " + SoulDefinition.Get(botSoul).Name + "ของ" + Names[BOT_IDX],
            });
            if (deckNote != null) State.Log.Insert(at, new LogEntry { Turn = State.TurnNumber, Player = ME, Msg = deckNote });
            _bot = new BotPlayer(State.Seed);
            _sel = Selection.None; ClearSoulStep(); SetHint("");
            _zone = ZoneKind.None;
            _rulesOpen = false; _choiceOpen = false;
            Overlay.Hide();
            Render();
            ScheduleBot();
        }

        /// <summary>
        /// The deck the player picked in the deck builder (DeckChoice.Chosen), as the engine plays it,
        /// or null for the starter deck: when none was picked, or the picked one is not complete,
        /// names a card the Card Library does not have or holds cards of another Soul (said in a
        /// warning). <paramref name="soul"/> is the Soul that goes with it: the one the picked deck
        /// names, or the starter deck's. Returns the line for the play log, or null when there is
        /// nothing to say.
        /// </summary>
        private string MyDeck(out DeckList deck, out SoulColor soul)
        {
            deck = null;
            DeckChoice.DefaultStarterSoul = StarterSoul;   // the deck builder shows what applies when nothing was chosen there
            DeckChoice.DefaultBotSoul = BotSoul;
            soul = DeckChoice.StarterSoulNow;
            if (!SoulDefinition.IsValid(soul)) soul = SoulColor.Red;
            var chosen = DeckChoice.Chosen;
            if (chosen == null) return null;
            string name = string.IsNullOrEmpty(chosen.name) ? "(ไม่มีชื่อ)" : chosen.name;
            if (!chosen.IsComplete)
            {
                Debug.LogWarning("GameController: the deck \"" + name + "\" chosen in the deck builder is not complete, so the starter deck is played instead.", this);
                return "เด็ค \"" + name + "\" ยังไม่ครบ · ใช้เด็คเริ่มต้นแทน";
            }
            var list = chosen.ToDeckList();
            var problems = Cards.FindProblems(list);
            if (problems.Count > 0)
            {
                Debug.LogWarning("GameController: the deck \"" + name + "\" chosen in the deck builder cannot be played with \"" + Cards.name +
                    "\", so the starter deck is played instead:\n  - " + string.Join("\n  - ", problems), this);
                return "เด็ค \"" + name + "\" ใช้กับการ์ดชุดนี้ไม่ได้ · ใช้เด็คเริ่มต้นแทน";
            }
            int foreign = chosen.CountOfOtherSouls(Cards.CreateDatabase());
            if (foreign > 0)
            {
                Debug.LogWarning("GameController: the deck \"" + name + "\" chosen in the deck builder holds " + foreign + " card(s) of another Soul than its own (" +
                    SoulDefinition.Get(chosen.Soul).Id + "), so the starter deck is played instead.", this);
                return "เด็ค \"" + name + "\" มีการ์ดของ Soul สีอื่น · ใช้เด็คเริ่มต้นแทน";
            }
            deck = list;
            soul = chosen.Soul;
            return "เด็คของคุณ: " + name;
        }

        /// <summary>
        /// The Soul of the bot for the game that is about to start: the colour chosen in the deck
        /// builder or in Bot Soul, or for Random one of the five. A game with a fixed Seed gets the
        /// same colour every time; the game's own random numbers are not used for it.
        /// </summary>
        private SoulColor PickBotSoul()
        {
            var pick = DeckChoice.BotSoulNow;
            if (pick != SoulPick.Random && SoulDefinition.IsValid((SoulColor)(int)pick)) return (SoulColor)(int)pick;
            if (Seed != 0) return (SoulColor)new Mulberry32(Seed ^ 0x534F554Cu).NextInt(SoulDefinition.Count);
            return (SoulColor)Random.Range(0, SoulDefinition.Count);
        }

        /// <summary>Leaves this game for the deck builder (DeckBuilderScene).</summary>
        public void OpenDeckBuilder()
        {
            if (string.IsNullOrEmpty(DeckBuilderScene))
            {
                Debug.LogError("GameController: \"Deck Builder Scene\" is empty. Type the name of the deck builder scene into it.", this);
                return;
            }
            if (!Application.CanStreamedLevelBeLoaded(DeckBuilderScene))
            {
                Debug.LogError("GameController: there is no scene \"" + DeckBuilderScene + "\" in the scene list of File > Build Profiles. " +
                    "Add Assets/Scenes/DeckBuilder.unity there, or fix the name in \"Deck Builder Scene\".", this);
                return;
            }
            SceneManager.LoadScene(DeckBuilderScene);
        }

        private void SetHint(string msg, bool err = false) { _hint = msg ?? ""; _hintErr = err; }

        public bool IsMyTurn => State != null && State.Current == ME && !State.Winner.HasValue && !_botBusy;

        /// <summary>
        /// One action of the player. A card (summon, boss summon, play) is announced and stays on
        /// show for Feel.MyCardShowTime before it takes effect; everything else happens at once.
        /// </summary>
        public bool DoAction(GameAction a)
        {
            FinishShow();
            bool show = Feel.MyCardShowTime > 0f && GameEngine.UsesCard(a);
            var res = show ? GameEngine.Announce(State, a) : GameEngine.Apply(State, a);
            if (!res.Ok) { SetHint(res.Reason, true); Render(); return false; }
            SetHint(""); _sel = Selection.None; ClearSoulStep();
            if (show) { _myShow = StartCoroutine(ShowMyCard()); return true; }
            Render();
            ScheduleBot();
            return true;
        }

        // ---------- a used card: on show, then its effect ----------
        // The card has been announced (State.Pending). Draws the game with it on show and waits.
        private IEnumerator ShowPending(float seconds)
        {
            PlayedCard.SetTimeLeft(1f);
            Render();
            for (float left = seconds; left > 0f; left -= Time.deltaTime)
            {
                PlayedCard.SetTimeLeft(left / seconds);
                yield return null;
            }
        }

        private IEnumerator ShowMyCard()
        {
            yield return ShowPending(Feel.MyCardShowTime);
            _myShow = null;
            ResolvePending();
        }

        private void ResolvePending()
        {
            var res = GameEngine.Resolve(State);
            if (!res.Ok) SetHint(res.Reason, true);
            Render();
            ScheduleBot();
        }

        /// <summary>
        /// A card of the player's that is still on show takes effect now. Every input of the player
        /// starts with this, so the show never makes the player wait. True when there was one.
        /// </summary>
        private bool FinishShow()
        {
            if (_myShow == null) return false;
            StopCoroutine(_myShow); _myShow = null;
            ResolvePending();
            return true;
        }

        // ---------- a trap that takes effect: face up for a moment ----------
        // Called while the events of the last action are still there. The show keeps nobody waiting:
        // the game goes on under it, and a card that is used meanwhile takes its place.
        private void QueueSprungTraps()
        {
            foreach (var ev in State.Events)
                if (ev.Type == GameEventType.TrapSprung) _sprung.Add(ev);
            if (_sprung.Count > 0 && _trapShow == null && isActiveAndEnabled) _trapShow = StartCoroutine(ShowSprungTraps());
        }

        private IEnumerator ShowSprungTraps()
        {
            while (_sprung.Count > 0)
            {
                var ev = _sprung[0]; _sprung.RemoveAt(0);
                float seconds = ev.Player == ME ? Feel.MyCardShowTime : Feel.BotCardShowTime;
                if (seconds <= 0f || State.Pending != null) continue;
                _shownTrap = ev;
                PlayedCard.SetTimeLeft(1f);
                RenderPlayedCard();
                for (float left = seconds; left > 0f && State.Pending == null; left -= Time.deltaTime)
                {
                    PlayedCard.SetTimeLeft(left / seconds);
                    yield return null;
                }
                _shownTrap = null;
            }
            _trapShow = null;
            if (State.Pending == null) RenderPlayedCard();
        }

        /// <summary>The trap that is on show because it has just taken effect, or null. Card ID in Cid, its owner in Player.</summary>
        public GameEvent ShownTrap => _shownTrap;

        private bool TakesInput()
        {
            FinishShow();
            if (!IsMyTurn) return false;
            CloseZone();   // the player moves on: the board under the zone viewer is needed again
            return true;
        }

        // ---------- bot driver ----------
        private void ScheduleBot()
        {
            if (State.Winner.HasValue || State.Current != BOT_IDX || _botBusy) return;
            _botBusy = true; _botSteps = 0; _sel = Selection.None; ClearSoulStep();
            Render();
            _botTimer = StartCoroutine(BotTick());
        }

        private IEnumerator BotTick()
        {
            yield return new WaitForSeconds(BotDelay);
            while (true)
            {
                if (State.Winner.HasValue || State.Current != BOT_IDX) { _botBusy = false; _botTimer = null; Render(); yield break; }
                var a = ++_botSteps > BotStepCap ? null : _bot.Step(State);
                ActionResult res;
                if (a != null && Feel.BotCardShowTime > 0f && GameEngine.UsesCard(a))
                {
                    // a card: on the table first, where the player can see it, and then its effect
                    res = GameEngine.Announce(State, a);
                    if (res.Ok)
                    {
                        yield return ShowPending(Feel.BotCardShowTime);
                        res = GameEngine.Resolve(State);
                    }
                }
                else res = a != null ? GameEngine.Apply(State, a) : ActionResult.Fail("no action");
                if (!res.Ok)
                {
                    Debug.LogWarning("bot action failed, advancing phase: " + a + " — " + res.Reason);
                    GameEngine.Apply(State, BotPlayer.FallbackAction(State));
                }
                Render();
                if (State.Current == BOT_IDX && !State.Winner.HasValue) yield return new WaitForSeconds(BotDelay);
                else { _botBusy = false; _botTimer = null; Render(); yield break; }
            }
        }

        // ---------- input ----------
        public void OnCell(int r, int c)
        {
            if (!TakesInput()) return;
            int uid = State.Board[r, c];
            var u = uid != 0 ? State.Units[uid] : null;
            var pl = State.Players[ME];
            if (_soulStep == SoulStep.PickAim) { OnSoulAim(r, c, u); return; }
            if (_soulStep == SoulStep.PickCard) ClearSoulStep();   // a click on the board instead of a card: the skill is dropped
            if (_sel.Kind == SelectionKind.Hand)
            {
                var inst = pl.FindInHand(_sel.Iid);
                var card = inst != null ? State.Cards[inst.Cid] : null;
                int iid = _sel.Iid;
                if (card != null && card.cardType == CardType.Monster && TrySummonClick(card, r, c, u, (sr, sc, target, choice) => GameAction.Summon(iid, sr, sc, target, choice))) return;
                if (card != null && GameEngine.NeedsTarget(State, card.cardId) && u != null && GameEngine.ValidTargets(State, ME, card.cardId).Contains(u.Uid)) { DoAction(GameAction.Play(_sel.Iid, u.Uid)); return; }
            }
            else if (_sel.Kind == SelectionKind.Boss)
            {
                if (TrySummonClick(State.Cards[pl.Boss.Inst.Cid], r, c, u, (sr, sc, target, choice) => GameAction.SummonBoss(sr, sc, target, choice))) return;
            }
            else if (_sel.Kind == SelectionKind.Unit)
            {
                var su = State.GetUnit(_sel.Uid);
                if (su != null && State.Phase == Phase.Fight)
                {
                    if (su.IsSoul)
                    {
                        if (su.Owner == ME && TrySoulCell(r, c)) return;
                    }
                    else if (GameEngine.CanUnitAct(State, su))
                    {
                        if (uid == 0 && GameEngine.MoveCells(State, su.Uid).Contains((r, c))) { DoAction(GameAction.Move(su.Uid, r, c)); return; }
                        if (IsAttackClick(su, r, c)) { DoAction(GameAction.Attack(su.Uid)); return; }
                    }
                }
            }
            // (re)select a unit, or clear
            if (u != null && u.Owner == ME)
            {
                if (_sel.Kind == SelectionKind.Unit && _sel.Uid == u.Uid) { _sel = Selection.None; SetHint(""); }
                else
                {
                    _sel = Selection.Unit(u.Uid);
                    if (State.Phase == Phase.Fight)
                    {
                        if (u.IsSoul) SetHint(SoulSelectHint());
                        else if (!GameEngine.CanUnitAct(State, u)) SetHint(GameEngine.WhyCannotAct(State, u));
                        // Root or Stun (of its card, or put on it for a while): it attacks and stays where it is
                        else if (!GameEngine.CanChangePosition(State, u.Uid)) SetHint((HasAttackClick(u)
                            ? "กดศัตรู (กรอบเหลืองหนา) เพื่อโจมตี"
                            : GameEngine.AttackRestriction(State, u) ?? NoAttackTargetHint(u)) + AttackAllNote(u) + "\nยูนิตนี้" + GameEngine.WhyCannotChangePosition(State, u.Uid));
                        // its card does not let it attack right now (Migospel alone): it can still move
                        else if (GameEngine.AttackRestriction(State, u) != null)
                            SetHint("เลือกช่องสีเหลืองเพื่อย้าย\n" + GameEngine.AttackRestriction(State, u));
                        else SetHint((HasAttackClick(u)
                            ? "เลือกช่องสีเหลืองเพื่อย้าย หรือกดศัตรู (กรอบเหลืองหนา) เพื่อโจมตี"
                            : "เลือกช่องสีเหลืองเพื่อย้าย (" + NoAttackTargetHint(u) + ")") + AttackAllNote(u));
                    }
                    else SetHint("แนวสีแดงคือแนวโจมตีของยูนิตนี้ (โจมตีได้ใน Fight phase)");
                }
            }
            else if (u != null && u.Owner != ME)
            {
                _sel = Selection.Unit(u.Uid);
                SetHint(!u.IsSoul && GameEngine.AttacksAll(State, u) ? BotAttackAllHint : "ยูนิตของบอท: แนวสีแดงคือแนวที่มันจะโจมตี");
            }
            else { _sel = Selection.None; SetHint(""); }
            Render();
        }

        // ---------- summoning: the cell, and the target of a Show off ----------
        /// <summary>
        /// A click on the board while a monster of the hand or the boss is selected. A free cell of
        /// the player's side summons there, unless the card's Show off needs a target (keywords:
        /// Show off): then the cell is only picked (white frame) and the next click names the
        /// target, or another free cell. False when the click means neither.
        /// </summary>
        /// <param name="summon">the action for (row, column, target, choice)</param>
        private bool TrySummonClick(CardDefinition card, int r, int c, Unit u, System.Func<int, int, int, int, GameAction> summon)
        {
            if (_sel.HasCell && u != null && GameEngine.ValidTargets(State, ME, card.cardId).Contains(u.Uid))
            {
                SummonOrAsk(card, _sel.Row, _sel.Col, u.Uid, summon);
                return true;
            }
            if (!GameEngine.CanPlace(State, ME, r, c)) return false;
            if (GameEngine.SummonNeedsTarget(State, ME, card.cardId))
            {
                _sel = _sel.AtCell(r, c);
                SetHint("เลือกเป้าหมายของ Show off (กรอบสีเหลือง)\n" +
                    (GameEngine.TargetsNarrowedByFamous(State, ME, card.cardId) ? KeywordText.FamousOnlyHint : "หรือกดช่องสีเขียวอื่นเพื่อเปลี่ยนช่อง"));
                Render();
                return true;
            }
            SummonOrAsk(card, r, c, GameAction.NoTarget, summon);
            return true;
        }

        /// <summary>
        /// The hint while a monster of the hand or the boss is selected and a cell is to be picked.
        /// A second line when the current Field card hits what comes onto the board (Enter Damage:
        /// Ruins): how much, and whether this unit would be destroyed by it at once.
        /// </summary>
        private string SummonHint(CardDefinition card)
        {
            string hint = card.cardType == CardType.Boss ? "เลือกช่องสีเขียวเพื่ออัญเชิญ " + card.cardName : "เลือกช่องสีเขียวในฝั่งของคุณเพื่ออัญเชิญ";
            string field = ZoneText.FieldEnterHint(State, card);
            return field.Length > 0 ? hint + "\n" + field : hint;
        }

        // ---------- summoning: the choice of a Show off (Choose one) ----------
        /// <summary>Is the box that asks which effect of a Show off to take on show?</summary>
        public bool IsChoosing => _choiceOpen;

        /// <summary>
        /// The cell (and the target) of a summon are picked. A card whose Show off is a Choose one
        /// asks which effect to take first, in a box: a button for each, and "ยกเลิก", which goes
        /// back to picking a cell with the card still selected. Any other card is summoned at once.
        /// </summary>
        private void SummonOrAsk(CardDefinition card, int r, int c, int target, System.Func<int, int, int, int, GameAction> summon)
        {
            var options = GameEngine.ShowOffOptions(State, card.cardId);
            if (options.Count == 0) { DoAction(summon(r, c, target, GameAction.NoChoice)); return; }
            var labels = new System.Collections.Generic.List<string>();
            foreach (var d in options) labels.Add(CardEffectText.Label(d));
            _sel = _sel.AtCell(r, c);   // the cell keeps its white frame under the box
            SetHint(KeywordText.ChooseOneHint);
            _choiceOpen = true;
            Render();
            Overlay.ShowChoice(KeywordText.ChooseOneTitle(card), KeywordText.ChooseOneBody(GameEngine.CellName(r, c)), labels,
                choice =>
                {
                    _choiceOpen = false;
                    Overlay.Hide();
                    DoAction(summon(r, c, target, choice));
                },
                () =>
                {
                    _choiceOpen = false;
                    Overlay.Hide();
                    _sel = _sel.Kind == SelectionKind.Boss ? Selection.Boss() : Selection.Hand(_sel.Iid);   // the cell is let go of
                    SetHint(SummonHint(card));
                    Render();
                });
        }

        /// <summary>
        /// The unit this one would hit if it attacked now; null when nothing is in its line, or its card does not let it attack
        /// right now. Null also for a unit whose attack hits every unit on the board (Attack All): AttackAllTargetsOf has those.
        /// </summary>
        private Unit AttackTargetOf(Unit u)
        {
            return u == null || GameEngine.AttackRestriction(State, u) != null || GameEngine.AttacksAll(State, u) ? null : GameEngine.FindAttackTarget(State, u.Uid);
        }

        /// <summary>What a unit with Attack All would hit if it attacked now: every other monster and boss on the board. Empty for any other unit, or while its card does not let it attack.</summary>
        private System.Collections.Generic.List<Unit> AttackAllTargetsOf(Unit u)
        {
            return u == null || GameEngine.AttackRestriction(State, u) != null || !GameEngine.AttacksAll(State, u) ? new System.Collections.Generic.List<Unit>() : GameEngine.AttackTargets(State, u);
        }

        /// <summary>
        /// Does a click on this cell order the attack of the unit? Its target, or with Attack All any enemy unit it would
        /// hit. A click on one of my own units never attacks, though that unit is hit as well: it selects it, as always.
        /// </summary>
        private bool IsAttackClick(Unit u, int r, int c)
        {
            var t = AttackTargetOf(u);
            if (t != null) return t.Row == r && t.Col == c;
            foreach (var hit in AttackAllTargetsOf(u))
                if (hit.Owner != u.Owner && hit.Row == r && hit.Col == c) return true;
            return false;
        }

        /// <summary>Is there a cell the player can click to order the attack of this unit right now?</summary>
        private bool HasAttackClick(Unit u)
        {
            if (AttackTargetOf(u) != null) return true;
            foreach (var hit in AttackAllTargetsOf(u)) if (hit.Owner != u.Owner) return true;
            return false;
        }

        public const string AttackAllHint = "การโจมตีโดนทุกยูนิตบนสนาม รวมฝั่งเรา (ไม่โดน Soul)";
        public const string BotAttackAllHint = "ยูนิตของบอท: การโจมตีของมันโดนทุกยูนิตบนสนาม (ไม่โดน Soul)";

        // the second line of the hint of a unit whose attack hits every unit on the board
        private string AttackAllNote(Unit u) => GameEngine.AttacksAll(State, u) && GameEngine.AttackRestriction(State, u) == null ? "\n" + AttackAllHint : "";

        private string NoAttackTargetHint(Unit u) => GameEngine.AttacksAll(State, u) ? "ไม่มียูนิตศัตรูให้โจมตี" : "ไม่มีเป้าหมายในแนวโจมตี";

        // ---------- the Soul's skill ----------
        private void ClearSoulStep()
        {
            _soulStep = SoulStep.None; _soulDiscard = 0; _soulWalk = null; _soulDeny = 0;
        }

        /// <summary>
        /// My Soul is selected and (r, c) was clicked: the red and the yellow Soul walk there if they
        /// can, the yellow Soul shoots what stands there if that is the target of its lane.
        /// </summary>
        private bool TrySoulCell(int r, int c)
        {
            var info = GameEngine.SoulActionInfo(State, ME);
            if (!info.CanUse) return false;
            if (info.Color == SoulColor.Red)
            {
                if (GameEngine.SoulWalkCells(State, ME).Contains((r, c))) { DoAction(GameAction.SoulSkill(r, c)); return true; }
            }
            else if (info.Color == SoulColor.Yellow)
            {
                if (GameEngine.SoulWalkCells(State, ME).Contains((r, c))) { DoAction(GameAction.SoulWalk(r, c)); return true; }
                var t = GameEngine.SoulShootTarget(State, ME);
                if (t != null && t.Row == r && t.Col == c) { DoAction(GameAction.SoulShoot()); return true; }
            }
            return false;
        }

        // what to do with my Soul once it is selected in the Fight phase
        private string SoulSelectHint()
        {
            var info = GameEngine.SoulActionInfo(State, ME);
            if (!info.CanUse) return info.Reason;
            var def = SoulDefinition.Get(info.Color);
            switch (info.Color)
            {
                case SoulColor.Red:
                    return "สกิล " + def.Name + ": เลือกช่องกรอบเหลืองรอบตัวเพื่อเดิน";
                case SoulColor.Yellow:
                    bool walk = GameEngine.SoulWalkCells(State, ME).Count > 0;
                    if (GameEngine.SoulShootTarget(State, ME) == null) return "สกิล " + def.Name + " (" + def.CostText + "): เลือกช่องกรอบเหลืองเพื่อเดิน (ไม่มีเป้าหมายในแนวยิง)";
                    return "สกิล " + def.Name + " (" + def.CostText + "): กดเป้าหมายกรอบเหลืองหนาเพื่อยิง" + (walk ? " หรือช่องกรอบเหลืองเพื่อเดิน" : "");
                default:
                    return "สกิล " + def.Name + " (" + def.CostText + "): ใช้ด้วยปุ่มที่แถบ Soul ด้านล่าง";
            }
        }

        private string SoulStepHint()
        {
            if (_soulStep == SoulStep.PickCard) return "สกิล Soul สีม่วง: เลือกการ์ดในมือ 1 ใบที่จะทิ้ง";
            var inst = State.Players[ME].FindInHand(_soulDiscard);
            string card = inst != null ? State.Cards[inst.Cid].cardName : "?";
            // keywords: Famous. The unit to keep from moving has to be a Famous one of the bot's.
            // Short: with the longest card name and the line that warns of an attack, the box holds no more
            if (GameEngine.DenyNarrowedByFamous(State, ME))
                return "ทิ้ง " + card + " · เดิน และ/หรือ ห้ามตัวที่มี Famous เคลื่อนที่ แล้วกด ยืนยัน";
            return "ทิ้ง " + card + " · เลือกช่องกรอบเหลืองเพื่อเดิน และ/หรือ ยูนิตที่จะห้ามเคลื่อนที่ แล้วกด ยืนยัน";
        }

        /// <summary>A button of the Soul bar: 0 = the left one. What it does goes by the colour of the player's Soul.</summary>
        public void OnSoulButton(int index)
        {
            if (!TakesInput()) return;
            if (_soulStep != SoulStep.None)
            {
                // the purple Soul's skill is being put together: the left button confirms, the right one drops it
                if (index == 0) ConfirmSoulSkill();
                else { ClearSoulStep(); SetHint(""); Render(); }
                return;
            }
            var info = GameEngine.SoulActionInfo(State, ME);
            if (!info.CanUse) { SetHint(info.Reason, true); Render(); return; }
            switch (info.Color)
            {
                case SoulColor.Yellow:
                    if (index == 0) DoAction(GameAction.SoulShoot());
                    else SelectMySoul();
                    break;
                case SoulColor.Purple:
                    _sel = Selection.None;
                    _soulStep = SoulStep.PickCard;
                    SetHint(SoulStepHint());
                    Render();
                    break;
                case SoulColor.Green:
                    DoAction(GameAction.SoulGreen());
                    break;
                case SoulColor.Cyan:
                    DoAction(GameAction.SoulCyan(index == 0 ? DrawSource.Deck : DrawSource.Item));
                    break;
                default:
                    SelectMySoul();
                    break;
            }
        }

        // "เดิน": the same as clicking my Soul on the board, its walk cells light up
        private void SelectMySoul()
        {
            _sel = Selection.Unit(State.Players[ME].SoulUid);
            SetHint(SoulSelectHint());
            Render();
        }

        // the purple Soul's skill, second step: a click on the board picks (or lets go of) the cell to
        // walk to or the unit to keep from moving
        private void OnSoulAim(int r, int c, Unit u)
        {
            if (u != null)
            {
                // keywords: Fear, Famous. A unit the skill may not pick stays unpicked, and the hint says why
                if (_soulDeny != u.Uid && !GameEngine.ValidDenyTargets(State, ME).Contains(u.Uid))
                {
                    SetHint(GameEngine.HasKeyword(u, CardKeyword.Fear) && u.Owner != ME ? GameEngine.FearTargetReason : GameEngine.FamousTargetReason, true);
                    Render();
                    return;
                }
                _soulDeny = _soulDeny == u.Uid ? 0 : u.Uid;
            }
            else if (GameEngine.SoulWalkCells(State, ME).Contains((r, c)))
                _soulWalk = _soulWalk.HasValue && _soulWalk.Value.r == r && _soulWalk.Value.c == c ? ((int r, int c)?)null : (r, c);
            else { SetHint("เลือกช่องกรอบเหลืองเพื่อเดิน หรือยูนิตที่จะห้ามเคลื่อนที่", true); Render(); return; }
            SetHint(SoulStepHint());
            Render();
        }

        private void ConfirmSoulSkill()
        {
            if (_soulStep != SoulStep.PickAim) { SetHint("เลือกการ์ดที่จะทิ้งก่อน", true); Render(); return; }
            if (!_soulWalk.HasValue && _soulDeny == 0) { SetHint("ต้องเดินหรือห้ามยูนิตเคลื่อนที่อย่างน้อย 1 อย่าง", true); Render(); return; }
            DoAction(GameAction.SoulPurple(_soulDiscard, _soulWalk, _soulDeny));
        }

        // the purple Soul's skill: the hand card clicked is the one to throw away (clicked again, it is let go of)
        private void OnSoulDiscard(CardInstance inst)
        {
            if (_soulStep == SoulStep.PickAim && _soulDiscard == inst.Iid) { _soulStep = SoulStep.PickCard; _soulDiscard = 0; }
            else { _soulStep = SoulStep.PickAim; _soulDiscard = inst.Iid; }
            SetHint(SoulStepHint());
            Render();
        }

        /// <param name="playable">as the hand drew the card: dimmed or not</param>
        public void OnHandCard(CardInstance inst, CardDefinition card, bool playable)
        {
            bool resolved = FinishShow();
            if (!IsMyTurn) return;
            CloseZone();
            if (_soulStep != SoulStep.None) { OnSoulDiscard(inst); return; }
            if (resolved) playable = IsPlayable(inst, card);   // the hand was drawn before the card on show took effect
            // the Fight phase takes the cards with Fast only (keywords: Fast)
            if (!GameEngine.PhaseAllows(State, card)) { SetHint(GameEngine.ActPhaseOnlyReason, true); Render(); return; }
            if (!playable) { SetHint(ReasonNotPlayable(card), true); Render(); return; }
            if (_sel.Kind == SelectionKind.Hand && _sel.Iid == inst.Iid) { _sel = Selection.None; SetHint(""); Render(); return; }
            if (card.cardType == CardType.Monster) { _sel = Selection.Hand(inst.Iid); SetHint(SummonHint(card)); }
            else if (GameEngine.NeedsTarget(State, card.cardId))
            {
                _sel = Selection.Hand(inst.Iid);
                SetHint("เลือกเป้าหมาย (กรอบสีเหลือง) บนกระดาน" + (GameEngine.TargetsNarrowedByFamous(State, ME, card.cardId) ? "\n" + KeywordText.FamousOnlyHint : ""));
            }
            else { DoAction(GameAction.Play(inst.Iid)); return; }
            Render();
        }

        private string ReasonNotPlayable(CardDefinition card)
        {
            var pl = State.Players[ME];
            int cost = card.Cost;
            if (!SoulDefinition.Allows(card.tribe, pl.Soul)) return SoulDefinition.TribeReason(card.tribe);
            if (pl.D < cost) return "D ไม่พอ (มี " + pl.D + " ต้องใช้ " + card.Cost + ")";
            if (card.cardType == CardType.Monster) return "ไม่มีช่องว่างในฝั่งของคุณ";
            if (GameEngine.NeedsTarget(State, card.cardId)) return "ไม่มีเป้าหมายที่ใช้การ์ดนี้ได้";
            return "ใช้ไม่ได้ตอนนี้";
        }

        /// <summary>One of the player's own decks was clicked: draw from it in the Draw phase.</summary>
        public void OnDeck(DrawSource source)
        {
            if (!TakesInput() || State.Phase != Phase.Draw) return;
            DoAction(GameAction.Draw(source));
        }

        public void OnBossZone()
        {
            if (!TakesInput() || State.Phase != Phase.Act) return;
            var pl = State.Players[ME];
            if (!pl.Boss.Revealed || pl.Boss.Summoned) return;
            var card = State.Cards[pl.Boss.Inst.Cid];
            if (!SoulDefinition.Allows(card.tribe, pl.Soul)) { SetHint(SoulDefinition.TribeReason(card.tribe), true); Render(); return; }
            if (pl.D < card.Cost) { SetHint("D ไม่พอสำหรับ Boss (ต้องใช้ " + card.Cost + ")", true); Render(); return; }
            if (_sel.Kind == SelectionKind.Boss) { _sel = Selection.None; SetHint(""); }
            else { _sel = Selection.Boss(); SetHint(SummonHint(card)); }
            Render();
        }

        /// <summary>The phase button: Act → Fight phase, Fight → end of turn (and "skip" when there is nothing left to draw).</summary>
        public void OnPhaseButton()
        {
            if (!TakesInput()) return;
            var pl = State.Players[ME];
            switch (State.Phase)
            {
                case Phase.Draw:
                    if (pl.Deck.Count == 0 && pl.ItemDeck.Count == 0) DoAction(GameAction.Draw(DrawSource.None));
                    break;
                case Phase.Act: DoAction(GameAction.EndAct()); break;
                case Phase.Fight: DoAction(GameAction.EndTurn()); break;
            }
        }

        public void ShowRules()
        {
            _rulesOpen = true;
            Overlay.ShowRules(() => { _rulesOpen = false; RenderOverlay(); });
        }

        // ---------- the zones: Killed, Actived, Field ----------
        private ZonePileView[] Piles => _piles ?? (_piles = new[] { KilledBot, ActivedBot, KilledMe, ActivedMe });

        /// <summary>A Killed / Actived pile was clicked: its cards are shown, or put away again if they were on show.</summary>
        public void OnZonePile(ZonePileView pile) => ToggleZone(pile.Kind, pile.Player);

        /// <summary>
        /// Opens the zone viewer on a zone, or closes it when it shows that zone already. A zone
        /// without cards has nothing to show and stays closed. Looking is not a move: it can be done
        /// at any time, also during the bot's turn. <paramref name="player"/> is not used for the Field zone.
        /// </summary>
        public void ToggleZone(ZoneKind kind, int player)
        {
            if (State == null || kind == ZoneKind.None) return;
            if (kind == ZoneKind.Field) player = ZoneText.NoPlayer;
            if (_zone == kind && _zonePlayer == player) { CloseZone(); return; }
            if (ZoneText.Count(State, kind, player) == 0) return;
            _zone = kind; _zonePlayer = player; _zoneRewind = true;
            RenderZones();
            RenderPreview();
        }

        /// <summary>Puts the zone viewer away.</summary>
        public void CloseZone()
        {
            if (_zone == ZoneKind.None) return;
            _zone = ZoneKind.None;
            RenderZones();
            RenderPreview();
        }

        private bool IsZoneOpen(ZoneKind kind, int player) => _zone == kind && (kind == ZoneKind.Field || _zonePlayer == player);

        /// <summary>The piles and the Field zone (their numbers and tooltips), and the zone viewer while it is open.</summary>
        private void RenderZones()
        {
            foreach (var pile in Piles)
            {
                bool open = IsZoneOpen(pile.Kind, pile.Player);
                pile.Render(ZoneText.Count(State, pile.Kind, pile.Player), open, ZoneText.PileTooltip(State, pile.Kind, pile.Player, open, ME));
            }
            Field.Render(State, _zone == ZoneKind.Field);
            if (_zone == ZoneKind.None) { if (ZoneViewer.IsOpen) ZoneViewer.Hide(); return; }
            Color side = _zone == ZoneKind.Field ? UiTheme.Text : _zonePlayer == ME ? UiTheme.Me : UiTheme.Bot;
            ZoneViewer.Show(ZoneText.Title(State, _zone, _zonePlayer), ZoneText.Order(State, _zone, _zonePlayer), side,
                ZoneText.Cards(State, _zone, _zonePlayer), _zoneRewind);
            _zoneRewind = false;
        }

        // ---------- render ----------
        public void Render()
        {
            if (State == null) return;
            TopBar.Render(State, BOT_IDX);
            DecksBot.Render(State, _sel, IsMyTurn, ME);
            DecksMe.Render(State, _sel, IsMyTurn, ME);
            RenderZones();
            var h = ComputeHighlights();
            var mySoul = State.SoulOf(ME);
            bool threatened = !State.Winner.HasValue && GameEngine.IsCellThreatened(State, ME, mySoul.Row, mySoul.Col);
            Board.Render(State, h, ME, threatened, Feel, Souls);
            // while the purple Soul's skill is put together, the card to throw away is the one lifted
            var handSel = _soulStep == SoulStep.PickAim ? Selection.Hand(_soulDiscard) : _sel;
            Hand.Render(State, ME, handSel, IsPlayable, OnHandCard);
            bool more = CanStillAct();
            RenderHint(threatened, more);
            RenderSoulBar();
            RenderTurnPanel(more);
            RenderPreview();
            RenderPlayedCard();
            Log.Render(State);
            RenderOverlay();
            QueueSprungTraps();
            Board.PlayEvents(State.Events);
            State.Events.Clear();
        }

        private bool IsPlayable(CardInstance inst, CardDefinition card)
        {
            var pl = State.Players[ME];
            int cost = card.Cost;
            if (IsMyTurn && _soulStep != SoulStep.None) return true;   // any card can be the one the purple Soul throws away
            if (!IsMyTurn || !GameEngine.PhaseAllows(State, card) || pl.D < cost) return false;   // Act phase; Fight phase with Fast
            if (!SoulDefinition.Allows(card.tribe, pl.Soul)) return false;   // a card of another Soul
            if (card.cardType == CardType.Monster) return GameEngine.PlaceCells(State, ME).Count > 0;
            return !GameEngine.NeedsTarget(State, card.cardId) || GameEngine.ValidTargets(State, ME, card.cardId).Count > 0;
        }

        /// <summary>Which cells to mark for the current selection.</summary>
        public Highlights ComputeHighlights()
        {
            var h = new Highlights();
            if (State.Winner.HasValue) return h;
            if (State.Pending != null)
            {
                // a card is on show: only what it is aimed at, or the cell it lands on (nothing to choose)
                // a summon with a Show off that is aimed at a unit: both
                var aim = PendingTarget();
                if (aim != null) h.Aim = Highlights.Key(aim.Row, aim.Col);
                if (State.Pending.Action.Type != ActionType.Play) h.Place.Add(Highlights.Key(State.Pending.Action.R, State.Pending.Action.C));
                return h;
            }
            bool myTurn = IsMyTurn;
            bool soulReady = myTurn && GameEngine.SoulActionInfo(State, ME).CanUse;
            if (myTurn && State.Phase == Phase.Fight)
            {
                foreach (var u in GameEngine.UnitsOf(State, ME))
                    if (u.IsSoul ? soulReady : GameEngine.CanUnitAct(State, u)) h.Selectable.Add(Highlights.Key(u.Row, u.Col));
            }
            if (myTurn && _soulStep == SoulStep.PickAim)
            {
                // the purple Soul's skill: the cells it can walk to, and the units it may pick to keep
                // from moving (keywords: Fear, Famous); what is picked so far has the white frame
                h.Choosing = true;
                foreach (var cell in GameEngine.SoulWalkCells(State, ME)) h.Move.Add(Highlights.Key(cell.r, cell.c));
                foreach (var uid in GameEngine.ValidDenyTargets(State, ME)) { var u = State.Units[uid]; h.Target.Add(Highlights.Key(u.Row, u.Col)); }
                if (_soulWalk.HasValue) h.Picked.Add(Highlights.Key(_soulWalk.Value.r, _soulWalk.Value.c));
                var denied = State.GetUnit(_soulDeny);
                if (denied != null) h.Picked.Add(Highlights.Key(denied.Row, denied.Col));
                return h;
            }
            if (_sel.IsNone) return h;
            if (_sel.Kind == SelectionKind.Hand && myTurn)
            {
                var inst = State.Players[ME].FindInHand(_sel.Iid);
                if (inst == null) return h;
                var card = State.Cards[inst.Cid];
                if (card.cardType == CardType.Monster) SummonHighlights(h, card);
                else if (GameEngine.NeedsTarget(State, card.cardId))
                {
                    h.Choosing = true;
                    foreach (var uid in GameEngine.ValidTargets(State, ME, card.cardId)) { var u = State.Units[uid]; h.Target.Add(Highlights.Key(u.Row, u.Col)); }
                }
            }
            else if (_sel.Kind == SelectionKind.Boss && myTurn)
            {
                SummonHighlights(h, State.Cards[State.Players[ME].Boss.Inst.Cid]);
            }
            else if (_sel.Kind == SelectionKind.Unit)
            {
                var u = State.GetUnit(_sel.Uid);
                if (u == null) return h;
                h.Selected = Highlights.Key(u.Row, u.Col);
                if (u.IsSoul)
                {
                    // my Soul with its skill unused: where the red and the yellow Soul can walk (the purple
                    // Soul's walk is part of the skill its button starts)
                    bool mine = soulReady && u.Owner == ME;
                    if (mine && (u.SoulColor == SoulColor.Red || u.SoulColor == SoulColor.Yellow))
                        foreach (var cell in GameEngine.SoulWalkCells(State, ME)) h.Move.Add(Highlights.Key(cell.r, cell.c));
                    if (GameEngine.SoulShoots(State, u))
                    {
                        // a Soul that shoots (yellow), mine or the bot's: its lane and what the shot would hit
                        foreach (var cell in GameEngine.AttackPath(State, u.Uid)) h.Line.Add(Highlights.Key(cell.r, cell.c));
                        var t = GameEngine.FindAttackTargetFrom(State, u.Owner, u.Row, u.Col);
                        if (t != null)
                        {
                            h.AtkTarget = Highlights.Key(t.Row, t.Col);
                            if (mine) h.Choosing = true;
                        }
                    }
                }
                else
                {
                    if (GameEngine.AttacksAll(State, u))
                    {
                        // its attack has no line: every enemy unit it would hit is framed like a target (thick),
                        // every unit of its own side that is hit as well gets the thin yellow frame
                        foreach (var hit in AttackAllTargetsOf(u))
                            if (hit.Owner != u.Owner) h.AtkTargets.Add(Highlights.Key(hit.Row, hit.Col)); else h.AlsoHit.Add(Highlights.Key(hit.Row, hit.Col));
                    }
                    else foreach (var cell in GameEngine.AttackPath(State, u.Uid)) h.Line.Add(Highlights.Key(cell.r, cell.c));
                    var t = AttackTargetOf(u);   // none while its card does not let it attack
                    if (t != null) h.AtkTarget = Highlights.Key(t.Row, t.Col);
                    // my monster that can still act (Fight phase): its attack target and the cells it can
                    // move to are the choice; any other unit only shows where it would attack
                    if (myTurn && u.Owner == ME && GameEngine.CanUnitAct(State, u))
                    {
                        h.Choosing = true;
                        foreach (var cell in GameEngine.MoveCells(State, u.Uid)) h.Move.Add(Highlights.Key(cell.r, cell.c));
                    }
                }
            }
            return h;
        }

        // A monster of the hand or the boss is selected: the cells it can be summoned on. Once the
        // cell is picked (white frame) because its Show off needs a target, the units that can be
        // picked as that target as well.
        private void SummonHighlights(Highlights h, CardDefinition card)
        {
            foreach (var cell in GameEngine.PlaceCells(State, ME)) h.Place.Add(Highlights.Key(cell.r, cell.c));
            if (!_sel.HasCell) return;
            h.Choosing = true;
            h.Picked.Add(Highlights.Key(_sel.Row, _sel.Col));
            foreach (var uid in GameEngine.ValidTargets(State, ME, card.cardId)) { var u = State.Units[uid]; h.Target.Add(Highlights.Key(u.Row, u.Col)); }
        }

        private static string Tag(Color c) => "<color=#" + ColorUtility.ToHtmlStringRGB(c) + ">";

        /// <summary>The hint above the phase button: what to do in this phase, or the answer to the last click.</summary>
        /// <param name="more">CanStillAct(): false once the phase button is the only thing left to press</param>
        private void RenderHint(bool threatened, bool more)
        {
            string msg;
            Color color = UiTheme.Muted;
            if (State.Winner.HasValue) msg = "เกมจบแล้ว";
            else if (State.Pending != null) { msg = PendingHint(); color = UiTheme.Text; }
            else if (State.Current == BOT_IDX) msg = "บอทกำลังเล่น…";
            else
            {
                var pl = State.Players[ME];
                if (!string.IsNullOrEmpty(_hint))
                {
                    msg = _hint;
                    if (_hintErr) color = UiTheme.Soul;
                }
                else if (State.Phase == Phase.Draw)
                {
                    msg = pl.Deck.Count + pl.ItemDeck.Count > 0
                        ? "เริ่มเทิร์นของคุณ: กดเด็คหลักหรือไอเทมเด็คของคุณ (มุมล่างซ้าย) เพื่อจั่วการ์ด 1 ใบ"
                        : "ไม่มีการ์ดเหลือให้จั่ว กดปุ่มมุมล่างขวาเพื่อข้าม";
                }
                else if (State.Phase == Phase.Act)
                    msg = more ? "Act phase: กดการ์ดในมือเพื่ออัญเชิญ/ใช้ (ใช้ D) ทำได้จนกว่าจะพอใจ แล้วกดปุ่มมุมล่างขวา"
                        : "ไม่มีการ์ดที่ใช้ได้แล้ว กดปุ่มสีชมพูมุมล่างขวาเพื่อไปต่อ";
                else
                    // broken by hand into three lines: with the Soul warning below it this is the longest hint,
                    // and the hint box holds four lines
                    msg = more ? "Fight phase: กดมอนสเตอร์\nเพื่อย้าย/โจมตี (1 อย่างต่อตัว)\nหรือใช้สกิล Soul ที่แถบด้านล่าง"
                        : "ไม่มียูนิตที่ทำอะไรได้แล้ว กดปุ่มสีชมพูมุมล่างขวาเพื่อจบเทิร์น";
                if (State.Phase == Phase.Fight && threatened)
                    msg += "\n" + Tag(UiTheme.Warn) + "Soul ของคุณอยู่ในแนวโจมตีของบอท</color>";
            }
            HintText.text = msg;
            HintText.color = color;
        }

        /// <summary>
        /// Whether the player can do anything in this phase besides pressing the phase button:
        /// play a card or summon the boss (Act phase), move or attack with a monster, use the
        /// Soul skill or a card with Fast (Fight phase).
        /// </summary>
        public bool CanStillAct()
        {
            if (!IsMyTurn) return false;
            var pl = State.Players[ME];
            if (State.Phase == Phase.Act)
            {
                foreach (var inst in pl.Hand)
                    if (IsPlayable(inst, State.Cards[inst.Cid])) return true;
                var boss = pl.Boss;
                var bossCard = State.Cards[boss.Inst.Cid];
                return boss.Revealed && !boss.Summoned && pl.D >= bossCard.Cost && SoulDefinition.Allows(bossCard.tribe, pl.Soul)
                    && GameEngine.PlaceCells(State, ME).Count > 0;
            }
            if (State.Phase == Phase.Fight)
            {
                if (GameEngine.SoulActionInfo(State, ME).CanUse) return true;   // the Soul's skill, in any of its forms
                foreach (var u in GameEngine.UnitsOf(State, ME))
                {
                    if (!u.IsSoul && GameEngine.CanUnitAct(State, u)
                        && (GameEngine.MoveCells(State, u.Uid).Count > 0 || AttackTargetOf(u) != null)) return true;
                }
                foreach (var inst in pl.Hand)
                    if (IsPlayable(inst, State.Cards[inst.Cid])) return true;   // a card with Fast
            }
            return false;
        }

        /// <summary>
        /// The Soul bar: the player's Soul, the cost of its skill, and the buttons of the skill for
        /// its colour. A button that cannot be pressed is grey and its tooltip says why.
        /// </summary>
        private void RenderSoulBar()
        {
            var pl = State.Players[ME];
            var soul = State.SoulOf(ME);
            var def = SoulDefinition.Get(pl.Soul);
            bool over = State.Winner.HasValue;
            bool used = !over && State.Current == ME && State.Phase == Phase.Fight && soul.SkillUsed;
            var art = SoulArtOf(pl.Soul);
            string label = used ? "ใช้แล้ว" : def.CostText;
            if (art == null) label = def.ColorName + " · " + label;   // no picture to tell the colour by
            SoulBar.RenderInfo(art, label, used ? UiTheme.Muted : UiTheme.Dt, SoulText.Tooltip(pl.Soul));

            if (_soulStep != SoulStep.None)
            {
                bool picked = _soulStep == SoulStep.PickAim && (_soulWalk.HasValue || _soulDeny != 0);
                string todo = _soulStep == SoulStep.PickCard ? "เลือกการ์ดในมือที่จะทิ้งก่อน" : "เลือกช่องที่จะเดิน หรือยูนิตที่จะห้ามเคลื่อนที่ก่อน";
                SoulBar.RenderButton(0, "ยืนยัน", picked, Tip("ยืนยัน", picked ? "ทิ้งการ์ดแล้วใช้สกิลตามที่เลือกไว้" : todo));
                SoulBar.RenderButton(1, "ยกเลิก", true, Tip("ยกเลิก", "ไม่ใช้สกิลตอนนี้ · ยังไม่มีอะไรถูกทิ้ง"));
                return;
            }

            // why the skill cannot be used at all right now; null when it can
            var info = GameEngine.SoulActionInfo(State, ME);
            string why = info.Reason;
            if (!over && State.Current != ME) why = "ยังไม่ถึงเทิร์นของคุณ";
            else if (!over && _botBusy) why = "รอบอทเล่นให้จบก่อน";
            bool can = why == null;
            string cost = " (" + def.CostText + ")";
            switch (pl.Soul)
            {
                case SoulColor.Yellow:
                {
                    var target = GameEngine.SoulShootTarget(State, ME);
                    string noWalk = GameEngine.CanChangePosition(State, soul.Uid) ? "ไม่มีช่องว่างให้เดิน" : "Soul " + GameEngine.WhyCannotChangePosition(State, soul.Uid);
                    bool walk = GameEngine.SoulWalkCells(State, ME).Count > 0;
                    SoulBar.RenderButton(0, "ยิง", can && target != null, Tip("ยิง" + cost,
                        why ?? (target != null ? "ยิง " + target.Name + " ในแนวหน้า " + def.Damage + " ดาเมจ" : "ไม่มีเป้าหมายในแนวยิง")));
                    SoulBar.RenderButton(1, "เดิน", can && walk, Tip("เดิน" + cost, why ?? (walk ? "เลือกช่องกรอบเหลือง บน/ล่าง/ซ้าย/ขวา ของ Soul" : noWalk)));
                    break;
                }
                case SoulColor.Purple:
                    SoulBar.RenderButton(0, "ใช้สกิล", can, Tip("ใช้สกิล" + cost, why ?? SoulText.Detail(pl.Soul)));
                    SoulBar.RenderButton(1, null, false);
                    break;
                case SoulColor.Green:
                    SoulBar.RenderButton(0, "ตั้งโล่", can, Tip("ตั้งโล่" + cost, why ?? SoulText.Detail(pl.Soul)));
                    SoulBar.RenderButton(1, null, false);
                    break;
                case SoulColor.Cyan:
                    SoulBar.RenderButton(0, "จั่วเด็ค", can && pl.Deck.Count > 0, Tip("จั่วเด็ค" + cost,
                        why ?? (pl.Deck.Count > 0 ? "จั่วจากเด็คหลัก 1 ใบ แล้ววาร์ปไปช่องว่างสุ่ม" : "เด็คหลักหมดแล้ว")));
                    SoulBar.RenderButton(1, "จั่วไอเทม", can && pl.ItemDeck.Count > 0, Tip("จั่วไอเทม" + cost,
                        why ?? (pl.ItemDeck.Count > 0 ? "จั่วจากไอเทมเด็ค 1 ใบ แล้ววาร์ปไปช่องว่างสุ่ม" : "ไอเทมเด็คหมดแล้ว")));
                    break;
                default:
                    SoulBar.RenderButton(0, "เดิน", can, Tip("เดิน" + cost, why ?? "เลือกช่องกรอบเหลืองรอบ Soul (8 ทิศ)"));
                    SoulBar.RenderButton(1, null, false);
                    break;
            }
        }

        private static string Tip(string title, string text) => "<b>" + title + "</b>\n" + text;

        /// <summary>
        /// The player's D and what the phase button does right now. The button is orange while
        /// something else can still be done and pink once it is the only thing left to press
        /// (nothing else can be done in the phase, or there is nothing to draw).
        /// </summary>
        /// <param name="more">CanStillAct()</param>
        private void RenderTurnPanel(bool more)
        {
            var pl = State.Players[ME];
            TurnPanel.RenderD(pl.D, pl.MaxD);
            if (State.Winner.HasValue) { TurnPanel.RenderPhase("เกมจบแล้ว", "", false); return; }
            if (!IsMyTurn) { TurnPanel.RenderPhase("เทิร์นของบอท", "รอบอทเล่นให้จบ", false); return; }
            Urge done = more ? Urge.None : Urge.Forced;
            switch (State.Phase)
            {
                case Phase.Draw:
                    if (pl.Deck.Count == 0 && pl.ItemDeck.Count == 0) TurnPanel.RenderPhase("ข้ามการจั่ว", "ไม่มีการ์ดเหลือให้จั่ว", true, Urge.Forced);
                    else TurnPanel.RenderPhase("Draw Phase", "จั่วการ์ดจากเด็คของคุณก่อน", false);
                    break;
                case Phase.Act:
                    if (State.TurnNumber == 1) TurnPanel.RenderPhase("End Phase", "เทิร์นแรกไม่มี Fight · กดจบเทิร์น", true, done);   // has to fit one line of the button
                    else TurnPanel.RenderPhase("Fight Phase", "กดเพื่อเข้าสู่ Fight Phase", true, done);
                    break;
                case Phase.Fight:
                    TurnPanel.RenderPhase("End Phase", "กดเพื่อจบเทิร์น", true, done);
                    break;
                default:
                    TurnPanel.RenderPhase("", "", false);
                    break;
            }
        }

        /// <summary>
        /// The large card at the top right: the card the pointer is on (a card in the zone viewer,
        /// hand card, unit on the board, a known boss, the field card), otherwise the selected one,
        /// otherwise nothing.
        /// </summary>
        public void RenderPreview()
        {
            if (State == null || Preview == null) return;
            var inZone = ZoneViewer != null ? ZoneViewer.HoveredCard : null;
            if (inZone != null) { Preview.ShowCard(inZone.Card, inZone.Note); return; }
            var hovered = Hand.HoveredCard;
            if (hovered != null) { Preview.ShowCard(State.Cards[hovered.Cid], "ในมือของคุณ"); return; }
            if (Board.TryGetHoveredCell(out int r, out int c) && ShowUnit(State.UnitAt(r, c))) return;
            if (DecksMe.IsBossHovered && ShowBoss(ME)) return;
            if (DecksBot.IsBossHovered && ShowBoss(BOT_IDX)) return;
            if (Field.IsCardHovered) { Preview.ShowCard(State.Cards[State.FieldCard.Cid], "ปัจจุบัน"); return; }

            if (_sel.Kind == SelectionKind.Hand)
            {
                var inst = State.Players[ME].FindInHand(_sel.Iid);
                if (inst != null) { Preview.ShowCard(State.Cards[inst.Cid], "ในมือของคุณ"); return; }
            }
            else if (_sel.Kind == SelectionKind.Unit)
            {
                if (ShowUnit(State.GetUnit(_sel.Uid))) return;
            }
            else if (_sel.Kind == SelectionKind.Boss)
            {
                if (ShowBoss(ME)) return;
            }
            Preview.Clear();
        }

        private bool ShowUnit(Unit u)
        {
            if (u == null) return false;
            string note = "ของ" + State.Players[u.Owner].Name;
            string status = SoulText.StatusLine(State, u);
            if (u.IsSoul) { Preview.ShowSoul(u, SoulArtOf(u.SoulColor), note, status); return true; }
            // the ATK it attacks with right now; when that is not what its card says, or it may not attack, a line says so
            int atk = GameEngine.EffectiveAtk(State, u);
            bool cannotAttack = GameEngine.AttackRestriction(State, u) != null;
            string live = KeywordText.AtkLine(u.Atk, atk, cannotAttack);
            if (live != null) status = string.IsNullOrEmpty(status) ? live : live + " · " + status;
            Preview.ShowUnit(State.Cards[u.Cid], u, note, status, atk, cannotAttack);
            return true;
        }

        // the bot's boss stays hidden until it is face up
        private bool ShowBoss(int p)
        {
            var pl = State.Players[p];
            if (p != ME && !pl.Boss.Revealed) return false;
            Preview.ShowCard(State.Cards[pl.Boss.Inst.Cid], "ของ" + pl.Name);
            return true;
        }

        // ---------- the card on show (State.Pending) ----------
        private void RenderPlayedCard()
        {
            var pc = State.Pending;
            if (pc == null)
            {
                // nothing is being used: a trap that has just taken effect is shown face up for a moment
                if (_shownTrap != null)
                    PlayedCard.Show(State.Cards[_shownTrap.Cid], State.Players[_shownTrap.Player].Name + KeywordText.TrapSprungTitle, _shownTrap.Player == ME ? UiTheme.Me : UiTheme.Bot);
                else if (PlayedCard.IsShowing) PlayedCard.Hide();
                return;
            }
            var card = State.Cards[pc.Inst.Cid];
            string who = State.Players[pc.Player].Name;
            Color side = pc.Player == ME ? UiTheme.Me : UiTheme.Bot;
            if (pc.Action.Type == ActionType.Play && card.Has(CardKeyword.Trap))
            {
                // a trap is put down face down: the player sees their own, of the bot's only that there is one
                if (pc.Player == ME) PlayedCard.Show(card, who + KeywordText.TrapSetTitle, side);
                else PlayedCard.ShowHidden(who + KeywordText.TrapSetTitle, side, KeywordText.HiddenTrapName, "Trap · คว่ำอยู่",
                    KeywordText.HiddenTrapText(State.Players[1 - pc.Player].Name));
                return;
            }
            string how = pc.Action.Type == ActionType.Play ? "ใช้การ์ด" : pc.Action.Type == ActionType.SummonBoss ? "อัญเชิญ BOSS" : "อัญเชิญ";
            PlayedCard.Show(card, who + how, side);
        }

        /// <summary>
        /// The unit the card on show is aimed at: its target, the Soul of the side that used it for
        /// a card that heals that Soul, or for a summon the target of the card's Show off. Null for
        /// any other summon, for a trap (which is aimed at nothing yet) and for a card with no such unit.
        /// </summary>
        private Unit PendingTarget()
        {
            var pc = State.Pending;
            if (pc == null) return null;
            var card = State.Cards[pc.Inst.Cid];
            if (pc.Action.Type != ActionType.Play)
                return card.SingleEffectOn(CardKeyword.ShowOff) && card.EffectNeedsTarget ? State.GetUnit(pc.Action.Target) : null;
            if (card.Has(CardKeyword.Trap)) return null;
            if (pc.Action.Target != GameAction.NoTarget) return State.GetUnit(pc.Action.Target);
            return card.effectKind == EffectKind.HealFull ? State.SoulOf(pc.Player) : null;
        }

        // the hint while a card is on show: who used what, and on what or where
        private string PendingHint()
        {
            var pc = State.Pending;
            string who = State.Players[pc.Player].Name;
            var definition = State.Cards[pc.Inst.Cid];
            string card = definition.cardName;
            var aim = PendingTarget();
            if (pc.Action.Type != ActionType.Play)
            {
                string at = who + "อัญเชิญ " + card + "\nลงที่ช่อง " + GameEngine.CellName(pc.Action.R, pc.Action.C);
                // what was picked for its Choose one, on a line of its own after the target
                var options = GameEngine.ShowOffOptions(State, definition.cardId);
                string picked = pc.Action.Choice >= 0 && pc.Action.Choice < options.Count
                    ? KeywordText.ChosenPrefix + CardEffectText.Label(options[pc.Action.Choice]) : null;
                // the target of its Show off on a line of its own: the hint box holds four
                if (aim == null) return picked == null ? at : at + " · " + picked;
                return at + " · เป้าหมาย:\n" + aim.Name + " ของ" + State.Players[aim.Owner].Name + " (" + GameEngine.CellName(aim.Row, aim.Col) + ")"
                    + (picked == null ? "" : "\n" + picked);
            }
            if (definition.Has(CardKeyword.Trap))
            {
                // the bot's trap lies face down: neither its name nor what it waits for is said
                string other = State.Players[1 - pc.Player].Name;
                return pc.Player == ME ? who + "วางกับดัก " + card + "\n" + KeywordText.TrapWaits(definition, other)
                    : who + "วางกับดัก 1 ใบ (คว่ำอยู่)\n" + KeywordText.HiddenTrapWaits(other);
            }
            if (aim == null) return who + "ใช้ " + card;
            return who + "ใช้ " + card + "\nเป้าหมาย: " + aim.Name + " ของ" + State.Players[aim.Owner].Name + " (" + GameEngine.CellName(aim.Row, aim.Col) + ")";
        }

        private void RenderOverlay()
        {
            if (_rulesOpen || _choiceOpen) return;
            if (!State.Winner.HasValue) { if (Overlay.IsVisible) Overlay.Hide(); return; }
            Overlay.ShowGameOver(State.Winner.Value == ME, State.TurnNumber, NewGame);
        }
    }
}
