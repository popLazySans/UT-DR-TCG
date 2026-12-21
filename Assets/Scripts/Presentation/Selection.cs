// Selection.cs — the `sel` object and computeHighlights() result of ui.js.
using System.Collections.Generic;

namespace UTCG.Presentation
{
    public enum SelectionKind { None, Hand, Boss, Unit,
        /// <summary>An item picked in the item menu whose effect needs a target: Iid is its card in the item deck.</summary>
        Item }

    /// <summary>sel in ui.js: { kind: 'hand', iid } | { kind: 'boss' } | { kind: 'unit', uid } | null; and the item menu's item (Item, iid).</summary>
    public struct Selection
    {
        public SelectionKind Kind;
        public int Iid;
        public int Uid;
        /// <summary>
        /// Hand (a monster) or Boss: the cell picked to summon on, while the target of the card's
        /// Show off is still to be picked. Any new selection lets go of it.
        /// </summary>
        public bool HasCell;
        public int Row, Col;

        public bool IsNone => Kind == SelectionKind.None;
        /// <summary>The same selection with (r, c) picked as the cell to summon on.</summary>
        public Selection AtCell(int r, int c)
        {
            var picked = this;
            picked.HasCell = true; picked.Row = r; picked.Col = c;
            return picked;
        }
        public static Selection None => new Selection { Kind = SelectionKind.None };
        public static Selection Hand(int iid) => new Selection { Kind = SelectionKind.Hand, Iid = iid };
        public static Selection Boss() => new Selection { Kind = SelectionKind.Boss };
        public static Selection Unit(int uid) => new Selection { Kind = SelectionKind.Unit, Uid = uid };
        /// <summary>The item iid of the item deck, waiting for its target.</summary>
        public static Selection Item(int iid) => new Selection { Kind = SelectionKind.Item, Iid = iid };
    }

    /// <summary>
    /// Cell highlight sets keyed by r*10+c, like computeHighlights() in ui.js, plus what the Unity
    /// version adds: the target of the card on show (Aim) and whether a target is being chosen.
    /// </summary>
    public sealed class Highlights
    {
        public readonly HashSet<int> Place = new HashSet<int>();
        public readonly HashSet<int> Move = new HashSet<int>();
        /// <summary>Targets the selected hand card can be used on.</summary>
        public readonly HashSet<int> Target = new HashSet<int>();
        public readonly HashSet<int> Line = new HashSet<int>();
        public readonly HashSet<int> Selectable = new HashSet<int>();
        /// <summary>
        /// The purple Soul's skill while it is being put together: the cell picked to walk to and
        /// the unit picked to be kept from moving. White frame, like the selected unit.
        /// </summary>
        public readonly HashSet<int> Picked = new HashSet<int>();
        public int AtkTarget = -1;
        /// <summary>
        /// The enemy units the selected unit hits when its attack hits every unit on the board
        /// (Attack All): each of them is framed and clicked like AtkTarget.
        /// </summary>
        public readonly HashSet<int> AtkTargets = new HashSet<int>();
        /// <summary>
        /// The units of its own side that such an attack hits as well: a thin yellow frame, the one of
        /// what a card on show is aimed at. They cannot be clicked to attack.
        /// </summary>
        public readonly HashSet<int> AlsoHit = new HashSet<int>();
        public int Selected = -1;
        /// <summary>The unit the card on show is aimed at (-1 = none).</summary>
        public int Aim = -1;
        /// <summary>
        /// The player is choosing a target: for the selected hand card, for the selected monster,
        /// which can still move or attack, for the shot of the yellow Soul, or for the purple Soul's
        /// skill. Then Target / AtkTarget can be clicked and every other cell that cannot be chosen
        /// gets the faint frame.
        /// </summary>
        public bool Choosing;

        public static int Key(int r, int c) => r * 10 + c;
    }
}
