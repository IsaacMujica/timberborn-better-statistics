# Better Statistics for modders

The Manage settlement window has several places where a mod can add something. Better Statistics gives you a call for each one the game doesn't already open up.

| Section | What you add | How |
|---|---|---|
| Tab | A whole tab | The game's own way: a `BatchControlModule`. Better Statistics makes sure two mods can pick the same number |
| Filter section, filter | Your text with a list any / yes / no: yes lists only some rows, no all others | `AddFilter`, or a blueprint file without code |
| Filter section, list | A list to pick one of several texts, with "all" before them | `AddFilterChoice` (version 3) |
| Filter section, goods | The same for the goods statistics tab | `AddGoodFilter` (version 3) |
| Filter section, own control | A slider, a switch, anything | `AddFilterItem` |
| Filter section, whole bar | Your own search, filters and sorting in place of the built-in ones, with a switch for the player | `AddFilterSet` |
| Sorting | One more choice in the sort list | `AddSorter` |
| Row details | An element at the end of each building's or beaver's row | `AddRowDetail` |
| Top bar | A button next to settings, switch side and close | `AddTopButton` |
| Title row | Anything, left of the district list | `AddTitleItem` |
| Above the list | A full-width panel | `AddAboveList` |
| Below the list | A full-width panel | `AddBelowList` |
| Look | Your own panel in the player's colors, on the right side | `BackgroundColor`, `TitleColor`, `BorderColor`, `IsOnRight`, `ColorsChanged`, `SideChanged` |
| Clear button | Your own controls back to "everything" when the player presses Clear | `FiltersCleared` (version 3) |

## Three ways to connect

**1. A blueprint file, no code.** A filter for your buildings, for example `Blueprints/StatisticsFilters/MyPumps.blueprint.json`:

```json
{
  "StatisticsFilterSpec": {
    "Id": "MyMod.Pumps",
    "TextLocKey": "MyMod.PumpsFilter",
    "TooltipLocKey": "MyMod.PumpsFilterTip",
    "Order": 100,
    "Tabs": [ "BatchControl.Workplaces" ],
    "Buildings": [ "MyPump.Folktails", "MyPump.IronTeeth" ]
  }
}
```

List the buildings of both factions; names that aren't in the game being played are never found. Leave `Tabs` empty to show the filter on every tab that lists one of the buildings. Only ship this file as an optional blueprint (`.optional.blueprint.json`) if your mod must also run without Better Statistics.

**2. The link file, no dependency.** Copy `link/BetterStatisticsLink.cs` into your mod and change its namespace. Every call does nothing when the player doesn't have Better Statistics.

**3. A direct reference.** Reference `TimberbornBetterStatistics.dll` (`Private=false`), list `LocalAI.TimberbornBetterStatistics` in `RequiredMods`, and call `TimberbornBetterStatistics.Statistics`. The calls have the same names.

"Version 3" is `ApiVersion`, which Better Statistics has since 0.4.0.0. With an older one the link file skips those calls and goes on; `BetterStatisticsLink.Version` tells which one the player has. Later versions only add calls.

## A whole filter bar

`AddFilterSet(id, name, tabs, create, turn)` is for a mod that already has its own search, filters and sorting. Its bar shows in the filter section of its tabs, and the built-in search and sorting step aside. The player gets a switch "<name> filters" in the window's settings, on by default. `turn(false)` must stop your filtering and sorting at once and leave every row as the game shows it; the built-in search and sorting then come back. Show your bar in its old place only while `IsReady` is false.

## Example

```csharp
public sealed class MyStatistics : ILoadableSingleton   // bound in the Game context
{
    public void Load()
    {
        BetterStatisticsLink.AddFilter("MyMod.Paused", "Paused", "Only paused buildings",
            entity => entity.GetComponent<PausableBuilding>()?.Paused == true);

        BetterStatisticsLink.AddSorter("MyMod.Workers", "workers",
            entity => entity.GetComponent<Workplace>()?.NumberOfAssignedWorkers,
            tab => tab == "BatchControl.Workplaces");

        // picked: 0 = "day", 1 = "night". "all" is added before them and doesn't ask you.
        BetterStatisticsLink.AddFilterChoice("MyMod.Shift", "Shift", new[] { "day", "night" },
            (entity, picked) => IsNightShift(entity) == (picked == 1));

        BetterStatisticsLink.AddGoodFilter("MyMod.Drinks", "Drinks", "Only drinks", good => good == "Water" || good == "Coffee");
    }
}
```

`example/` is a complete sample mod in English and Spanish: one entry in every section, a filter without code, and a tab of its own with its own filter bar.

## Rules

- Call from `Load()` of a game-context singleton, on the main thread. Those entries are removed when the player leaves the game. Entries added before a game is loaded stay.
- `id` is yours and unique, for example `MyMod.Pumps`. Adding the same id again replaces the entry; `Remove(id)` takes it away.
- `tabs` receives the key of the open tab and says if your entry shows there. No `tabs` means every tab; a filter then shows only where the rows are buildings or beavers.
- `order`: low numbers come first.
- Your element is created once per game and kept, so keep a reference and change it instead of building it again. Row details are the exception: one element for each row that is seen.
- A filter is any (off), yes (only what `keep` accepts) or no (only the rest). There are three filters on a line, so keep its text under about 16 characters; the full text is in the tooltip. Up to 0.4 this was one button with three clicks; the call is the same.
- With the player's "Fast opening" on, a row gets its parts when it is first on screen. If you patch one of the game's row factories, your postfix runs once for the empty row and once for a second, full row whose parts are moved into the first: change the parts, not the row's root. `AddRowDetail` is not affected.
- Active filters add up: a row must pass all of them. While any filter or sorting is on, `keep` and `key` run once a second for each row, so keep them light.
- After your own control changes, call `Refresh()`. When `FiltersCleared` runs, set it back to "everything".
- When your code throws, only that entry is switched off until the next load. Its id and the error are in Player.log.
- Take your `ColorsChanged`, `SideChanged` and `FiltersCleared` listeners off again in `Unload()`.

## Tab keys

| Tab | Key |
|---|---|
| Population | `BatchControl.Population` |
| Housing | `BatchControl.Housing` |
| Workplaces | `BatchControl.Workplaces` |
| Storage | `BatchControl.Storage` |
| Power | `BatchControl.Mechanical` |
| Wellbeing | `Wellbeing.DisplayName` |
| Migration | `BatchControl.Migration` |
| Distribution | `BatchControl.Distribution` |
| Goods statistics | `BatchControl.GoodStatistics` |
| Population statistics | `BatchControl.PopulationStatistics` |

A mod's tab uses its own `TabNameLocKey`. With direct reference these are constants in `StatisticsTabs`.

## What is already there

Don't add these again; they show on every tab, also yours, that lists something they apply to:

- Filters: problems, paused, missing workers, employed, unemployed, and one group.
- Sorting: name, problems, age, workers, free worker places, worker places, productivity, district, road distance.
- Search in name, district and visible problems. A button to fold each group.

`FiltersOn` is true while these are in use. If your mod has filters of its own for the game's tabs, let them rest while it is true.

## Known limits

- With a Settlement Stats version from before `AddFilterSet`, its own search, filters and sorting stay in charge of the tabs it covers, so the built-in ones are not shown there. Other mods' filters are.
- On the two graph tabs the filter section works on goods and graphs, not on rows, so `keep` and `key` are not used there. `AddGoodFilter` is for the goods tab; it rests while another mod's whole filter bar (Settlement Stats) is in charge of that tab.
- Where TImprove 4 UI shows its own fold buttons, the built-in ones stay away. When Settlement Stats hides those (its setting "Collapse buttons"), the built-in ones show.
- The game hides the title row on some tabs, and title items with it.
