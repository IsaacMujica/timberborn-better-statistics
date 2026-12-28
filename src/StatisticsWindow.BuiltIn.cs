using System;
using Timberborn.EntitySystem;

namespace TimberbornBetterStatistics
{
    // The filters and sorting this mod brings, added with the same calls other mods use. Each shows on the tabs, also
    // those of other mods, that list something it applies to.
    public sealed partial class StatisticsWindow
    {
        private const string BuiltInPrefix = "BetterStatistics.";

        private void AddBuiltIns()
        {
            BuiltInFilter("Problems", 10, entity => Facts.Problems(entity) is int count ? count > 0 : (bool?)null);
            BuiltInFilter("Paused", 11, Facts.Paused);
            // The game's own rule: a paused or blocked workplace is not short of workers.
            BuiltInFilter("MissingWorkers", 12, entity => Facts.Workplace(entity)?.Understaffed);
            // Children and others who can't work are neither of these two.
            BuiltInFilter("Employed", 13, Facts.Employed);
            BuiltInFilter("Unemployed", 14, entity => !Facts.Employed(entity));

            BuiltInSorter("Name", 0, entity => new NameKey(Facts.Name(entity)));
            BuiltInSorter("Problems", 1, entity => Facts.Problems(entity));
            BuiltInSorter("Age", 2, entity => Facts.Age(entity));
            BuiltInSorter("Workers", 3, entity => Facts.Workplace(entity)?.NumberOfAssignedWorkers);
            BuiltInSorter("FreePlaces", 4, entity => Facts.Workplace(entity) is { } place ? Math.Max(0, place.DesiredWorkers - place.NumberOfAssignedWorkers) : (int?)null);
            BuiltInSorter("WorkerPlaces", 5, entity => Facts.Workplace(entity)?.MaxWorkers);
            BuiltInSorter("Productivity", 6, entity => Facts.Productivity(entity));
            BuiltInSorter("District", 7, entity => Facts.District(entity) is { } name ? new NameKey(name) : null);
            BuiltInSorter("Distance", 8, entity => Facts.RoadDistance(entity));
        }

        // Null from `value` = the filter says nothing about this row.
        private void BuiltInFilter(string name, int order, Func<EntityComponent, bool?> value) =>
            Statistics.AddFilter(BuiltInPrefix + name, T("BetterStatistics.Filter" + name), T("BetterStatistics.Filter" + name + "Tip"),
                entity => value(entity) == true, _ => OwnFilters() && ListsEntities() && Rows.Has(_tab, entity => value(entity) != null), order);

        private void BuiltInSorter(string name, int order, Func<EntityComponent, IComparable> key) =>
            Statistics.AddSorter(BuiltInPrefix + "Sort" + name, T("BetterStatistics.Sort" + name), key, _ => Rows.Has(_tab, entity => key(entity) != null), order);

        // Names in the player's language, so accents sort where they belong.
        private sealed class NameKey : IComparable
        {
            private readonly string _name;
            internal NameKey(string name) => _name = name;
            public int CompareTo(object other) => string.Compare(_name, (other as NameKey)?._name, StringComparison.CurrentCultureIgnoreCase);
        }
    }
}
