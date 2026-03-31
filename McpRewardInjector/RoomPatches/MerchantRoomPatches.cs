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
    private static readonly string[] EnterCandidates = { "Enter", "EnterInternal", "EnterInternalAsync", "OnEnter" };
    private static readonly string[] ExitCandidates = { "Exit", "ExitInternal", "ExitInternalAsync", "OnExit" };

    private static MethodInfo? _enterMethod;
    private static MethodInfo? _exitMethod;

    public static void Apply(Harmony harmony)
    {
        _enterMethod = FindMethod(typeof(MerchantRoom), EnterCandidates);
        _exitMethod = FindMethod(typeof(MerchantRoom), ExitCandidates);

        if (_enterMethod != null)
        {
            harmony.Patch(_enterMethod,
                prefix: new HarmonyMethod(typeof(MerchantRoomPatches), nameof(Enter_Prefix)));
            McpMod.Logger.Info($"[Patch] MerchantRoom enter → {_enterMethod.Name}");
        }
        else
        {
            McpMod.Logger.Error("[Patch] MerchantRoom: no enter method found, shop reward injection may not work");
        }

        if (_exitMethod != null)
        {
            harmony.Patch(_exitMethod,
                prefix: new HarmonyMethod(typeof(MerchantRoomPatches), nameof(Exit_Prefix)));
            McpMod.Logger.Info($"[Patch] MerchantRoom exit → {_exitMethod.Name}");
        }
        else
        {
            McpMod.Logger.Error("[Patch] MerchantRoom: no exit method found");
        }
    }

    public static void Enter_Prefix()
    {
        McpMod.Logger.Info("MerchantRoom entered: enable shop reward mode");
        RewardPool.IsShopRewardEnabled = true;
    }

    public static void Exit_Prefix()
    {
        McpMod.Logger.Info("MerchantRoom exited: disable shop reward mode");
        RewardPool.IsShopRewardEnabled = false;
    }

    private static MethodInfo? FindMethod(Type type, string[] candidates)
    {
        foreach (var name in candidates)
        {
            var method = AccessTools.Method(type, name);
            if (method != null) return method;
        }
        // Fallback: match by return type Task + has IRunState parameter
        return type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .FirstOrDefault(m => m.ReturnType == typeof(System.Threading.Tasks.Task)
                              && m.Name.Contains("Enter", StringComparison.OrdinalIgnoreCase)
                              && m.GetParameters().Length >= 1);
    }
}
