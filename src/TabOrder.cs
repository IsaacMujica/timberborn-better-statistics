using System;
using System.Collections.Generic;
using System.Linq;

namespace TimberbornBetterStatistics
{
    // The game throws when two tabs use the same order number, and its own buttons open tabs by position (0, 1, 2, 6, 7).
    // Resolve gives every tab a number of its own and keeps the game's first eight tabs in front. Plain data, no game types.
    public static class TabOrder
    {
        private const int LastStockHotkeyOrder = 8;

        // order[i] is the number mod i asked for; stock[i] is true for the game's own tabs. Result: one unique number per tab.
        public static int[] Resolve(IReadOnlyList<int> order, IReadOnlyList<bool> stock)
        {
            var wanted = new int[order.Count];
            for (int i = 0; i < wanted.Length; i++)
                wanted[i] = stock[i] ? order[i] : Math.Max(order[i], LastStockHotkeyOrder + 1);
            var result = new int[wanted.Length];
            long previous = long.MinValue;
            foreach (int i in Enumerable.Range(0, wanted.Length).OrderBy(i => wanted[i]).ThenBy(i => stock[i] ? 0 : 1).ThenBy(i => i))
            {
                previous = Math.Max(previous + 1, wanted[i]);
                result[i] = (int)Math.Min(previous, int.MaxValue);
            }
            return result;
        }

        // False when the numbers can stay as they are.
        public static bool NeedsChange(IReadOnlyList<int> order, IReadOnlyList<bool> stock) => !Resolve(order, stock).SequenceEqual(order);
    }
}
