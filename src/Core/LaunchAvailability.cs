using System;
using System.IO;

namespace SixLauncher
{
    internal static class LaunchAvailability
    {
        public static bool IsSupported(int engine)
        {
            // Other platforms need a validated adapter for each engine.
            return engine >= 0 && engine < EngineCatalog.Names.Length && Path.DirectorySeparatorChar == '\\';
        }

        public static void RequireWindows()
        {
            if (Path.DirectorySeparatorChar != '\\')
                throw new PlatformNotSupportedException("Ce moteur n’a pas encore été validé sur ce système.");
        }
    }
}
