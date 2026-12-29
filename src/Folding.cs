using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace TimberbornBetterStatistics
{
    // Where a fold button stands: over the left end of a title row, in the top left corner of a card, or first in a row.
    internal enum FoldPlace { Title, Corner, Row }

    // Which groups are folded (kept until the game is left), and the small + / - button on each group.
    internal static class Folding
    {
        private const string ButtonName = "BetterStatisticsFold";
        private static readonly HashSet<string> Folded = new HashSet<string>(StringComparer.Ordinal);

        internal static Func<string, Action, Button> CreateButton { get; set; }

        // Runs after a click, to show or hide the group's content.
        internal static Action Changed { get; set; }

        internal static bool IsFolded(string key) => Folded.Contains(key);

        internal static void Clear() => Folded.Clear();

        internal static void SetAll(IReadOnlyCollection<string> keys, bool folded)
        {
            if (folded) Folded.UnionWith(keys);
            else Folded.ExceptWith(keys);
            Changed?.Invoke();
        }

        internal static bool AllFolded(IReadOnlyCollection<string> keys) => keys.Count > 0 && Folded.IsSupersetOf(keys);

        internal static bool AnyFolded(IReadOnlyCollection<string> keys) => Folded.Overlaps(keys);

        // Makes the button the first time, keeps its sign right, and says if the group is folded.
        internal static bool Show(VisualElement place, string groupKey, FoldPlace where)
        {
            var button = place.Q<Button>(ButtonName);
            if (button == null)
            {
                // The key is read at the click: the game's Population tab makes its rows while this still is the key of the tab before.
                button = CreateButton("-", () =>
                {
                    var key = (string)place.Q<Button>(ButtonName).userData;
                    if (!Folded.Remove(key)) Folded.Add(key);
                    Changed?.Invoke();
                });
                button.name = ButtonName;
                button.style.width = 22;
                button.style.height = 20;
                button.style.paddingLeft = button.style.paddingRight = button.style.paddingTop = button.style.paddingBottom = 0;
                button.style.unityTextAlign = TextAnchor.MiddleCenter;
                if (where == FoldPlace.Row) button.style.marginTop = 11; // centred on the goods group's 26 px icon, which starts 8 px down
                else
                {
                    button.style.position = Position.Absolute;
                    button.style.left = 4;
                    button.style.top = 1;
                }
                if (where == FoldPlace.Title)
                {
                    // As high as the title: a taller button would cover the one of the next group.
                    button.style.height = StyleKeyword.Auto;
                    button.style.bottom = 1;
                    button.style.marginTop = button.style.marginBottom = 0;
                    place.style.overflow = Overflow.Hidden;
                }
                place.Insert(0, button);
            }
            button.userData = groupKey;
            button.style.display = DisplayStyle.Flex;
            bool folded = Folded.Contains(groupKey);
            button.text = folded ? "+" : "-";
            return folded;
        }

        internal static void Hide(VisualElement place)
        {
            var button = place.Q<Button>(ButtonName);
            if (button != null) button.style.display = DisplayStyle.None;
        }
    }
}
