using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Timberborn.BatchControl;
using Timberborn.EntitySystem;
using Timberborn.GameDistricts;
using UnityEngine;
using UnityEngine.UIElements;

namespace TimberbornBetterStatistics
{
    // Filters, sorts, folds and extends the rows of the open tab. The game keeps its rows; they are only hidden, moved within
    // their group, or given one more element. Main thread only.
    internal static class Rows
    {
        private static readonly AccessTools.FieldRef<BatchControlTab, List<BatchControlRowGroup>> Groups =
            AccessTools.FieldRefAccess<BatchControlTab, List<BatchControlRowGroup>>("_rowGroups");
        private static readonly AccessTools.FieldRef<BatchControlRowGroup, List<BatchControlRow>> RowsOf =
            AccessTools.FieldRefAccess<BatchControlRowGroup, List<BatchControlRow>>("_rows");
        private static readonly AccessTools.FieldRef<BatchControlRowGroup, BatchControlRow> HeaderOf =
            AccessTools.FieldRefAccess<BatchControlRowGroup, BatchControlRow>("_headerRow");
        private static readonly AccessTools.FieldRef<BatchControlRow, List<IBatchControlRowItem>> ItemsOf =
            AccessTools.FieldRefAccess<BatchControlRow, List<IBatchControlRowItem>>("_batchControlRowItems");
        private static readonly Action<BatchControlRowGroup, int> SetVisibleCount =
            (Action<BatchControlRowGroup, int>)Delegate.CreateDelegate(typeof(Action<BatchControlRowGroup, int>),
                AccessTools.PropertySetter(typeof(BatchControlRowGroup), nameof(BatchControlRowGroup.VisibleChildrenCount)));

        // What applies now: filter buttons, own controls with a rule, the search, and the only group to show. None = the stock list.
        private static readonly List<Entry> Active = new List<Entry>();
        private static SearchText _search = new SearchText(null);
        private static string _onlyGroup;

        // Groups whose box is hidden because no row is left: other mods put controls in it that would stay behind.
        private static readonly HashSet<BatchControlRowGroup> Emptied = new HashSet<BatchControlRowGroup>();

        // The open tab's key when its groups can be folded; null = no fold buttons.
        internal static string FoldTab { get; set; }

        internal static bool Filtering => Active.Count > 0 || !_search.IsEmpty || _onlyGroup != null;

        // The player picked something that Clear turns off; the rule of a mod's own control alone is not that.
        internal static bool Picked { get; private set; }

        internal static void SetFilters(IEnumerable<Entry> active, string search, string onlyGroup)
        {
            Active.Clear();
            Active.AddRange(active);
            _search = new SearchText(search);
            _onlyGroup = onlyGroup;
            Picked = Active.Any(entry => entry.IsOn) || !_search.IsEmpty || onlyGroup != null;
        }

        // Groups without a title that were unfolded once: what the player folds after that stays folded.
        private static readonly HashSet<BatchControlRowGroup> Unfolded = new HashSet<BatchControlRowGroup>();

        // The window was closed: the game throws its rows away.
        internal static void Forget()
        {
            Emptied.Clear();
            Unfolded.Clear();
            FastRows.Forget();
        }

        // With one district picked the first rows may all be hidden, so then every row is there at once.
        internal static Func<bool> OneDistrict { get; set; }

        internal static void Stage(BatchControlTab tab)
        {
            if (OneDistrict?.Invoke() == true && !tab.IgnoreDistrictSelection) FastRows.Forget();
            else FastRows.Stage(Groups(tab), group => RowsOf(group));
        }

        // TImprove 4 UI can fold every group when a tab opens ("Auto-collapse management groups"). A tab with one group and no
        // title, as other mods and the statistics tabs have, then shows only a "+" on an empty page. Its box is found by name
        // because that mod is not required; without it, or when it changes, nothing happens.
        private static void UnfoldUntitled(BatchControlRowGroup group)
        {
            var header = HeaderOf(group);
            if (group.Root.GetType().Name != "CollapsiblePanel" || header.Entity || header.Root.childCount > 0 || ItemsOf(header).Count > 0 || !Unfolded.Add(group)) return;
            group.Root.GetType().GetMethod("SetExpand", new[] { typeof(bool) })?.Invoke(group.Root, new object[] { true });
        }

        internal static IEnumerable<BatchControlRow> All(BatchControlTab tab) => Groups(tab).SelectMany(group => RowsOf(group));

        internal static bool HasEntityRows(BatchControlTab tab) => All(tab).Any(row => row.Entity);

        internal static bool Lists(BatchControlTab tab, HashSet<string> templates) =>
            All(tab).Any(row => row.Entity && templates.Contains(Facts.TemplateName(row.Entity)));

        // Looks at the first rows of each group only: a group holds one kind of building or beaver, except in the power tab.
        internal static bool Has(BatchControlTab tab, Func<EntityComponent, bool> what) =>
            Groups(tab).Any(group => RowsOf(group).Where(row => row.Entity).Take(5).Any(row => what(row.Entity)));

        // The group's title; null when it has none (power networks). A group of a district is named after it.
        private static string Caption(BatchControlRowGroup group)
        {
            var header = HeaderOf(group);
            string caption = header.Entity ? header.Entity.GetComponent<DistrictCenter>()?.DistrictName ?? Facts.Name(header.Entity) : header.Root.Q<Label>("Text")?.text;
            return string.IsNullOrWhiteSpace(caption) ? null : caption;
        }

        internal static List<string> Captions(BatchControlTab tab) => Groups(tab).Select(Caption).Where(caption => caption != null).Distinct().ToList();

        private static bool Accepts(EntityComponent entity)
        {
            foreach (var entry in Active)
            {
                bool matches = entry.Run(() => entry.Keep(entity), true);
                if (!entry.Failed && !FilterStates.Shows(entry.State, matches)) return false;
            }
            return _search.IsEmpty || _search.Finds(Facts.Searchable(entity));
        }

        // After the game decided which rows of a group show: hides those the filters reject, then those of a folded group.
        internal static void AfterVisibility(BatchControlRowGroup group, ref bool anyVisible)
        {
            UnfoldUntitled(group);
            if (Emptied.Remove(group)) group.Root.style.display = DisplayStyle.Flex;
            if (Filtering && anyVisible)
            {
                bool shown = _onlyGroup == null || _onlyGroup == Caption(group);
                int visible = 0;
                foreach (var row in RowsOf(group))
                {
                    if (row.Root.style.display.value == DisplayStyle.None) continue;
                    Total++;
                    // Rows without a building or beaver (totals, notes) are not filtered.
                    if (!shown || row.Entity && !Accepts(row.Entity)) row.Root.style.display = DisplayStyle.None;
                    else visible++;
                }
                Shown += visible;
                SetVisibleCount(group, visible);
                anyVisible = visible > 0;
                HeaderOf(group).Root.style.display = anyVisible ? DisplayStyle.Flex : DisplayStyle.None;
                if (!anyVisible)
                {
                    group.Root.style.display = DisplayStyle.None;
                    Emptied.Add(group);
                }
            }
            Fold(group);
        }

        private static string FoldKey(BatchControlRowGroup group) => FoldTab + "|" + (Caption(group) ?? RuntimeHelpers.GetHashCode(group).ToString());

        // A title of plain VisualElements, without a name, is an empty stand-in. One set of buttons per group: ours stay away
        // while Settlement Stats shows its button in the title, or TImprove 4 UI shows its + or - beside it. Settlement Stats
        // can hide TImprove's (its setting "Collapse buttons"), and then ours are the ones to use.
        private static bool CanFold(BatchControlRowGroup group)
        {
            var title = HeaderOf(group).Root;
            if (string.IsNullOrEmpty(title.name)) return false;
            var other = title.Q<Button>("SettlementStatsCollapse");
            return !IsShown(other) && !(title.parent?.Children().OfType<Button>().Any(IsShown) ?? false);
        }

        private static bool IsShown(Button button) => button != null && button.style.display.value != DisplayStyle.None;

        internal static int CountFoldable(BatchControlTab tab) => FoldTab == null ? 0 : Groups(tab).Count(CanFold);

        // The title and its count stay; only the rows go.
        private static void Fold(BatchControlRowGroup group)
        {
            var title = HeaderOf(group).Root;
            if (FoldTab == null || !CanFold(group))
            {
                Folding.Hide(title);
                return;
            }
            bool folded = Folding.Show(title, FoldKey(group), FoldPlace.Title);
            // A district's title starts with its icon at the left edge.
            if (HeaderOf(group).Entity) title.style.paddingLeft = 30;
            if (!folded) return;
            foreach (var row in RowsOf(group)) row.Root.style.display = DisplayStyle.None;
        }

        internal static List<string> FoldKeys(BatchControlTab tab) =>
            FoldTab == null ? new List<string>() : Groups(tab).Where(CanFold).Select(FoldKey).ToList();

        // Rows left by the filters, and rows the game would list, since BeginCount.
        internal static int Shown { get; private set; }
        internal static int Total { get; private set; }

        // Rows the open tab lists now, folded groups included.
        internal static int CountVisible(BatchControlTab tab) => Groups(tab).Sum(group => group.VisibleChildrenCount);

        internal static void BeginCount() => Shown = Total = 0;

        // Puts the rows of every group in the sorter's order, or back in the game's own order (sorter null).
        internal static void Sort(BatchControlTab tab, Entry sorter, bool descending)
        {
            foreach (var group in Groups(tab))
            {
                var rows = RowsOf(group);
                if (rows.Count < 2) continue;
                IReadOnlyList<BatchControlRow> order = rows;
                if (sorter != null)
                {
                    var keyed = rows.Select(row => (row, key: row.Entity ? sorter.Run(() => sorter.Key(row.Entity), null) : null)).ToList();
                    if (sorter.Failed) return;
                    var withKey = keyed.Where(pair => pair.key != null);
                    IEnumerable<(BatchControlRow row, IComparable key)> sorted = sorter.Run(() =>
                        (descending ? withKey.OrderByDescending(pair => pair.key) : withKey.OrderBy(pair => pair.key)).ToList(), null);
                    if (sorted == null) return;
                    order = sorted.Concat(keyed.Where(pair => pair.key == null)).Select(pair => pair.row).ToList();
                }
                Arrange(rows.Select(row => row.Root).ToList(), order.Select(row => row.Root).ToList());
            }
        }

        // Puts the elements in this order. Only when they are one block in one parent: another mod may have put them in a box of its own.
        internal static void Arrange(IReadOnlyList<VisualElement> elements, IReadOnlyList<VisualElement> order)
        {
            var parent = elements.Count < 2 ? null : elements[0].parent;
            if (parent == null) return;
            int first = int.MaxValue, last = -1;
            foreach (var element in elements)
            {
                if (element.parent != parent) return;
                int index = parent.IndexOf(element);
                first = Math.Min(first, index);
                last = Math.Max(last, index);
            }
            if (last - first + 1 != elements.Count) return;
            for (int i = 0; i < order.Count; i++)
            {
                if (parent.IndexOf(order[i]) == first + i) continue;
                order[i].RemoveFromHierarchy();
                parent.Insert(first + i, order[i]);
            }
        }

        private sealed class Details
        {
            internal int Version;
            internal float NextUpdate;
            internal readonly List<(Entry entry, VisualElement element)> Items = new List<(Entry, VisualElement)>();
        }

        private static readonly ConditionalWeakTable<BatchControlRow, Details> DetailsOf = new ConditionalWeakTable<BatchControlRow, Details>();

        // After the game drew a row that is on screen (every frame): adds the mods' elements once, then updates them.
        internal static void AfterRowDrawn(BatchControlRow row)
        {
            if (!row.Entity) return;
            var details = DetailsOf.GetOrCreateValue(row);
            if (details.Version != Registry.Version) CreateDetails(row, details);
            if (Time.unscaledTime >= details.NextUpdate) UpdateDetails(row, details);
        }

        // Apart from the check above, so the checks of every frame make no garbage.
        private static void CreateDetails(BatchControlRow row, Details details)
        {
            details.Version = Registry.Version;
            foreach (var item in details.Items) item.element.RemoveFromHierarchy();
            details.Items.Clear();
            foreach (var entry in Registry.RowDetails)
            {
                if (!entry.ShowsOn(Statistics.CurrentTab)) continue;
                var element = entry.Run(() => entry.CreateDetail(row.Entity), null);
                if (element == null) continue;
                row.Root.Add(element);
                details.Items.Add((entry, element));
            }
            details.NextUpdate = 0;
        }

        private static void UpdateDetails(BatchControlRow row, Details details)
        {
            details.NextUpdate = Time.unscaledTime + 0.5f;
            foreach (var (entry, element) in details.Items)
                if (entry.UpdateDetail != null) entry.Run<object>(() => { entry.UpdateDetail(row.Entity, element); return null; }, null);
        }
    }
}
