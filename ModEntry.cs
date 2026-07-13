using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace CustomRunConfigs;

[ModInitializer(nameof(Initialize))]
public static class ModEntry
{
    public static void Initialize()
    {
        new Harmony("kebin.customrunconfigs").PatchAll(typeof(ModEntry).Assembly);
        Log.Info("[CustomRunConfigs] Initialized.");
    }
}
