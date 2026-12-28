using System;
using System.Collections.Generic;
using System.Linq;
using Bindito.Core;
using Timberborn.BatchControl;
using Timberborn.Characters;
using Timberborn.CoreUI;
using Timberborn.EntitySystem;
using Timberborn.SingletonSystem;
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
            // Tabs are added the game's own way. Both ask for the same numbers: Better Statistics keeps them apart.
            // Without it the game stops while loading, so leave one of these out if you try that.
            MultiBind<BatchControlModule>().ToProvider<FirstTabs>().AsSingleton();
            MultiBind<BatchControlModule>().ToProvider<SecondTabs>().AsSingleton();
        }
    }

    // One entry in each section, and one that fails on purpose.
    public sealed class Example : ILoadableSingleton, IUnloadableSingleton
    {
        private Label _tabName;

        public void Load()
        {
            BetterStatisticsLink.AddFilter("Example.High", "z > 5", "Example filter: only what stands higher than level 5", entity => Height(entity) > 5);
            BetterStatisticsLink.AddFilterItem("Example.Slider", CreateSlider, entity => Height(entity) >= _lowest, tab => tab == "BatchControl.Population");
            BetterStatisticsLink.AddSorter("Example.Height", "height", entity => Height(entity));
            BetterStatisticsLink.AddRowDetail("Example.Detail", entity => Note("z " + Height(entity)), (entity, element) => ((Label)element).text = "z " + Height(entity));
            BetterStatisticsLink.AddTopButton("Example.Button", "Ex", null, "Example button: writes to the log", () => Debug.Log("[Example] Button pressed on " + BetterStatisticsLink.CurrentTab));
            BetterStatisticsLink.AddTitleItem("Example.Title", () => Note("title item"));
            BetterStatisticsLink.AddAboveList("Example.Above", () => _tabName = Note("above the list"));
            BetterStatisticsLink.AddBelowList("Example.Below", () => Note("below the list"));
            BetterStatisticsLink.AddFilter("Example.Broken", "broken", "Fails on purpose: it switches itself off", entity => throw new InvalidOperationException("on purpose"));
            BetterStatisticsLink.ColorsChanged += OnColorsChanged;
            BetterStatisticsLink.SideChanged += OnSideChanged;
        }

        public void Unload()
        {
            BetterStatisticsLink.ColorsChanged -= OnColorsChanged;
            BetterStatisticsLink.SideChanged -= OnSideChanged;
        }

        private float _lowest;

        private VisualElement CreateSlider()
        {
            var slider = new Slider("z from", 0, 20) { value = _lowest };
            slider.style.width = 220;
            slider.RegisterValueChangedCallback(change =>
            {
                _lowest = change.newValue;
                BetterStatisticsLink.Refresh();
            });
            return slider;
        }

        private static int Height(EntityComponent entity) => Mathf.RoundToInt(entity.Transform.position.y);

        private static Label Note(string text)
        {
            var label = new Label(text);
            label.style.color = Color.white;
            label.style.marginLeft = 6;
            return label;
        }

        private void OnColorsChanged()
        {
            Debug.Log("[Example] Colors changed: background " + BetterStatisticsLink.BackgroundColor);
            if (_tabName != null) _tabName.style.color = BetterStatisticsLink.BorderColor;
        }

        private void OnSideChanged() => Debug.Log("[Example] Window on the " + (BetterStatisticsLink.IsOnRight ? "right" : "left"));
    }

    // Six empty tabs, twice, to test a full tab bar.
    public abstract class ExampleTabs : IProvider<BatchControlModule>
    {
        private readonly VisualElementLoader _loader;
        private readonly BatchControlDistrict _district;
        private readonly EventBus _eventBus;

        protected ExampleTabs(VisualElementLoader loader, BatchControlDistrict district, EventBus eventBus)
        {
            _loader = loader;
            _district = district;
            _eventBus = eventBus;
        }

        public BatchControlModule Get()
        {
            var builder = new BatchControlModule.Builder();
            for (int i = 0; i < 6; i++) builder.AddTab(new ExampleTab(_loader, _district, _eventBus), 95 + i);
            return builder.Build();
        }
    }

    public sealed class FirstTabs : ExampleTabs
    {
        public FirstTabs(VisualElementLoader loader, BatchControlDistrict district, EventBus eventBus) : base(loader, district, eventBus)
        {
        }
    }

    public sealed class SecondTabs : ExampleTabs
    {
        public SecondTabs(VisualElementLoader loader, BatchControlDistrict district, EventBus eventBus) : base(loader, district, eventBus)
        {
        }
    }

    public sealed class ExampleTab : BatchControlTab
    {
        public ExampleTab(VisualElementLoader loader, BatchControlDistrict district, EventBus eventBus) : base(loader, district, eventBus)
        {
        }

        public override string TabNameLocKey => "BetterStatisticsExample.Tab";
        public override string TabImage => "Characters";
        public override string BindingKey => "BetterStatisticsExampleTab";
        protected override IEnumerable<BatchControlRowGroup> GetRowGroups(IEnumerable<EntityComponent> entities) => Enumerable.Empty<BatchControlRowGroup>();
    }
}
