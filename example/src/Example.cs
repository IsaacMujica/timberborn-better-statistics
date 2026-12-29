using System;
using System.Collections.Generic;
using System.Linq;
using Bindito.Core;
using Timberborn.BatchControl;
using Timberborn.CoreUI;
using Timberborn.EntitySystem;
using Timberborn.Localization;
using Timberborn.SingletonSystem;
using Timberborn.WorkSystem;
using UnityEngine;
using UnityEngine.UIElements;
using YourMod;

namespace BetterStatisticsExample
{
    [Context("Game")]
    public sealed class ExampleConfigurator : Configurator
    {
        protected override void Configure()
        {
            Bind<Example>().AsSingleton();
            Bind<HeightTab>().AsSingleton();
            MultiBind<BatchControlModule>().ToProvider<HeightTabModule>().AsSingleton();
        }
    }

    // One entry in each section of the window, all about how high a building or beaver stands. Copy the ones you need.
    public sealed class Example : ILoadableSingleton, IUnloadableSingleton
    {
        private const int High = 6, Middle = 3;

        private readonly ILoc _loc;
        private Slider _slider;
        private Label _above;

        public Example(ILoc loc) => _loc = loc;

        public void Load()
        {
            // Filter section.
            BetterStatisticsLink.AddFilter("Example.High", T("High"), T("HighTip"), entity => Height(entity) >= High);
            BetterStatisticsLink.AddFilterChoice("Example.Level", T("Level"), new[] { T("LevelLow"), T("LevelMiddle"), T("LevelHigh") },
                (entity, picked) => Level(entity) == picked, OnWorkplaces);
            BetterStatisticsLink.AddFilterItem("Example.Slider", CreateSlider, entity => _slider == null || Height(entity) >= _slider.value, OnPopulation);
            BetterStatisticsLink.AddGoodFilter("Example.Wood", T("Wood"), T("WoodTip"), good => good == "Log" || good == "Plank" || good == "TreatedPlank");
            BetterStatisticsLink.AddFilterSet("Example.Set", T("Name"), tab => tab == HeightTab.Key, CreateFilterBar, on => HeightTab.Lowest = on ? _setLowest : 0);
            // "Small homes" is a filter without code: mod/Blueprints/StatisticsFilters.

            // Sorting and rows.
            BetterStatisticsLink.AddSorter("Example.Height", T("Height"), entity => Height(entity));
            BetterStatisticsLink.AddRowDetail("Example.Detail", entity => Note(HeightText(entity)), (entity, element) => ((Label)element).text = HeightText(entity), OnWorkplaces);

            // Around the list.
            BetterStatisticsLink.AddTopButton("Example.Button", "Ex", null, T("ButtonTip"), () => Debug.Log("[Example] Button pressed on " + BetterStatisticsLink.CurrentTab));
            BetterStatisticsLink.AddTitleItem("Example.Title", () => Note(T("Title")), OnWorkplaces);
            BetterStatisticsLink.AddAboveList("Example.Above", () => _above = Note(T("Above")), OnWorkplaces);
            BetterStatisticsLink.AddBelowList("Example.Below", () => Note(T("Below")), OnWorkplaces);

            BetterStatisticsLink.ColorsChanged += OnColorsChanged;
            BetterStatisticsLink.SideChanged += OnSideChanged;
            BetterStatisticsLink.FiltersCleared += OnFiltersCleared;
        }

        // The entries go away by themselves, the listeners don't.
        public void Unload()
        {
            BetterStatisticsLink.ColorsChanged -= OnColorsChanged;
            BetterStatisticsLink.SideChanged -= OnSideChanged;
            BetterStatisticsLink.FiltersCleared -= OnFiltersCleared;
            HeightTab.Lowest = 0;
        }

        private static bool OnWorkplaces(string tab) => tab == "BatchControl.Workplaces";
        private static bool OnPopulation(string tab) => tab == "BatchControl.Population";

        internal static int Height(EntityComponent entity) => Mathf.RoundToInt(entity.Transform.position.y);

        private static int Level(EntityComponent entity) => Height(entity) >= High ? 2 : Height(entity) >= Middle ? 1 : 0;

        private string HeightText(EntityComponent entity) => T("Height") + " " + Height(entity);

        // A control of your own: tell the window when it changes, and set it back when the player presses Clear.
        private VisualElement CreateSlider()
        {
            _slider = new Slider(T("From"), 0, 20);
            _slider.style.width = 220;
            _slider.style.color = Color.white;
            _slider.RegisterValueChangedCallback(_ => BetterStatisticsLink.Refresh());
            return _slider;
        }

        private void OnFiltersCleared() => _slider?.SetValueWithoutNotify(0);

        // A whole filter bar, on this mod's own tab. It is made again each time the tab opens, so its state is kept here.
        private int _setLowest;

        private VisualElement CreateFilterBar(string tab)
        {
            Button button = null;
            button = new Button(() =>
            {
                _setLowest = _setLowest == 0 ? High : 0;
                HeightTab.Lowest = _setLowest;
                button.text = BarText();
                BetterStatisticsLink.Refresh();
            }) { text = BarText() };
            button.style.width = 180;
            button.style.height = 26;
            button.style.color = Color.white;
            button.style.backgroundColor = BetterStatisticsLink.TitleColor;
            return button;
        }

        private string BarText() => T(_setLowest == 0 ? "BarAll" : "BarHigh");

        private void OnColorsChanged()
        {
            Debug.Log("[Example] Colors changed: background " + BetterStatisticsLink.BackgroundColor);
            if (_above != null) _above.style.color = BetterStatisticsLink.BorderColor;
        }

        private static void OnSideChanged() => Debug.Log("[Example] Window on the " + (BetterStatisticsLink.IsOnRight ? "right" : "left"));

        private string T(string key) => _loc.T("BetterStatisticsExample." + key);

        internal static Label Note(string text)
        {
            var label = new Label(text);
            label.style.color = Color.white;
            label.style.marginLeft = 6;
            return label;
        }
    }

    // A tab of your own is added the game's way; Better Statistics only keeps the numbers of two mods apart.
    public sealed class HeightTabModule : IProvider<BatchControlModule>
    {
        private readonly HeightTab _tab;

        public HeightTabModule(HeightTab tab) => _tab = tab;

        public BatchControlModule Get()
        {
            var builder = new BatchControlModule.Builder();
            builder.AddTab(_tab, 95);
            return builder.Build();
        }
    }

    // Lists the workplaces with their height, one group for each kind.
    public sealed class HeightTab : BatchControlTab
    {
        internal const string Key = "BetterStatisticsExample.Tab";

        // Set by the filter bar: rows below this height are not shown.
        internal static int Lowest;

        private readonly VisualElementLoader _loader;
        private readonly BatchControlRowGroupFactory _groups;

        public HeightTab(VisualElementLoader loader, BatchControlDistrict district, EventBus eventBus, BatchControlRowGroupFactory groups) : base(loader, district, eventBus)
        {
            _loader = loader;
            _groups = groups;
        }

        public override string TabNameLocKey => Key;
        public override string TabImage => "Workplaces";
        public override string BindingKey => "BetterStatisticsExampleTab";

        protected override IEnumerable<BatchControlRowGroup> GetRowGroups(IEnumerable<EntityComponent> entities)
        {
            foreach (var kind in entities.Where(entity => entity.GetComponent<Workplace>()).GroupBy(entity => entity.GetComponent<LabeledEntitySpec>().DisplayNameLocKey))
            {
                var group = _groups.CreateSortedWithTextHeader(kind.Key);
                foreach (var entity in kind)
                    group.AddRow(new BatchControlRow(_loader.LoadVisualElement("Game/BatchControl/BatchControlRow"), entity,
                        () => Example.Height(entity) >= Lowest, new TextItem(entity.GetComponent<LabeledEntity>().DisplayName + ": " + Example.Height(entity))));
                yield return group;
            }
        }

        private sealed class TextItem : IBatchControlRowItem
        {
            public VisualElement Root { get; }
            internal TextItem(string text) => Root = Example.Note(text);
        }
    }
}
