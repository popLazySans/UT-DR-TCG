// DeckBuilderController.cs — runs the deck builder (Assets/Scenes/DeckBuilder.unity). It sits
// on the scene's "DeckBuilder" object and gets its three pages through the Inspector:
//   ListPage  the saved decks, a new deck, which deck the next game is played with
//   SoulPage  the five Souls to choose from
//   EditPage  one deck: its name, its Soul, the card pool to pick from, what the deck holds
// A deck is made for one Soul: "new deck" asks for the Soul first (SoulPage), and only then
// opens the edit page. Any card may be put in any number of times while its part of the deck
// has room (main deck 30 Monster/Action, field 3, boss 1; no items: they are bought in the shop
// during the game, Rules.ItemShop, so the pool's Item button only lists them, words only, with
// their price, and the item the heart is on is shown in the card preview), except a card that
// belongs to another Soul (CardDefinition.tribe). A right click on a pool card puts it into the
// deck; a left click shows it large in the middle of the screen with the cards it has to do
// with (CardZoomView, CardDefinition.RelatedCards). A deck can be saved at any time, and played
// once every part is full. Playing sets DeckChoice.Chosen and opens the game scene, where the
// player plays that deck with its Soul and the bot the starter deck.
// The same Soul page chooses the Soul the starter deck is played with and the Soul of the bot
// (DeckChoice.StarterSoul / BotSoul); like the chosen deck, these last until the game is closed.
//
// The decks are files: one <id>.json per deck in Application.persistentDataPath/<Save Folder Name>
// (DeckStore). Nothing is written until the player saves.
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class DeckBuilderController : MonoBehaviour
    {
        [Header("Card data")]
        [Tooltip("The cards that can be put into a deck (Assets/Cards/Card Library.asset), the same asset the Game scene plays with")]
        public CardLibrary Cards;
        [Tooltip("The pictures of the five Souls (Assets/Souls/Soul Library.asset), the same asset the Game scene shows. Empty = the Souls are shown without a picture")]
        [OptionalReference] public SoulLibrary Souls;

        [Header("Saving")]
        [Tooltip("Folder the decks are saved in, inside Application.persistentDataPath: one .json file per deck")]
        public string SaveFolderName = "Decks";

        [Header("Scenes")]
        [Tooltip("Name of the game scene, opened by \"กลับไปที่เกม\" and by playing a deck. It has to be in the scene list of File > Build Profiles")]
        public string GameScene = "Game";

        [Header("Pages (objects of the DeckBuilder scene)")]
        public DeckListPageView ListPage;
        [Tooltip("The five Souls to choose from: before a new deck, for the starter deck, for the bot")]
        public SoulPickPageView SoulPage;
        public DeckEditPageView EditPage;

        /// <summary>
        /// For tests: a folder to use instead of the one in persistentDataPath, so that a test never
        /// reads or writes the player's decks. Set it before the scene starts.
        /// </summary>
        public static string SaveFolderOverride;

        public const string DefaultName = "เด็คใหม่";
        /// <summary>What the edit page says when a new deck is opened. Short: it shares the top bar with a Soul's name (the left button is in the hint of the empty card preview).</summary>
        public const string ClickHint = "คลิกขวาเพื่อใส่ลงเด็ค";
        public const int NameLimit = 20;

        public DeckStore Store { get; private set; }
        /// <summary>The deck on the edit page (a copy: the saved one changes only on Save), or null.</summary>
        public SavedDeck Editing { get; private set; }
        /// <summary>The decks on the list page, the last saved first.</summary>
        public List<SavedDeck> Decks { get; private set; } = new List<SavedDeck>();
        public CardDatabase Database { get; private set; }
        /// <summary>Every card that can go into a deck, in the order the pool shows them.</summary>
        public List<CardDefinition> Pool { get; } = new List<CardDefinition>();
        /// <summary>Every item, to look at under the pool's Item button (no deck holds one): the cheapest first, as in the shop.</summary>
        public List<CardDefinition> Items { get; } = new List<CardDefinition>();
        public bool IsEditing => EditPage != null && EditPage.gameObject.activeSelf;
        /// <summary>What the Soul page is open for.</summary>
        public enum SoulChoice { None, NewDeck, StarterDeck, Bot, EditedDeck }
        /// <summary>What a Soul is being chosen for right now; None while the Soul page is closed.</summary>
        public SoulChoice Choosing { get; private set; }
        /// <summary>The deck on the edit page differs from what was saved (or, for a new deck, from the empty one).</summary>
        public bool IsDirty => Editing != null && !Editing.SameContentAs(_baseline);

        private SavedDeck _baseline;     // the edited deck as it was last saved / opened
        private bool _onDisk;            // the edited deck has a file
        private bool _confirmBack, _confirmDelete;
        private CardDefinition _previewed;

        private void Start()
        {
            KeywordText.ShownHealCount = 0;   // no game on screen: a card that counts heals shows 0
            if (ListPage == null || EditPage == null || SoulPage == null)
            {
                Debug.LogError("DeckBuilderController: a page reference is missing. Assign \"List Page\", \"Soul Page\" and \"Edit Page\" in the Inspector, " +
                    "or restore the default UI with the menu UTCG > Rebuild Deck Builder UI.", this);
                enabled = false;
                return;
            }
            if (Cards == null)
            {
                Debug.LogError("DeckBuilderController: no card data. Assign the Card Library asset (Assets/Cards) to \"Cards\" in the Inspector.", this);
                enabled = false;
                return;
            }
            var problems = Cards.FindProblems();
            if (problems.Count > 0)
            {
                Debug.LogError("DeckBuilderController: the card data in \"" + Cards.name + "\" cannot be used:\n  - " + string.Join("\n  - ", problems), Cards);
                enabled = false;
                return;
            }
            Database = Cards.CreateDatabase();
            Pool.Clear();
            Items.Clear();
            foreach (var card in Database.All)
            {
                if (card.token) continue;   // a token (Dummy) is put on the board by a card: no deck holds it
                if (SavedDeck.TrySectionOf(card.cardType, out _)) Pool.Add(card);
                else if (card.cardType == CardType.Item) Items.Add(card);
            }
            Pool.Sort(DeckText.Compare);
            Items.Sort(ItemText.ComparePrice);

            Store = new DeckStore(FolderPath());

            ListPage.NewClicked += NewDeck;
            ListPage.BackClicked += BackToGame;
            ListPage.UseStarterClicked += UseStarterDeck;
            ListPage.StarterSoulClicked += ChooseStarterSoul;
            ListPage.BotSoulClicked += ChooseBotSoul;
            SoulPage.BackClicked += CloseSoulPage;
            SoulPage.Picked += PickSoul;
            EditPage.Summary.SoulClicked += ChooseDeckSoul;
            EditPage.BackClicked += OnBack;
            EditPage.DeleteClicked += OnDelete;
            EditPage.SaveClicked += () => Save();
            EditPage.PlayClicked += SaveAndPlay;
            EditPage.NameChanged += Rename;
            EditPage.Pool.Changed += OnPoolChanged;
            EditPage.Pool.HoverChanged += RenderPreview;
            EditPage.Pool.ItemPicked += ShowInPreview;
            EditPage.Contents.HoverChanged += RenderPreview;
            EditPage.NameInput.characterLimit = NameLimit;
            if (EditPage.Zoom == null)
                Debug.LogWarning("DeckBuilderController: the edit page has no \"Zoom\", so a left click on a pool card only shows it in the card preview. " +
                    "The menu UTCG > Add Card Zoom To Deck Builder puts it into the scene.", this);
            if (Souls == null)
                Debug.LogWarning("DeckBuilderController: \"Souls\" is empty, so the Souls are shown without a picture. Assign the Soul Library asset " +
                    "(Assets/Souls) to it, or let the menu UTCG > Rebuild Deck Builder UI do that.", this);

            ShowList();
        }

        private Sprite SoulArtOf(SoulColor colour) => Souls != null ? Souls.ArtOf(colour) : null;

        private string FolderPath()
        {
            if (!string.IsNullOrEmpty(SaveFolderOverride)) return SaveFolderOverride;
            string folder = string.IsNullOrWhiteSpace(SaveFolderName) ? "Decks" : SaveFolderName.Trim();
            return Path.Combine(Application.persistentDataPath, folder);
        }

        /// <summary>Uses another folder from now on and shows the list of the decks in it (tests).</summary>
        public void UseFolder(string folder)
        {
            Store = new DeckStore(folder);
            ShowList();
        }

        // =====================================================================
        // list page
        // =====================================================================

        /// <summary>Reads the decks again and shows the list page.</summary>
        public void ShowList(string message = null, bool warn = false)
        {
            Editing = null; _baseline = null;
            Choosing = SoulChoice.None;
            EditPage.gameObject.SetActive(false);
            SoulPage.gameObject.SetActive(false);
            ListPage.gameObject.SetActive(true);

            var problems = new List<string>();
            Decks = Store.LoadAll(problems);
            var chosen = DeckChoice.Chosen;
            if (chosen != null)   // the newest saved version of the deck in use, or none if it is gone
            {
                var saved = Decks.Find(d => d.id == chosen.id);
                DeckChoice.Chosen = saved != null ? saved.Clone() : null;
            }
            ListPage.Render(Decks, DeckChoice.Chosen, EditDeck, PlayDeck, Souls, Database, DeckChoice.StarterSoulNow, DeckChoice.BotSoulNow);
            ListPage.SetFolder(Store.Folder);
            if (problems.Count > 0)
            {
                Debug.LogWarning("DeckBuilderController: " + problems.Count + " file(s) in " + Store.Folder + " could not be read and are left alone:\n  - " + string.Join("\n  - ", problems), this);
                ListPage.SetMessage("อ่านไฟล์เด็คไม่ได้ " + problems.Count + " ไฟล์ (รายละเอียดอยู่ใน Console) · " + (message ?? ""), true);
            }
            else ListPage.SetMessage(message, warn);
        }

        /// <summary>A new deck starts with its Soul: opens the Soul page, and the edit page once a Soul is picked.</summary>
        public void NewDeck() => OpenSoulPage(SoulChoice.NewDeck);

        /// <summary>Opens the edit page with a new, empty deck for this Soul.</summary>
        public void NewDeck(SoulColor soul) => OpenEditor(SavedDeck.CreateNew(NewName(), soul), false);

        /// <summary>Opens the Soul page to choose the Soul the starter deck is played with.</summary>
        public void ChooseStarterSoul() => OpenSoulPage(SoulChoice.StarterDeck);

        /// <summary>Opens the Soul page to choose the Soul of the bot (one colour, or another one each game).</summary>
        public void ChooseBotSoul() => OpenSoulPage(SoulChoice.Bot);

        /// <summary>Opens the Soul page to give the deck on the edit page another Soul.</summary>
        public void ChooseDeckSoul()
        {
            if (Editing == null) return;
            Disarm();
            OpenSoulPage(SoulChoice.EditedDeck);
        }

        private void OpenSoulPage(SoulChoice what)
        {
            Choosing = what;
            ListPage.gameObject.SetActive(false);
            EditPage.gameObject.SetActive(false);
            SoulPage.gameObject.SetActive(true);
            switch (what)
            {
                case SoulChoice.StarterDeck:
                    SoulPage.Show("เลือก Soul ที่ใช้กับเด็คเริ่มต้น", Souls, (SoulPick)(int)DeckChoice.StarterSoulNow, false);
                    break;
                case SoulChoice.Bot:
                    SoulPage.Show("เลือก Soul ของบอท · ตอนนี้: " + SoulText.PickName(DeckChoice.BotSoulNow), Souls, DeckChoice.BotSoulNow, true);
                    break;
                case SoulChoice.EditedDeck:
                    SoulPage.Show("เปลี่ยน Soul ของเด็คนี้", Souls, (SoulPick)(int)Editing.Soul, false);
                    break;
                default:
                    SoulPage.Show("เด็คใหม่: เลือก Soul ที่จะใช้กับเด็คนี้ก่อน", Souls, null, false);
                    break;
            }
        }

        /// <summary>The Soul picked on the Soul page: what happens next goes by what the page was opened for.</summary>
        public void PickSoul(SoulPick pick)
        {
            bool random = pick == SoulPick.Random;
            var colour = random ? SoulColor.Red : (SoulColor)(int)pick;
            if (!random && !SoulDefinition.IsValid(colour)) return;
            string name = random ? SoulText.PickName(pick) : SoulDefinition.Get(colour).Name;
            switch (Choosing)
            {
                case SoulChoice.NewDeck:
                    if (random) return;
                    Choosing = SoulChoice.None;
                    SoulPage.gameObject.SetActive(false);
                    NewDeck(colour);
                    EditPage.SetMessage(name + " · " + ClickHint);
                    break;
                case SoulChoice.StarterDeck:
                    if (random) return;
                    DeckChoice.StarterSoul = colour;
                    ShowList("เด็คเริ่มต้นใช้ " + name);
                    break;
                case SoulChoice.Bot:
                    DeckChoice.BotSoul = pick;
                    ShowList(random ? "บอทสุ่มสี Soul ทุกเกม" : "บอทใช้ " + name);
                    break;
                case SoulChoice.EditedDeck:
                    if (random || Editing == null) return;
                    Editing.Soul = colour;
                    ReturnToEditor();
                    int other = Editing.CountOfOtherSouls(Database);
                    if (other > 0) EditPage.SetMessage("เปลี่ยน Soul แล้ว · มีการ์ดสีอื่น " + other + " ใบ", true);   // what to do about it is under the deck's counts
                    else EditPage.SetMessage("เปลี่ยนเป็น " + name);
                    break;
            }
        }

        /// <summary>Leaves the Soul page with nothing chosen: back to the page it was opened from.</summary>
        public void CloseSoulPage()
        {
            if (Choosing == SoulChoice.EditedDeck && Editing != null) ReturnToEditor();
            else ShowList();
        }

        // back from the Soul page to the deck that is being edited, as it was left
        private void ReturnToEditor()
        {
            Choosing = SoulChoice.None;
            SoulPage.gameObject.SetActive(false);
            EditPage.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            RenderEdit();
        }

        public void EditDeck(SavedDeck deck) => OpenEditor(deck.Clone(), true);

        /// <summary>Plays the next games with this deck and opens the game. Nothing happens for a deck that is not complete or holds cards of another Soul.</summary>
        public void PlayDeck(SavedDeck deck)
        {
            if (deck == null || !deck.IsComplete || deck.CountOfOtherSouls(Database) > 0) return;
            DeckChoice.Chosen = deck.Clone();
            LoadScene(GameScene);
        }

        public void UseStarterDeck()
        {
            DeckChoice.Chosen = null;
            ShowList("เกมต่อไปใช้เด็คเริ่มต้น");
        }

        public void BackToGame() => LoadScene(GameScene);

        // "เด็คใหม่", or "เด็คใหม่ 2", "เด็คใหม่ 3"... when that name is taken
        private string NewName()
        {
            var taken = new HashSet<string>();
            foreach (var d in Decks) taken.Add(d.name);
            if (!taken.Contains(DefaultName)) return DefaultName;
            for (int i = 2; ; i++)
                if (!taken.Contains(DefaultName + " " + i)) return DefaultName + " " + i;
        }

        // =====================================================================
        // edit page
        // =====================================================================

        private void OpenEditor(SavedDeck deck, bool onDisk)
        {
            Editing = deck;
            _baseline = deck.Clone();
            _onDisk = onDisk;
            _confirmBack = _confirmDelete = false;
            _previewed = null;
            Choosing = SoulChoice.None;
            ListPage.gameObject.SetActive(false);
            SoulPage.gameObject.SetActive(false);
            EditPage.gameObject.SetActive(true);
            EditPage.SetName(deck.name);
            EditPage.SetMessage(onDisk ? "" : ClickHint);
            Canvas.ForceUpdateCanvases();   // the page was hidden: let its layout run before the bars are sized
            RenderEdit();
            EditPage.Preview.Clear();
            ShowPickedItem();
        }

        /// <summary>Puts one more copy of the card into the deck, if its part has room.</summary>
        public bool AddCard(CardDefinition card)
        {
            if (Editing == null || card == null) return false;
            Disarm();
            if (!Editing.Add(card))
            {
                if (!Editing.Allows(card)) EditPage.SetMessage(SoulDefinition.TribeReason(card.tribe), true);
                else if (SavedDeck.TrySectionOf(card.cardType, out var section))
                    EditPage.SetMessage(DeckText.SectionName(section) + " เต็มแล้ว (" + Editing.Count(section) + "/" + SavedDeck.Capacity(section) + ") · เอาใบอื่นออกก่อน", true);
                RenderEdit();
                return false;
            }
            EditPage.SetMessage("");
            ShowInPreview(card);
            RenderEdit();
            return true;
        }

        /// <summary>
        /// Looks at a card of the pool (a left click): the card in full in the middle of the screen,
        /// over the darkened page, with the cards it has to do with beside it. Nothing changes in the deck.
        /// </summary>
        public void ViewCard(CardDefinition card)
        {
            if (Editing == null || card == null) return;
            ShowInPreview(card);
            if (EditPage.Zoom == null) return;
            int inDeck = Editing.CountOf(card.cardId);
            EditPage.Zoom.Show(card, inDeck > 0 ? "ในเด็ค " + inDeck : null, card.RelatedCards);
        }

        /// <summary>Takes one copy of the card out of the deck.</summary>
        public bool RemoveCard(float cardId)
        {
            if (Editing == null) return false;
            Disarm();
            bool removed = Editing.Remove(cardId);
            EditPage.SetMessage("");
            RenderEdit();
            return removed;
        }

        public void Rename(string name)
        {
            if (Editing == null) return;
            Disarm();
            Editing.name = name ?? "";
            RenderButtons();
        }

        /// <summary>Writes the deck to its file. Returns false when writing failed (said on the page).</summary>
        public bool Save()
        {
            if (Editing == null) return false;
            Disarm();
            Editing.name = string.IsNullOrWhiteSpace(Editing.name) ? NewName() : Editing.name.Trim();
            EditPage.SetName(Editing.name);
            try
            {
                Store.Save(Editing);
            }
            catch (System.Exception e)
            {
                Debug.LogError("DeckBuilderController: could not save the deck to " + Store.PathOf(Editing.id) + ": " + e.Message, this);
                EditPage.SetMessage("บันทึกไม่สำเร็จ: " + e.Message, true);
                RenderButtons();
                return false;
            }
            _baseline = Editing.Clone();
            _onDisk = true;
            if (DeckChoice.Chosen != null && DeckChoice.Chosen.id == Editing.id) DeckChoice.Chosen = Editing.Clone();
            EditPage.SetMessage(Editing.IsComplete ? "บันทึกแล้ว" : "บันทึกแล้ว · ยังไม่ครบ จึงยังเล่นไม่ได้");
            RenderButtons();
            return true;
        }

        public void SaveAndPlay()
        {
            if (Editing == null || !Editing.IsComplete || Editing.CountOfOtherSouls(Database) > 0) return;
            if (!Save()) return;
            PlayDeck(Editing);
        }

        private void OnBack()
        {
            if (Editing == null) return;
            if (IsDirty && !_confirmBack)
            {
                _confirmBack = true; _confirmDelete = false;
                EditPage.SetMessage("ยังไม่ได้บันทึก · กดอีกครั้งเพื่อออก", true);
                RenderButtons();
                return;
            }
            ShowList();
        }

        private void OnDelete()
        {
            if (Editing == null) return;
            if (!_confirmDelete)
            {
                _confirmDelete = true; _confirmBack = false;
                EditPage.SetMessage(_onDisk ? "กดอีกครั้งเพื่อลบไฟล์ของเด็คนี้" : "ยังไม่ได้บันทึก · กดอีกครั้งเพื่อทิ้ง", true);
                RenderButtons();
                return;
            }
            string name = Editing.name;
            if (_onDisk)
            {
                try { Store.Delete(Editing.id); }
                catch (System.Exception e)
                {
                    Debug.LogError("DeckBuilderController: could not delete " + Store.PathOf(Editing.id) + ": " + e.Message, this);
                    EditPage.SetMessage("ลบไม่สำเร็จ: " + e.Message, true);
                    _confirmDelete = false;
                    RenderButtons();
                    return;
                }
            }
            if (DeckChoice.Chosen != null && DeckChoice.Chosen.id == Editing.id) DeckChoice.Chosen = null;
            ShowList((_onDisk ? "ลบ \"" : "ทิ้ง \"") + name + "\" แล้ว");
        }

        // a press of anything else cancels a pending "press again"
        private void Disarm()
        {
            if (!_confirmBack && !_confirmDelete) return;
            _confirmBack = _confirmDelete = false;
            EditPage.SetMessage("");
        }

        private void RenderEdit()
        {
            EditPage.Summary.Render(Editing, Database, SoulArtOf(Editing.Soul));
            RenderPool();
            EditPage.Contents.Render(Editing, Database, id => RemoveCard(id), card => AddCard(card));
            RenderButtons();
            if (_previewed != null && EditPage.Preview.IsShowing) ShowInPreview(_previewed);   // its "ในเด็ค N" follows
        }

        private void RenderPool()
        {
            if (Editing == null) return;
            EditPage.Pool.Render(Pool, Items, Editing, card => AddCard(card), card => ViewCard(card));
        }

        // a type button or the search: the pool again, and with the items listed, the one the heart is on in the preview
        private void OnPoolChanged()
        {
            RenderPool();
            ShowPickedItem();
        }

        private void ShowPickedItem()
        {
            if (Editing != null && EditPage.Pool.ShowsItems && EditPage.Pool.PickedItem != null) ShowInPreview(EditPage.Pool.PickedItem);
        }

        private void RenderButtons()
        {
            EditPage.SetButtons(IsDirty, Editing.IsComplete && EditPage.Summary.UnknownCount == 0 && EditPage.Summary.OtherSoulCount == 0, _confirmBack, _confirmDelete);
        }

        // the card under the pointer; the last one stays on show when the pointer leaves
        private void RenderPreview()
        {
            var card = EditPage.Pool.HoveredCard ?? EditPage.Contents.HoveredCard;
            if (card != null) ShowInPreview(card);
        }

        private void ShowInPreview(CardDefinition card)
        {
            if (card == null) return;
            _previewed = card;
            if (card.cardType == CardType.Item)   // no deck holds one: no picture (items are words), its price in place of "ในเด็ค N"
            {
                EditPage.Preview.ShowItem(card, ItemText.PreviewPrice(card));
                return;
            }
            int inDeck = Editing != null ? Editing.CountOf(card.cardId) : 0;
            EditPage.Preview.ShowCard(card, inDeck > 0 ? "ในเด็ค " + inDeck : null);
        }

        // =====================================================================
        // scenes
        // =====================================================================

        private void LoadScene(string scene)
        {
            if (string.IsNullOrEmpty(scene) || !Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError("DeckBuilderController: there is no scene \"" + scene + "\" in the scene list of File > Build Profiles. " +
                    "Add Assets/Scenes/Game.unity there, or fix the name in \"Game Scene\".", this);
                if (IsEditing) EditPage.SetMessage("เปิดฉากเกมไม่ได้ (ดู Console)", true);
                else ListPage.SetMessage("เปิดฉากเกมไม่ได้ (ดู Console)", true);
                return;
            }
            SceneManager.LoadScene(scene);
        }
    }
}
