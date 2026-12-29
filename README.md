# Better Statistics

Better Statistics is a Timberborn mod that improves the Manage settlement window: every tab in sight, search, filters and sorting in one place, and your own colors. Other mods can add to every part of the window.

[Steam Workshop page](https://steamcommunity.com/sharedfiles/filedetails/?id=3863612334) · [mod.io page](https://mod.io/g/timberborn/m/better-statistics) · [All my Timberborn mods](https://github.com/IsaacMujica/timberborn-mods)

![Workplaces, only the buildings with problems](pictures/1-problems.jpg)

## What it does for players

- Search by name, district or problem. Capitals and accents don't matter.
- Filter for problems, paused buildings, understaffed workplaces, and beavers with or without a job. Every tool keeps its place on every tab.
- Sort by name, kind of problem, age, workers, free worker places, worker places, productivity, district or road distance to the district center.
- Show one group only, or fold the groups you don't need.
- Search, sort and tidy the goods and population graphs.
- See how many beavers are of each age, for the settlement or one district.
- Open long lists faster in a big town.
- See every tab at once, in rows, or use one scrolling row.
- Move the window to the other side. The camera moves too.
- Hide tabs and choose the window's colors.

## Requirements

- Timberborn 1.1.2.9 or newer
- [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=3284904751) 2.4.1 or newer
- Optional: [Mod Settings](https://steamcommunity.com/sharedfiles/filedetails/?id=3283831040) (eMka), to change the settings from the main menu too

It works with Folktails and Iron Teeth, and saves nothing in your settlement.

## How it works

### Tabs

The game has room for 14 tabs before they run under the close button. Here they wrap into rows. Settings, switch side and close have a place of their own at the right. The game finds a tab by its position, so the tabs keep their order.

Two mods that give their tab the same number stop the game while it loads. This mod moves the second one to the next free number and writes that in the log.

![Two rows of tabs, with settings, switch side and close side by side](pictures/2-two-rows.jpg)

### Filters and sorting

A filter is a list with any, yes and no: every row, only these, only the others. Active filters add up, and the count shows how many rows are left. Rows are only hidden or moved inside their group; "as the game" brings the game's order back. Sorted by kind of problem, rows with the same problem stand together inside each group, and rows without one come last.

The goods tab can be limited to one group and can hide goods with no stock, production or use on the last day.

![Goods statistics with idle goods hidden](pictures/4-goods.jpg)

Population statistics has a card with the number of beavers of each age, for the settlement or one district.

![The Beaver age card](pictures/3-beaver-age.jpg)

### Side and colors

With the window on the right, the camera shifts to the left so the town stays in view. The game's border is a picture, so with a border color of your own plain lines take its place. **Default** brings the game's look back.

![The settings open, with colors of your own](pictures/5-colors.jpg)

![The window on the right side](pictures/6-right-side.jpg)

### Speed

When a list opens, the game builds every part of every row, also for the hundreds that are off screen. With **Fast opening** a row starts as an empty box of the right height, and the game's own code fills it when it first comes on screen. A long list also opens with its first 60 rows only; the others join over the next frames, 200 at a time, or at once when you sort or filter. If that fails, the list is built the game's way. In our largest test town, Population with 1,556 rows opened in 0.07 seconds instead of 0.38.

While the window is closed, nothing is scanned. While it is open, filters and sorting run when you change something, and once a second while one is on. The two graph tabs are checked once a second.

### Changes to the game

The mod patches these parts: adding the window's tabs, opening the window (camera side), deciding which rows of a group show, making and drawing the rows of six lists (fast opening, details from other mods), and making the goods tab's groups and cards. A patch that fails switches itself off, says so in the log and leaves the game's own behavior. If the window can't be set up, it stays as the game made it.

## Settings

The gear at the top of the window opens them. Changes are saved at once, in `%USERPROFILE%\AppData\LocalLow\Mechanistry\Timberborn\BetterStatistics\settings.txt`, and used for all your settlements.

| Setting | Default | What it does |
|---|---|---|
| One scrolling row | off | One row of tabs with arrows, in place of several rows |
| Camera follows the side | on | Shifts the view when the window is on the right |
| Filter section | on | Search, filters and sorting above the lists |
| Fold groups | on | A + or - button on each group |
| Fast opening | on | Rows are built when they come on screen, not all at once |
| Background, Title row, Border | the game's look | Color and transparency |
| Tabs shown | all | Hidden tabs still open with their hotkey |

When another mod brings its own filter bar, a switch for it appears here too.

## For mod authors

You can add filters, lists, sorting, row details, buttons and panels, with a blueprint file, with one file you copy into your mod (no dependency), or with a direct reference.

```csharp
BetterStatisticsLink.AddFilter("MyMod.Paused", "Paused", "Only paused buildings",
    entity => entity.GetComponent<PausableBuilding>()?.Paused == true);
```

- Guide: [docs/MODDERS.md](docs/MODDERS.md)
- The file to copy: [link/BetterStatisticsLink.cs](link/BetterStatisticsLink.cs)
- A complete sample mod: [example/](example)

If an add-on fails, only that add-on is switched off, and the log names it.

## Works with other mods

- [TImprove 4 UI](https://steamcommunity.com/sharedfiles/filedetails/?id=3472334132): its switch-side button is moved next to close, and its fold buttons are used.
- [Settlement Stats](https://github.com/IsaacMujica/timberborn-settlement-stats): its own tabs stay. Search and filters come from this mod.
- Tabs of other mods appear in the rows by themselves.

## Known limits

- When two mods use the same hotkey for their tabs, the game opens the first one in the bar.
- On the two graph tabs, the filter section works on goods and graphs, not on buildings.

## Build it yourself

You need bash (Git Bash works), the .NET 8 SDK, your own copy of Timberborn, and the Harmony and Mod Settings mods. The game's files are not included here.

```bash
./build.sh "<Timberborn>/Timberborn_Data/Managed" "<Harmony mod folder>" "<Mod Settings mod folder>/version-1.1/Scripts"
```

It runs the small tests first and writes the mod and the sample mod to `out/`, never to the Mods folder.

## Report a problem

Post in the Discussions tab of the [Workshop page](https://steamcommunity.com/sharedfiles/filedetails/?id=3863612334) and attach your full log:

1. Close the game right after the problem happens, because the log is replaced each time the game starts.
2. Press Win+R, paste `%USERPROFILE%\AppData\LocalLow\Mechanistry\Timberborn` and press Enter.
3. Take `Player.log`, or `Player-prev.log` if you already restarted the game.
4. If the game showed an error window, also take the newest zip from `Documents\Timberborn\Error reports`.
5. Upload the files to a file host and paste the link in your post, with what you were doing and your mod list.

## About

- Version described: 0.5.3.0. The version history is in the Workshop page's Change Notes.
- Made with the help of AI: AI tools were used to write, test and document this mod.
- Licence: [MIT](LICENSE). You may reuse and change this code if you keep the copyright notice. It covers this repository only, not the game or other mods.
- This is a fan-made mod. It is not made or endorsed by Mechanistry.
