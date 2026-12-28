using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace TimberbornBetterStatistics
{
    // The gear opens a box under the tab bar: switches, colors, and which tabs show. Changes go through
    // StatisticsSettings.Change, so Mod Settings (when installed) and the saved file both see them.
    public sealed partial class StatisticsWindow
    {
        private const float ColorBarWidth = 240, BarHeight = 28, MarkerSize = 10, NameWidth = 150;

        private VisualElement _settingsBox, _middleLine, _sideLine;
        private bool _settingsOpen;

        private void BuildSettingsBox()
        {
            _settingsBox = FullWidth("BetterStatisticsSettingsBox");
            _settingsBox.style.paddingTop = 8;
            _settingsBox.style.paddingBottom = 8;
            _root.Insert(_root.IndexOf(_topRow), _settingsBox);
        }

        private void ToggleSettings()
        {
            _settingsOpen = !_settingsOpen;
            RefreshSettingsBox();
        }

        // Rebuilt from the current values whenever a setting changes; only while it is open.
        private void RefreshSettingsBox()
        {
            _settingsBox.Clear();
            SetShown(_settingsBox, _settingsOpen);
            if (!_settingsOpen) return;
            var switches = Row();
            switches.style.flexWrap = Wrap.Wrap;
            foreach (var option in StatisticsSettings.Options.Where(option => option.Shown && !option.IsColor))
            {
                var button = TextButton(T("BetterStatistics." + option.Key) + ": " + T(option.Value != 0 ? "BetterStatistics.On" : "BetterStatistics.Off"),
                    () => StatisticsSettings.Change(option.Key, option.Value != 0 ? 0 : 1));
                button.style.marginBottom = 4;
                ShowPressed(button, option.Value != 0);
                Tip(button, T("BetterStatistics." + option.Key + "Tip"));
                switches.Add(button);
            }
            // A set without a tab has nothing to switch.
            foreach (var set in Registry.Of(Section.FilterSet).Where(set => _tabs.Any(tab => set.ShowsOn(tab.TabNameLocKey))).ToList())
            {
                bool on = !StatisticsSettings.IsSetOff(set.Id);
                var button = TextButton(string.Format(T("BetterStatistics.FilterSet"), set.Text) + ": " + T(on ? "BetterStatistics.On" : "BetterStatistics.Off"),
                    () => StatisticsSettings.SetSetOff(set.Id, on));
                button.style.marginBottom = 4;
                ShowPressed(button, on);
                Tip(button, string.Format(T("BetterStatistics.FilterSetTip"), set.Text));
                switches.Add(button);
            }
            _settingsBox.Add(switches);
            foreach (var option in StatisticsSettings.Options.Where(option => option.IsColor)) _settingsBox.Add(ColorRow(option));

            var tabs = Row();
            tabs.style.flexWrap = Wrap.Wrap;
            tabs.style.marginTop = 4;
            var title = Text(T("BetterStatistics.Tabs"), TextColor, NameWidth);
            tabs.Add(title);
            foreach (var tab in _tabs)
            {
                string key = tab.TabNameLocKey;
                bool shown = !StatisticsSettings.IsTabHidden(key);
                var button = TextButton(T(key), () =>
                {
                    // One tab always stays, or the window would have no way to change tabs.
                    if (shown && ShownTabs() <= 1) return;
                    StatisticsSettings.SetTabHidden(key, shown);
                });
                button.style.marginBottom = 2;
                ShowPressed(button, shown);
                if (!shown) button.style.color = Muted;
                Tip(button, T(shown ? "BetterStatistics.TabHideTip" : "BetterStatistics.TabShowTip"));
                tabs.Add(button);
            }
            _settingsBox.Add(tabs);
        }

        // Name, swatch, color bar, the RRGGBB code (Enter applies), transparency, Default.
        private VisualElement ColorRow(StatisticsOption option)
        {
            var row = Row();
            row.style.marginBottom = 3;
            row.Add(Text(T("BetterStatistics." + option.Key), TextColor, NameWidth));
            var swatch = new VisualElement { pickingMode = PickingMode.Ignore };
            swatch.style.width = 26;
            swatch.style.height = 26;
            swatch.style.marginRight = 4;
            swatch.style.backgroundColor = ToColor(option.Value);
            Border(swatch, Gold);
            row.Add(swatch);

            var field = Field("BetterStatisticsColorCode", 26, 80);
            field.SetValueWithoutNotify(RgbText(option.Value));
            Tip(field, T("BetterStatistics.ColorCodeTip"));
            // Enter only: focus-out would rebuild this box before the next click could land.
            field.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Return && evt.keyCode != KeyCode.KeypadEnter) return;
                evt.StopPropagation();
                if (StatisticsSettings.TryHex(field.value, option.Value, out int color)) StatisticsSettings.Change(option.Key, color);
                else field.SetValueWithoutNotify(RgbText(option.Value));
            }, TrickleDown.TrickleDown);
            row.Add(ColorBar(option, color =>
            {
                swatch.style.backgroundColor = ToColor(color);
                field.SetValueWithoutNotify(RgbText(color));
            }));
            row.Add(field);

            row.Add(TransparencyButton("-", option, -10));
            var percent = Text(StatisticsSettings.Transparency(option.Value) + "%", TextColor, 40);
            percent.style.unityTextAlign = TextAnchor.MiddleCenter;
            row.Add(percent);
            row.Add(TransparencyButton("+", option, 10));
            row.Add(TextButton(T("BetterStatistics.Default"), () => StatisticsSettings.Change(option.Key, option.Default)));
            return row;
        }

        private Button TransparencyButton(string text, StatisticsOption option, int step)
        {
            var button = TextButton(text, () => StatisticsSettings.Change(option.Key,
                StatisticsSettings.WithTransparency(option.Value, StatisticsSettings.Transparency(option.Value) + step)));
            Tip(button, T("BetterStatistics.TransparencyTip"));
            return button;
        }

        // The bar picks a color: a drag previews it (swatch, marker, code); the release commits it with Change, once.
        // Change rebuilds this box, so it must not run during the drag.
        private VisualElement ColorBar(StatisticsOption option, Action<int> preview)
        {
            var bar = new VisualElement { name = "BetterStatisticsColorBar" };
            bar.style.width = ColorBarWidth;
            bar.style.height = BarHeight;
            bar.style.marginLeft = 2;
            bar.style.marginRight = 6;
            var picture = LoadSprite("ColorBar");
            if (picture != null)
            {
                bar.style.backgroundImage = new StyleBackground(picture);
                bar.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            }
            Tip(bar, T("BetterStatistics.ColorBarTip"));

            // A round cream ring, 2 px, centred on the chosen point.
            var marker = new VisualElement { pickingMode = PickingMode.Ignore };
            marker.style.position = Position.Absolute;
            marker.style.width = MarkerSize;
            marker.style.height = MarkerSize;
            marker.style.borderTopLeftRadius = MarkerSize / 2;
            marker.style.borderTopRightRadius = MarkerSize / 2;
            marker.style.borderBottomLeftRadius = MarkerSize / 2;
            marker.style.borderBottomRightRadius = MarkerSize / 2;
            marker.style.borderTopWidth = marker.style.borderBottomWidth = marker.style.borderLeftWidth = marker.style.borderRightWidth = 2;
            var cream = new Color(0.93f, 0.89f, 0.80f);
            marker.style.borderTopColor = marker.style.borderBottomColor = marker.style.borderLeftColor = marker.style.borderRightColor = cream;
            bar.Add(marker);
            StatisticsSettings.BarPlace(option.Value, out float savedX, out float savedY);
            PlaceMarker(marker, savedX, savedY);

            bool dragging = false;
            void Show(float x, float y)
            {
                PlaceMarker(marker, x, y);
                preview(StatisticsSettings.BarColor(x, y, option.Value));
            }
            bar.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0 || !Locate(bar, evt.localPosition, out float x, out float y)) return;
                bar.CapturePointer(evt.pointerId);
                dragging = true;
                Show(x, y);
                evt.StopPropagation();
            });
            bar.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (!dragging || !Locate(bar, evt.localPosition, out float x, out float y)) return;
                Show(x, y);
                evt.StopPropagation();
            });
            bar.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (!dragging) return;
                dragging = false;
                bool picked = Locate(bar, evt.localPosition, out float x, out float y);
                int color = picked ? StatisticsSettings.BarColor(x, y, option.Value) : option.Value;
                bar.ReleasePointer(evt.pointerId);
                evt.StopPropagation();
                StatisticsSettings.Change(option.Key, color);
            });
            bar.RegisterCallback<PointerCaptureOutEvent>(_ =>
            {
                // Released without a pointer-up: the saved color comes back.
                if (!dragging) return;
                dragging = false;
                StatisticsSettings.BarPlace(option.Value, out float backX, out float backY);
                PlaceMarker(marker, backX, backY);
                preview(option.Value);
            });
            return bar;
        }

        // The point in the bar as 0..1 (y = 0 at the top); false when the bar has no size yet.
        private static bool Locate(VisualElement bar, Vector2 local, out float x, out float y)
        {
            float width = bar.contentRect.width, height = bar.contentRect.height;
            x = y = 0;
            if (float.IsNaN(width) || float.IsNaN(height) || width <= 0 || height <= 0) return false;
            x = local.x / width;
            y = local.y / height;
            return true;
        }

        // The marker stays inside the bar, centred on the point.
        private static void PlaceMarker(VisualElement marker, float x, float y)
        {
            marker.style.left = Mathf.Clamp(x * ColorBarWidth - MarkerSize / 2, 0, ColorBarWidth - MarkerSize);
            marker.style.top = Mathf.Clamp(y * BarHeight - MarkerSize / 2, 0, BarHeight - MarkerSize);
        }

        private static string RgbText(int color) => StatisticsSettings.Hex(color).Substring(0, 6);

        // ---- Colors on the window ----

        // The stock borders are pictures, which can't be tinted. With a border color of the player's, plain lines take their place.
        private void AddLines()
        {
            _middleLine = Line("BetterStatisticsMiddleLine");
            _middleLine.style.left = 0;
            _middleLine.style.right = 0;
            _middleLine.style.height = 4;
            _sideLine = Line("BetterStatisticsSideLine");
            _sideLine.style.top = 0;
            _sideLine.style.bottom = 0;
            _sideLine.style.width = 4;
        }

        private VisualElement Line(string name)
        {
            var line = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            line.style.position = Position.Absolute;
            _root.Add(line);
            return line;
        }

        // The border is on the side of the window that faces the town.
        private void PlaceSideBorder()
        {
            _rightBorder.style.right = _right ? StyleKeyword.Auto : StyleKeyword.Null;
            _rightBorder.style.left = _right ? -5 : StyleKeyword.Null;
            _sideLine.style.right = _right ? StyleKeyword.Auto : -2;
            _sideLine.style.left = _right ? -2 : StyleKeyword.Auto;
        }

        private void ApplyColors()
        {
            var background = Stock("BackgroundColor");
            _topRow.style.backgroundColor = background;
            _content.style.backgroundColor = background;
            // The parts this mod adds have no stock color of their own.
            foreach (var part in new[] { _filterSection, _aboveList, _belowList }) part.style.backgroundColor = Statistics.BackgroundColor;
            _middleRow.style.backgroundColor = Stock("TitleColor");
            _settingsBox.style.backgroundColor = Statistics.TitleColor;

            bool stockBorder = StatisticsSettings.IsStock("BorderColor");
            SetShown(_middleLine, !stockBorder);
            SetShown(_sideLine, !stockBorder);
            _middleBorder.style.display = stockBorder ? StyleKeyword.Null : DisplayStyle.None;
            _rightBorder.style.display = stockBorder ? StyleKeyword.Null : DisplayStyle.None;
            _middleLine.style.backgroundColor = Statistics.BorderColor;
            _sideLine.style.backgroundColor = Statistics.BorderColor;
            PlaceSideBorder();

            var colors = (Statistics.BackgroundColor, Statistics.TitleColor, Statistics.BorderColor);
            if (colors == _colors) return;
            _colors = colors;
            Statistics.RaiseColorsChanged();
        }

        private (Color, Color, Color) _colors;

        // Null leaves the game's own style in place.
        private static StyleColor Stock(string key) => StatisticsSettings.IsStock(key) ? StyleKeyword.Null : ToColor(StatisticsSettings.Find(key).Value);

        private static Color ToColor(int color) =>
            new Color(((color >> 24) & 0xFF) / 255f, ((color >> 16) & 0xFF) / 255f, ((color >> 8) & 0xFF) / 255f, (color & 0xFF) / 255f);
    }
}
