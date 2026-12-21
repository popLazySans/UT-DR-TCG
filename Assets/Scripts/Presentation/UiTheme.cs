// UiTheme.cs — the palette of the UI: black behind everything, white text and frames, the
// player blue and the bot red, and three colours for what can be pressed: orange = it can be
// pressed, pink = it has to be pressed to go on, yellow = the pointer is on it or holds it down.
// On the board, what can be chosen as a target has a yellow frame and turns white while the
// pointer is on it (colours and timing of that: GameFeelConfig).
// The base colours (blue, pink, green, yellow, orange) are fixed by the project's owner: new UI
// takes its colours from them instead of adding shades.
// The resting colours of the UI are stored on the Images / texts of the Game scene
// and its prefabs (the scene builder filled them in from this palette), so a change to
// Me / Bot / ZoneMe / ZoneBot also needs UTCG > Rebuild UI In Scene or a manual recolour
// there. At runtime the views use these constants only for the colours that depend on the
// game state: whose turn it is, highlights, HP, card type, flashes...
using UnityEngine;
using UTCG.Core;

namespace UTCG.Presentation
{
    /// <summary>Whether something that can be pressed has to be: no (orange), there is no other way on (pink).</summary>
    public enum Urge { None, Forced }

    public static class UiTheme
    {
        // Three names for the same black: the screen, a panel on it, a box in a panel. What tells
        // them apart is the frame around each.
        public static readonly Color Bg = Hex("#000000");
        public static readonly Color Panel = Hex("#000000");
        public static readonly Color Panel2 = Hex("#000000");
        public static readonly Color Line = Hex("#34344a");
        public static readonly Color LineStrong = Hex("#6c6c86");
        public static readonly Color Text = Hex("#ffffff");
        public static readonly Color Muted = Hex("#9b9bb0");
        // The base colours: blue, pink ("red magenta"), green and yellow as in the reference
        // picture of the four colours, orange as in the menu the buttons are modelled on.
        public static readonly Color Blue = Hex("#00a2e8");
        public static readonly Color Pink = Hex("#ea79c8");
        public static readonly Color Green = Hex("#b5e61d");
        public static readonly Color Yellow = Hex("#ffff00");
        public static readonly Color Orange = Hex("#ff7f27");

        public static readonly Color Soul = Hex("#ff2a2a");
        /// <summary>The purple of the purple Soul's picture: the one Soul colour the base colours do not have.</summary>
        public static readonly Color SoulPurple = Hex("#dd32d9");
        public static readonly Color Dt = Yellow;
        /// <summary>G (gold), the money of the shop (Rules.ItemShop): the yellow of D, as both are what a player spends.</summary>
        public static readonly Color Gold = Yellow;
        public static readonly Color Me = Blue;                  // the player's side: blue
        public static readonly Color Bot = Hex("#ff6b6b");       // the other side: red
        public static readonly Color Good = Green;
        public static readonly Color Warn = Hex("#ffb44d");

        /// <summary>
        /// The colour of a unit's ATK: as printed (Warn) while it is what the card says, green
        /// above it, red below it, grey while the unit may not attack.
        /// </summary>
        /// <param name="atk">the ATK the unit has right now</param>
        /// <param name="printed">the ATK of its card</param>
        public static Color AtkColor(int atk, int printed, bool cannotAttack = false)
        {
            if (cannotAttack) return Muted;
            return atk > printed ? Good : atk < printed ? Soul : Warn;
        }
        /// <summary>
        /// Frame and label of a button at rest: it can be pressed, nothing more. Also the phase
        /// button while something else can still be done, a deck that can be drawn from (there
        /// are two to choose from) and a boss that can be summoned.
        /// </summary>
        public static readonly Color Button = Orange;
        /// <summary>Any of them, orange or pink, while the pointer is on it or holds it down.</summary>
        public static readonly Color ButtonLit = Yellow;
        /// <summary>
        /// "This has to be pressed to go on": the phase button once nothing else can be done in
        /// the phase, or when there is nothing to draw.
        /// </summary>
        public static readonly Color Forced = Pink;
        /// <summary>The white a target under the pointer turns (the default of GameFeelConfig.BlinkColor).</summary>
        public static readonly Color Target = Hex("#ffffff");
        public static readonly Color FieldLog = Blue;            // log lines about the field card
        public static readonly Color ZoneBot = Hex("#130909");
        public static readonly Color ZoneMe = Hex("#090c14");
        public static readonly Color ActionBorder = Hex("#8c8c00");   // the yellow, darker
        public static readonly Color ItemBorder = Hex("#647f10");     // the green, darker
        public static readonly Color FlashDmg = Hex("#6b1111");
        public static readonly Color FlashHeal = Hex("#465a0b");
        public static readonly Color FlashCell = Hex("#3a1010");
        public static readonly Color OverlayDim = new Color(0f, 0f, 0f, 0.82f);

        private static Color Hex(string h)
        {
            return ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.magenta;
        }

        public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        /// <summary>
        /// The colour that stands for a Soul: the frame of its card, its name, the tags of the states
        /// its skill leaves on a unit. Red is the Soul red; yellow, green and blue are the base colours.
        /// </summary>
        public static Color OfSoul(SoulColor soul)
        {
            switch (soul)
            {
                case SoulColor.Yellow: return Yellow;
                case SoulColor.Purple: return SoulPurple;
                case SoulColor.Green: return Green;
                case SoulColor.Cyan: return Blue;
                default: return Soul;
            }
        }

        /// <summary>
        /// The colour of a card's name on a card (CardView, CardFaceView): that of its Soul for a card
        /// only one Soul can use (CardDefinition.tribe), so it stands apart from the cards every Soul
        /// can use, whose name is white.
        /// </summary>
        public static Color NameOf(CardDefinition card)
        {
            if (card == null || card.tribe == CardTribe.None) return Text;
            return OfSoul(SoulDefinition.ColorOf(card.tribe));
        }

        public static string Tag(Color c) => "<color=#" + ColorUtility.ToHtmlStringRGB(c) + ">";

        /// <summary>Frame and label colour, at rest, of something that can be pressed.</summary>
        public static Color Of(Urge urge) => urge == Urge.Forced ? Forced : Button;

        /// <summary>Colour of the words a text marks as bold.</summary>
        public static readonly Color Emphasis = Dt;

        /// <summary>
        /// The pixel font of the UI has a single weight, so bold shows nothing in it: what a rich
        /// text marks with &lt;b&gt; is given the emphasis colour instead (the tag itself stays, for
        /// a font that does have a bold weight).
        /// </summary>
        public static string Emphasise(string richText)
        {
            if (string.IsNullOrEmpty(richText)) return richText;
            string open = "<color=#" + ColorUtility.ToHtmlStringRGB(Emphasis) + "><b>";
            return richText.Replace("<b>", open).Replace("</b>", "</b></color>");
        }
    }
}
