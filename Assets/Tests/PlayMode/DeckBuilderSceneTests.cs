// DeckBuilderSceneTests.cs — proves the deck builder authored in Assets/Scenes/DeckBuilder.unity
// is wired up and can be used through its own buttons: start a deck, pick cards from the pool
// (filters and search: a right click puts a card in, a left click shows it large with its related
// cards), watch the counts and the gauge, save, edit, delete. Every test points
// the deck builder at a temporary folder (DeckBuilderController.SaveFolderOverride), so the
// player's own decks are never read or written.
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UTCG.Core;
using UTCG.Presentation;

namespace UTCG.Tests.PlayMode
{
    public class DeckBuilderSceneTests
    {
#if UNITY_EDITOR
        private Scene _scene;
        private string _folder;

        private IEnumerator LoadDeckBuilder()
        {
            _folder = Path.Combine(Path.GetTempPath(), "utcg-deckbuilder-test-" + System.Guid.NewGuid().ToString("N"));
            DeckBuilderController.SaveFolderOverride = _folder;
            DeckChoice.Chosen = null;
            DeckChoice.StarterSoul = null;
            DeckChoice.BotSoul = null;
            DeckChoice.DefaultStarterSoul = SoulColor.Red;
            DeckChoice.DefaultBotSoul = SoulPick.Random;
            _scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/DeckBuilder.unity", new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            yield return null;
            Assert.IsTrue(_scene.isLoaded);
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
            DeckBuilderController.SaveFolderOverride = null;
            DeckChoice.Chosen = null;
            DeckChoice.StarterSoul = null;
            DeckChoice.BotSoul = null;
            if (_folder != null && Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        private static DeckBuilderController Controller()
        {
            var ctrl = Object.FindFirstObjectByType<DeckBuilderController>();
            Assert.IsNotNull(ctrl, "the scene has a DeckBuilderController");
            Assert.IsTrue(ctrl.enabled, "the controller disables itself when a reference or the card data is missing");
            return ctrl;
        }

        private static CardDefinition CardOf(DeckBuilderController ctrl, float id) => ctrl.Database[id];

        /// <summary>"+ สร้างเด็คใหม่", then the tile of this Soul on the Soul page: the edit page opens.</summary>
        private static void StartDeck(DeckBuilderController ctrl, SoulColor soul = SoulColor.Red)
        {
            ctrl.ListPage.NewButton.onClick.Invoke();
            Assert.AreEqual(DeckBuilderController.SoulChoice.NewDeck, ctrl.Choosing, "a new deck asks for its Soul first");
            Assert.IsTrue(ctrl.SoulPage.gameObject.activeSelf);
            Assert.IsFalse(ctrl.IsEditing, "no deck is being built before the Soul is chosen");
            ctrl.SoulPage.TileOf(soul).PickButton.onClick.Invoke();
            Assert.IsTrue(ctrl.IsEditing, "picking the Soul opens the edit page");
            Assert.AreEqual(soul, ctrl.Editing.Soul);
        }

        private static PointerEventData Press(PointerEventData.InputButton button) => new PointerEventData(EventSystem.current) { button = button };

        /// <summary>Clicks the card in the pool with the right mouse button, as the player does to put it into the deck.</summary>
        private static void Click(DeckBuilderController ctrl, float id, int times = 1)
        {
            var view = ctrl.EditPage.Pool.ViewOf(CardOf(ctrl, id));
            Assert.IsNotNull(view, "card " + id + " is in the pool");
            Assert.IsNotNull(view.RightClick, "a pool card hears the right mouse button");
            for (int i = 0; i < times; i++) view.RightClick.OnPointerClick(Press(PointerEventData.InputButton.Right));
        }

        /// <summary>Clicks the card in the pool with the left mouse button, as the player does to look at it.</summary>
        private static void Look(DeckBuilderController ctrl, CardDefinition card)
        {
            var view = ctrl.EditPage.Pool.ViewOf(card);
            Assert.IsNotNull(view, card.cardName + " is in the pool");
            view.Card.Button.onClick.Invoke();
        }

        [UnityTest]
        public IEnumerator LeftClick_ShowsTheCardInTheMiddleWithItsRelatedCards_AndRightClick_PutsItIntoTheDeck()
        {
            yield return LoadDeckBuilder();
            var ctrl = Controller();
            var page = ctrl.EditPage;
            StartDeck(ctrl);
            yield return null;
            var zoom = page.Zoom;
            Assert.IsNotNull(zoom, "the edit page has the card zoom (UTCG > Add Card Zoom To Deck Builder)");
            Assert.IsFalse(zoom.IsShowing, "nothing is looked at yet");
            Assert.AreEqual(zoom.Related.Length, zoom.RelatedSlots.Length);
            Assert.Greater(zoom.Related.Length, 0, "there is room for related cards");
            StringAssert.Contains(DeckBuilderController.ClickHint, page.MessageText.text, "a new deck says which mouse button puts a card in");

            // the left button: the card in the middle of the screen, nothing goes into the deck
            var dog = CardOf(ctrl, CardDatabase.AnnoyingDog);
            Look(ctrl, dog);
            Assert.IsTrue(zoom.IsShowing);
            Assert.AreSame(dog, zoom.Shown);
            Assert.AreEqual(dog.cardName, zoom.Main.NameText.text);
            Assert.AreEqual(0, ctrl.Editing.CountOf(dog.cardId), "looking at a card does not put it into the deck");
            Assert.IsFalse(ctrl.IsDirty);
            Assert.AreEqual(dog.RelatedCards.Count, zoom.ShownRelated.Count);
            var dim = zoom.Panel.GetComponent<UnityEngine.UI.Image>();
            Assert.IsTrue(dim.raycastTarget, "the dark layer takes the clicks: nothing under it can be pressed");
            Assert.Greater(dim.color.a, 0.5f, "the page behind is darkened");
            Canvas.ForceUpdateCanvases();
            var screen = WorldRect((RectTransform)zoom.Panel.transform);
            Assert.IsTrue(Inside(WorldRect((RectTransform)page.Pool.transform), screen), "the dark layer covers the page");
            var main = WorldRect((RectTransform)zoom.Main.transform);
            if (dog.RelatedCards.Count == 0) Assert.AreEqual(screen.center.x, main.center.x, 1f, "a card alone stands in the middle");
            Assert.AreEqual(screen.center.y, main.center.y, 40f);

            // any click closes it; so does leaving the page
            zoom.OnPointerClick(Press(PointerEventData.InputButton.Left));
            Assert.IsFalse(zoom.IsShowing);
            Assert.IsNull(zoom.Shown);
            Look(ctrl, dog);
            zoom.OnPointerClick(Press(PointerEventData.InputButton.Right));
            Assert.IsFalse(zoom.IsShowing, "the right button closes it too");
            Assert.AreEqual(0, ctrl.Editing.CountOf(dog.cardId));

            // the right button: into the deck, and the card is not put on show; the left one on the same component does nothing
            Click(ctrl, CardDatabase.AnnoyingDog, 2);
            Assert.AreEqual(2, ctrl.Editing.CountOf(dog.cardId));
            Assert.IsFalse(zoom.IsShowing);
            page.Pool.ViewOf(dog).RightClick.OnPointerClick(Press(PointerEventData.InputButton.Left));
            Assert.AreEqual(2, ctrl.Editing.CountOf(dog.cardId), "only the right button puts a card in");
            Look(ctrl, dog);
            StringAssert.Contains("ในเด็ค 2", zoom.Main.TypeText.text, "the large card says how many copies the deck holds");
            zoom.Hide();

            // a card that names other cards shows them beside it: the token a card summons is no card of the pool, and is shown all the same
            CardDefinition summoner = null, most = null;
            foreach (var card in ctrl.Pool)
            {
                if (summoner == null && card.effectKind == EffectKind.SummonToken && card.effectCard != null) summoner = card;
                if (most == null || card.RelatedCards.Count > most.RelatedCards.Count) most = card;
            }
            Assert.IsNotNull(summoner, "the library has a card that summons a token");
            Look(ctrl, summoner);
            Assert.AreSame(summoner, zoom.Shown);
            CollectionAssert.Contains(zoom.ShownRelated, summoner.effectCard, summoner.cardName + " shows " + summoner.effectCard.cardName);
            Assert.IsFalse(ctrl.Pool.Contains(summoner.effectCard), "a token is not in the pool");
            int at = summoner.RelatedCards.IndexOf(summoner.effectCard);
            Assert.IsTrue(zoom.RelatedSlots[at].activeSelf);
            Assert.AreEqual(summoner.effectCard.cardName, zoom.Related[at].NameText.text);
            Debug.Log("deck builder: " + summoner.cardName + " is shown with " + summoner.effectCard.cardName);
            zoom.Hide();

            // the card with the most related cards: one face each, side by side on the screen, none over another; an item is words
            Look(ctrl, most);
            int shown = Mathf.Min(most.RelatedCards.Count, zoom.Related.Length);
            Assert.AreEqual(shown, zoom.ShownRelated.Count);
            Canvas.ForceUpdateCanvases();
            yield return null;
            var last = WorldRect((RectTransform)zoom.Main.transform);
            Assert.IsTrue(Inside(last, screen), "the card is on the screen");
            for (int i = 0; i < zoom.Related.Length; i++)
            {
                Assert.AreEqual(i < shown, zoom.RelatedSlots[i].activeSelf, "related slot " + i);
                if (i >= shown) continue;
                var other = most.RelatedCards[i];
                Assert.AreEqual(other.cardName, zoom.Related[i].NameText.text);
                if (other.cardType == CardType.Item)
                {
                    Assert.IsFalse(zoom.Related[i].ArtImage.enabled, "an item has no picture");
                    StringAssert.Contains(ItemText.PreviewPrice(other), zoom.Related[i].TypeText.text);
                }
                var rect = WorldRect((RectTransform)zoom.Related[i].transform);
                Assert.IsTrue(Inside(rect, screen), other.cardName + " is on the screen");
                Assert.GreaterOrEqual(rect.xMin, last.xMax - 0.5f, other.cardName + " stands right of the card before it");
                last = rect;
            }
            Debug.Log("deck builder: " + most.cardName + " is shown with " + shown + " related card(s)");

            // the page is left with the card on show: it is gone when the page comes back
            Assert.IsTrue(zoom.IsShowing);
            ctrl.ShowList();
            StartDeck(ctrl);
            Assert.IsFalse(zoom.IsShowing);
        }

        [UnityTest]
        public IEnumerator DeckBuilderScene_IsWiredUp_AndStartsOnTheList()
        {
            yield return LoadDeckBuilder();
            var ctrl = Controller();
            Assert.AreEqual(_scene, ctrl.gameObject.scene);
            Assert.AreEqual(_folder, ctrl.Store.Folder, "tests use their own folder");
            Assert.IsTrue(ctrl.ListPage.gameObject.activeSelf, "the first page is the list of decks");
            Assert.IsFalse(ctrl.EditPage.gameObject.activeSelf);
            Assert.IsNotNull(ctrl.SoulPage, "the page the Soul is chosen on");
            Assert.IsFalse(ctrl.SoulPage.gameObject.activeSelf);
            Assert.IsNotNull(ctrl.Souls, "the controller has the Soul Library asset");
            Assert.AreEqual(SoulDefinition.Count, ctrl.SoulPage.Tiles.Length, "one tile for each Soul");
            Assert.IsTrue(ctrl.ListPage.EmptyText.gameObject.activeSelf, "no deck saved yet");
            StringAssert.Contains(_folder, ctrl.ListPage.FolderText.text, "the page says where decks are saved");
            StringAssert.Contains("เด็คเริ่มต้น", ctrl.ListPage.InUseText.text);
            Assert.IsFalse(ctrl.ListPage.UseStarterButton.interactable, "the starter deck is already in use");
            Assert.IsFalse(Directory.Exists(_folder), "opening the deck builder writes nothing");

            Assert.IsTrue(Application.CanStreamedLevelBeLoaded(ctrl.GameScene), "the game scene \"" + ctrl.GameScene + "\" is in the scene list, so the deck builder can open it");
            int items = 0, tokens = 0;
            foreach (var card in ctrl.Cards.cards) if (card != null && card.cardType == CardType.Item) items++;
            foreach (var card in ctrl.Cards.cards) if (card != null && card.token) tokens++;
            Assert.Greater(items, 0, "the library has items");
            Assert.AreEqual(ctrl.Cards.cards.Count - items - tokens, ctrl.Pool.Count, "every card of the library but the items (bought in the shop) and the tokens (a card brings them) can be picked");
            Assert.AreEqual(items, ctrl.Items.Count, "the items are there to look at (the Item button)");
            Assert.AreEqual(CardPoolView.FilterCount, ctrl.EditPage.Pool.FilterButtons.Length);
            Assert.AreEqual(CostGaugeView.Columns, ctrl.EditPage.Summary.Gauge.Bars.Length);
        }

        [UnityTest]
        public IEnumerator ThePool_ShowsEachCardsPicture_AndACardWithASpriteSheetMoves()
        {
            yield return LoadDeckBuilder();
            var ctrl = Controller();
            var page = ctrl.EditPage;
            StartDeck(ctrl);
            yield return null;
            yield return null;
            // whatever picture the library's cards have: the pool card and the big card show it
            CardDefinition moving = null;
            int shown = 0;
            foreach (var card in ctrl.Cards.cards)
            {
                var view = page.Pool.ViewOf(card);
                if (view == null || !view.gameObject.activeInHierarchy) continue;
                shown++;
                Assert.AreSame(CardArt.SpriteNow(card), view.Card.ArtImage.sprite, card.cardName + ": the pool card shows the card's picture");
                Assert.AreEqual(card.StillArt != null, view.Card.ArtImage.enabled, card.cardName);
                if (moving == null && card.HasArtAnimation && card.artAnimation.loop && card.artAnimation.FrameCount > 1) moving = card;
            }
            Assert.Greater(shown, 0, "the pool shows cards");
            if (moving == null) { Debug.Log("deck builder: no card of the library has a looping sprite sheet, nothing moves"); yield break; }

            // a card with a sprite sheet: its pool card and the big card move, in step
            page.Preview.ShowCard(moving);
            var pool = page.Pool.ViewOf(moving).Card.ArtImage;
            var face = page.Preview.Face.ArtImage;
            var seen = new HashSet<Sprite>();
            float longest = 0f;   // a frame may be held for seconds: wait as long as the slowest frame of this sheet
            foreach (var frame in moving.artAnimation.frames) longest = Mathf.Max(longest, frame.seconds);
            float end = Time.unscaledTime + longest + 2f;
            while (Time.unscaledTime < end && seen.Count < 2)
            {
                Assert.AreSame(moving.artAnimation.SpriteAt(CardArt.Now), pool.sprite, moving.cardName + ": the frame of this moment");
                Assert.AreSame(pool.sprite, face.sprite, "the big card shows the same frame");
                seen.Add(pool.sprite);
                yield return null;
            }
            Assert.AreEqual(2, seen.Count, moving.cardName + " moved in the pool");
            Debug.Log("deck builder: " + moving.cardName + " moves in the pool and on the big card (" + moving.artAnimation.name + ")");
        }

        [UnityTest]
        public IEnumerator NewDeck_PickCards_Save_ThenItIsOnTheList()
        {
            yield return LoadDeckBuilder();
            var ctrl = Controller();
            var page = ctrl.EditPage;
            StartDeck(ctrl);
            yield return null;
            Assert.IsTrue(ctrl.IsEditing);
            Assert.AreEqual("เด็คใหม่", page.NameInput.text);
            Assert.AreEqual(ctrl.Pool.Count, page.Pool.Visible.Count, "the pool shows every card");
            Assert.AreEqual("0/30", page.Summary.MainCountText.text);
            Assert.IsFalse(page.PlayButton.interactable, "an empty deck cannot be played");
            yield return null;
            foreach (var g in page.PlayButton.GetComponent<ButtonSkin>().Graphics)
                Assert.AreEqual(UiTheme.LineStrong, g.color, "a button that cannot be pressed is grey, not orange");
            foreach (var g in page.SaveButton.GetComponent<ButtonSkin>().Graphics)
                Assert.AreEqual(UiTheme.Button, g.color, "one that can is orange");

            // the main deck: 18 + 12, and one more is refused
            Click(ctrl, CardDatabase.AnnoyingDog, 18);
            Click(ctrl, CardDatabase.JustActing, 12);
            Assert.AreEqual("30/30", page.Summary.MainCountText.text);
            Assert.AreEqual("Monster 18 ใบ", page.Summary.MonsterText.text);
            Assert.AreEqual("Action 12 ใบ", page.Summary.ActionText.text);
            int dogCost = CardOf(ctrl, CardDatabase.AnnoyingDog).Cost;
            Assert.AreEqual(18, page.Summary.Gauge.Shown[CostGaugeView.ColumnOf(dogCost)], "the gauge counts the monsters by D");
            Click(ctrl, CardDatabase.AnnoyingDog);
            Assert.AreEqual(18, ctrl.Editing.CountOf(CardDatabase.AnnoyingDog), "a full part takes no more");
            StringAssert.Contains("เต็มแล้ว", page.MessageText.text);
            var dogView = page.Pool.ViewOf(CardOf(ctrl, CardDatabase.AnnoyingDog));
            Assert.AreEqual("ในเด็ค 18", dogView.CountText.text, "the pool says how many copies are in the deck");
            Assert.Less(dogView.Card.Group.alpha, 1f, "a card whose part is full is dimmed");

            // the contents: one line per card, - and + work
            var rows = page.Contents.RowsOf(DeckSection.Main);
            Assert.AreEqual(2, rows.Count);
            var dogRow = rows.Find(r => r.CardId == CardDatabase.AnnoyingDog);
            Assert.AreEqual("x18", dogRow.CountText.text);
            dogRow.MinusButton.onClick.Invoke();
            Assert.AreEqual("29/30", page.Summary.MainCountText.text);
            page.Contents.RowsOf(DeckSection.Main).Find(r => r.CardId == CardDatabase.AnnoyingDog).PlusButton.onClick.Invoke();
            Assert.AreEqual("30/30", page.Summary.MainCountText.text);

            // the other parts (no items: they are bought in the shop)
            Click(ctrl, CardDatabase.StrangeForest, 3);
            Assert.IsFalse(page.PlayButton.interactable, "no boss yet");
            Click(ctrl, CardDatabase.BiggerAnnoyingDog);
            Assert.IsTrue(ctrl.Editing.IsComplete);
            Assert.IsTrue(page.PlayButton.interactable, "a complete deck can be played");
            Assert.AreEqual("Boss 1/1", page.Summary.BossText.text);
            Assert.AreEqual(1, page.Contents.RowsOf(DeckSection.Boss).Count);

            // name, then save: the Save button is pink while there is something to save
            page.NameInput.text = "หมาล้วน";
            Assert.AreEqual("หมาล้วน", ctrl.Editing.name);
            Assert.IsTrue(ctrl.IsDirty);
            Assert.AreEqual(UiTheme.Forced, page.SaveSkin.Normal);
            page.SaveButton.onClick.Invoke();
            Assert.IsFalse(ctrl.IsDirty);
            Assert.AreEqual(UiTheme.Button, page.SaveSkin.Normal);
            Assert.IsTrue(File.Exists(Path.Combine(_folder, ctrl.Editing.id + ".json")), "saved as <id>.json in the folder");

            page.BackButton.onClick.Invoke();
            yield return null;
            Assert.IsFalse(ctrl.IsEditing, "nothing unsaved: Back goes straight to the list");
            var tiles = ctrl.ListPage.Tiles;
            Assert.AreEqual(1, tiles.Count);
            Assert.AreEqual("หมาล้วน", tiles[0].NameText.text);
            StringAssert.Contains("พร้อมเล่น", tiles[0].StatusText.text);
            StringAssert.Contains(SoulDefinition.Get(SoulColor.Red).Name, tiles[0].StatusText.text, "the tile names the deck's Soul");
            Assert.IsTrue(tiles[0].PlayButton.interactable);
            Assert.IsFalse(ctrl.ListPage.EmptyText.gameObject.activeSelf);

            // edit it again: what was saved comes back
            tiles[0].EditButton.onClick.Invoke();
            Assert.IsTrue(ctrl.IsEditing);
            Assert.AreEqual("หมาล้วน", page.NameInput.text);
            Assert.AreEqual(18, ctrl.Editing.CountOf(CardDatabase.AnnoyingDog));
            Assert.IsFalse(ctrl.IsDirty);
        }

        [UnityTest]
        public IEnumerator Filters_AndSearch_NarrowThePool()
        {
            yield return LoadDeckBuilder();
            var ctrl = Controller();
            var pool = ctrl.EditPage.Pool;
            StartDeck(ctrl);
            yield return null;

            // items are bought in the shop of the game: no deck holds one, so no card of the pool is an item
            // (the Item button lists them in words instead: TheItemButton_ListsEveryItem...)
            Assert.IsNull(pool.ViewOf(CardOf(ctrl, CardDatabase.Pie)), "no item in the pool");
            Assert.IsNull(pool.ViewOf(CardOf(ctrl, CardDatabase.DogBone)));
            foreach (var card in pool.Visible) Assert.AreNotEqual(CardType.Item, card.cardType);
            for (int i = 0; i < CardPoolView.FilterCount; i++)
                Assert.IsTrue(pool.FilterButtons[i].gameObject.activeSelf, (CardPoolView.Filter)i + " filter");
            var contents = ctrl.EditPage.Contents;
            Assert.IsFalse(contents.Headers[(int)DeckSection.Item].gameObject.activeSelf, "no item part in the deck");
            Assert.IsTrue(contents.Headers[(int)DeckSection.Main].gameObject.activeSelf);
            Assert.IsFalse(ctrl.EditPage.Summary.ItemText.gameObject.activeSelf, "the summary counts no items");

            pool.FilterButtons[(int)CardPoolView.Filter.Monster].onClick.Invoke();
            Assert.Greater(pool.Visible.Count, 0);
            foreach (var card in pool.Visible) Assert.AreEqual(CardType.Monster, card.cardType);
            Assert.AreEqual(UiTheme.Text, pool.FilterButtons[(int)CardPoolView.Filter.Monster].GetComponent<ButtonSkin>().Normal, "the chosen filter is white");
            Assert.AreEqual(UiTheme.Button, pool.FilterButtons[0].GetComponent<ButtonSkin>().Normal);

            pool.FilterButtons[(int)CardPoolView.Filter.All].onClick.Invoke();
            var forest = CardOf(ctrl, CardDatabase.StrangeForest);
            pool.SearchInput.text = forest.cardName.Substring(0, 5).ToLowerInvariant();
            Assert.Contains(forest, (System.Collections.ICollection)pool.Visible, "the search finds a card by name, in any case");
            foreach (var card in pool.Visible) Assert.IsTrue(CardPoolView.Matches(card, CardPoolView.Filter.All, pool.Search));

            var dog = CardOf(ctrl, CardDatabase.AnnoyingDog);
            pool.SearchInput.text = "D" + dog.Cost;
            Assert.Contains(dog, (System.Collections.ICollection)pool.Visible, "\"D1\" finds the cards that cost 1");

            pool.SearchInput.text = "no card is called this";
            Assert.AreEqual(0, pool.Visible.Count);
            Assert.IsTrue(pool.EmptyText.gameObject.activeSelf);
            pool.SearchInput.text = "";
            Assert.AreEqual(ctrl.Pool.Count, pool.Visible.Count);
        }

        [UnityTest]
        public IEnumerator TheItemButton_ListsEveryItem_InWords_WithItsPrice_AndNoneGoesIntoTheDeck()
        {
            yield return LoadDeckBuilder();
            var ctrl = Controller();
            var page = ctrl.EditPage;
            var pool = page.Pool;
            StartDeck(ctrl);
            yield return null;
            Assert.IsTrue(pool.CardsRoot.activeSelf, "the cards are shown first");
            Assert.IsFalse(pool.ItemsRoot.activeSelf);
            Assert.IsFalse(page.Preview.IsShowing);

            pool.FilterButtons[(int)CardPoolView.Filter.Item].onClick.Invoke();
            yield return null;
            Assert.IsTrue(pool.ShowsItems);
            Assert.IsFalse(pool.CardsRoot.activeSelf, "the list of items takes the place of the cards");
            Assert.IsTrue(pool.ItemsRoot.activeSelf);
            Assert.AreEqual(0, pool.Visible.Count, "no card is shown");
            Assert.AreEqual(UiTheme.Text, pool.FilterButtons[(int)CardPoolView.Filter.Item].GetComponent<ButtonSkin>().Normal, "the chosen button is white");
            Assert.AreEqual(0, pool.ItemsRoot.GetComponentsInChildren<CardView>(true).Length, "words only: no card, no picture");

            // every item of the library, the cheapest first as in the shop: a line each, name and price
            var items = new List<CardDefinition>();
            foreach (var card in ctrl.Cards.cards) if (card != null && card.cardType == CardType.Item) items.Add(card);
            Assert.Greater(items.Count, 0);
            CollectionAssert.AreEquivalent(items, (System.Collections.ICollection)pool.VisibleItems);
            for (int i = 1; i < pool.VisibleItems.Count; i++)
                Assert.LessOrEqual(pool.VisibleItems[i - 1].Price, pool.VisibleItems[i].Price, "the cheapest first");
            Assert.AreEqual(ItemText.PoolCount(items.Count, items.Count), pool.ResultText.text);
            var bone = CardOf(ctrl, CardDatabase.DogBone);
            var pie = CardOf(ctrl, CardDatabase.Pie);
            Assert.AreEqual(bone, pool.VisibleItems[0], "Dog Bone (1 G) before Pie (4 G)");
            foreach (var item in pool.VisibleItems)
            {
                var row = pool.RowOf(item);
                Assert.IsNotNull(row, item.cardName + " has a line");
                Assert.IsTrue(row.gameObject.activeInHierarchy);
                Assert.AreEqual(item.cardName, row.Label.text);
                Assert.AreEqual(ItemText.Gold(item.Price), row.Count.text, "its price in the shop on the right");
            }
            Assert.AreEqual("1 G", pool.RowOf(bone).Count.text);
            Assert.AreEqual("4 G", pool.RowOf(pie).Count.text);
            Assert.AreEqual(ItemText.PoolNote, pool.ItemNoteText.text, "under the list: where items come from");
            Assert.IsFalse(pool.ItemEmptyText.gameObject.activeSelf);

            // the heart starts on the first item, and the preview shows it: no picture, its price on the type line
            Assert.AreEqual(bone, pool.PickedItem);
            Assert.IsTrue(pool.RowOf(bone).Heart.enabled);
            Assert.IsFalse(pool.RowOf(pie).Heart.enabled);
            Assert.AreEqual(UiTheme.ButtonLit, pool.RowOf(bone).Label.color);
            Assert.AreEqual(UiTheme.Text, pool.RowOf(pie).Label.color);
            Assert.IsTrue(page.Preview.IsShowing);
            Assert.AreEqual(bone.cardName, page.Preview.ShownName);
            StringAssert.Contains(ItemText.PreviewPrice(bone), page.Preview.Face.TypeText.text);
            Assert.IsFalse(page.Preview.Face.ArtImage.enabled, "an item has no picture");

            // a click puts the heart on another item, which the preview shows; nothing goes into the deck
            pool.RowOf(pie).Button.onClick.Invoke();
            Assert.AreEqual(pie, pool.PickedItem);
            Assert.IsTrue(pool.RowOf(pie).Heart.enabled);
            Assert.IsFalse(pool.RowOf(bone).Heart.enabled, "one heart");
            Assert.AreEqual(pie.cardName, page.Preview.ShownName);
            StringAssert.Contains("ราคา 4 G", page.Preview.Face.TypeText.text);
            Assert.AreEqual(0, ctrl.Editing.CountOf(pie.cardId));
            Assert.IsFalse(ctrl.IsDirty, "an item never goes into the deck");

            // the pointer on a line does the same, and the heart stays when it leaves
            var boneRow = pool.RowOf(bone);
            boneRow.Hover.OnPointerEnter(null);
            Assert.AreEqual(bone, pool.PickedItem);
            Assert.AreEqual(bone.cardName, page.Preview.ShownName);
            boneRow.Hover.OnPointerExit(null);
            Assert.AreEqual(bone, pool.PickedItem);
            Assert.IsTrue(boneRow.Heart.enabled);

            // the search: an item left out takes the heart to the first one left, and the preview follows
            pool.SearchInput.text = "pie";
            Assert.AreEqual(2, pool.VisibleItems.Count);
            CollectionAssert.Contains(pool.VisibleItems, pie);
            pie = pool.VisibleItems[0];
            Assert.AreEqual(pie, pool.PickedItem);
            Assert.AreEqual(pie.cardName, page.Preview.ShownName);
            Assert.AreEqual(ItemText.PoolCount(2, items.Count), pool.ResultText.text);
            pool.SearchInput.text = "no item is called this";
            Assert.AreEqual(0, pool.VisibleItems.Count);
            Assert.IsNull(pool.PickedItem);
            Assert.IsTrue(pool.ItemEmptyText.gameObject.activeSelf);
            Assert.AreEqual(ItemText.PoolEmpty, pool.ItemEmptyText.text);
            pool.SearchInput.text = "";
            Assert.AreEqual(items.Count, pool.VisibleItems.Count);
            Assert.AreEqual(bone, pool.PickedItem);

            // it fits: every name and price on its line, the note's lines in the column, none wrapped, all inside the pool's frame
            yield return null;
            Canvas.ForceUpdateCanvases();
            var column = WorldRect((RectTransform)pool.transform);
            foreach (var item in pool.VisibleItems)
            {
                var row = pool.RowOf(item);
                row.Label.ForceMeshUpdate();   // a long name gets a smaller font (Name Fit Text): measured as it is drawn
                Assert.IsFalse(row.Label.isTextTruncated, item.cardName + " is not cut");
                Assert.LessOrEqual(row.Label.renderedWidth, row.Label.rectTransform.rect.width + 0.5f, item.cardName + " fits its line");
                Assert.LessOrEqual(row.Count.preferredWidth, row.Count.rectTransform.rect.width + 0.5f, "the price fits");
                Assert.IsTrue(Inside(WorldRect((RectTransform)row.transform), column), item.cardName + "'s line is in the pool");
            }
            pool.ItemNoteText.ForceMeshUpdate();
            Assert.AreEqual(ItemText.PoolNote.Split('\n').Length, pool.ItemNoteText.textInfo.lineCount, "each line of the note on a line of its own");
            Assert.LessOrEqual(pool.ItemNoteText.preferredHeight, pool.ItemNoteText.rectTransform.rect.height + 0.5f, "the note fits its box");
            Assert.IsTrue(Inside(WorldRect(pool.ItemNoteText.rectTransform), column), "the note is in the pool");
            var type = page.Preview.Face.TypeText;
            foreach (var item in pool.VisibleItems)
            {
                pool.PickItem(item);
                type.ForceMeshUpdate();
                Assert.AreEqual(1, type.textInfo.lineCount, "\"" + type.text + "\": the preview's type line with the price stays on one line");
            }
            pool.PickItem(bone);

            // back to the cards: the list goes and the cards come back, still with no item among them
            pool.FilterButtons[(int)CardPoolView.Filter.All].onClick.Invoke();
            Assert.IsFalse(pool.ShowsItems);
            Assert.IsTrue(pool.CardsRoot.activeSelf);
            Assert.IsFalse(pool.ItemsRoot.activeSelf);
            Assert.AreEqual(ctrl.Pool.Count, pool.Visible.Count);
            Assert.AreEqual(0, pool.VisibleItems.Count);
            foreach (var card in pool.Visible) Assert.AreNotEqual(CardType.Item, card.cardType);
            Assert.IsFalse(ctrl.IsDirty);

            // and to the items again: the heart is where it was
            pool.FilterButtons[(int)CardPoolView.Filter.Item].onClick.Invoke();
            Assert.AreEqual(bone, pool.PickedItem);
            Assert.AreEqual(bone.cardName, page.Preview.ShownName);
        }

        private static Rect WorldRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        private static bool Inside(Rect inner, Rect outer) =>
            inner.xMin >= outer.xMin - 0.5f && inner.xMax <= outer.xMax + 0.5f && inner.yMin >= outer.yMin - 0.5f && inner.yMax <= outer.yMax + 0.5f;

        [UnityTest]
        public IEnumerator BackWithUnsavedChanges_AndDelete_TakeASecondPress()
        {
            yield return LoadDeckBuilder();
            var ctrl = Controller();
            var page = ctrl.EditPage;

            // a new deck with a card in it, left without saving
            StartDeck(ctrl);
            Click(ctrl, CardDatabase.AnnoyingDog);
            page.BackButton.onClick.Invoke();
            Assert.IsTrue(ctrl.IsEditing, "the first press only asks");
            Assert.AreEqual(page.BackConfirmText, page.BackLabel.text);
            page.BackButton.onClick.Invoke();
            Assert.IsFalse(ctrl.IsEditing);
            Assert.IsFalse(Directory.Exists(_folder), "leaving without saving writes nothing");

            // a saved deck, deleted
            StartDeck(ctrl);
            Click(ctrl, CardDatabase.JustActing, 2);
            page.SaveButton.onClick.Invoke();
            string file = Path.Combine(_folder, ctrl.Editing.id + ".json");
            Assert.IsTrue(File.Exists(file));
            page.DeleteButton.onClick.Invoke();
            Assert.IsTrue(ctrl.IsEditing);
            Assert.AreEqual(page.DeleteConfirmText, page.DeleteLabel.text);
            Assert.IsTrue(File.Exists(file), "the first press only asks");
            Click(ctrl, CardDatabase.JustActing);   // anything else in between calls it off
            Assert.AreEqual(page.DeleteText, page.DeleteLabel.text);
            page.DeleteButton.onClick.Invoke();
            page.DeleteButton.onClick.Invoke();
            Assert.IsFalse(ctrl.IsEditing);
            Assert.IsFalse(File.Exists(file), "the second press deletes the file");
            Assert.AreEqual(0, ctrl.ListPage.Tiles.Count);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PlayingADeck_ChoosesItForTheNextGame()
        {
            yield return LoadDeckBuilder();
            var ctrl = Controller();
            var page = ctrl.EditPage;
            StartDeck(ctrl);
            Click(ctrl, CardDatabase.JustActing, DeckList.MainSize);
            Click(ctrl, CardDatabase.Blank, DeckList.FieldSize);
            Click(ctrl, CardDatabase.BiggerAnnoyingDog);
            Assert.IsTrue(page.PlayButton.interactable);

            // no game scene to go to here: the choice is made and saved, the scene change is refused with an error
            ctrl.GameScene = "NoSuchScene";
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("no scene \"NoSuchScene\""));
            page.PlayButton.onClick.Invoke();
            Assert.IsNotNull(DeckChoice.Chosen, "the deck is chosen for the next game");
            Assert.AreEqual(ctrl.Editing.id, DeckChoice.Chosen.id);
            Assert.IsTrue(DeckChoice.Chosen.IsComplete);
            Assert.IsTrue(File.Exists(Path.Combine(_folder, ctrl.Editing.id + ".json")), "playing saves the deck first");

            // the list marks it, and the starter deck can be chosen again
            page.BackButton.onClick.Invoke();
            var tile = ctrl.ListPage.Tiles[0];
            Assert.IsTrue(tile.InUseRoot.activeSelf, "the deck in use is marked");
            Assert.IsTrue(ctrl.ListPage.UseStarterButton.interactable);
            ctrl.ListPage.UseStarterButton.onClick.Invoke();
            Assert.IsNull(DeckChoice.Chosen);
            Assert.IsFalse(ctrl.ListPage.Tiles[0].InUseRoot.activeSelf);
            yield return null;
        }

        [UnityTest]
        public IEnumerator NewDeck_AsksForItsSoulFirst()
        {
            yield return LoadDeckBuilder();
            var ctrl = Controller();
            var soulPage = ctrl.SoulPage;
            var green = SoulDefinition.Get(SoulColor.Green);

            ctrl.ListPage.NewButton.onClick.Invoke();
            yield return null;
            Assert.IsTrue(soulPage.gameObject.activeSelf, "\"new deck\" opens the Soul page");
            Assert.IsFalse(ctrl.ListPage.gameObject.activeSelf);
            Assert.IsFalse(ctrl.IsEditing);
            Assert.IsNull(ctrl.Editing, "there is no deck before its Soul is chosen");
            Assert.AreEqual(DeckBuilderController.SoulChoice.NewDeck, ctrl.Choosing);
            StringAssert.Contains("เลือก Soul", soulPage.TitleText.text);
            Assert.IsFalse(soulPage.RandomButton.gameObject.activeSelf, "a deck cannot have a random Soul");
            Canvas.ForceUpdateCanvases();
            var first = soulPage.Tiles[0];
            foreach (var def in SoulDefinition.All)
            {
                var tile = soulPage.TileOf(def.Color);
                Assert.IsNotNull(tile, def.Id);
                Assert.AreEqual(def.Name, tile.NameText.text);
                StringAssert.Contains(def.CostText, tile.CostText.text);
                StringAssert.Contains(def.Skill, tile.SkillText.text, def.Id + ": the skill in one line");
                StringAssert.Contains(SoulText.Detail(def.Color), tile.SkillText.text, def.Id + ": and in full");
                Assert.AreSame(ctrl.Souls.ArtOf(def.Color), tile.ArtImage.sprite, def.Id + ": the picture of the Soul Library");
                Assert.IsTrue(tile.ArtImage.enabled);
                Assert.IsFalse(tile.IsCurrent, "nothing is chosen yet");
                Assert.IsTrue(tile.PickButton.interactable);
                tile.SkillText.ForceMeshUpdate();
                Assert.LessOrEqual(tile.SkillText.preferredHeight, tile.SkillText.rectTransform.rect.height + 0.5f, def.Id + ": the skill text fits its tile");
                Assert.AreEqual(first.CostText.transform.position.y, tile.CostText.transform.position.y, 0.01f, def.Id + ": the rows of the tiles stand level");
                Assert.AreEqual(first.PickButton.transform.position.y, tile.PickButton.transform.position.y, 0.01f);
            }

            // back: nothing was made
            soulPage.BackButton.onClick.Invoke();
            Assert.IsTrue(ctrl.ListPage.gameObject.activeSelf);
            Assert.IsFalse(soulPage.gameObject.activeSelf);
            Assert.AreEqual(DeckBuilderController.SoulChoice.None, ctrl.Choosing);
            Assert.IsNull(ctrl.Editing);
            Assert.IsFalse(Directory.Exists(_folder));

            // green: the edit page opens with an empty deck of that Soul
            ctrl.ListPage.NewButton.onClick.Invoke();
            soulPage.TileOf(SoulColor.Green).PickButton.onClick.Invoke();
            yield return null;
            Assert.IsTrue(ctrl.IsEditing);
            Assert.IsFalse(soulPage.gameObject.activeSelf);
            Assert.AreEqual(SoulColor.Green, ctrl.Editing.Soul);
            var summary = ctrl.EditPage.Summary;
            Assert.AreEqual(green.Name, summary.SoulNameText.text);
            Assert.AreSame(ctrl.Souls.ArtOf(SoulColor.Green), summary.SoulImage.sprite);
            StringAssert.Contains(SoulText.Detail(SoulColor.Green), summary.SoulTooltip.Text);
            StringAssert.Contains(green.Name, ctrl.EditPage.MessageText.text);
            Assert.IsFalse(ctrl.EditPage.MessageText.isTextTruncated);

            // saved: the file names the Soul, the tile on the list shows it, and it is still green when edited again
            ctrl.EditPage.SaveButton.onClick.Invoke();
            string file = Path.Combine(_folder, ctrl.Editing.id + ".json");
            StringAssert.Contains("\"soul\": \"green\"", File.ReadAllText(file));
            ctrl.EditPage.BackButton.onClick.Invoke();
            var deckTile = ctrl.ListPage.Tiles[0];
            StringAssert.Contains(green.Name, deckTile.StatusText.text);
            Assert.AreSame(ctrl.Souls.ArtOf(SoulColor.Green), deckTile.SoulImage.sprite);
            deckTile.EditButton.onClick.Invoke();
            Assert.AreEqual(SoulColor.Green, ctrl.Editing.Soul);
        }

        [UnityTest]
        public IEnumerator SoulOfTheStarterDeck_AndOfTheBot_AreChosenOnTheSoulPage()
        {
            yield return LoadDeckBuilder();
            var ctrl = Controller();
            var list = ctrl.ListPage;
            var soulPage = ctrl.SoulPage;
            var cyan = SoulDefinition.Get(SoulColor.Cyan);
            StringAssert.Contains(SoulDefinition.Get(SoulColor.Red).Name, list.InUseText.text, "the starter deck has the red Soul unless another is chosen");
            StringAssert.Contains(SoulText.PickName(SoulPick.Random), list.BotSoulText.text, "the bot's Soul is random unless one is chosen");
            Assert.IsTrue(list.StarterSoulButton.interactable);

            // the Soul of the starter deck
            list.StarterSoulButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual(DeckBuilderController.SoulChoice.StarterDeck, ctrl.Choosing);
            Assert.IsTrue(soulPage.TileOf(SoulColor.Red).IsCurrent, "the Soul in use is marked");
            Assert.IsFalse(soulPage.TileOf(SoulColor.Cyan).IsCurrent);
            Assert.IsFalse(soulPage.RandomButton.gameObject.activeSelf);
            Canvas.ForceUpdateCanvases();
            yield return null;
            Assert.AreEqual(soulPage.TileOf(SoulColor.Cyan).CostText.transform.position.y, soulPage.TileOf(SoulColor.Red).CostText.transform.position.y, 0.01f,
                "the rows of the marked tile stand level with the others'");
            soulPage.TileOf(SoulColor.Cyan).PickButton.onClick.Invoke();
            Assert.AreEqual(SoulColor.Cyan, DeckChoice.StarterSoul);
            Assert.IsTrue(list.gameObject.activeSelf);
            Assert.IsFalse(soulPage.gameObject.activeSelf);
            StringAssert.Contains(cyan.Name, list.InUseText.text);
            StringAssert.Contains(cyan.Name, list.MessageText.text);

            // the Soul of the bot: one colour...
            list.BotSoulButton.onClick.Invoke();
            Assert.AreEqual(DeckBuilderController.SoulChoice.Bot, ctrl.Choosing);
            Assert.IsTrue(soulPage.RandomButton.gameObject.activeSelf, "the bot may have another Soul each game");
            foreach (var tile in soulPage.Tiles) Assert.IsFalse(tile.IsCurrent, "random: no tile is marked");
            Assert.AreEqual(UiTheme.Text, soulPage.RandomSkin.Normal, "the random button is the white one while random is the choice");
            soulPage.TileOf(SoulColor.Yellow).PickButton.onClick.Invoke();
            Assert.AreEqual(SoulPick.Yellow, DeckChoice.BotSoul);
            StringAssert.Contains(SoulText.PickName(SoulPick.Yellow), list.BotSoulText.text);
            // ...or another one each game again
            list.BotSoulButton.onClick.Invoke();
            Assert.IsTrue(soulPage.TileOf(SoulColor.Yellow).IsCurrent);
            Assert.AreEqual(UiTheme.Button, soulPage.RandomSkin.Normal);
            soulPage.RandomButton.onClick.Invoke();
            Assert.AreEqual(SoulPick.Random, DeckChoice.BotSoul);
            StringAssert.Contains(SoulText.PickName(SoulPick.Random), list.BotSoulText.text);

            // back changes nothing, and none of this writes a file
            list.BotSoulButton.onClick.Invoke();
            soulPage.BackButton.onClick.Invoke();
            Assert.AreEqual(SoulPick.Random, DeckChoice.BotSoul);
            Assert.AreEqual(SoulColor.Cyan, DeckChoice.StarterSoul);
            Assert.IsTrue(list.gameObject.activeSelf);
            Assert.IsFalse(Directory.Exists(_folder), "choosing Souls writes nothing");
        }

        [UnityTest]
        public IEnumerator ChangingTheSoulOfADeck_KeepsItsCards_ButCardsOfAnotherSoulBlockPlaying()
        {
            yield return LoadDeckBuilder();
            var ctrl = Controller();
            var page = ctrl.EditPage;
            var dog = CardOf(ctrl, CardDatabase.AnnoyingDog);
            try
            {
                dog.tribe = CardTribe.Red;   // the red Soul's own card, for as long as this test runs
                StartDeck(ctrl, SoulColor.Red);
                Click(ctrl, CardDatabase.AnnoyingDog, DeckList.MainSize);
                Click(ctrl, CardDatabase.Blank, DeckList.FieldSize);
                Click(ctrl, CardDatabase.BiggerAnnoyingDog);
                Assert.IsTrue(ctrl.Editing.IsComplete);
                Assert.AreEqual(0, page.Summary.OtherSoulCount);
                Assert.IsTrue(page.PlayButton.interactable, "a red deck may hold the red Soul's cards");
                page.Preview.ShowCard(dog);
                StringAssert.Contains("เฉพาะ " + SoulDefinition.Get(SoulColor.Red).Name, page.Preview.Face.RulesText.text, "the card's face says whose it is");

                // the Soul page for this deck: its Soul is marked; back leaves the deck as it was
                page.Summary.SoulButton.onClick.Invoke();
                Assert.AreEqual(DeckBuilderController.SoulChoice.EditedDeck, ctrl.Choosing);
                Assert.IsTrue(ctrl.SoulPage.gameObject.activeSelf);
                Assert.IsFalse(ctrl.IsEditing);
                Assert.IsTrue(ctrl.SoulPage.TileOf(SoulColor.Red).IsCurrent);
                ctrl.SoulPage.BackButton.onClick.Invoke();
                Assert.IsTrue(ctrl.IsEditing, "back returns to the deck");
                Assert.AreEqual(SoulColor.Red, ctrl.Editing.Soul);
                Assert.AreEqual(DeckList.MainSize, ctrl.Editing.CountOf(CardDatabase.AnnoyingDog));

                // green: the cards stay, but the red Soul's cards keep the deck from being played
                page.Summary.SoulButton.onClick.Invoke();
                ctrl.SoulPage.TileOf(SoulColor.Green).PickButton.onClick.Invoke();
                yield return null;
                Assert.IsTrue(ctrl.IsEditing);
                Assert.AreEqual(SoulColor.Green, ctrl.Editing.Soul);
                Assert.AreEqual(DeckList.MainSize, ctrl.Editing.CountOf(CardDatabase.AnnoyingDog), "no card is taken out behind the player's back");
                Assert.AreEqual(DeckList.MainSize, page.Summary.OtherSoulCount);
                Assert.IsTrue(ctrl.IsDirty, "another Soul is a change to save");
                Assert.IsFalse(page.PlayButton.interactable);
                StringAssert.Contains("มีการ์ดสีอื่น " + DeckList.MainSize, page.MessageText.text);
                page.MessageText.ForceMeshUpdate();
                Assert.IsFalse(page.MessageText.isTextTruncated, "the message fits the top bar");
                StringAssert.Contains("เอาออกก่อน", page.Summary.StatusText.text, "the deck's summary says what to do");
                AssertRowsMarkOtherSoul(page, CardDatabase.AnnoyingDog);
                var dogView = page.Pool.ViewOf(dog);
                Assert.AreEqual("ของสี" + SoulDefinition.Get(SoulColor.Red).ColorName, dogView.CountText.text, "the pool says whose card it is");
                Assert.Less(dogView.Card.Group.alpha, 1f, "and dims it");

                // one out, and it cannot be put back
                ctrl.RemoveCard(CardDatabase.AnnoyingDog);
                Assert.AreEqual(DeckList.MainSize - 1, page.Summary.OtherSoulCount);
                Click(ctrl, CardDatabase.AnnoyingDog);
                Assert.AreEqual(DeckList.MainSize - 1, ctrl.Editing.CountOf(CardDatabase.AnnoyingDog), "a card of another Soul is refused");
                StringAssert.Contains(SoulDefinition.TribeReason(CardTribe.Red), page.MessageText.text);
                page.MessageText.ForceMeshUpdate();
                Assert.IsFalse(page.MessageText.isTextTruncated);

                // saved as it is: the list says why it cannot be played, and playing it is refused
                page.SaveButton.onClick.Invoke();
                page.BackButton.onClick.Invoke();
                var tile = ctrl.ListPage.Tiles[0];
                StringAssert.Contains("มีการ์ดสีอื่น", tile.StatusText.text);
                Canvas.ForceUpdateCanvases();
                yield return null;
                tile.StatusText.ForceMeshUpdate();
                Assert.IsFalse(tile.StatusText.isTextTruncated, "the status fits the tile");
                Assert.IsFalse(tile.PlayButton.interactable);
                StringAssert.Contains("Soul สีอื่น", tile.PlayTooltip.Text);
                ctrl.PlayDeck(tile.Deck);
                Assert.IsNull(DeckChoice.Chosen, "a deck with cards of another Soul is not chosen for a game");

                // every one of them out and the main deck filled again: it can be played
                tile.EditButton.onClick.Invoke();
                while (ctrl.Editing.CountOf(CardDatabase.AnnoyingDog) > 0) ctrl.RemoveCard(CardDatabase.AnnoyingDog);
                Assert.AreEqual(0, page.Summary.OtherSoulCount);
                Click(ctrl, CardDatabase.JustActing, DeckList.MainSize);
                Assert.IsTrue(page.PlayButton.interactable);
            }
            finally
            {
                dog.tribe = CardTribe.None;   // the asset object lives on after the test
            }
        }

        private static void AssertRowsMarkOtherSoul(DeckEditPageView page, float cardId)
        {
            var row = page.Contents.RowsOf(DeckSection.Main).Find(r => r.CardId == cardId);
            Assert.IsNotNull(row, "the card is listed in the deck");
            Assert.AreEqual(UiTheme.Warn, row.NameText.color, "a card of another Soul is listed in the warning colour");
            Assert.IsFalse(row.PlusButton.interactable, "and takes no more copies");
            Assert.IsTrue(row.MinusButton.interactable, "but can be taken out");
        }
#endif
    }
}
