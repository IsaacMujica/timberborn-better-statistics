using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Timberborn.AssetSystem;
using Timberborn.BatchControl;
using Timberborn.BlueprintSystem;
using Timberborn.CameraSystem;
using Timberborn.Characters;
using Timberborn.CoreUI;
using Timberborn.DropdownSystem;
using Timberborn.Goods;
using Timberborn.Localization;
using Timberborn.SingletonSystem;
using Timberborn.TooltipSystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace TimberbornBetterStatistics
{
    // Rearranges the game's Manage settlement window once it is built: the tab bar (this file), the sections for other
    // mods (.Sections.cs), the built-in filters (.BuiltIn.cs), and the settings box with colors (.Settings.cs). Main thread only.
    public sealed partial class StatisticsWindow : ILoadableSingleton, IPostLoadableSingleton, IUpdatableSingleton, IUnloadableSingleton
    {
        // Number of the game being loaded (Registry.BeginGame), set by the configurator.
        internal static int Game;
        internal static StatisticsWindow Instance { get; private set; }

        private const float TabWidth = 48, TabHeight = 44, ActiveTabHeight = 52, ButtonSize = 32, CameraOffset = 0.2f;
        private static readonly Color Gold = new Color(0.80f, 0.68f, 0.40f);
        private static readonly Color TextColor = new Color(0.93f, 0.89f, 0.78f);
        private static readonly Color Muted = new Color(0.70f, 0.66f, 0.56f);
        private static readonly Color ButtonColor = new Color(0.20f, 0.18f, 0.15f);
        private static readonly Color PressedColor = new Color(0.42f, 0.34f, 0.18f);

        private readonly IBatchControlBox _box;
        private readonly CameraHorizontalShifter _cameraShifter;
        private readonly CameraService _camera;
        private readonly EventBus _eventBus;
        private readonly ISpecService _specs;
        private readonly IAssetLoader _assets;
        private readonly ITooltipRegistrar _tooltips;
        private readonly VisualElementInitializer _initializer;
        private readonly VisualElementLoader _loader;
        private readonly DropdownItemsSetter _dropdowns;
        private readonly IGoodService _goods;
        private readonly GoodsGroupSpecService _goodGroups;
        private readonly BatchControlDistrict _district;
        private readonly CharacterPopulation _characters;
        private readonly ILoc _loc;
        private readonly int _game = Game;

        private VisualElement _root, _topRow, _tabButtons, _clip, _fixed, _middleRow, _content, _middleBorder, _rightBorder;
        private Button _scrollLeft, _scrollRight, _ownSide;
        private List<BatchControlTab> _tabs = new List<BatchControlTab>();
        private BatchControlTab _tab;   // the open tab; null while the window is closed
        private float _scroll;
        private bool _attached, _right;

        public StatisticsWindow(IBatchControlBox box, CameraHorizontalShifter cameraShifter, CameraService camera, EventBus eventBus, ISpecService specs,
            IAssetLoader assets, ITooltipRegistrar tooltips, VisualElementInitializer initializer, VisualElementLoader loader,
            DropdownItemsSetter dropdowns, IGoodService goods, GoodsGroupSpecService goodGroups,
            BatchControlDistrict district, CharacterPopulation characters, ILoc loc)
        {
            _box = box;
            _cameraShifter = cameraShifter;
            _camera = camera;
            _eventBus = eventBus;
            _specs = specs;
            _assets = assets;
            _tooltips = tooltips;
            _initializer = initializer;
            _loader = loader;
            _dropdowns = dropdowns;
            _goods = goods;
            _goodGroups = goodGroups;
            _district = district;
            _characters = characters;
            _loc = loc;
        }

        public void Load()
        {
            StatisticsSettings.FilePath = Path.Combine(Application.persistentDataPath, "BetterStatistics", "settings.txt");
            StatisticsSettings.Load();
        }

        // After every Load: the window exists and other mods (TImprove 4 UI's switch-side button) have added their parts.
        public void PostLoad()
        {
            try
            {
                Attach();
                _attached = true;
                Instance = this;
                FastRows.Loader = _loader;
                FastRows.Initializer = _initializer;
                Rows.OneDistrict = () => _district.SelectedDistrict;
                FastRows.Rebuild = () => { if (_tab != null) _tab.IsDirty = true; };
                Statistics.IsReady = true;
                StatisticsSettings.Changed += OnSettingsChanged;
                _eventBus.Register(this);
                Log.Info("Window ready: " + _tabs.Count + " tabs, switch side from " + (_ownSide == null ? "another mod" : "this mod") + ".");
            }
            catch (Exception e)
            {
                Log.Warning("The window could not be changed. " + e);
            }
        }

        public void Unload()
        {
            StatisticsSettings.Changed -= OnSettingsChanged;
            StatisticsSettings.External = null;
            StatisticsSettings.FilePath = null;
            Rows.SetFilters(Array.Empty<Entry>(), null, null);
            FastRows.Loader = null;
            FastRows.Initializer = null;
            FastRows.Rebuild = null;
            Rows.OneDistrict = null;
            Rows.FoldTab = null;
            Rows.Forget();
            Folding.Clear();
            Folding.CreateButton = null;
            Folding.Changed = null;
            Statistics.CurrentTab = null;
            Statistics.IsReady = false;
            Registry.EndGame(_game);
            if (Instance == this) Instance = null;
        }

        private void Attach()
        {
            // Everything that reads the game's private parts is looked up before the first change, so with a game version that
            // no longer has them the window stays stock.
            RuntimeHelpers.RunClassConstructor(typeof(Rows).TypeHandle);
            _root = (VisualElement)Field(_box, "_root");
            var controller = Field(_box, "_batchControlBoxTabController");
            _tabs = ((IEnumerable<BatchControlTab>)AccessTools.Property(controller.GetType(), "Tabs").GetValue(controller)).ToList();
            _topRow = Find("TopRow");
            _tabButtons = Find("TabButtons");
            _middleRow = Find("MiddleRow");
            _content = Find("Content");
            _middleBorder = Find("MiddleBorder");
            _rightBorder = Find("RightBorder");
            var close = Find("CancelButton");
            if (_tabButtons.childCount != _tabs.Count) Log.Warning(_tabButtons.childCount + " tab buttons for " + _tabs.Count + " tabs.");

            // What other mods put between the tabs and the close button joins the buttons that never move.
            var strangers = _topRow.Children().Skip(_topRow.IndexOf(_tabButtons) + 1).Where(element => element != close).ToList();

            BuildTabs();
            BuildFixedButtons(strangers, close);
            BuildSections();
            BuildSettingsBox();
            AddLines();
            _topRow.RegisterCallback<GeometryChangedEvent>(_ => LayoutTabs());
            ApplySettings();
        }

        private static object Field(object owner, string name) =>
            (AccessTools.Field(owner.GetType(), name) ?? throw new MissingFieldException(owner.GetType().Name, name)).GetValue(owner);

        private VisualElement Find(string name) => _root.Q<VisualElement>(name) ?? throw new InvalidOperationException("No " + name + " in the window.");

        // ---- Tabs ----

        // The game finds the active tab by its position in TabButtons, so the buttons stay in it, in order. Only the
        // container moves, into a clipped box between two arrows (the arrows show in scrolling mode).
        private void BuildTabs()
        {
            var bar = Row();
            bar.name = "BetterStatisticsTabs";
            bar.style.alignItems = Align.FlexEnd;
            bar.style.flexGrow = 1;
            bar.style.flexShrink = 1;
            bar.style.flexBasis = 0;
            bar.style.minWidth = 0;
            _topRow.Insert(_topRow.IndexOf(_tabButtons), bar);
            _scrollLeft = TextButton("<", () => ScrollBy(-3 * TabWidth));
            _scrollRight = TextButton(">", () => ScrollBy(3 * TabWidth));
            _scrollLeft.style.marginBottom = _scrollRight.style.marginBottom = 10;
            _clip = new VisualElement { name = "BetterStatisticsClip" };
            _clip.style.flexGrow = 1;
            _clip.style.flexShrink = 1;
            _clip.style.flexBasis = 0;
            _clip.style.minWidth = 0;
            _clip.style.flexDirection = FlexDirection.Row;
            bar.Add(_scrollLeft);
            bar.Add(_clip);
            bar.Add(_scrollRight);
            _clip.Add(_tabButtons);
            foreach (var tab in _tabButtons.Children()) tab.style.flexShrink = 0;
            _clip.RegisterCallback<GeometryChangedEvent>(_ => LayoutTabs());
            _clip.RegisterCallback<WheelEvent>(evt =>
            {
                if (!StatisticsSettings.ScrollTabs || MaxScroll() <= 0) return;
                ScrollBy(Math.Sign(evt.delta.y != 0 ? evt.delta.y : evt.delta.x) * TabWidth);
                evt.StopPropagation();
            });
        }

        private void ApplyTabMode()
        {
            bool scroll = StatisticsSettings.ScrollTabs;
            for (int i = 0; i < _tabs.Count && i < _tabButtons.childCount; i++)
                _tabButtons[i].style.display = StatisticsSettings.IsTabHidden(_tabs[i].TabNameLocKey) ? DisplayStyle.None : DisplayStyle.Flex;
            _clip.style.overflow = scroll ? Overflow.Hidden : Overflow.Visible;
            _tabButtons.style.flexWrap = scroll ? Wrap.NoWrap : Wrap.Wrap;
            _tabButtons.style.flexShrink = scroll ? 0 : 1;
            _tabButtons.style.flexGrow = scroll ? 0 : 1;
            if (!scroll) _scroll = 0;
            LayoutTabs();
        }

        private int ShownTabs() => _tabButtons.Children().Count(tab => tab.style.display.value != DisplayStyle.None);

        // Runs when the bar changes size. In rows every tab gets the same height: the stock active tab is 6 px taller, so
        // the rows would jump at each click.
        private void LayoutTabs()
        {
            float width = _clip.layout.width;
            if (!(width > 0)) return;
            bool scroll = StatisticsSettings.ScrollTabs;
            bool rows = !scroll && ShownTabs() > Mathf.Max(1, Mathf.FloorToInt(width / TabWidth));
            foreach (var tab in _tabButtons.Children())
            {
                tab.style.height = rows ? TabHeight : StyleKeyword.Null;
                tab.style.marginTop = rows ? 2 : StyleKeyword.Null;
            }
            // One row is as high as the active tab. When that tab is hidden, everything below would move up without this.
            _tabButtons.style.minHeight = rows ? StyleKeyword.Null : ActiveTabHeight;
            // Hidden, not removed: removing the arrows would change the width and bring them back.
            var arrows = scroll ? DisplayStyle.Flex : DisplayStyle.None;
            _scrollLeft.style.display = arrows;
            _scrollRight.style.display = arrows;
            ScrollBy(0);
            // The line under the bar has a fixed place in the stock window (50 px, for one row of 52).
            if (_topRow.layout.height > 0)
            {
                _middleBorder.style.top = _topRow.layout.height - 2;
                _middleLine.style.top = _topRow.layout.height;
            }
        }

        private float MaxScroll() => Mathf.Max(0, ShownTabs() * TabWidth - _clip.layout.width);

        private void ScrollBy(float distance)
        {
            float max = StatisticsSettings.ScrollTabs ? MaxScroll() : 0;
            _scroll = Mathf.Clamp(_scroll + distance, 0, max);
            _tabButtons.style.translate = new Translate(-_scroll, 0);
            _scrollLeft.style.visibility = max > 0 ? Visibility.Visible : Visibility.Hidden;
            _scrollRight.style.visibility = _scrollLeft.style.visibility;
            _scrollLeft.SetEnabled(_scroll > 0);
            _scrollRight.SetEnabled(_scroll < max);
        }

        private void ScrollToOpenTab()
        {
            if (!StatisticsSettings.ScrollTabs || _tab == null || !(_clip.layout.width > 0)) return;
            int index = _tabButtons.Children().Take(_tabs.IndexOf(_tab)).Count(tab => tab.style.display.value != DisplayStyle.None);
            float left = index * TabWidth, right = left + TabWidth;
            if (left < _scroll) ScrollBy(left - _scroll);
            else if (right > _scroll + _clip.layout.width) ScrollBy(right - _clip.layout.width - _scroll);
        }

        // ---- Settings, switch side, close ----

        private void BuildFixedButtons(List<VisualElement> strangers, VisualElement close)
        {
            _fixed = Row();
            _fixed.name = "BetterStatisticsButtons";
            _fixed.style.flexShrink = 0;
            _fixed.style.alignSelf = Align.FlexStart;
            _fixed.style.marginTop = 8;
            _fixed.style.marginLeft = 6;
            _fixed.style.marginRight = 12;
            _topRow.Add(_fixed);
            _topButtons = Row();
            _fixed.Add(_topButtons);

            VisualElement side = null;
            foreach (var element in strangers)
            {
                var button = element as Button ?? element.Q<Button>();
                if (side == null && button != null && button.text == "\u2194")
                {
                    side = element;
                    button.style.width = ButtonSize;
                    button.style.height = ButtonSize;
                    button.style.minWidth = ButtonSize;
                    button.style.marginLeft = 2;
                    button.style.marginRight = 2;
                    // Its own click runs first.
                    button.RegisterCallback<ClickEvent>(_ => button.schedule.Execute(OnSideChanged));
                }
                else _fixed.Add(element);
            }
            _fixed.Add(IconButton("BetterStatisticsSettings", "Gear", "...", ToggleSettings, "BetterStatistics.SettingsTip"));
            if (side == null)
            {
                _ownSide = IconButton("BetterStatisticsSide", "Side", "<>", () => StatisticsSettings.Change("SideRight", StatisticsSettings.SideRight ? 0 : 1), "BetterStatistics.SideTip");
                side = _ownSide;
            }
            _fixed.Add(side);
            _fixed.Add(close);
            close.style.position = Position.Relative;
            close.style.top = 0;
            close.style.right = 0;
            close.style.marginLeft = 2;
            close.style.marginRight = 0;
            close.style.marginTop = 0;
            close.style.marginBottom = 0;
            close.style.flexShrink = 0;
        }

        // The side is read from the window itself, so it is right whichever mod moved it.
        private void OnSideChanged()
        {
            if (_ownSide != null) _root.style.alignSelf = StatisticsSettings.SideRight ? Align.FlexEnd : Align.FlexStart;
            bool right = _root.style.alignSelf.value == Align.FlexEnd;
            if (right == _right) return;
            _right = right;
            Statistics.IsOnRight = right;
            PlaceSideBorder();
            if (_tab != null) ShiftCamera();
            Statistics.RaiseSideChanged();
        }

        // The game is about to show the window and has just asked for its own camera shift.
        internal void OnPanelOpened()
        {
            OnSideChanged();
            if (_right) ShiftCamera();
        }

        // The game adds the asked offset to the current one, so asking twice would shift too far: subtract what is there.
        private void ShiftCamera()
        {
            var projection = _camera.ProjectionMatrix;
            if (Mathf.Approximately(projection.m00, 0)) return;
            float wanted = _right && StatisticsSettings.MirrorCamera ? CameraOffset : -CameraOffset;
            _cameraShifter.EnableHorizontalCameraShift(wanted - projection.m02 / projection.m00);
        }

        // ---- Events ----

        [OnEvent]
        public void OnTabShown(BatchControlTabShownEvent shown)
        {
            _tab = shown.BatchControlTab;
            Statistics.CurrentTab = _tab.TabNameLocKey;
            Safely("Opening a tab", () =>
            {
                ScrollToOpenTab();
                ShowSections();
            });
        }

        [OnEvent]
        public void OnWindowHidden(BatchControlBoxHiddenEvent hidden)
        {
            _tab = null;
            Statistics.CurrentTab = null;
            _settingsOpen = false;
            Safely("Closing the window", () =>
            {
                RefreshSettingsBox();
                _search.SetValueWithoutNotify(string.Empty);
                _updateSearchHint();
                ApplyFilters();
                Rows.Forget();
                _cardsChanged = false;
            });
        }

        public void UpdateSingleton()
        {
            if (!_attached || _tab == null) return;
            FastRows.AttachSome();
            if (_shownVersion != Registry.Version || FoldButtonsChanged()) Safely("Showing the sections", ShowSections);
            UpdateRows();
        }

        private void OnSettingsChanged() => Safely("Applying the settings", ApplySettings);

        // The game's own window must go on when a part of ours fails.
        private static void Safely(string what, Action action)
        {
            try { action(); }
            catch (Exception e) { Log.Warning(what + " failed. " + e); }
        }

        private void ApplySettings()
        {
            ApplyTabMode();
            OnSideChanged();
            if (_tab != null && _right) ShiftCamera();
            ApplyColors();
            TurnSets();
            RefreshSettingsBox();
            if (_tab != null) ShowSections();
        }

        // ---- Small parts ----

        private string T(string key) => _loc.T(key);

        private static VisualElement Row()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            return row;
        }

        private static Label Text(string text, Color color, float width = 0)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.style.color = color;
            label.style.fontSize = 13;
            if (width > 0) label.style.width = width;
            return label;
        }

        private Button TextButton(string text, Action action)
        {
            var button = new Button(action) { text = text };
            button.style.height = 26;
            button.style.flexShrink = 0;
            button.style.marginLeft = 2;
            button.style.marginRight = 2;
            button.style.paddingLeft = 7;
            button.style.paddingRight = 7;
            button.style.fontSize = 13;
            button.style.color = TextColor;
            button.style.backgroundColor = ButtonColor;
            Border(button, Gold);
            return button;
        }

        private Button IconButton(string name, string sprite, string letters, Action action, string tooltipKey)
        {
            var icon = LoadSprite(sprite);
            var button = IconButton(icon, letters, action);
            button.name = name;
            Tip(button, T(tooltipKey));
            return button;
        }

        private Button IconButton(Sprite icon, string letters, Action action)
        {
            var button = TextButton(icon == null ? letters : string.Empty, action);
            button.style.width = ButtonSize;
            button.style.height = ButtonSize;
            button.style.paddingLeft = button.style.paddingRight = button.style.paddingTop = button.style.paddingBottom = 2;
            if (icon == null) return button;
            var image = new VisualElement { pickingMode = PickingMode.Ignore };
            image.style.flexGrow = 1;
            image.style.backgroundImage = new StyleBackground(icon);
            button.Add(image);
            return button;
        }

        private Sprite LoadSprite(string name)
        {
            try { return _assets.LoadSafe<Sprite>("Sprites/BetterStatistics/" + name); }
            catch (Exception e) { Log.Warning("Picture " + name + " not loaded: " + e.Message); return null; }
        }

        private void Tip(VisualElement element, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            try { _tooltips.Register(element, text); }
            catch (Exception e) { Log.Warning("Tooltip not registered: " + e.Message); }
        }

        private static void Border(VisualElement element, Color color)
        {
            element.style.borderTopWidth = element.style.borderBottomWidth = element.style.borderLeftWidth = element.style.borderRightWidth = 1;
            element.style.borderTopColor = element.style.borderBottomColor = element.style.borderLeftColor = element.style.borderRightColor = color;
        }

        // The game's text field, cut down to one row of the given height; it blocks the game's hotkeys while in use.
        private TextField Field(string name, float height, float width)
        {
            var field = new TextField { name = name };
            field.AddToClassList("text-field");
            field.style.height = height;
            field.style.width = width;
            field.style.fontSize = 13;
            foreach (var part in field.Query<VisualElement>().ToList())
            {
                part.style.minHeight = StyleKeyword.Null;
                part.style.maxHeight = height;
                part.style.paddingTop = part.style.paddingBottom = part.style.marginTop = part.style.marginBottom = 0;
            }
            field.style.backgroundColor = new Color(0.08f, 0.12f, 0.10f, 0.95f);
            field.style.color = TextColor;
            Border(field, Gold);
            _initializer.InitializeVisualElement(field);
            return field;
        }
    }
}
