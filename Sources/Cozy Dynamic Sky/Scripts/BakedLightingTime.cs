using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// A baked Lighting Scenario (Adaptive Probe Volumes) and the time of day it was baked at.
    /// The Sky Controller blends between the two scenarios around the current time.
    /// </summary>
    [Serializable]
    public struct BakedLightingTime
    {
        [Tooltip("Name of the Lighting Scenario in the scene's Baking Set.")]
        public string scenario;
        [Tooltip("Time of day (hours) the scenario is baked at and fully shown at.")]
        [Range(0f, SkyController.HoursPerDay)]
        public float hour;

        public BakedLightingTime(string scenario, float hour)
        {
            this.scenario = scenario;
            this.hour = hour;
        }

        public static List<BakedLightingTime> CreateDefaults()
        {
            return new List<BakedLightingTime>
            {
                new BakedLightingTime("Night", 0f),
                new BakedLightingTime("Morning", 7f),
                new BakedLightingTime("Afternoon", 13f),
                new BakedLightingTime("Sunset", 18f),
            };
        }

        /// <summary>
        /// Finds the scenario at or before <paramref name="timeOfDay"/>, the next one after it (wrapping
        /// around midnight), and how far the time is between them (0 = all "from", 1 = all "to").
        /// Entries without a scenario name are ignored. Returns false when there are none.
        /// </summary>
        public static bool FindBlend(IReadOnlyList<BakedLightingTime> times, float timeOfDay,
            out BakedLightingTime from, out BakedLightingTime to, out float blend)
        {
            from = default;
            to = default;
            blend = 0f;

            bool hasFrom = false;
            bool hasTo = false;
            bool hasAny = false;
            BakedLightingTime earliest = default;
            BakedLightingTime latest = default;

            for (int i = 0; i < times.Count; i++)
            {
                BakedLightingTime time = times[i];
                if (string.IsNullOrEmpty(time.scenario))
                {
                    continue;
                }

                if (!hasAny || time.hour < earliest.hour) earliest = time;
                if (!hasAny || time.hour > latest.hour) latest = time;
                hasAny = true;

                if (time.hour <= timeOfDay && (!hasFrom || time.hour > from.hour))
                {
                    from = time;
                    hasFrom = true;
                }
                if (time.hour > timeOfDay && (!hasTo || time.hour < to.hour))
                {
                    to = time;
                    hasTo = true;
                }
            }

            if (!hasAny)
            {
                return false;
            }

            // Before the first key of the day, blend from the last key of the previous day; after the last
            // key, blend towards the first key of the next day.
            if (!hasFrom) from = latest;
            if (!hasTo) to = earliest;

            float span = Mathf.Repeat(to.hour - from.hour, SkyController.HoursPerDay);
            if (span <= 0f)
            {
                // Only one scenario: show it on its own.
                to = from;
                return true;
            }

            float elapsed = Mathf.Repeat(timeOfDay - from.hour, SkyController.HoursPerDay);
            blend = Mathf.Clamp01(elapsed / span);
            return true;
        }
    }
}
