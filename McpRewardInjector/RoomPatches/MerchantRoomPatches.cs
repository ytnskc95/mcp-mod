using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Rooms;

namespace McpMod.McpRewardInjector.RoomPatches;

/// <summary>
/// 拦截商店房间的进入和离开事件
/// 兼容多版本：0.99 用 Enter/Exit，0.100+ 可能改名为 EnterInternal/ExitInternal 等
/// </summary>
public static class MerchantRoomPatches
{
    private static readonly string[] EnterCandidates = ["Enter", "EnterInternal", "EnterInternalAsync", "OnEnter"];
    private static readonly string[] ExitCandidates = ["Exit", "ExitInternal", "ExitInternalAsync", "OnExit"];

    public static void Apply(Harmony harmony)
    {
        var enterMethod = FindMethod(typeof(MerchantRoom), EnterCandidates, "Enter");
        var exitMethod = FindMethod(typeof(MerchantRoom), ExitCandidates, "Exit");

        if (enterMethod != null)
        {
            harmony.Patch(enterMethod,
                prefix: new HarmonyMethod(typeof(MerchantRoomPatches), nameof(Enter_Prefix)));
            McpMod.Logger.Info($"[Patch] MerchantRoom enter → {enterMethod.Name}");
        }
        else
        {
            McpMod.Logger.Error("[Patch] MerchantRoom: no enter method found, shop reward injection may not work");
        }

        if (exitMethod != null)
        {
            harmony.Patch(exitMethod,
                prefix: new HarmonyMethod(typeof(MerchantRoomPatches), nameof(Exit_Prefix)));
            McpMod.Logger.Info($"[Patch] MerchantRoom exit → {exitMethod.Name}");
        }
        else
        {
            McpMod.Logger.Error("[Patch] MerchantRoom: no exit method found");
        }
    }

    public static void Enter_Prefix(object __instance)
    {
        if (__instance is not MerchantRoom) return;
        McpMod.Logger.Info("MerchantRoom entered: enable shop reward mode");
        RewardPool.IsShopRewardEnabled = true;
    }

    public static void Exit_Prefix(object __instance)
    {
        if (__instance is not MerchantRoom) return;
        McpMod.Logger.Info("MerchantRoom exited: disable shop reward mode");
        RewardPool.IsShopRewardEnabled = false;
    }

    private static MethodInfo? FindMethod(Type type, string[] candidates, string contains)
    {
        foreach (var name in candidates)
        {
            var method = AccessTools.Method(type, name);
            if (method != null && method.DeclaringType == type) return method;
        }

        return type.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .FirstOrDefault(m => m.ReturnType == typeof(Task)
                                 && m.Name.Contains(contains, StringComparison.OrdinalIgnoreCase)
                                 && m.GetParameters().Length >= 1);
    }
}