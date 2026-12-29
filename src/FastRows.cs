using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Timberborn.BatchControl;
using Timberborn.CoreUI;
using Timberborn.EntitySystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace TimberbornBetterStatistics
{
    // Opens the long lists fast. The game builds every part of every row (7 to 15 templates each) before a tab shows, also
    // for the hundreds of rows that are off screen. Here a row starts as its empty box, which already has its full height,
    // and the game's own factory fills it the first time it is on screen. Main thread only, as all of the interface.
    internal static class FastRows
    {
        internal const string Name = "Fast opening";

        private static readonly FieldInfo Items = AccessTools.Field(typeof(BatchControlRow), "_batchControlRowItems")
            ?? throw new MissingFieldException(nameof(BatchControlRow), "_batchControlRowItems");
        private static readonly Action<BatchControlRow, IBatchControlRowItem> AddItem =
            (Action<BatchControlRow, IBatchControlRowItem>)Delegate.CreateDelegate(typeof(Action<BatchControlRow, IBatchControlRowItem>),
                AccessTools.Method(typeof(BatchControlRow), "AddItem") ?? throw new MissingMethodException(nameof(BatchControlRow), "AddItem"));

        private sealed class Maker
        {
            internal object Factory;
            internal MethodBase Create;
        }

        // Rows still empty, with what fills them. The game drops its rows when the window closes.
        private static readonly ConditionalWeakTable<BatchControlRow, Maker> Empty = new ConditionalWeakTable<BatchControlRow, Maker>();

        // Set while a game is loaded.
        internal static VisualElementLoader Loader { get; set; }
        internal static VisualElementInitializer Initializer { get; set; }

        // The box of a row, looked up once: the game's loader asks every asset provider again for each row.
        private static VisualTreeAsset _box;

        private static VisualElement NewBox()
        {
            if (!_box) _box = Loader.LoadVisualTreeAsset("Game/BatchControl/BatchControlRow");
            var box = _box.CloneTree().ElementAt(0);
            Initializer.InitializeVisualElement(box);
            return box;
        }

        // Runs when a row could not be filled: builds the open tab again, the stock way.
        internal static Action Rebuild { get; set; }

        private static bool _filling, _used;

        // The rows of beavers and buildings, by tab. All make a "BatchControlRow" box around parts that depend only on the entity.
        internal static IEnumerable<MethodBase> Factories()
        {
            foreach (var (assembly, type) in new[]
            {
                ("Characters", "CharacterBatchControlRowFactory"), ("Workplaces", "WorkplacesBatchControlRowFactory"), ("Storage", "StorageBatchControlRowFactory"),
                ("Housing", "HousingBatchControlRowFactory"), ("Attractions", "AttractionsBatchControlRowFactory"), ("Power", "MechanicalBatchControlRowFactory"),
            })
            {
                var method = Find("Timberborn." + assembly + "BatchControl", type);
                if (method != null) yield return method;
                else Log.Warning(type + " not found: that list opens at the game's own speed.");
            }
        }

        // A failure here would leave the whole mod without its hooks.
        private static MethodInfo Find(string assembly, string type)
        {
            try
            {
                var method = Type.GetType(assembly + "." + type + ", " + assembly)?.GetMethod("Create", new[] { typeof(EntityComponent) });
                return method != null && method.ReturnType == typeof(BatchControlRow) && method.GetParameters()[0].Name == "entity" ? method : null;
            }
            catch (Exception e)
            {
                Log.Warning(type + ": " + e.Message);
                return null;
            }
        }

        // The empty row, or null to let the game build it whole.
        internal static BatchControlRow CreateEmpty(object factory, MethodBase create, EntityComponent entity)
        {
            if (_filling || Loader == null || !StatisticsSettings.FastOpening || !Hook.Works(Name)) return null;
            var row = new BatchControlRow(NewBox(), entity);
            _used = true;
            Empty.Add(row, new Maker { Factory = factory, Create = create });
            return row;
        }

        internal static void Fill(BatchControlRow row)
        {
            if (!_used || !Empty.TryGetValue(row, out var maker)) return;
            Empty.Remove(row);
            _filling = true;
            try
            {
                var whole = (BatchControlRow)maker.Create.Invoke(maker.Factory, new object[] { row.Entity });
                foreach (var item in (List<IBatchControlRowItem>)Items.GetValue(whole)) AddItem(row, item);
            }
            catch (Exception e)
            {
                Hook.Fail(Name, e);
                Rebuild?.Invoke();
            }
            finally { _filling = false; }
        }

        internal static bool IsEmpty(BatchControlRow row) => _used && Empty.TryGetValue(row, out _);

        // The game takes a row for visible when it is within the list, also a row without size (in a group another mod folded)
        // and every row while the list is as tall as all of them. In the game all 1556 beavers were filled at once that way or
        // another (0.5.1.0). An empty row has a fixed height of 42 px, so it waits until it really is on the screen.
        internal static bool MustWait(BatchControlRow row)
        {
            if (!IsEmpty(row)) return false;
            var place = row.Root.worldBound;
            var screen = row.Root.panel?.visualTree.worldBound;
            return screen == null || !(place.height >= 1) || !(place.yMax > screen.Value.yMin && place.yMin < screen.Value.yMax);
        }

        // ---- Rows that join the window a little later ----

        // Every row in the window costs style and layout work before the first picture, also far below the screen. So only the
        // first rows are in it when the list opens, more than any screen shows, and the others join in the next frames, in order.
        internal const int AtOnce = 60, PerFrame = 200;

        private static readonly Queue<(VisualElement parent, VisualElement row)> Waiting = new Queue<(VisualElement, VisualElement)>();
        private static readonly HashSet<BatchControlRowGroup> WaitingGroups = new HashSet<BatchControlRowGroup>();
        private static int _stagedFrame;

        internal static int WaitingCount => Waiting.Count;

        // The list was just built and is not in the window yet. Only groups made of our empty rows, which stand together at
        // the end of their parent; anything else stays as it is.
        internal static void Stage(IReadOnlyList<BatchControlRowGroup> groups, Func<BatchControlRowGroup, List<BatchControlRow>> rowsOf)
        {
            Forget();
            if (!_used || !StatisticsSettings.FastOpening || !Hook.Works(Name)) return;
            _stagedFrame = Time.frameCount;
            int inside = 0;
            foreach (var group in groups)
            {
                var rows = rowsOf(group);
                int first = 0;
                while (first < rows.Count && inside < AtOnce)
                    if (rows[first++].VisibilityGetter()) inside++;
                if (first == rows.Count) continue;
                var parent = rows[first].Root.parent;
                if (parent == null || parent.IndexOf(rows[first].Root) + rows.Count - first != parent.childCount) continue;
                bool ours = true;
                for (int i = first; i < rows.Count && ours; i++) ours = rows[i].Root.parent == parent && IsEmpty(rows[i]);
                if (!ours) continue;
                for (int i = rows.Count - 1; i >= first; i--) parent.RemoveAt(parent.childCount - 1);
                for (int i = first; i < rows.Count; i++) Waiting.Enqueue((parent, rows[i].Root));
                WaitingGroups.Add(group);
            }
        }

        internal static void AttachSome()
        {
            if (Waiting.Count > 0 && Time.frameCount != _stagedFrame) Attach(PerFrame);
        }

        // Before anything that needs every row in its place: sorting, filtering, a row that comes or goes.
        internal static void AttachAll() => Attach(int.MaxValue);

        internal static void BeforeChange(BatchControlRowGroup group)
        {
            if (WaitingGroups.Contains(group)) AttachAll();
        }

        private static void Attach(int count)
        {
            for (; count > 0 && Waiting.Count > 0; count--)
            {
                var (parent, row) = Waiting.Dequeue();
                parent.Add(row);
            }
            if (Waiting.Count == 0) WaitingGroups.Clear();
        }

        // The game threw the rows away.
        internal static void Forget()
        {
            Waiting.Clear();
            WaitingGroups.Clear();
        }

        internal static bool IsHidden(BatchControlRow row) => row.Root.style.display.value == DisplayStyle.None;
    }

    [HarmonyPatch]
    internal static class RowFactoryPatch
    {
        private static List<MethodBase> _targets;
        private static bool Prepare() => (_targets ??= FastRows.Factories().ToList()).Count > 0;
        private static IEnumerable<MethodBase> TargetMethods() => _targets;

        private static bool Prefix(object __instance, MethodBase __originalMethod, EntityComponent entity, ref BatchControlRow __result)
        {
            try
            {
                var row = FastRows.CreateEmpty(__instance, __originalMethod, entity);
                if (row == null) return true;
                __result = row;
                return false;
            }
            catch (Exception e)
            {
                Hook.Fail(FastRows.Name, e);
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(BatchControlTab), nameof(BatchControlTab.GetContent))]
    internal static class TabContentPatch
    {
        private static void Postfix(BatchControlTab __instance)
        {
            try { Rows.Stage(__instance); }
            catch (Exception e)
            {
                FastRows.AttachAll();
                Hook.Fail(FastRows.Name, e);
            }
        }
    }

    // The game counts places among all rows of the group.
    [HarmonyPatch]
    internal static class RowChangePatch
    {
        private static IEnumerable<MethodBase> TargetMethods() => new MethodBase[]
        {
            AccessTools.Method(typeof(BatchControlRowGroup), nameof(BatchControlRowGroup.AddRow)),
            AccessTools.Method(typeof(BatchControlRowGroup), nameof(BatchControlRowGroup.RemoveRow)),
        };

        private static void Prefix(BatchControlRowGroup __instance) => FastRows.BeforeChange(__instance);
    }
}
