using System;

namespace Joseon.Gameplay.Prototype
{
    public static class PrototypeLaunchOptions
    {
        private static bool launched;
        private static bool balanceLaunched;
        public static bool AllowsNavalTest(string[] args, bool development) => development && args != null && Array.Exists(args, arg => arg == "--naval-test");
        public static bool NavalTest => AllowsNavalTest(Environment.GetCommandLineArgs(), UnityEngine.Debug.isDebugBuild || UnityEngine.Application.isEditor);
        public static bool ConsumeNavalAutoLaunch()
        { if (!NavalTest || launched) return false; launched = true; return true; }
        public static bool AllowsBalanceTest(string[] args, bool development) => development && args != null && Array.Exists(args, arg => arg == "--balance-test");
        public static bool BalanceNavalMode => Array.Exists(Environment.GetCommandLineArgs(), arg => arg == "--balance-naval");
        public static bool ConsumeBalanceAutoLaunch()
        {
            if (balanceLaunched || !AllowsBalanceTest(Environment.GetCommandLineArgs(), UnityEngine.Debug.isDebugBuild || UnityEngine.Application.isEditor)) return false;
            balanceLaunched = true;
            return true;
        }
    }
}
