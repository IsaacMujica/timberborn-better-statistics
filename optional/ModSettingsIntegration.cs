using Bindito.Core;
using ModSettings.Common;
using ModSettings.Core;
using Timberborn.Modding;
using Timberborn.SettingsSystem;

namespace TimberbornBetterStatistics.ModSettingsIntegration
{
    // Loaded by OptionalModSettings only when Mod Settings is installed (never scanned by the game).
    public sealed class BetterStatisticsModSettingsConfigurator : Configurator
    {
        protected override void Configure() => Bind<BetterStatisticsModSettings>().AsSingleton();
    }

    public sealed class BetterStatisticsModSettings : ModSettingsOwner
    {
        public BetterStatisticsModSettings(ISettings settings, ModSettingsOwnerRegistry registry, ModRepository repository)
            : base(settings, registry, repository)
        {
        }

        protected override string ModId => "LocalAI.TimberbornBetterStatistics";
        public override ModSettingsContext ChangeableOn => ModSettingsContext.All;

        // Property names are the saved keys, and the keys of StatisticsSettings: keep them.
        public ModSetting<bool> ScrollTabs { get; } = Switch(nameof(ScrollTabs));
        public ModSetting<bool> MirrorCamera { get; } = Switch(nameof(MirrorCamera));
        public ModSetting<bool> FilterSection { get; } = Switch(nameof(FilterSection));
        public ModSetting<bool> FoldGroups { get; } = Switch(nameof(FoldGroups));
        public ModSetting<bool> FastOpening { get; } = Switch(nameof(FastOpening));
        public ColorModSetting BackgroundColor { get; } = Color(nameof(BackgroundColor));
        public ColorModSetting TitleColor { get; } = Color(nameof(TitleColor));
        public ColorModSetting BorderColor { get; } = Color(nameof(BorderColor));

        private static ModSetting<bool> Switch(string key) => new ModSetting<bool>(StatisticsSettings.Find(key).Default != 0, Describe(key));

        // "RRGGBBAA" text; the picker has a transparency slider.
        private static ColorModSetting Color(string key) => new ColorModSetting(StatisticsSettings.Hex(StatisticsSettings.Find(key).Default), Describe(key), true);

        private static ModSettingDescriptor Describe(string key) =>
            ModSettingDescriptor.CreateLocalized("BetterStatistics." + key).SetLocalizedTooltip("BetterStatistics." + key + "Tip");

        protected override void OnAfterLoad()
        {
            StatisticsSettings.External = SetFromWindow;
            Follow(nameof(ScrollTabs), ScrollTabs);
            Follow(nameof(MirrorCamera), MirrorCamera);
            Follow(nameof(FilterSection), FilterSection);
            Follow(nameof(FoldGroups), FoldGroups);
            Follow(nameof(FastOpening), FastOpening);
            Follow(nameof(BackgroundColor), BackgroundColor);
            Follow(nameof(TitleColor), TitleColor);
            Follow(nameof(BorderColor), BorderColor);
        }

        private static void Follow(string key, ModSetting<bool> setting)
        {
            void Take() => StatisticsSettings.Apply(key, setting.Value ? 1 : 0);
            Take();
            setting.ValueChanged += (_, _) => Take();
        }

        // Text that is not a color keeps the current value.
        private static void Follow(string key, ColorModSetting setting)
        {
            void Take()
            {
                if (StatisticsSettings.TryHex(setting.Value, StatisticsSettings.Find(key).Value, out int color)) StatisticsSettings.Apply(key, color);
            }
            Take();
            setting.ValueChanged += (_, _) => Take();
        }

        private bool SetFromWindow(string key, int value)
        {
            switch (key)
            {
                case nameof(ScrollTabs): ScrollTabs.SetValue(value != 0); return true;
                case nameof(MirrorCamera): MirrorCamera.SetValue(value != 0); return true;
                case nameof(FilterSection): FilterSection.SetValue(value != 0); return true;
                case nameof(FoldGroups): FoldGroups.SetValue(value != 0); return true;
                case nameof(FastOpening): FastOpening.SetValue(value != 0); return true;
                case nameof(BackgroundColor): BackgroundColor.SetValue(StatisticsSettings.Hex(value)); return true;
                case nameof(TitleColor): TitleColor.SetValue(StatisticsSettings.Hex(value)); return true;
                case nameof(BorderColor): BorderColor.SetValue(StatisticsSettings.Hex(value)); return true;
                default: return false;
            }
        }
    }
}
