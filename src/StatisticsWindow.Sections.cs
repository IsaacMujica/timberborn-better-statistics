using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace TimberbornBetterStatistics
{
    // The places where this mod and others add things: filter section, title row, above and below the list, top buttons.
    public sealed partial class StatisticsWindow
    {
        private const float RowRefreshSeconds = 1f;

        private VisualElement _topButtons, _titleItems, _filterSection, _filterItems, _setPlace, _aboveList, _belowList;
        private VisualElement _searchLine, _sortLine, _ownItems;
        private Choice _sort, _group;
        private Toggle _idle;
        private Button _directionButton, _foldButton, _unfoldButton, _clearButton;
        private Label _count, _searchHint;
        private TextField _search;
        private Action _updateSearchHint;
        private readonly Dictionary<Entry, VisualElement> _elements = new Dictionary<Entry, VisualElement>();
        private readonly Dictionary<Entry, Choice> _lists = new Dictionary<Entry, Choice>();
        private const float FoldCheckSeconds = 0.25f;
        private int _shownVersion = -1;
        private int _foldable;
        private float _nextFoldCheck;
        private List<Entry> _sorters = new List<Entry>();
        private string _sorterId;
        private bool _descending, _sorted, _rowsDirty, _hideIdle, _cardsChanged;
        // The group picked on each tab.
        private readonly Dictionary<string, string> _groups = new Dictionary<string, string>(StringComparer.Ordinal);
        private float _nextRowRefresh;

        private void BuildSections()
        {
            // The window stacks its children from the bottom up: a lower index is lower on the screen.
            _belowList = FullWidth("BetterStatisticsBelowList");
            _root.Insert(0, _belowList);
            _aboveList = FullWidth("BetterStatisticsAboveList");
            _root.Insert(_root.IndexOf(_content) + 1, _aboveList);
            _filterSection = FullWidth("BetterStatisticsFilters");
            _root.Insert(_root.IndexOf(_aboveList) + 1, _filterSection);

            _titleItems = Row();
            _titleItems.name = "BetterStatisticsTitleItems";
            _titleItems.style.marginRight = 10;
            var spacer = _middleRow.Q<VisualElement>("Spacer");
            _middleRow.Insert(spacer != null ? _middleRow.IndexOf(spacer) + 1 : 1, _titleItems);

            // Another mod's whole filter bar, on a line of its own.
            _setPlace = new VisualElement { name = "BetterStatisticsFilterSets" };
            _filterSection.Add(_setPlace);
            BuildSearchLine();
            BuildSortLine();
            BuildFilterLines();

            Folding.CreateButton = (text, action) => TextButton(text, action);
            Folding.Changed = RefreshRows;
            AddBuiltIns();
            AddBlueprintFilters();
        }

        // From the top: search and folding, then sorting and group, then the filters. The first two lines are the same on
        // every tab, and a tool that has nothing to do there is gray: each stays where the player learned to find it.
        private void BuildSearchLine()
        {
            _searchLine = Row();
            _searchLine.style.height = 32;
            _search = Field("BetterStatisticsSearch", 26, 230);
            _search.style.marginRight = 4;
            _searchHint = Hint(_search, out _updateSearchHint);
            _search.RegisterValueChangedCallback(_ => ApplyFilters());
            _searchLine.Add(_search);
            _clearButton = FixedButton("BetterStatistics.Clear", 90, ClearFilters);
            Tip(_clearButton, T("BetterStatistics.ClearTip"));
            _searchLine.Add(_clearButton);
            _count = Text(string.Empty, Muted, 170);
            _count.style.marginLeft = 6;
            _searchLine.Add(_count);
            _searchLine.Add(Spring());
            _unfoldButton = FixedButton("BetterStatistics.UnfoldAll", 116, () => Folding.SetAll(FoldKeys(), false));
            _searchLine.Add(_unfoldButton);
            _foldButton = FixedButton("BetterStatistics.FoldAll", 116, () => Folding.SetAll(FoldKeys(), true));
            _searchLine.Add(_foldButton);
            _filterSection.Add(_searchLine);
        }

        private void BuildSortLine()
        {
            _sortLine = Row();
            _sortLine.style.height = 32;
            _sort = new Choice(this, T("BetterStatistics.Sort"), 60);
            _sort.Root.style.width = 260;
            _sortLine.Add(_sort.Root);
            _directionButton = FixedButton("BetterStatistics.Ascending", 130, () => { _descending = !_descending; ShowDirection(); RefreshRows(); });
            Tip(_directionButton, T("BetterStatistics.DirectionTip"));
            _directionButton.style.marginLeft = 6;
            _sortLine.Add(_directionButton);
            _sortLine.Add(Spring());
            _group = new Choice(this, T("BetterStatistics.Group"), 60);
            _group.Root.style.width = 300;
            _sortLine.Add(_group.Root);
            _filterSection.Add(_sortLine);
        }

        // The filters stand in columns of equal width; other mods' own controls get a line below them.
        private void BuildFilterLines()
        {
            _filterItems = Row();
            _filterItems.style.flexWrap = Wrap.Wrap;
            _filterSection.Add(_filterItems);
            _ownItems = Row();
            _ownItems.style.flexWrap = Wrap.Wrap;
            _filterSection.Add(_ownItems);
            _idle = _loader.LoadVisualElement("Game/BatchControl/PopulationStatisticsToggle").Q<Toggle>("Toggle");
            _idle.text = T("BetterStatistics.HideIdle");
            _idle.style.width = Length.Percent(FilterColumn);
            _idle.style.height = 30;
            _idle.style.marginLeft = _idle.style.marginRight = _idle.style.marginTop = _idle.style.marginBottom = 0;
            _idle.RegisterValueChangedCallback(changed => { _hideIdle = changed.newValue; ApplyFilters(); });
            Tip(_idle, T("BetterStatistics.HideIdleTip"));
        }

        // Percent of the line: three filters. The game's list keeps 56 px for its arrow and margins, so in narrower columns the
        // picked text ("unemployed", Spanish "todos") would be cut.
        private const float FilterColumn = 100f / 3;

        private Button FixedButton(string text, float width, Action action)
        {
            var button = TextButton(T(text), action);
            button.style.width = width;
            button.style.paddingLeft = button.style.paddingRight = 2;
            button.style.unityTextAlign = TextAnchor.MiddleCenter;
            return button;
        }

        private static VisualElement Spring()
        {
            var spring = new VisualElement();
            spring.style.flexGrow = 1;
            return spring;
        }

        private static VisualElement FullWidth(string name)
        {
            var element = new VisualElement { name = name };
            element.style.flexShrink = 0;
            element.style.paddingLeft = 12;
            element.style.paddingRight = 12;
            element.style.paddingTop = 4;
            element.style.paddingBottom = 4;
            element.style.display = DisplayStyle.None;
            return element;
        }

        private static Label Hint(TextField field, out Action update)
        {
            var hint = Text(string.Empty, Muted);
            hint.style.position = Position.Absolute;
            hint.style.left = 6;
            hint.style.top = 0;
            hint.style.bottom = 0;
            hint.style.unityTextAlign = TextAnchor.MiddleLeft;
            field.Add(hint);
            bool focused = false;
            void Update() => hint.style.display = !focused && string.IsNullOrEmpty(field.value) ? DisplayStyle.Flex : DisplayStyle.None;
            field.RegisterValueChangedCallback(_ => Update());
            field.RegisterCallback<FocusInEvent>(_ => { focused = true; Update(); });
            field.RegisterCallback<FocusOutEvent>(_ => { focused = false; Update(); });
            update = Update;
            return hint;
        }

        // Filters that other mods describe in a blueprint file (StatisticsFilterSpec).
        private void AddBlueprintFilters()
        {
            foreach (var spec in _specs.GetSpecs<StatisticsFilterSpec>())
            {
                try
                {
                    var buildings = new HashSet<string>(Items(spec.Buildings), StringComparer.Ordinal);
                    var tabs = new HashSet<string>(Items(spec.Tabs), StringComparer.Ordinal);
                    if (buildings.Count == 0) { Log.Warning("Filter " + spec.Id + " names no buildings."); continue; }
                    Statistics.AddFilter(spec.Id, T(spec.TextLocKey), string.IsNullOrEmpty(spec.TooltipLocKey) ? null : T(spec.TooltipLocKey),
                        entity => buildings.Contains(Facts.TemplateName(entity)),
                        tab => tabs.Count > 0 ? tabs.Contains(tab) : _tab != null && Rows.Lists(_tab, buildings), spec.Order);
                }
                catch (Exception e) { Log.Warning("Filter blueprint " + spec.Id + " skipped. " + e); }
            }
        }

        private static IEnumerable<string> Items(ImmutableArray<string> array) => array.IsDefaultOrEmpty ? Enumerable.Empty<string>() : array;

        private const string SettlementStatsId = "SettlementStats";

        // A Settlement Stats from before AddFilterSet puts its own search, filters and sorting on these tabs and works every
        // second; two would fight, so ours stay away there. A newer one adds the set SettlementStatsId instead.
        private static readonly HashSet<string> SettlementStatsTabs = new HashSet<string>(StringComparer.Ordinal)
        {
            StatisticsTabs.Workplaces, StatisticsTabs.Housing, StatisticsTabs.Storage, StatisticsTabs.Power, StatisticsTabs.Wellbeing, StatisticsTabs.Distribution,
            StatisticsTabs.Population, StatisticsTabs.GoodStatistics, StatisticsTabs.PopulationStatistics,
        };

        private static readonly Lazy<bool> SettlementStatsLoaded = new Lazy<bool>(() =>
            AppDomain.CurrentDomain.GetAssemblies().Any(assembly => assembly.GetName().Name == "TimberbornSettlementStats"));

        // The rows are buildings or beavers; on the game's other tabs they are districts.
        private bool ListsEntities() => _tab.TabNameLocKey != StatisticsTabs.Migration && _tab.TabNameLocKey != StatisticsTabs.Distribution
            && !Cards.IsCardTab(_tab.TabNameLocKey) && Rows.HasEntityRows(_tab);

        private static bool HasOldSettlementStats() =>
            SettlementStatsLoaded.Value && Registry.Of(Section.FilterSet).All(entry => entry.Id != SettlementStatsId);

        // Our own search, filters and sorting work on the open tab: no other bar is in charge there.
        private bool OwnFilters() => StatisticsSettings.FilterSection && _tab != null && _setPlace.childCount == 0
            && !(SettlementStatsTabs.Contains(_tab.TabNameLocKey) && HasOldSettlementStats());

        private bool OwnCards() => Cards.IsCardTab(_tab.TabNameLocKey) && OwnFilters();

        private static readonly Lazy<bool> TImproveLoaded = new Lazy<bool>(() =>
            AppDomain.CurrentDomain.GetAssemblies().Any(assembly => assembly.GetName().Name == "TImprove4Ui"));

        // Both have fold buttons of their own, which can come and go while a tab is open: Settlement Stats hides TImprove's a
        // moment after the tab opens, and either can be switched in the settings.
        private bool FoldButtonsChanged()
        {
            if (Rows.FoldTab == null || !(TImproveLoaded.Value || SettlementStatsLoaded.Value) || Time.unscaledTime < _nextFoldCheck) return false;
            _nextFoldCheck = Time.unscaledTime + FoldCheckSeconds;
            int before = _foldable;
            _foldable = Rows.CountFoldable(_tab);
            return _foldable != before;
        }

        private List<string> FoldKeys() => _tab == null ? new List<string>() : OwnCards() ? Cards.FoldKeys.ToList() : Rows.FoldKeys(_tab);

        // Tells each filter set if it is on, when that changed.
        private void TurnSets()
        {
            foreach (var entry in Registry.Of(Section.FilterSet).ToList())
            {
                bool on = !StatisticsSettings.IsSetOff(entry.Id);
                if (entry.Turned == on) continue;
                entry.Turned = on;
                entry.Run<object>(() => { entry.Turn(on); return null; }, null);
                // Its order may still be in the rows: the game's order comes back with the next refresh.
                _sorted = true;
            }
        }

        // Shows the bars of the sets that are on for this tab.
        private void ShowSets(string tab)
        {
            TurnSets();
            _setPlace.Clear();
            foreach (var entry in Registry.Of(Section.FilterSet).ToList())
            {
                if (entry.Turned != true || !entry.ShowsOn(tab)) continue;
                var bar = entry.Run(() => entry.CreateSet(tab), null);
                if (bar == null) continue;
                _initializer.InitializeVisualElement(bar);
                _setPlace.Add(bar);
            }
            SetShown(_setPlace, _setPlace.childCount > 0);
        }

        // A filter that names no tabs shows wherever there is something to filter.
        private bool Shows(Entry entry, string tab)
        {
            if (!entry.ShowsOn(tab)) return false;
            if (entry.Section == Section.GoodFilter) return OwnCards();
            return entry.NamesTabs || entry.Section != Section.Filter && entry.Section != Section.FilterChoice || ListsEntities();
        }

        // Fills every section for the open tab. An entry's element is made once per game and kept.
        private void ShowSections()
        {
            _shownVersion = Registry.Version;
            string tab = _tab.TabNameLocKey;
            foreach (var gone in _elements.Keys.Except(Registry.Of((Section[])Enum.GetValues(typeof(Section)))).ToList())
            {
                _elements[gone]?.RemoveFromHierarchy();
                _elements.Remove(gone);
                _lists.Remove(gone);
            }
            Fill(_topButtons, tab, Section.TopButton);
            Fill(_titleItems, tab, Section.Title);
            SetShown(_aboveList, Fill(_aboveList, tab, Section.AboveList) > 0);
            SetShown(_belowList, Fill(_belowList, tab, Section.BelowList) > 0);

            ShowSets(tab);
            bool own = OwnFilters(), cards = own && Cards.IsCardTab(tab), search = cards || own && ListsEntities();
            Rows.FoldTab = StatisticsSettings.FoldGroups && tab != StatisticsTabs.Migration && !Cards.IsCardTab(tab) ? tab : null;
            _foldable = Rows.CountFoldable(_tab);
            int filters = Fill(_filterItems, tab, Section.Filter, Section.FilterChoice, Section.GoodFilter) + Fill(_ownItems, tab, Section.FilterItem);
            if (cards && tab == StatisticsTabs.GoodStatistics) _filterItems.Insert(0, _idle);
            _sorters = own && ListsEntities() ? Registry.Of(Section.Sorter).Where(entry => entry.ShowsOn(tab)).ToList()
                : cards ? Registry.Of(Section.Sorter).Where(entry => entry.Id == SortByName).ToList() : new List<Entry>();
            _searchHint.text = T(cards ? "BetterStatistics.SearchName" : "BetterStatistics.Search");
            _search.SetEnabled(search);
            bool groups = OfferGroups(own, tab);
            OfferSorters();
            bool on = StatisticsSettings.FilterSection;
            bool lines = on && (search || groups || filters > 0 || Rows.FoldTab != null && Rows.FoldKeys(_tab).Count > 0);
            SetShown(_searchLine, lines);
            // Beside another mod's bar only what folds is ours.
            SetShown(_sortLine, lines && (search || groups));
            SetShown(_filterItems, on && _filterItems.childCount > 0);
            SetShown(_ownItems, on && _ownItems.childCount > 0);
            SetShown(_filterSection, _setPlace.childCount > 0 || lines);
            ApplyFilters();
        }

        // The list to pick one group; gray where there are not at least two.
        private bool OfferGroups(bool own, string tab)
        {
            var names = !own || tab == StatisticsTabs.Migration || tab == StatisticsTabs.PopulationStatistics ? new List<string>()
                : tab == StatisticsTabs.GoodStatistics ? _goodGroups.GoodGroupSpecs.Select(group => group.DisplayName.Value).ToList() : Rows.Captions(_tab);
            // A group that is gone (the last building of its kind) would leave an empty list.
            if (_groups.TryGetValue(tab, out var picked) && !names.Contains(picked)) _groups.Remove(tab);
            _group.Offer(names.Prepend(T("BetterStatistics.AllGroups")), () => names.IndexOf(OnlyGroup()) + 1, index =>
            {
                if (index == 0) _groups.Remove(tab);
                else _groups[tab] = names[index - 1];
                ApplyFilters();
            });
            _group.Enable(names.Count > 1);
            return names.Count > 1;
        }

        private string OnlyGroup() => _tab != null && _groups.TryGetValue(_tab.TabNameLocKey, out var group) ? group : null;

        private static void SetShown(VisualElement element, bool shown) => element.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;

        private int Fill(VisualElement place, string tab, params Section[] sections)
        {
            place.Clear();
            foreach (var entry in Registry.Of(sections).ToList())
            {
                if (!Shows(entry, tab)) continue;
                if (!_elements.TryGetValue(entry, out var element))
                {
                    element = Build(entry);
                    _elements[entry] = element;
                }
                if (element != null) place.Add(element);
            }
            return place.childCount;
        }

        private VisualElement Build(Entry entry)
        {
            switch (entry.Section)
            {
                case Section.FilterChoice:
                    return FilterList(entry, entry.Texts.Prepend(T("BetterStatistics.All")), () => entry.Picked, index => entry.Picked = index, entry.Tooltip);
                case Section.Filter:
                case Section.GoodFilter:
                    // In the order of FilterState.
                    return FilterList(entry, new[] { T("BetterStatistics.FilterAny"), T("BetterStatistics.FilterYes"), T("BetterStatistics.FilterNo") },
                        () => (int)entry.State, index => entry.State = (FilterState)index,
                        (string.IsNullOrEmpty(entry.Tooltip) ? string.Empty : entry.Tooltip + "\n") + T("BetterStatistics.FilterTip"));
                case Section.TopButton:
                    var button = IconButton(entry.Icon, entry.Text ?? "?", () => entry.Run<object>(() => { entry.Click(); return null; }, null));
                    Tip(button, entry.Tooltip);
                    return button;
                default:
                    return entry.Run(() =>
                    {
                        var element = entry.Create();
                        if (element != null) _initializer.InitializeVisualElement(element);
                        return element;
                    }, null);
            }
        }

        private VisualElement FilterList(Entry entry, IEnumerable<string> texts, Func<int> get, Action<int> set, string tooltip)
        {
            string label = entry.Text ?? entry.Id;
            var list = new Choice(this, label, entry.Section == Section.FilterChoice ? 80 : 115);
            list.Root.style.width = Length.Percent(FilterColumn);
            list.Root.style.paddingRight = 10;
            list.Offer(texts, get, index => { set(index); ApplyFilters(); });
            // With its name, which may be too long for the column.
            Tip(list.Root, string.IsNullOrEmpty(tooltip) ? label : label + "\n" + tooltip);
            _lists[entry] = list;
            return list.Root;
        }

        private static void ShowPressed(Button button, bool pressed) => button.style.backgroundColor = pressed ? PressedColor : ButtonColor;

        // ---- Filtering and sorting ----

        private void ApplyFilters()
        {
            string tab = _tab?.TabNameLocKey;
            if (tab == null || !StatisticsSettings.FilterSection) Rows.SetFilters(Array.Empty<Entry>(), null, null);
            else
            {
                bool own = OwnFilters() && !Cards.IsCardTab(tab);
                Rows.SetFilters(Registry.Of(Section.Filter, Section.FilterChoice, Section.FilterItem)
                        .Where(entry => entry.Keep != null && (entry.IsOn || entry.Section == Section.FilterItem) && Shows(entry, tab)).ToList(),
                    own && ListsEntities() ? _search.value : null, own ? OnlyGroup() : null);
            }
            RefreshRows();
        }

        // Everything but the sorting. Other mods set their own controls back when they hear of it.
        private void ClearFilters()
        {
            _search.SetValueWithoutNotify(string.Empty);
            _updateSearchHint();
            _hideIdle = false;
            _idle.SetValueWithoutNotify(false);
            _groups.Clear();
            foreach (var entry in Registry.Of(Section.Filter, Section.FilterChoice, Section.GoodFilter))
            {
                entry.State = FilterState.Off;
                entry.Picked = 0;
                if (_lists.TryGetValue(entry, out var list)) list.Refresh();
            }
            Statistics.RaiseFiltersCleared();
            ShowSections();
        }

        private void RefreshRows() => _rowsDirty = true;

        private const string SortByName = BuiltInPrefix + "SortName";

        private Entry Sorter() => StatisticsSettings.FilterSection ? _sorters.Find(entry => entry.Id == _sorterId) : null;

        private void OfferSorters()
        {
            var sorters = _sorters;
            _sort.Offer(sorters.Select(entry => entry.Text).Prepend(T("BetterStatistics.SortGame")), () => sorters.FindIndex(entry => entry.Id == _sorterId) + 1, index =>
            {
                _sorterId = index == 0 ? null : sorters[index - 1].Id;
                ShowDirection();
                RefreshRows();
            });
            _sort.Enable(sorters.Count > 0);
            ShowDirection();
        }

        private void ShowDirection()
        {
            _directionButton.SetEnabled(Sorter() != null);
            _directionButton.text = T(_descending ? "BetterStatistics.Descending" : "BetterStatistics.Ascending");
        }

        // Each frame while the window is open: redoes filters and order when something changed, and once a second while
        // any is on (workers, statuses and rows change by themselves). With nothing on it only counts, except on the two
        // graph tabs, where the game adds its cards late.
        private void UpdateRows()
        {
            if (Registry.RefreshRequested)
            {
                Registry.RefreshRequested = false;
                _rowsDirty = true;
            }
            var sorter = Sorter();
            bool cards = OwnCards();
            bool active = cards || Rows.Filtering || sorter != null;
            if (!_rowsDirty && Time.unscaledTime < _nextRowRefresh) return;
            bool redo = _rowsDirty || active;
            _rowsDirty = false;
            _nextRowRefresh = Time.unscaledTime + RowRefreshSeconds;
            try
            {
                ShowAges();
                if (!redo)
                {
                    ShowTotal();
                    return;
                }
                if (!cards && (_sorted || sorter != null || Rows.Filtering)) FastRows.AttachAll();
                Rows.BeginCount();
                _tab.UpdateRowsVisibility();
                if (Cards.IsCardTab(_tab.TabNameLocKey)) RefreshCards(cards, sorter != null);
                else
                {
                    if (sorter != null || _sorted) Rows.Sort(_tab, sorter, _descending);
                    _sorted = sorter != null;
                    if (Rows.Filtering) ShowCount(Rows.Picked, Rows.Shown, Rows.Total);
                    else ShowTotal();
                }
                var keys = FoldKeys();
                _unfoldButton.SetEnabled(Folding.AnyFolded(keys));
                _foldButton.SetEnabled(keys.Count > 0 && !Folding.AllFolded(keys));
            }
            catch (Exception e)
            {
                Log.Warning("Rows not refreshed; filters and sorting are off. " + e);
                Rows.SetFilters(Array.Empty<Entry>(), null, null);
                _sorters.Clear();
            }
        }

        // When another bar takes over, the cards get the game's look back once and are then left alone.
        private void RefreshCards(bool own, bool sorted)
        {
            if (!own && !_cardsChanged)
            {
                ShowCount(false, 0, 0);
                return;
            }
            _cardsChanged = own;
            var view = new Cards.View { GoodName = id => _goods.GetGood(id).PluralDisplayName.Value };
            if (own)
            {
                view.Search = new SearchText(_search.value);
                view.Group = OnlyGroup();
                view.HideIdle = _hideIdle && _tab.TabNameLocKey == StatisticsTabs.GoodStatistics;
                view.GoodFilters = Registry.Of(Section.GoodFilter).Where(entry => entry.IsOn).ToList();
                view.ByName = sorted;
                view.Descending = _descending;
                view.Fold = StatisticsSettings.FoldGroups; // TImprove 4 UI has no fold buttons on these two tabs
            }
            Cards.Apply(_tab, view);
            ShowCount(view.Filtering, Cards.Shown, Cards.Total);
            // The game has not made the cards of this row yet: look again soon.
            if (Cards.Total == 0) _nextRowRefresh = Time.unscaledTime + 0.1f;
        }

        // Nothing is filtered: all of all. Where another bar is in charge the count is its own business.
        private void ShowTotal()
        {
            int total = OwnFilters() && !Cards.IsCardTab(_tab.TabNameLocKey) ? Rows.CountVisible(_tab) : 0;
            ShowCount(false, total, total);
        }

        private void ShowCount(bool picked, int shown, int total)
        {
            _clearButton.SetEnabled(picked);
            _count.text = total == 0 ? string.Empty : string.Format(T("BetterStatistics.Count"), shown, total);
            _count.style.color = picked ? TextColor : Muted;
        }
    }
}
