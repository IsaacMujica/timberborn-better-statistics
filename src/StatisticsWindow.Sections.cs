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
        private VisualElement _groupPlace, _sortPlace;
        private Button _directionButton, _idleButton, _foldButton, _clearButton;
        private Label _count, _searchHint;
        private TextField _search;
        private Action _updateSearchHint;
        private readonly Dictionary<Entry, VisualElement> _elements = new Dictionary<Entry, VisualElement>();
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
            _filterSection.style.flexDirection = FlexDirection.Row;
            _filterSection.style.flexWrap = Wrap.Wrap;
            _filterSection.style.alignItems = Align.Center;
            _root.Insert(_root.IndexOf(_aboveList) + 1, _filterSection);

            _titleItems = Row();
            _titleItems.name = "BetterStatisticsTitleItems";
            _titleItems.style.marginRight = 10;
            var spacer = _middleRow.Q<VisualElement>("Spacer");
            _middleRow.Insert(spacer != null ? _middleRow.IndexOf(spacer) + 1 : 1, _titleItems);

            // Another mod's whole filter bar, on a line of its own.
            _setPlace = new VisualElement { name = "BetterStatisticsFilterSets" };
            _setPlace.style.width = Length.Percent(100);
            _filterSection.Add(_setPlace);

            _search = Field("BetterStatisticsSearch", 26, 190);
            _search.style.marginRight = 4;
            _searchHint = Hint(_search, out _updateSearchHint);
            _search.RegisterValueChangedCallback(_ => ApplyFilters());
            _filterSection.Add(_search);
            _groupPlace = Row();
            _filterSection.Add(_groupPlace);
            _idleButton = TextButton(T("BetterStatistics.HideIdle"), () => { _hideIdle = !_hideIdle; ShowPressed(_idleButton, _hideIdle); ApplyFilters(); });
            Tip(_idleButton, T("BetterStatistics.HideIdleTip"));
            _filterSection.Add(_idleButton);
            _filterItems = Row();
            _filterItems.style.flexWrap = Wrap.Wrap;
            _filterItems.style.flexShrink = 1;
            _filterSection.Add(_filterItems);
            _clearButton = TextButton(T("BetterStatistics.Clear"), ClearFilters);
            Tip(_clearButton, T("BetterStatistics.ClearTip"));
            _filterSection.Add(_clearButton);
            _count = Text(string.Empty, Muted);
            _count.style.marginLeft = 4;
            _count.style.marginRight = 6;
            _filterSection.Add(_count);
            var spring = new VisualElement();
            spring.style.flexGrow = 1;
            _filterSection.Add(spring);
            _sortPlace = Row();
            _filterSection.Add(_sortPlace);
            _directionButton = TextButton(string.Empty, () => { _descending = !_descending; ShowDirection(); RefreshRows(); });
            Tip(_directionButton, T("BetterStatistics.DirectionTip"));
            _filterSection.Add(_directionButton);
            _foldButton = TextButton(string.Empty, () => Folding.ToggleAll(FoldKeys()));
            _filterSection.Add(_foldButton);

            Folding.CreateButton = (text, action) => TextButton(text, action);
            Folding.Changed = RefreshRows;
            AddBuiltIns();
            AddBlueprintFilters();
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
        private bool Shows(Entry entry, string tab) => entry.ShowsOn(tab) && (entry.Section != Section.Filter || entry.NamesTabs || ListsEntities());

        // Fills every section for the open tab. An entry's element is made once per game and kept.
        private void ShowSections()
        {
            _shownVersion = Registry.Version;
            string tab = _tab.TabNameLocKey;
            foreach (var gone in _elements.Keys.Except(Registry.Of((Section[])Enum.GetValues(typeof(Section)))).ToList())
            {
                _elements[gone]?.RemoveFromHierarchy();
                _elements.Remove(gone);
            }
            Fill(_topButtons, tab, Section.TopButton);
            Fill(_titleItems, tab, Section.Title);
            SetShown(_aboveList, Fill(_aboveList, tab, Section.AboveList) > 0);
            SetShown(_belowList, Fill(_belowList, tab, Section.BelowList) > 0);

            ShowSets(tab);
            bool own = OwnFilters(), cards = own && Cards.IsCardTab(tab), search = cards || own && ListsEntities();
            Rows.FoldTab = StatisticsSettings.FoldGroups && tab != StatisticsTabs.Migration && !Cards.IsCardTab(tab) ? tab : null;
            _foldable = Rows.CountFoldable(_tab);
            int filters = Fill(_filterItems, tab, Section.Filter, Section.FilterItem);
            _sorters = own && ListsEntities() ? Registry.Of(Section.Sorter).Where(entry => entry.ShowsOn(tab)).ToList()
                : cards ? Registry.Of(Section.Sorter).Where(entry => entry.Id == SortByName).ToList() : new List<Entry>();
            _searchHint.text = T(cards ? "BetterStatistics.SearchName" : "BetterStatistics.Search");
            SetShown(_search, search);
            SetShown(_idleButton, cards && tab == StatisticsTabs.GoodStatistics);
            ShowPressed(_idleButton, _hideIdle);
            bool groups = ShowGroups(own, tab);
            ShowSorters();
            bool section = StatisticsSettings.FilterSection && (search || groups || filters > 0 || Rows.FoldTab != null && Rows.FoldKeys(_tab).Count > 0);
            SetShown(_filterSection, _setPlace.childCount > 0 || section);
            SetShown(_filterItems, StatisticsSettings.FilterSection);
            ApplyFilters();
        }

        // The list to pick one group, where there are at least two.
        private bool ShowGroups(bool own, string tab)
        {
            _groupPlace.Clear();
            if (!own || tab == StatisticsTabs.Migration) return false;
            var names = tab == StatisticsTabs.GoodStatistics ? _goodGroups.GoodGroupSpecs.Select(group => group.DisplayName.Value).ToList()
                : tab == StatisticsTabs.PopulationStatistics ? new List<string>() : Rows.Captions(_tab);
            // A group that is gone (the last building of its kind) would leave an empty list.
            if (_groups.TryGetValue(tab, out var picked) && !names.Contains(picked)) _groups.Remove(tab);
            if (names.Count < 2) return false;
            var texts = names.Prepend(T("BetterStatistics.AllGroups")).ToList();
            _groupPlace.Add(Choice(T("BetterStatistics.Group"), 170, texts, () => names.IndexOf(OnlyGroup()) + 1, index =>
            {
                if (index == 0) _groups.Remove(tab);
                else _groups[tab] = names[index - 1];
                ApplyFilters();
            }));
            return true;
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
                case Section.Filter:
                    Button filter = null;
                    filter = TextButton(entry.Text ?? entry.Id, () =>
                    {
                        entry.State = FilterStates.Next(entry.State);
                        ShowState(filter, entry);
                        ApplyFilters();
                    });
                    filter.style.marginTop = 1;
                    filter.style.marginBottom = 1;
                    ShowState(filter, entry);
                    Tip(filter, (string.IsNullOrEmpty(entry.Tooltip) ? string.Empty : entry.Tooltip + "\n") + T("BetterStatistics.FilterTip"));
                    return filter;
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

        private static readonly Color HideColor = new Color(0.45f, 0.20f, 0.14f);

        private void ShowState(Button filter, Entry entry)
        {
            string text = entry.Text ?? entry.Id;
            filter.text = entry.State == FilterState.Only ? string.Format(T("BetterStatistics.FilterOnly"), text)
                : entry.State == FilterState.Hide ? string.Format(T("BetterStatistics.FilterHide"), text) : text;
            filter.style.backgroundColor = entry.State == FilterState.Only ? PressedColor : entry.State == FilterState.Hide ? HideColor : ButtonColor;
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
                Rows.SetFilters(Registry.Of(Section.Filter, Section.FilterItem)
                        .Where(entry => entry.Keep != null && (entry.State != FilterState.Off || entry.Section == Section.FilterItem) && Shows(entry, tab)).ToList(),
                    own && ListsEntities() ? _search.value : null, own ? OnlyGroup() : null);
            }
            RefreshRows();
        }

        // Everything but the sorting and the other mods' own controls.
        private void ClearFilters()
        {
            _search.SetValueWithoutNotify(string.Empty);
            _updateSearchHint();
            _hideIdle = false;
            _groups.Clear();
            foreach (var entry in Registry.Of(Section.Filter))
            {
                entry.State = FilterState.Off;
                if (_elements.TryGetValue(entry, out var element) && element is Button filter) ShowState(filter, entry);
            }
            ShowSections();
        }

        private void RefreshRows() => _rowsDirty = true;

        private const string SortByName = BuiltInPrefix + "SortName";

        private Entry Sorter() => StatisticsSettings.FilterSection ? _sorters.Find(entry => entry.Id == _sorterId) : null;

        private void ShowSorters()
        {
            _sortPlace.Clear();
            ShowDirection();
            if (_sorters.Count == 0) return;
            var sorters = _sorters;
            _sortPlace.Add(Choice(T("BetterStatistics.Sort"), 170, sorters.Select(entry => entry.Text).Prepend(T("BetterStatistics.SortGame")).ToList(),
                () => sorters.FindIndex(entry => entry.Id == _sorterId) + 1, index =>
                {
                    _sorterId = index == 0 ? null : sorters[index - 1].Id;
                    ShowDirection();
                    RefreshRows();
                }));
        }

        private void ShowDirection()
        {
            SetShown(_directionButton, Sorter() != null);
            _directionButton.text = T(_descending ? "BetterStatistics.Descending" : "BetterStatistics.Ascending");
        }

        // Each frame while the window is open: redoes filters and order when something changed, and once a second while
        // any is on (workers, statuses and rows change by themselves). With nothing on it does nothing, except on the two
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
            if (!_rowsDirty && !(active && Time.unscaledTime >= _nextRowRefresh)) return;
            _rowsDirty = false;
            _nextRowRefresh = Time.unscaledTime + RowRefreshSeconds;
            try
            {
                Rows.BeginCount();
                _tab.UpdateRowsVisibility();
                if (Cards.IsCardTab(_tab.TabNameLocKey)) RefreshCards(cards, sorter != null);
                else
                {
                    if (sorter != null || _sorted) Rows.Sort(_tab, sorter, _descending);
                    _sorted = sorter != null;
                    ShowCount(Rows.Filtering, Rows.Shown, Rows.Total);
                }
                var keys = FoldKeys();
                SetShown(_foldButton, StatisticsSettings.FilterSection && keys.Count > 1);
                _foldButton.text = T(Folding.AllFolded(keys) ? "BetterStatistics.UnfoldAll" : "BetterStatistics.FoldAll");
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
            if (!own && !_cardsChanged) return;
            _cardsChanged = own;
            var view = new Cards.View { GoodName = id => _goods.GetGood(id).PluralDisplayName.Value };
            if (own)
            {
                view.Search = new SearchText(_search.value);
                view.Group = OnlyGroup();
                view.HideIdle = _hideIdle && _tab.TabNameLocKey == StatisticsTabs.GoodStatistics;
                view.ByName = sorted;
                view.Descending = _descending;
                view.Fold = StatisticsSettings.FoldGroups; // TImprove 4 UI has no fold buttons on these two tabs
            }
            Cards.Apply(_tab, view);
            ShowCount(view.Filtering, Cards.Shown, Cards.Total);
            // The game has not made the cards of this row yet: look again soon.
            if (Cards.Total == 0) _nextRowRefresh = Time.unscaledTime + 0.1f;
        }

        private void ShowCount(bool filtering, int shown, int total)
        {
            SetShown(_count, filtering);
            SetShown(_clearButton, filtering);
            if (filtering) _count.text = string.Format(T("BetterStatistics.Count"), shown, total);
        }
    }
}
