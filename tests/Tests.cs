using System;
using System.IO;
using System.Linq;
using TimberbornBetterStatistics;

int failed = 0, run = 0;
void Check(string name, bool ok) { run++; if (!ok) { failed++; Console.WriteLine("FAIL " + name); } }

int[] stockOrder = { 1, 2, 3, 4, 5, 6, 7, 8, 90, 91 };
// Positions of all tabs, stock first in the input.
int[] Positions(params int[] mods)
{
    var order = stockOrder.Concat(mods).ToArray();
    var stock = order.Select((_, i) => i < stockOrder.Length).ToArray();
    var result = TabOrder.Resolve(order, stock);
    Check("unique " + string.Join(",", mods), result.Distinct().Count() == result.Length);
    return Enumerable.Range(0, order.Length).OrderBy(i => result[i]).ToArray();
}
bool StockHotkeysHold(int[] positions) => Enumerable.Range(0, 8).All(i => positions[i] == i);

Check("stock alone unchanged", !TabOrder.NeedsChange(stockOrder, stockOrder.Select(_ => true).ToArray()));
Check("no clash unchanged", !TabOrder.NeedsChange(stockOrder.Concat(new[] { 92, 93 }).ToArray(), stockOrder.Select(_ => true).Concat(new[] { false, false }).ToArray()));
Check("same number twice", Positions(92, 92, 92).Skip(10).SequenceEqual(new[] { 10, 11, 12 }));
Check("clash with stock keeps stock first", StockHotkeysHold(Positions(1, 3, 8)));
Check("before stock is moved behind", StockHotkeysHold(Positions(0, -5, int.MinValue)));
Check("clash with 90 goes after it", Positions(90).SequenceEqual(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 10, 9 }));
Check("20 mods on one number", StockHotkeysHold(Positions(Enumerable.Repeat(90, 20).ToArray())));

var file = Path.Combine(Path.GetTempPath(), "bs-test-" + Guid.NewGuid().ToString("N"), "settings.txt");
Log.Sink = _ => { };
StatisticsSettings.FilePath = file;
int changes = 0;
StatisticsSettings.Changed += () => changes++;
StatisticsSettings.Change("BackgroundColor", unchecked((int)0xFF8000C0));
StatisticsSettings.Change("ScrollTabs", 5);
StatisticsSettings.SetTabHidden("A.Tab", true);
StatisticsSettings.SetTabHidden("A.Tab", true);
Check("one change per real change", changes == 3);
StatisticsSettings.Apply("BackgroundColor", 0);
StatisticsSettings.Apply("ScrollTabs", 0);
StatisticsSettings.Load();
Check("color comes back", StatisticsSettings.Hex(StatisticsSettings.Find("BackgroundColor").Value) == "FF8000C0");
Check("switch comes back as 1", StatisticsSettings.Find("ScrollTabs").Value == 1);
Check("hidden tab comes back", StatisticsSettings.IsTabHidden("A.Tab"));
StatisticsSettings.SetSetOff("SettlementStats", true);
StatisticsSettings.SetTabHidden("A.Tab", false);
StatisticsSettings.Load();
Check("filter set stays off", StatisticsSettings.IsSetOff("SettlementStats") && !StatisticsSettings.IsTabHidden("A.Tab"));
StatisticsSettings.External = (key, value) => key != "SideRight";
StatisticsSettings.Apply("ScrollTabs", 0);
StatisticsSettings.Change("SideRight", 1);
File.WriteAllText(file, "ScrollTabs\t1\nSideRight\t1\nnonsense\nBorderColor\tabc\n");
StatisticsSettings.Load();
Check("Mod Settings wins over the file", !StatisticsSettings.ScrollTabs);
Check("side is ours", StatisticsSettings.SideRight);
Check("bad color ignored", StatisticsSettings.IsStock("BorderColor"));
Check("six digits keep transparency", StatisticsSettings.TryHex("#00FF00", 0x11223380, out int six) && StatisticsSettings.Hex(six) == "00FF0080");
Check("bad code refused", !StatisticsSettings.TryHex("GGGGGG", 0, out _));
foreach (int color in new[] { 0x1D3529E6, 0x152722FF, unchecked((int)0x977D52FF) })
{
    StatisticsSettings.BarPlace(color, out float x, out float y);
    Check("bar place inside " + StatisticsSettings.Hex(color), x >= 0 && x <= 1 && y >= 0 && y <= 1);
}
Check("search: every word, any order", new SearchText("ana pump").Finds("Water Pump\nBanana") && !new SearchText("pump xyz").Finds("Water Pump"));
Check("search: accents and capitals", new SearchText("almacen").Finds("Gran ALMAC\u00c9N"));
Check("search: spaces only", new SearchText("  ").IsEmpty && new SearchText(null).Finds(null));
Check("filter: list order any, yes, no", (int)FilterState.Off == 0 && (int)FilterState.Only == 1 && (int)FilterState.Hide == 2);
Check("filter: only", FilterStates.Shows(FilterState.Only, true) && !FilterStates.Shows(FilterState.Only, false));
Check("filter: hide", !FilterStates.Shows(FilterState.Hide, true) && FilterStates.Shows(FilterState.Hide, false));
Check("own control's rule", FilterStates.Shows(FilterState.Off, true) && !FilterStates.Shows(FilterState.Off, false));
var few = new Ages(new[] { 0, 3, 3, 11 });
Check("ages: one bar a day", few.Step == 1 && few.Bars.Length == 12 && few.Bars[3] == 2 && few.Range(3) == "3" && few.Highest == 2 && few.Oldest == 11);
var many = new Ages(Enumerable.Range(0, 60));
Check("ages: steps of 5", many.Step == 5 && many.Bars.Length == 12 && many.Bars.All(bar => bar == 5) && many.Range(11) == "55-59" && many.Average == 29.5);
Check("ages: nobody", new Ages(Array.Empty<int>()).Bars.Length == 0);
Check("ages: any span fits and loses none", Enumerable.Range(0, 20000).Where(i => i % 37 == 0).All(oldest => new Ages(new[] { -2, oldest }) is { } a && a.Bars.Length <= Ages.MaxBars && a.Bars.Sum() == 2));
Directory.Delete(Path.GetDirectoryName(file), true);
Console.WriteLine(run - failed + " of " + run + " passed");
return failed;
