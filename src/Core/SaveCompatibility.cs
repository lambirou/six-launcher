using System;
using System.Collections.Generic;
using System.Globalization;

namespace SixLauncher
{
    internal enum SaveRouteStatus
    {
        Validated,
        Unverified,
        Incompatible
    }

    internal sealed class SaveRouteEntry
    {
        public int SourceEngine;
        public int TargetEngine;
        public string SourceBuild;
        public string TargetBuild;
        public string Evidence;
    }

    // Same-engine restores with an identical build are mechanically supported by SixLauncher.
    // A cross-engine route is enabled only after a save has been loaded and saved again in the
    // target game. Unit tests can register a synthetic route on a private matrix instance.
    internal sealed class SaveCompatibilityMatrix
    {
        private readonly List<SaveRouteEntry> validated = new List<SaveRouteEntry>();

        public SaveCompatibilityMatrix()
        {
            foreach (int engine in new[] { 0, 1, 2, 3, 4 })
                foreach (int target in new[] { 0, 1, 2, 3, 4 })
                    if (engine != target) Unverified.Add(Tuple.Create(engine, target));
        }

        public readonly List<Tuple<int, int>> Unverified = new List<Tuple<int, int>>();

        public void RegisterValidated(int sourceEngine, int targetEngine, string sourceBuild, string targetBuild, string evidence)
        {
            if (String.IsNullOrWhiteSpace(sourceBuild) || String.IsNullOrWhiteSpace(targetBuild))
                throw new ArgumentException("Builds and game validation evidence are required.");
            if (String.IsNullOrWhiteSpace(evidence))
                throw new ArgumentException("A route cannot be validated without in-game evidence.");
            validated.Add(new SaveRouteEntry
            {
                SourceEngine = sourceEngine, TargetEngine = targetEngine,
                SourceBuild = sourceBuild.Trim(), TargetBuild = targetBuild.Trim(), Evidence = evidence.Trim()
            });
        }

        public SaveRouteStatus Check(int sourceEngine, string sourceBuild, int targetEngine, string targetBuild, int formatVersion)
        {
            if (formatVersion != 2 || sourceEngine < 0 || sourceEngine >= EngineCatalog.Names.Length || targetEngine < 0 || targetEngine >= EngineCatalog.Names.Length)
                return SaveRouteStatus.Incompatible;
            string source = NormalizeBuild(sourceBuild);
            string target = NormalizeBuild(targetBuild);
            if (source.Length == 0 || target.Length == 0) return SaveRouteStatus.Unverified;
            if (sourceEngine == targetEngine && String.Equals(source, target, StringComparison.OrdinalIgnoreCase))
                return SaveRouteStatus.Validated;
            foreach (SaveRouteEntry route in validated)
                if (route.SourceEngine == sourceEngine && route.TargetEngine == targetEngine &&
                    String.Equals(NormalizeBuild(route.SourceBuild), source, StringComparison.OrdinalIgnoreCase) &&
                    String.Equals(NormalizeBuild(route.TargetBuild), target, StringComparison.OrdinalIgnoreCase))
                    return SaveRouteStatus.Validated;
            return SaveRouteStatus.Unverified;
        }

        public string Evidence(int sourceEngine, string sourceBuild, int targetEngine, string targetBuild)
        {
            string source = NormalizeBuild(sourceBuild);
            string target = NormalizeBuild(targetBuild);
            foreach (SaveRouteEntry route in validated)
                if (route.SourceEngine == sourceEngine && route.TargetEngine == targetEngine &&
                    String.Equals(NormalizeBuild(route.SourceBuild), source, StringComparison.OrdinalIgnoreCase) &&
                    String.Equals(NormalizeBuild(route.TargetBuild), target, StringComparison.OrdinalIgnoreCase))
                    return route.Evidence;
            return "";
        }

        public static string StatusKey(SaveRouteStatus status)
        {
            switch (status)
            {
                case SaveRouteStatus.Validated: return "save.compatibility.validated";
                case SaveRouteStatus.Incompatible: return "save.compatibility.incompatible";
                default: return "save.compatibility.unverified";
            }
        }

        private static string NormalizeBuild(string value)
        {
            return (value ?? "").Trim().ToLower(CultureInfo.InvariantCulture);
        }
    }
}
