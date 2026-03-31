using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Rooms;

namespace McpMod.McpRewardInjector.RoomPatches;

/// <summary>
/// 拦截战斗房间的进入和离开事件
/// 兼容多版本：0.99 用 Enter/Exit，0.100+ 可能改名
/// </summary>
public static class CombatRoomPatches
{
    private static readonly string[] EnterCandidates = ["EnterInternal", "Enter", "EnterInternalAsync", "OnEnter"];
    private static readonly string[] ExitCandidates = ["ExitInternal", "Exit", "ExitInternalAsync", "OnExit"];

    public static void Apply(Harmony harmony)
    {
        var enterMethod = FindMethod(typeof(CombatRoom), EnterCandidates, "Enter");
        var exitMethod = FindMethod(typeof(CombatRoom), ExitCandidates, "Exit");

        if (enterMethod != null)
        {
            harmony.Patch(enterMethod,
                prefix: new HarmonyMethod(typeof(CombatRoomPatches), nameof(Enter_Prefix)));
            McpMod.Logger.Info($"[Patch] CombatRoom enter → {enterMethod.Name}");
        }
        else
        {
            McpMod.Logger.Error("[Patch] CombatRoom: no enter method found, combat reward injection may not work");
        }

        if (exitMethod != null)
        {
            harmony.Patch(exitMethod,
                prefix: new HarmonyMethod(typeof(CombatRoomPatches), nameof(Exit_Prefix)));
            McpMod.Logger.Info($"[Patch] CombatRoom exit → {exitMethod.Name}");
        }
        else
        {
            McpMod.Logger.Error("[Patch] CombatRoom: no exit method found");
        }
    }

    public static void Enter_Prefix(object __instance)
    {
        if (__instance is not CombatRoom) return;
        McpMod.Logger.Info("CombatRoom entered: enable combat reward mode");
        RewardPool.IsCombatRewardEnabled = true;
    }

    public static void Exit_Prefix(object __instance)
    {
        if (__instance is not CombatRoom) return;
        McpMod.Logger.Info("CombatRoom exited: disable combat reward mode");
        RewardPool.IsCombatRewardEnabled = false;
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