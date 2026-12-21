// CardPreviewView.cs — the large card at the top right (the CardPreview object of the
// Game scene). It shows the card the pointer is on, or else the selected one, in full
// (a CardFaceView). With nothing to show it leaves an empty outline.
using UnityEngine;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class CardPreviewView : MonoBehaviour
    {
        [Header("Shown while there is no card to preview")]
        public GameObject EmptyRoot;

        [Header("The card")]
        public CardFaceView Face;

        public bool IsShowing => Face.gameObject.activeSelf;
        /// <summary>Name on the card being shown, or null.</summary>
        public string ShownName => IsShowing ? Face.NameText.text : null;

        public void Clear()
        {
            Face.gameObject.SetActive(false);
            EmptyRoot.SetActive(true);
        }

        /// <summary>A card as printed. `note` is added to the type line ("in your hand", ...).</summary>
        public void ShowCard(CardDefinition card, string note = null)
        {
            Open();
            Face.ShowCard(card, note);
        }

        /// <summary>An item: the card as printed but without its picture (CardFaceView.ShowItem). `note` is added to the type line.</summary>
        public void ShowItem(CardDefinition card, string note = null)
        {
            Open();
            Face.ShowItem(card, note);
        }

        /// <summary>A unit on the board: its card with the unit's current ATK and HP.</summary>
        /// <param name="status">the temporary states of the unit in words, or null</param>
        /// <param name="atk">the ATK the unit attacks with right now; null = the ATK of its card</param>
        /// <param name="cannotAttack">its card does not let it attack right now</param>
        public void ShowUnit(CardDefinition card, Unit unit, string note = null, string status = null, int? atk = null, bool cannotAttack = false)
        {
            Open();
            Face.ShowUnit(card, unit, note, status, atk, cannotAttack);
        }

        /// <summary>A Soul on the board. `art` is the picture of its colour (from the Soul Library).</summary>
        public void ShowSoul(Unit soul, Sprite art, string note = null, string status = null)
        {
            Open();
            Face.ShowSoul(soul, art, note, status);
        }

        private void Open()
        {
            EmptyRoot.SetActive(false);
            Face.gameObject.SetActive(true);
        }
    }
}
