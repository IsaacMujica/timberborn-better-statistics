using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Timberborn.BatchControl;
using Timberborn.Goods;
using Timberborn.GoodsSampling;
using UnityEngine.UIElements;

namespace TimberbornBetterStatistics
{
    // The game's two graph tabs list no buildings or beavers but cards: one per good, in groups, and one per population
    // graph. This filters, sorts and folds those. The game makes them when their row is first on screen, so they are
    // looked up at each pass; there are a few dozen in the row that is shown.
    internal static class Cards
    {
        private static readonly ConditionalWeakTable<VisualElement, GoodSampleHistory> Goods = new ConditionalWeakTable<VisualElement, GoodSampleHistory>();
        private static readonly ConditionalWeakTable<VisualElement, GoodGroupSpec> GoodGroups = new ConditionalWeakTable<VisualElement, GoodGroupSpec>();
        private static readonly ConditionalWeakTable<VisualElement, object> GamePlaces = new ConditionalWeakTable<VisualElement, object>();

        internal static void Remember(VisualElement card, GoodSampleHistory history) => Goods.Add(card, history);
        internal static void Remember(VisualElement group, GoodGroupSpec spec) => GoodGroups.Add(group, spec);

        // What to show. The defaults give the game's own view.
        internal struct View
        {
            internal SearchText Search;
            internal string Group;      // name of the only group to show; null = all
            internal bool HideIdle, ByName, Descending, Fold;
            internal Func<string, string> GoodName;
            internal IReadOnlyList<Entry> GoodFilters;  // those that are on

            internal bool Filtering => Search != null && !Search.IsEmpty || Group != null || HideIdle || GoodFilters?.Count > 0;
        }

        internal static int Shown { get; private set; }
        internal static int Total { get; private set; }
        internal static readonly List<string> FoldKeys = new List<string>();

        internal static bool IsCardTab(string tab) => tab == StatisticsTabs.GoodStatistics || tab == StatisticsTabs.PopulationStatistics;

        internal static void Apply(BatchControlTab tab, View view)
        {
            Shown = Total = 0;
            FoldKeys.Clear();
            foreach (var row in Rows.All(tab))
            {
                // Only one row shows: the settlement's, or that of the selected district.
                if (row.Root.style.display.value == DisplayStyle.None) continue;
                if (tab.TabNameLocKey == StatisticsTabs.PopulationStatistics) ApplyGraphs(row.Root, view);
                else foreach (var group in row.Root.Children()) ApplyGoods(group, view);
            }
        }

        private static void ApplyGoods(VisualElement group, View view)
        {
            var items = group.Q<VisualElement>("Items");
            if (items == null || !GoodGroups.TryGetValue(group, out var spec)) return;
            var cards = new List<(VisualElement element, string name)>();
            bool any = false;
            foreach (var card in items.Children())
            {
                if (!Goods.TryGetValue(card, out var history)) return;
                string name = view.GoodName(history.GoodId);
                cards.Add((card, name));
                any |= Show(card, (view.Group == null || view.Group == spec.DisplayName.Value)
                    && (view.Search == null || view.Search.Finds(name)) && !(view.HideIdle && IsIdle(history)) && Accepts(view.GoodFilters, history.GoodId));
            }
            Set(group, any);
            Sort(items, cards, view);
            Fold(group, "Goods|" + spec.Id, view.Fold, FoldPlace.Row, items);
        }

        private static bool Accepts(IReadOnlyList<Entry> filters, string good)
        {
            if (filters == null) return true;
            foreach (var entry in filters)
            {
                bool matches = entry.Run(() => entry.KeepGood(good), true);
                if (!entry.Failed && !FilterStates.Shows(entry.State, matches)) return false;
            }
            return true;
        }

        private static void ApplyGraphs(VisualElement row, View view)
        {
            var cards = new List<(VisualElement element, string name)>();
            foreach (var graph in row.Children())
            {
                var title = graph.Q<Label>("Title");
                if (title == null) continue;
                cards.Add((graph, title.text));
                Show(graph, view.Search == null || view.Search.Finds(title.text));
                Fold(title.parent, "Graph|" + title.text, view.Fold, FoldPlace.Corner, graph.Q("Graph"), graph.Q("Toggles"));
            }
            Sort(row, cards, view);
        }

        private static bool Show(VisualElement card, bool show)
        {
            Total++;
            if (show) Shown++;
            Set(card, show);
            return show;
        }

        private static void Set(VisualElement element, bool shown) => element.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;

        private static void Fold(VisualElement place, string key, bool on, FoldPlace where, params VisualElement[] content)
        {
            bool folded = false;
            if (on)
            {
                FoldKeys.Add(key);
                folded = Folding.Show(place, key, where);
            }
            else Folding.Hide(place);
            foreach (var part in content) if (part != null) Set(part, !folded);
        }

        // Without stock, production or use on the last day.
        private static bool IsIdle(GoodSampleHistory history)
        {
            var samples = history.GoodSamples;
            if (samples.Count == 0) return true;
            var last = samples[samples.Count - 1];
            return last.Stock == 0 && last.Production == 0 && last.Consumption == 0;
        }

        private static void Sort(VisualElement parent, List<(VisualElement element, string name)> cards, View view)
        {
            for (int i = 0; i < cards.Count; i++)
                if (!GamePlaces.TryGetValue(cards[i].element, out _)) GamePlaces.Add(cards[i].element, i);
            var inGameOrder = cards.OrderBy(card => GamePlaces.TryGetValue(card.element, out object place) ? (int)place : 0);
            IEnumerable<(VisualElement element, string name)> order = inGameOrder;
            if (view.ByName)
                order = view.Descending ? inGameOrder.OrderByDescending(card => card.name, StringComparer.CurrentCultureIgnoreCase)
                    : inGameOrder.OrderBy(card => card.name, StringComparer.CurrentCultureIgnoreCase);
            Rows.Arrange(cards.Select(card => card.element).ToList(), order.Select(card => card.element).ToList());
        }
    }

    // The factories of the goods tab are internal, so they are found by name. Without them (another game version) the
    // goods tab keeps its stock look and everything else goes on.
    internal static class GoodsTab
    {
        internal static MethodBase Create(string factory)
        {
            var type = AccessTools.TypeByName("Timberborn.GoodStatisticsBatchControl." + factory);
            var method = type == null ? null : AccessTools.Method(type, "Create");
            if (method == null) Log.Warning(factory + " not found: no filters on the goods statistics tab.");
            return method;
        }

        internal static VisualElement Root(object made) => (VisualElement)AccessTools.Property(made.GetType(), "Root").GetValue(made);
    }

    [HarmonyPatch]
    internal static class GoodCardPatch
    {
        private static MethodBase _target;
        private static bool Prepare() => (_target ??= GoodsTab.Create("GoodStatisticsBatchControlItemFactory")) != null;
        private static MethodBase TargetMethod() => _target;

        private static void Postfix(GoodSampleHistory goodSampleHistory, object __result)
        {
            if (!Hook.Works("Goods filters")) return;
            try { Cards.Remember(GoodsTab.Root(__result), goodSampleHistory); }
            catch (Exception e) { Hook.Fail("Goods filters", e); }
        }
    }

    [HarmonyPatch]
    internal static class GoodGroupPatch
    {
        private static MethodBase _target;
        private static bool Prepare() => (_target ??= GoodsTab.Create("GoodStatisticsGroupFactory")) != null;
        private static MethodBase TargetMethod() => _target;

        private static void Postfix(GoodGroupSpec goodGroupSpec, object __result)
        {
            if (!Hook.Works("Goods filters")) return;
            try { Cards.Remember(GoodsTab.Root(__result), goodGroupSpec); }
            catch (Exception e) { Hook.Fail("Goods filters", e); }
        }
    }
}
