using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace TimberbornBetterStatistics
{
    // One saved option: a bool (0 or 1) or a color (one int, 0xRRGGBBAA, the top byte is red).
    public sealed class StatisticsOption
    {
        public string Key { get; }
        public bool IsColor { get; }
        // Shown in the window's settings box, and on the Mod Settings page when there is one.
        public bool Shown { get; }
        public int Default { get; }
        public int Value { get; internal set; }

        internal StatisticsOption(string key, int def, bool isColor = false, bool shown = true)
        {
            Key = key;
            IsColor = isColor;
            Shown = shown;
            Default = def;
            Value = def;
        }
    }

    // The player's options. They live in one file next to the game's saves folder, never in a save.
    public static class StatisticsSettings
    {
        private const string HiddenTabsKey = "HiddenTabs", SetsOffKey = "FilterSetsOff";

        private static readonly List<StatisticsOption> _options = new List<StatisticsOption>
        {
            new StatisticsOption("ScrollTabs", 0),
            new StatisticsOption("MirrorCamera", 1),
            new StatisticsOption("FilterSection", 1),
            new StatisticsOption("FoldGroups", 1),
            new StatisticsOption("FastOpening", 1),
            // The stock colors (game 1.1.2.9, BatchControlStyle.uss). A color left at its default keeps the stock look.
            new StatisticsOption("BackgroundColor", 0x1D3529E6, true),
            new StatisticsOption("TitleColor", 0x152722FF, true),
            // The stock border is a picture; this is only the color the swatch starts from.
            new StatisticsOption("BorderColor", unchecked((int)0x977D52FF), true),
            // Used only when no other mod brings a switch-side button.
            new StatisticsOption("SideRight", 0, shown: false),
        };

        // Tabs the player hid, and other mods' filter bars the player turned off.
        private static readonly HashSet<string> _hiddenTabs = new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<string> _setsOff = new HashSet<string>(StringComparer.Ordinal);

        public static IReadOnlyList<StatisticsOption> Options => _options;

        // Off: the tabs wrap into rows. On: one row that scrolls.
        public static bool ScrollTabs => Get("ScrollTabs") != 0;
        // The camera shifts to the free side when the window is on the right.
        public static bool MirrorCamera => Get("MirrorCamera") != 0;
        public static bool FilterSection => Get("FilterSection") != 0;
        // A + / - button on each group. A group where TImprove 4 UI or Settlement Stats shows its own button doesn't get a second one.
        public static bool FoldGroups => Get("FoldGroups") != 0;
        // Rows are built when they come on screen, not all at once.
        public static bool FastOpening => Get("FastOpening") != 0;
        public static bool SideRight => Get("SideRight") != 0;

        public static event Action Changed;

        // Set by the optional Mod Settings page. It returns true when it owns the option and will apply it itself.
        public static Func<string, int, bool> External { get; set; }

        // Where Load and Save read and write the options; null = do not save.
        public static string FilePath { get; set; }

        public static StatisticsOption Find(string key) => _options.Find(option => option.Key == key);

        private static int Get(string key) => Find(key)?.Value ?? 0;

        public static bool IsStock(string key)
        {
            var option = Find(key);
            return option == null || option.Value == option.Default;
        }

        public static void Apply(string key, int value)
        {
            var option = Find(key);
            if (option == null) return;
            int next = option.IsColor ? value : value != 0 ? 1 : 0;
            if (next == option.Value) return;
            option.Value = next;
            Changed?.Invoke();
        }

        // From the window: hand the value to Mod Settings when it owns it, and save it here in any case.
        public static void Change(string key, int value)
        {
            if (External == null || !External(key, value)) Apply(key, value);
            Save();
        }

        public static bool IsTabHidden(string tab) => _hiddenTabs.Contains(tab);

        public static void SetTabHidden(string tab, bool hidden) => Put(_hiddenTabs, tab, hidden);

        public static bool IsSetOff(string id) => _setsOff.Contains(id);

        public static void SetSetOff(string id, bool off) => Put(_setsOff, id, off);

        private static void Put(HashSet<string> names, string name, bool present)
        {
            if (present ? !names.Add(name) : !names.Remove(name)) return;
            Changed?.Invoke();
            Save();
        }

        private static string Line(string key, HashSet<string> names) =>
            key + "\t" + string.Join("|", names.OrderBy(name => name, StringComparer.Ordinal)) + "\n";

        private static void Read(HashSet<string> names, string text)
        {
            names.Clear();
            foreach (var name in text.Split('|')) if (name.Length > 0) names.Add(name);
        }

        // Lines of key, tab, value. Written to a temporary file first, then moved over the old one.
        public static void Save()
        {
            if (FilePath == null) return;
            try
            {
                var text = new StringBuilder();
                foreach (var option in _options) text.Append(option.Key).Append('\t').Append(option.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
                text.Append(Line(HiddenTabsKey, _hiddenTabs)).Append(Line(SetsOffKey, _setsOff));
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                var temp = FilePath + ".tmp";
                File.WriteAllText(temp, text.ToString());
                if (File.Exists(FilePath)) File.Replace(temp, FilePath, null);
                else File.Move(temp, FilePath);
            }
            catch (Exception e)
            {
                Log.Warning("Settings not saved: " + e.Message);
            }
        }

        public static void Load()
        {
            if (FilePath == null || !File.Exists(FilePath)) return;
            try
            {
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    var parts = line.Split('\t');
                    if (parts.Length != 2) continue;
                    if (parts[0] == HiddenTabsKey) { Read(_hiddenTabs, parts[1]); continue; }
                    if (parts[0] == SetsOffKey) { Read(_setsOff, parts[1]); continue; }
                    var option = Find(parts[0]);
                    // Mod Settings may have been changed in the main menu since: its values win.
                    if (option != null && External != null && option.Shown) continue;
                    if (option != null && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
                        option.Value = option.IsColor ? value : value != 0 ? 1 : 0;
                }
                Changed?.Invoke();
            }
            catch (Exception e)
            {
                // A damaged file must not stop the game: the options keep their current values.
                Log.Warning("Settings unreadable; keeping the current values. " + e.Message);
            }
        }

        // 8 upper-case digits, RRGGBBAA.
        public static string Hex(int color) => ((uint)color).ToString("X8", CultureInfo.InvariantCulture);

        // "RRGGBB" or "RRGGBBAA", optional "#". Six digits keep the alpha of `current`, and alpha 0 becomes 255 so the
        // typed color is visible. Eight digits are taken as given: a 100% transparent color from the slider stays so.
        public static bool TryHex(string text, int current, out int color)
        {
            color = current;
            var digits = (text ?? string.Empty).Trim();
            if (digits.StartsWith("#", StringComparison.Ordinal)) digits = digits.Substring(1);
            if (digits.Length != 6 && digits.Length != 8) return false;
            if (!uint.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint value)) return false;
            color = digits.Length == 6 ? WithAlphaOf(value, current) : unchecked((int)value);
            return true;
        }

        // RGB (24 bits) with the alpha of `current`; alpha 0 becomes 255, so a color picked by its RGB is visible.
        private static int WithAlphaOf(uint rgb, int current)
        {
            uint alpha = (uint)current & 0xFF;
            if (alpha == 0) alpha = 0xFF;
            return unchecked((int)((rgb << 8) | alpha));
        }

        private const float BarGrayStart = 0.94f; // the bar's right strip is gray
        private const float BarSaturation = 0.40f; // the muted colors of Sprites/BetterStatistics/ColorBar.png
        private const float BarLightTop = 0.74f, BarLightSpan = 0.68f; // lightness at the top edge, and the drop to the bottom

        // The bar's color at x, y (0..1, y = 0 at the top): hue from left to right, lightness from the top down; the
        // strip at the right end is gray. Keeps the alpha of `current`. Must match the picture.
        public static int BarColor(float x, float y, int current)
        {
            x = Unit(x);
            float lightness = BarLightTop - BarLightSpan * Unit(y);
            float saturation = 0, hue = 0;
            if (x < BarGrayStart)
            {
                hue = x / BarGrayStart * 360;
                saturation = BarSaturation;
            }
            float chroma = (1 - Math.Abs(2 * lightness - 1)) * saturation;
            float h = hue / 60;
            float second = chroma * (1 - Math.Abs(h % 2 - 1));
            float r = 0, g = 0, b = 0;
            switch ((int)h)
            {
                case 0: r = chroma; g = second; break;
                case 1: r = second; g = chroma; break;
                case 2: g = chroma; b = second; break;
                case 3: g = second; b = chroma; break;
                case 4: r = second; b = chroma; break;
                default: r = chroma; b = second; break;
            }
            float m = lightness - chroma / 2;
            uint rgb = (Channel(r + m) << 16) | (Channel(g + m) << 8) | Channel(b + m);
            return WithAlphaOf(rgb, current);
        }

        // The place on the bar (BarColor's x and y) that gives this color: gray colors go to the gray strip.
        public static void BarPlace(int color, out float x, out float y)
        {
            float r = ((color >> 24) & 0xFF) / 255f, g = ((color >> 16) & 0xFF) / 255f, b = ((color >> 8) & 0xFF) / 255f;
            float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            float delta = max - min;
            float lightness = (max + min) / 2;
            float saturation = delta == 0 ? 0 : delta / (1 - Math.Abs(2 * lightness - 1));
            y = Unit((BarLightTop - lightness) / BarLightSpan);
            if (saturation < 0.08f)
            {
                x = 0.97f;
                return;
            }
            float sector;
            if (max == r) sector = (g - b) / delta;
            else if (max == g) sector = (b - r) / delta + 2;
            else sector = (r - g) / delta + 4;
            if (sector < 0) sector += 6;
            x = sector * 60 / 360 * BarGrayStart;
        }

        private static float Unit(float value) => Math.Max(0f, Math.Min(1f, value));

        private static uint Channel(float value) => (uint)Math.Round(Unit(value) * 255);

        // Share of transparency in percent: 0 = solid, 100 = invisible.
        public static int Transparency(int color) => (int)Math.Round((255 - (color & 0xFF)) * 100.0 / 255);

        // Same color with the alpha for `percent` transparency (clamped to 0..100).
        public static int WithTransparency(int color, int percent)
        {
            int clamped = Math.Max(0, Math.Min(100, percent));
            int alpha = (int)Math.Round(255 * (100 - clamped) / 100.0);
            return unchecked((int)((uint)color & 0xFFFFFF00u)) | alpha;
        }
    }
}
