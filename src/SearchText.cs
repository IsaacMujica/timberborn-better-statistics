using System;
using System.Globalization;

namespace TimberbornBetterStatistics
{
    // What the player typed in the search field: words that must all be found, in any order. Capitals and accents don't matter.
    public sealed class SearchText
    {
        private readonly string[] _words;

        public SearchText(string text) => _words = (text ?? string.Empty).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

        public bool IsEmpty => _words.Length == 0;

        public bool Finds(string text)
        {
            var compare = CultureInfo.CurrentCulture.CompareInfo;
            foreach (var word in _words)
                if (compare.IndexOf(text ?? string.Empty, word, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) < 0) return false;
            return true;
        }
    }

    // What an any / yes / no filter does now: nothing, only what matches, or only the rest. The list shows them in this order.
    public enum FilterState { Off, Only, Hide }

    public static class FilterStates
    {
        // matches: what the filter says about this row. A filter that is off (an own control's rule) lets through what matches.
        public static bool Shows(FilterState state, bool matches) => matches != (state == FilterState.Hide);
    }
}
