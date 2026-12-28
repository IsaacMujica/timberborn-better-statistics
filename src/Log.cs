using System;

namespace TimberbornBetterStatistics
{
    public static class Log
    {
        public static Action<string> Sink = Console.WriteLine;

        internal static void Info(string text) => Sink("[BetterStatistics] " + text);
        internal static void Warning(string text) => Sink("[BetterStatistics] Warning: " + text);
    }
}
