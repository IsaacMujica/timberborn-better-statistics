using System;
using System.Collections.Generic;
using System.Linq;

namespace TimberbornBetterStatistics
{
    // How many are of each age, in at most `MaxBars` steps of equal length. Plain numbers, so it is tested outside the game.
    internal sealed class Ages
    {
        internal const int MaxBars = 12;
        private static readonly int[] Steps = { 1, 2, 5, 10, 20, 25, 50, 100, 200, 500, 1000 };

        internal int Total { get; }
        internal int Oldest { get; }
        internal double Average { get; }
        internal int Step { get; }          // days per bar
        internal int[] Bars { get; }        // bar i counts the ages from i * Step to (i + 1) * Step - 1
        internal int Highest { get; }

        internal Ages(IEnumerable<int> ages)
        {
            // A beaver placed by a map or another mod can have a day of birth that is still to come.
            var list = ages.Select(age => Math.Max(0, age)).ToList();
            Total = list.Count;
            Bars = Array.Empty<int>();
            if (Total == 0) return;
            Oldest = list.Max();
            Average = list.Average();
            Step = Array.Find(Steps, step => Oldest / step < MaxBars);
            if (Step == 0) Step = Oldest / MaxBars + 1;
            Bars = new int[Oldest / Step + 1];
            foreach (int age in list) Bars[age / Step]++;
            Highest = Bars.Max();
        }

        internal string Range(int bar) => Step == 1 ? bar.ToString() : bar * Step + "-" + ((bar + 1) * Step - 1);
    }
}
