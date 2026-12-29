using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using Timberborn.Buildings;
using Timberborn.Characters;
using Timberborn.EntityNaming;
using Timberborn.EntitySystem;
using Timberborn.GameDistricts;
using Timberborn.StatusSystem;
using Timberborn.TemplateSystem;
using Timberborn.WorkSystem;
using Timberborn.Workshops;
using UnityEngine;

namespace TimberbornBetterStatistics
{
    // What the built-in filters, sorting and search read from a building or beaver. Null = it has no such value.
    internal static class Facts
    {
        internal static string TemplateName(EntityComponent entity) => entity.GetComponent<TemplateSpec>()?.TemplateName ?? string.Empty;

        // The building's type and its own name ("Water Pump", "Water Pump 12"), or the beaver's name.
        internal static string Name(EntityComponent entity)
        {
            var label = entity.GetComponent<LabeledEntity>();
            var named = entity.GetComponent<NamedEntity>();
            string type = label != null ? label.DisplayName : null, own = named != null ? named.EntityName : null;
            return string.IsNullOrEmpty(own) ? type ?? entity.Name : string.IsNullOrEmpty(type) || own.StartsWith(type, StringComparison.CurrentCulture) ? own : own + " " + type;
        }

        internal static string District(EntityComponent entity)
        {
            var building = entity.GetComponent<DistrictBuilding>();
            var citizen = building != null ? null : entity.GetComponent<Citizen>();
            var district = building != null ? building.District : citizen != null ? citizen.AssignedDistrict : null;
            return district ? district.DistrictName : null;
        }

        internal static bool? Paused(EntityComponent entity) => entity.GetComponent<PausableBuilding>()?.Paused;

        internal static Workplace Workplace(EntityComponent entity) => entity.GetComponent<Workplace>();

        internal static bool? Employed(EntityComponent entity) => entity.GetComponent<Worker>()?.Employed;

        internal static int? Age(EntityComponent entity) => entity.GetComponent<Character>()?.Age;

        internal static float? Productivity(EntityComponent entity) => entity.GetComponent<WorkshopProductivityCounter>()?.CalculateProductivity();

        // Number of status icons the game shows on it now.
        internal static int? Problems(EntityComponent entity)
        {
            var subject = entity.GetComponent<StatusSubject>();
            if (subject == null) return null;
            int count = 0;
            foreach (var status in subject.ActiveStatuses) if (status.IsVisible()) count++;
            return count;
        }

        // The visible problems as one text, the same for every row with the same ones; null without any.
        internal static string ProblemNames(EntityComponent entity)
        {
            var subject = entity.GetComponent<StatusSubject>();
            if (subject == null) return null;
            List<string> names = null;
            foreach (var status in subject.ActiveStatuses)
                if (status.IsVisible()) (names ??= new List<string>()).Add(status.StatusDescription ?? string.Empty);
            names?.Sort(StringComparer.CurrentCulture);
            return names == null ? null : string.Join("\n", names);
        }

        private static readonly StringBuilder Text = new StringBuilder();

        // Everything the search looks in: name, district and the text of the visible statuses.
        internal static string Searchable(EntityComponent entity)
        {
            Text.Clear().Append(Name(entity)).Append('\n').Append(District(entity));
            var subject = entity.GetComponent<StatusSubject>();
            if (subject != null)
                foreach (var status in subject.ActiveStatuses) if (status.IsVisible()) Text.Append('\n').Append(status.StatusDescription);
            return Text.ToString();
        }

        private sealed class Distance
        {
            internal int? Value;
            internal float Until;
        }

        private const float DistanceSeconds = 10f;
        private static readonly ConditionalWeakTable<EntityComponent, Distance> Distances = new ConditionalWeakTable<EntityComponent, Distance>();

        internal static bool HasRoadDistance(EntityComponent entity) => entity.GetComponent<DistrictBuildingDistance>() != null;

        // The road distance the building's own panel shows. The game searches a path for it, so it is kept for a while.
        internal static int? RoadDistance(EntityComponent entity)
        {
            var distance = Distances.GetOrCreateValue(entity);
            if (Time.unscaledTime < distance.Until) return distance.Value;
            distance.Until = Time.unscaledTime + DistanceSeconds;
            var source = entity.GetComponent<DistrictBuildingDistance>();
            distance.Value = source != null && source.TryGetDistanceToDistrict(out int value) ? value : (int?)null;
            return distance.Value;
        }
    }
}
