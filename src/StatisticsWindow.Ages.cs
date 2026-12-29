using System.Linq;
using Timberborn.BatchControl;
using Timberborn.Beavers;
using Timberborn.Characters;
using UnityEngine;
using UnityEngine.UIElements;

namespace TimberbornBetterStatistics
{
    // The "Beaver age" card on the population statistics tab: a bar per age now, for the settlement or the chosen district.
    // It has the parts the game's own graph cards have (Title, Graph, Toggles), so search, sorting and folding work on it.
    public sealed partial class StatisticsWindow
    {
        private const string AgeCardName = "BetterStatisticsAges";
        private const float AgeBarsHeight = 150, AgeBarMax = 104;
        private static readonly Color AgeBarColor = new Color(0.16f, 0.59f, 0.80f);

        private void ShowAges()
        {
            if (_tab.TabNameLocKey != StatisticsTabs.PopulationStatistics) return;
            // Only one row shows: the settlement's, or that of the selected district. The game fills it when it is on screen.
            var row = Rows.All(_tab).FirstOrDefault(r => r.Root.style.display.value != DisplayStyle.None)?.Root;
            var game = row?.Children().FirstOrDefault(card => card.name != AgeCardName && card.Q<Label>("Title") != null);
            if (game == null) return;
            var card = row.Children().FirstOrDefault(element => element.name == AgeCardName);
            if (card == null)
            {
                card = _loader.LoadVisualElement("Game/BatchControl/PopulationStatisticsGraph");
                card.name = AgeCardName;
                card.Q<Label>("Title").text = T("BetterStatistics.Ages");
                var stock = card.Q("Graph");
                var bars = Row();
                bars.name = "Graph";
                bars.style.height = AgeBarsHeight;
                bars.style.alignItems = Align.FlexEnd;
                bars.style.justifyContent = Justify.Center;
                bars.style.paddingBottom = 4;
                stock.parent.Insert(stock.parent.IndexOf(stock), bars);
                stock.RemoveFromHierarchy();
                card.Q("Toggles").Add(Text(string.Empty, TextColor));
                // Under the game's first card, "Population".
                row.Insert(row.IndexOf(game) + 1, card);
            }
            var district = _district.SelectedDistrict;
            var beavers = _characters.Characters.Where(character => character.GetComponent<Beaver>() != null
                && (!district || character.GetComponent<Timberborn.GameDistricts.Citizen>()?.AssignedDistrict == district)).ToList();
            var ages = new Ages(beavers.Select(beaver => beaver.Age));
            int children = beavers.Count(beaver => beaver.GetComponent<Child>() != null);
            card.Q("Toggles").Q<Label>().text = string.Format(T("BetterStatistics.AgesLine"), ages.Average.ToString("0"), ages.Oldest, ages.Total - children, children);
            DrawAges(card.Q("Graph"), ages);
        }

        // The bars are kept while their number stays the same.
        private static void DrawAges(VisualElement place, Ages ages)
        {
            while (place.childCount > ages.Bars.Length) place.RemoveAt(place.childCount - 1);
            while (place.childCount < ages.Bars.Length)
            {
                var column = new VisualElement();
                column.style.width = Length.Percent(100f / Ages.MaxBars);
                column.style.alignItems = Align.Center;
                column.style.justifyContent = Justify.FlexEnd;
                column.Add(Text(string.Empty, TextColor));
                var bar = new VisualElement();
                bar.style.width = Length.Percent(70);
                bar.style.backgroundColor = AgeBarColor;
                column.Add(bar);
                column.Add(Text(string.Empty, Muted));
                place.Add(column);
            }
            for (int i = 0; i < ages.Bars.Length; i++)
            {
                ((Label)place[i][0]).text = ages.Bars[i] == 0 ? string.Empty : ages.Bars[i].ToString();
                place[i][1].style.height = ages.Bars[i] == 0 ? 1 : Mathf.Max(2, AgeBarMax * ages.Bars[i] / ages.Highest);
                ((Label)place[i][2]).text = ages.Range(i);
            }
        }
    }
}
