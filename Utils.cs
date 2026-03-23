using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Saves;

namespace McpMod;

public static class Utils
{
    public static Player? GetCurrentPlayer()
    {
        var instance = CombatManager.Instance;
        var state = instance.DebugOnlyGetState();
        return LocalContext.GetMe(state);
    }
}

[HarmonyPatch(typeof(UserDataPathProvider))]
public class ProfileDirPatch
{
    [HarmonyPatch("GetProfileDir")]
    [HarmonyPostfix]
    private static void GetProfileDirPostfix(ref string __result)
    {
        if (__result.StartsWith("modded/"))
        {
            var text = __result;
            var length = "modded/".Length;
            __result = text.Substring(length, text.Length - length);
        }
    }
}

[HarmonyPatch(typeof(ModManager), nameof(ModManager.GetGameplayRelevantModNameList))]
internal class ModManagerPatch
{
    private static void Postfix(ref List<string>? __result)
    {
        if (__result == null) return;

        __result.RemoveAll(name => name.StartsWith("McpMod"));
        if (__result.Count == 0)
        {
            __result = null;
            McpMod.Logger.Info("No mods left, returning null");
        }
        else
        {
            McpMod.Logger.Info($"Mods Count: {__result.Count}");
        }
    }
}
