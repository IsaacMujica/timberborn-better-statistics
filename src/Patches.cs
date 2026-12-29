using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Timberborn.BatchControl;

namespace TimberbornBetterStatistics
{
    // Every hook leaves the stock result in place when it fails, and says so once in the log.
    internal static class Hook
    {
        private static readonly HashSet<string> Broken = new HashSet<string>();

        internal static bool Works(string name) => !Broken.Contains(name);

        internal static void Fail(string name, Exception e)
        {
            if (Broken.Add(name)) Log.Warning(name + " failed; the stock behaviour is used. " + e);
        }

        internal static MethodInfo Internal(string type, string method) =>
            AccessTools.Method(typeof(BatchControlTab).Assembly.GetType("Timberborn.BatchControl." + type, true), method)
            ?? throw new MissingMethodException(type, method);
    }

    // Two mods with the same tab number would stop the game while loading.
    [HarmonyPatch]
    internal static class TabOrderPatch
    {
        private static MethodBase TargetMethod() => Hook.Internal("BatchControlBoxTabController", "AddTabs");

        private static void Prefix(ref ImmutableArray<BatchControlModule> ____batchControlModules)
        {
            try
            {
                var tabs = ____batchControlModules.SelectMany(module => module.Tabs).ToList();
                var order = tabs.Select(pair => pair.Key).ToList();
                var stock = tabs.Select(pair => pair.Value.GetType().Assembly.GetName().Name.StartsWith("Timberborn.", StringComparison.Ordinal)).ToList();
                if (!TabOrder.NeedsChange(order, stock)) return;
                var resolved = TabOrder.Resolve(order, stock);
                var builder = new BatchControlModule.Builder();
                for (int i = 0; i < tabs.Count; i++)
                {
                    builder.AddTab(tabs[i].Value, resolved[i]);
                    if (resolved[i] != order[i]) Log.Info("Tab " + tabs[i].Value.TabNameLocKey + " moved from number " + order[i] + " to " + resolved[i] + ".");
                }
                ____batchControlModules = ImmutableArray.Create(builder.Build());
            }
            catch (Exception e) { Hook.Fail("Tab numbers", e); }
        }
    }

    // The game shifts the camera for a window on the left; this repeats it for the side the window is really on.
    [HarmonyPatch]
    internal static class CameraPatch
    {
        private static MethodBase TargetMethod() => Hook.Internal("BatchControlBox", "GetPanel");

        private static void Postfix()
        {
            try { StatisticsWindow.Instance?.OnPanelOpened(); }
            catch (Exception e) { Hook.Fail("Camera side", e); }
        }
    }

    // First, so a mod that hides more rows (Settlement Stats' collapsed groups) works on the filtered list.
    [HarmonyPatch(typeof(BatchControlRowGroup), nameof(BatchControlRowGroup.UpdateVisibleRows))]
    internal static class RowVisibilityPatch
    {
        [HarmonyPriority(Priority.First)]
        private static void Postfix(BatchControlRowGroup __instance, ref bool __result)
        {
            if (!Hook.Works("Row filters")) return;
            try { Rows.AfterVisibility(__instance, ref __result); }
            catch (Exception e) { Hook.Fail("Row filters", e); }
        }
    }

    // The game asks this for every row it takes for visible, each frame. A row hidden by a filter or a folded group has no size
    // and stands at the top of its group, so with that top on screen the game would fill and update all of them.
    [HarmonyPatch(typeof(BatchControlRow), nameof(BatchControlRow.UpdateItems))]
    internal static class RowUpdatePatch
    {
        private static bool Prefix(BatchControlRow __instance)
        {
            if (!Hook.Works("Row drawing")) return true;
            try
            {
                if (StatisticsSettings.FastOpening && (FastRows.IsHidden(__instance) || FastRows.MustWait(__instance))) return false;
                FastRows.Fill(__instance);
            }
            catch (Exception e) { Hook.Fail("Row drawing", e); }
            return true;
        }

        private static void Postfix(BatchControlRow __instance)
        {
            if (!Registry.HadRowDetails || FastRows.IsHidden(__instance) || FastRows.IsEmpty(__instance) || !Hook.Works("Row details")) return;
            try { Rows.AfterRowDrawn(__instance); }
            catch (Exception e) { Hook.Fail("Row details", e); }
        }
    }
}
