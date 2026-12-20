// CostGaugeView.cs — the bar chart in the deck builder: how many Monster cards of the deck
// cost each D value, from 0 to 10. A card that costs more than 10 counts in the last column
// (max D stops at 10). The tallest bar is MaxBarHeight high, the others in proportion; the
// number of cards stands over each column. Part of the DeckBuilder scene (Summary/Gauge).
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace UTCG.Presentation
{
    public sealed class CostGaugeView : MonoBehaviour
    {
        public const int Columns = 11;

        [Tooltip("One bar per D value, D 0 first; each grows up from the bottom of its column")]
        public RectTransform[] Bars = new RectTransform[Columns];
        [Tooltip("The number over each column, D 0 first")]
        public TextMeshProUGUI[] Counts = new TextMeshProUGUI[Columns];
        [Tooltip("Height of the tallest bar")]
        public float MaxBarHeight = 120f;
        [Tooltip("Height of a bar for a single card while another column has many")]
        public float MinBarHeight = 4f;

        private readonly int[] _shown = new int[Columns];

        /// <summary>The numbers shown, D 0 first.</summary>
        public IReadOnlyList<int> Shown => _shown;

        /// <summary>The column a card of this cost counts in.</summary>
        public static int ColumnOf(int cost) => Mathf.Clamp(cost, 0, Columns - 1);

        /// <param name="counts">cards per column, D 0 first (missing columns count as 0)</param>
        public void Render(IList<int> counts)
        {
            int max = 0;
            for (int i = 0; i < Columns; i++)
            {
                _shown[i] = counts != null && i < counts.Count ? Mathf.Max(0, counts[i]) : 0;
                max = Mathf.Max(max, _shown[i]);
            }
            for (int i = 0; i < Columns; i++)
            {
                int n = _shown[i];
                // whole, even canvas units: the bars stay on the pixel grid
                float h = n == 0 ? 0f : Mathf.Max(MinBarHeight, Mathf.Round(n * MaxBarHeight / max * 0.5f) * 2f);
                if (Bars[i] != null) Bars[i].sizeDelta = new Vector2(Bars[i].sizeDelta.x, h);
                if (Counts[i] != null) Counts[i].text = n > 0 ? n.ToString() : "";
            }
        }
    }
}
