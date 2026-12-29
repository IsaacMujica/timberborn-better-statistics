using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Timberborn.BlueprintSystem;
using Timberborn.EntitySystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace System.Runtime.CompilerServices
{
    // Needed for init-only properties (records) on netstandard2.1.
    internal static class IsExternalInit
    {
    }
}

namespace TimberbornBetterStatistics
{
    // ---- For other mods: a filter without code ----
    //
    // A blueprint file in your mod, for example Blueprints/StatisticsFilters/MyPumps.blueprint.json:
    //    { "StatisticsFilterSpec": { "Id": "MyMod.Pumps", "TextLocKey": "MyMod.PumpsFilter", "TooltipLocKey": "MyMod.PumpsTip",
    //      "Order": 100, "Tabs": [ "BatchControl.Workplaces" ], "Buildings": [ "MyPump.Folktails", "MyPump.IronTeeth" ] } }
    // It adds a filter that lists only the named buildings, or all others. Names of the other
    // faction are never found, so one file serves both. No Tabs = every tab that lists one of the buildings.
    public sealed record StatisticsFilterSpec : ComponentSpec
    {
        [Serialize] public string Id { get; init; }
        [Serialize] public string TextLocKey { get; init; }
        [Serialize] public string TooltipLocKey { get; init; }
        [Serialize] public int Order { get; init; }
        [Serialize] public ImmutableArray<string> Tabs { get; init; }
        [Serialize] public ImmutableArray<string> Buildings { get; init; }
    }

    // The game's own tabs, as the `tabs` functions below receive them (BatchControlTab.TabNameLocKey). A mod's tab uses its own key.
    public static class StatisticsTabs
    {
        public const string Population = "BatchControl.Population";
        public const string Housing = "BatchControl.Housing";
        public const string Workplaces = "BatchControl.Workplaces";
        public const string Storage = "BatchControl.Storage";
        public const string Power = "BatchControl.Mechanical";
        public const string Wellbeing = "Wellbeing.DisplayName";
        public const string Migration = "BatchControl.Migration";
        public const string Distribution = "BatchControl.Distribution";
        public const string GoodStatistics = "BatchControl.GoodStatistics";
        public const string PopulationStatistics = "BatchControl.PopulationStatistics";
    }

    // ---- For other mods: every section of the Manage settlement window ----
    //
    // Reference this DLL (Private=false, and list the mod in RequiredMods), or copy link/BetterStatisticsLink.cs into your
    // mod to use the same calls without needing Better Statistics to be installed.
    //
    // Call from Load() of a game-context singleton; those entries go away when the game is left. Main thread only.
    //  - id: yours, for example "MyMod.Pumps". The same id again replaces the entry; Remove(id) takes it away.
    //  - tabs: gets the open tab's key (StatisticsTabs) and says if the entry shows there; null = every tab.
    //  - order: low numbers first. The built-in search is first in its section.
    //  - An entry whose code throws is switched off and named in Player.log; the window and the other entries go on.
    //
    // Tabs are added the game's own way (a BatchControlModule); this mod makes sure two mods can use the same number.
    public static class Statistics
    {
        public const int ApiVersion = 3;

        // Filter section: your text with a list "any / yes / no". Yes lists only the rows `keep` accepts, no only the others.
        // Active filters add up.
        public static void AddFilter(string id, string text, string tooltip, Func<EntityComponent, bool> keep, Func<string, bool> tabs = null, int order = 100) =>
            Registry.Add(new Entry(Section.Filter, id, tabs, order) { Text = text, Tooltip = tooltip, Keep = NotNull(keep, nameof(keep)) });

        // Filter section: a list to pick one of `texts`, with "all" before them. `keep` gets the row and the number of the
        // picked text (0 = the first of yours); it is not asked while "all" is picked. Needs ApiVersion 3.
        public static void AddFilterChoice(string id, string label, IReadOnlyList<string> texts, Func<EntityComponent, int, bool> keep, Func<string, bool> tabs = null, int order = 100)
        {
            NotNull(keep, nameof(keep));
            var entry = new Entry(Section.FilterChoice, id, tabs, order) { Text = label, Texts = NotNull(texts, nameof(texts)).ToArray() };
            entry.Keep = entity => keep(entity, entry.Picked - 1);
            Registry.Add(entry);
        }

        // Filter section of the goods statistics tab: like AddFilter, for goods. `keep` gets the good's id, for
        // example "Water". Needs ApiVersion 3.
        public static void AddGoodFilter(string id, string text, string tooltip, Func<string, bool> keep, int order = 100) =>
            Registry.Add(new Entry(Section.GoodFilter, id, tab => tab == StatisticsTabs.GoodStatistics, order) { Text = text, Tooltip = tooltip, KeepGood = NotNull(keep, nameof(keep)) });

        // Filter section: anything of your own (a slider, a switch). `keep` is optional and always applies on its tabs;
        // return true for every row while your control filters nothing, and call Refresh() when it changes. Set it back when
        // FiltersCleared runs.
        public static void AddFilterItem(string id, Func<VisualElement> create, Func<EntityComponent, bool> keep = null, Func<string, bool> tabs = null, int order = 100) =>
            Registry.Add(new Entry(Section.FilterItem, id, tabs, order) { Create = NotNull(create, nameof(create)), Keep = keep });

        // Filter section: a complete filter bar of your own (search, filters, sorting) that takes the place of the built-in
        // search and sorting on its tabs. On by default; the player can turn it off in the window's settings ("<name> filters").
        //  - create: makes the bar for the tab that was opened; called each time it opens.
        //  - turn: true = filter and sort with your bar; false = stop at once and leave every row as the game shows it.
        //    Called before the first tab opens and at every change.
        // Needs ApiVersion 2. Add the set even when you have nothing to show now, with tabs that say no.
        public static void AddFilterSet(string id, string name, Func<string, bool> tabs, Func<string, VisualElement> create, Action<bool> turn, int order = 100) =>
            Registry.Add(new Entry(Section.FilterSet, id, NotNull(tabs, nameof(tabs)), order) { Text = name, CreateSet = NotNull(create, nameof(create)), Turn = NotNull(turn, nameof(turn)) });

        // Sorting: one more choice in the sort button. Rows without a value (null) go last.
        public static void AddSorter(string id, string text, Func<EntityComponent, IComparable> key, Func<string, bool> tabs = null, int order = 100) =>
            Registry.Add(new Entry(Section.Sorter, id, tabs, order) { Text = text, Key = NotNull(key, nameof(key)) });

        // Row details: an element at the end of a building's or beaver's row (null = none for this one). `update` is optional
        // and runs about twice a second for the rows on screen.
        public static void AddRowDetail(string id, Func<EntityComponent, VisualElement> create, Action<EntityComponent, VisualElement> update = null, Func<string, bool> tabs = null, int order = 100) =>
            Registry.Add(new Entry(Section.RowDetail, id, tabs, order) { CreateDetail = NotNull(create, nameof(create)), UpdateDetail = update });

        // Top bar: a button next to settings, switch side and close. Without an icon the text is shown (one or two letters).
        public static void AddTopButton(string id, string text, Sprite icon, string tooltip, Action click, int order = 100) =>
            Registry.Add(new Entry(Section.TopButton, id, null, order) { Text = text, Icon = icon, Tooltip = tooltip, Click = NotNull(click, nameof(click)) });

        // Title row: anything, left of the time and district lists. The game hides this row on some tabs.
        public static void AddTitleItem(string id, Func<VisualElement> create, Func<string, bool> tabs = null, int order = 100) =>
            Registry.Add(new Entry(Section.Title, id, tabs, order) { Create = NotNull(create, nameof(create)) });

        // A full-width element above the list, under the filter section.
        public static void AddAboveList(string id, Func<VisualElement> create, Func<string, bool> tabs = null, int order = 100) =>
            Registry.Add(new Entry(Section.AboveList, id, tabs, order) { Create = NotNull(create, nameof(create)) });

        // A full-width element at the bottom of the window.
        public static void AddBelowList(string id, Func<VisualElement> create, Func<string, bool> tabs = null, int order = 100) =>
            Registry.Add(new Entry(Section.BelowList, id, tabs, order) { Create = NotNull(create, nameof(create)) });

        public static void Remove(string id) => Registry.Remove(id);

        // Filters and sorts the open tab again, for example after your own control changed.
        public static void Refresh() => Registry.RequestRefresh();

        // Key of the open tab; null while the window is closed. The game posts BatchControlTabShownEvent when it changes.
        public static string CurrentTab { get; internal set; }

        // True once the window is ready for this game. While it is false (this mod's hooks failed), show your parts yourself.
        public static bool IsReady { get; internal set; }

        // True while the built-in search, filters and sorting are in use: the window is ready and the player has not turned the
        // filter section off. A mod with filters of its own for the game's tabs can step aside while this is true.
        public static bool FiltersOn => IsReady && StatisticsSettings.FilterSection;

        public static bool IsOnRight { get; internal set; }

        public static Color BackgroundColor => ToColor("BackgroundColor");
        public static Color TitleColor => ToColor("TitleColor");
        public static Color BorderColor => ToColor("BorderColor");

        public static event Action ColorsChanged;
        public static event Action SideChanged;
        // The player pressed Clear: set your own controls back to "everything". Needs ApiVersion 3.
        public static event Action FiltersCleared;

        internal static void RaiseColorsChanged() => Raise(ColorsChanged, nameof(ColorsChanged));
        internal static void RaiseSideChanged() => Raise(SideChanged, nameof(SideChanged));
        internal static void RaiseFiltersCleared() => Raise(FiltersCleared, nameof(FiltersCleared));

        // One listener that throws must not stop the others.
        private static void Raise(Action listeners, string name)
        {
            if (listeners == null) return;
            foreach (Action listener in listeners.GetInvocationList())
            {
                try { listener(); }
                catch (Exception e) { Log.Warning("A " + name + " listener of " + listener.Method.DeclaringType?.Assembly.GetName().Name + " failed. " + e); }
            }
        }

        private static Color ToColor(string key)
        {
            int color = StatisticsSettings.Find(key).Value;
            return new Color(((color >> 24) & 0xFF) / 255f, ((color >> 16) & 0xFF) / 255f, ((color >> 8) & 0xFF) / 255f, (color & 0xFF) / 255f);
        }

        private static T NotNull<T>(T value, string name) where T : class => value ?? throw new ArgumentNullException(name);
    }

    internal enum Section { Filter, FilterChoice, GoodFilter, FilterItem, FilterSet, Sorter, RowDetail, TopButton, Title, AboveList, BelowList }

    // One thing a mod (or this one) added. Its code runs only through Run, which switches a failing entry off.
    internal sealed class Entry
    {
        internal readonly Section Section;
        internal readonly string Id;
        internal readonly int Order;
        private readonly Func<string, bool> _tabs;
        internal int Game;

        internal string Text, Tooltip;
        internal Sprite Icon;
        internal Action Click;
        internal Func<EntityComponent, bool> Keep;
        internal Func<string, bool> KeepGood;
        internal string[] Texts;      // of a list
        internal int Picked;          // in a list; 0 = all
        internal Func<EntityComponent, IComparable> Key;
        internal Func<VisualElement> Create;
        internal Func<EntityComponent, VisualElement> CreateDetail;
        internal Action<EntityComponent, VisualElement> UpdateDetail;

        internal Func<string, VisualElement> CreateSet;
        internal Action<bool> Turn;
        internal bool? Turned;  // what a filter set was last told

        internal FilterState State;   // of an any / yes / no filter
        internal bool Failed { get; private set; }

        internal Entry(Section section, string id, Func<string, bool> tabs, int order)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("An id is needed, for example \"MyMod.Pumps\".", nameof(id));
            Section = section;
            Id = id;
            Order = order;
            _tabs = tabs;
        }

        // A filter set to yes or no, or a list with something picked.
        internal bool IsOn => State != FilterState.Off || Picked > 0;

        internal bool NamesTabs => _tabs != null;

        internal bool ShowsOn(string tab) => !Failed && tab != null && (_tabs == null || Run(() => _tabs(tab), false));

        internal T Run<T>(Func<T> code, T fallback)
        {
            if (Failed) return fallback;
            try { return code(); }
            catch (Exception e)
            {
                Failed = true;
                Log.Warning("\"" + Id + "\" (" + Section + ") failed and is switched off until the next load. " + e);
                Registry.MarkChanged();
                return fallback;
            }
        }
    }

    internal static class Registry
    {
        private static readonly List<Entry> Entries = new List<Entry>();
        // Counts the games loaded since the start; entries added during one go away with it.
        private static int _game;

        internal static int Version { get; private set; }
        internal static bool RefreshRequested { get; set; }

        // Row details are asked for on every row drawn, so their list is kept ready. Once there was one, rows are still looked
        // at after the last is gone, to take its element away.
        internal static bool HadRowDetails { get; private set; }
        internal static Entry[] RowDetails { get; private set; } = Array.Empty<Entry>();

        internal static int BeginGame() => ++_game;

        internal static void EndGame(int game)
        {
            if (Entries.RemoveAll(entry => entry.Game == game) == 0) return;
            HadRowDetails = false;
            MarkChanged();
        }

        internal static void Add(Entry entry)
        {
            entry.Game = _game;
            var old = Entries.Find(e => e.Id == entry.Id);
            if (old != null)
            {
                entry.State = old.State;
                if (entry.Texts != null && old.Picked <= entry.Texts.Length) entry.Picked = old.Picked;
                Entries.Remove(old);
            }
            Entries.Add(entry);
            MarkChanged();
        }

        internal static void Remove(string id)
        {
            if (Entries.RemoveAll(entry => entry.Id == id) > 0) MarkChanged();
        }

        internal static void MarkChanged()
        {
            Version++;
            RowDetails = Of(Section.RowDetail).ToArray();
            HadRowDetails |= RowDetails.Length > 0;
        }

        internal static void RequestRefresh() => RefreshRequested = true;

        internal static IEnumerable<Entry> Of(params Section[] sections) =>
            Entries.Where(entry => !entry.Failed && sections.Contains(entry.Section)).OrderBy(entry => entry.Order).ThenBy(entry => entry.Id, StringComparer.Ordinal);
    }
}
