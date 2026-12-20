// DeckStore.cs — reads and writes the player's decks: one JSON file per deck, named
// <deck id>.json, in one folder. The deck builder gives it the folder
// (Application.persistentDataPath + "/" + DeckBuilderController.SaveFolderName); tests give
// it a folder of their own so they never touch the player's decks.
using System;
using System.Collections.Generic;
using System.IO;
using UTCG.Core;
using UnityEngine;

namespace UTCG.Presentation
{
    public sealed class DeckStore
    {
        public const string Extension = ".json";

        public string Folder { get; }

        public DeckStore(string folder)
        {
            if (string.IsNullOrEmpty(folder)) throw new ArgumentException("DeckStore needs a folder", nameof(folder));
            Folder = folder;
        }

        public string PathOf(string deckId) => Path.Combine(Folder, deckId + Extension);

        /// <summary>
        /// Every deck in the folder, the last saved first. A missing folder is no decks (it is not
        /// created here); a file that cannot be read is left alone and reported in <paramref name="problems"/>.
        /// </summary>
        public List<SavedDeck> LoadAll(List<string> problems = null)
        {
            var decks = new List<SavedDeck>();
            if (!Directory.Exists(Folder)) return decks;
            foreach (var file in Directory.GetFiles(Folder, "*" + Extension))
            {
                try
                {
                    var deck = JsonUtility.FromJson<SavedDeck>(File.ReadAllText(file));
                    if (deck == null) throw new InvalidDataException("the file is empty");
                    var fileId = Path.GetFileNameWithoutExtension(file);
                    if (string.IsNullOrEmpty(deck.id)) deck.id = fileId;
                    if (deck.id != fileId) throw new InvalidDataException("the deck inside has id \"" + deck.id + "\"");
                    deck.Entries(DeckSection.Main);   // fills in lists the file left out
                    decks.Add(deck);
                }
                catch (Exception e)
                {
                    problems?.Add(Path.GetFileName(file) + ": " + e.Message);
                }
            }
            decks.Sort((a, b) => b.savedAt != a.savedAt ? b.savedAt.CompareTo(a.savedAt) : string.CompareOrdinal(a.name, b.name));
            return decks;
        }

        /// <summary>Writes the deck (creating the folder if needed) and stamps savedAt. Writes a new file and then swaps it in, so a failed write leaves the old file whole.</summary>
        public void Save(SavedDeck deck)
        {
            if (deck == null) throw new ArgumentNullException(nameof(deck));
            if (string.IsNullOrEmpty(deck.id)) deck.id = Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(Folder);
            deck.savedAt = DateTime.UtcNow.Ticks;
            var path = PathOf(deck.id);
            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(deck, true));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        /// <summary>Removes the deck's file; false when there was none.</summary>
        public bool Delete(string deckId)
        {
            if (string.IsNullOrEmpty(deckId)) return false;
            var path = PathOf(deckId);
            if (!File.Exists(path)) return false;
            File.Delete(path);
            return true;
        }
    }

    /// <summary>
    /// What the player picked in the deck builder for the next games. It lives only while the
    /// game runs: the Game scene reads it in NewGame (the bot always plays the starter deck).
    /// </summary>
    public static class DeckChoice
    {
        /// <summary>The deck the player plays, with the Soul it names. Null = the starter deck.</summary>
        public static SavedDeck Chosen;
        /// <summary>The Soul the player has while playing the starter deck, as chosen in the deck builder. Null = not chosen: DefaultStarterSoul.</summary>
        public static SoulColor? StarterSoul;
        /// <summary>The Soul of the bot, or Random, as chosen in the deck builder. Null = not chosen: DefaultBotSoul.</summary>
        public static SoulPick? BotSoul;

        /// <summary>
        /// The starter deck both sides play when no deck of their own is chosen. Null = what the Game
        /// scene's controller has in "Starter Deck". Nothing on the screen sets it: the scene tests
        /// that were written for the mock deck do.
        /// </summary>
        public static StarterDeckKind? StarterDeck;

        /// <summary>What the Game scene's controller has in "Starter Soul" (it writes it here each time a game starts).</summary>
        public static SoulColor DefaultStarterSoul = SoulColor.Red;
        /// <summary>What the Game scene's controller has in "Bot Soul".</summary>
        public static SoulPick DefaultBotSoul = SoulPick.Random;

        /// <summary>The Soul the starter deck is played with in the next game.</summary>
        public static SoulColor StarterSoulNow => StarterSoul ?? DefaultStarterSoul;
        /// <summary>The Soul of the bot in the next game (Random = another colour each game).</summary>
        public static SoulPick BotSoulNow => BotSoul ?? DefaultBotSoul;
    }
}
