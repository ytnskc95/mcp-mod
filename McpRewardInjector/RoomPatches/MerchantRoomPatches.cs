using HarmonyLib;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace McpMod.McpRewardInjector.RoomPatches;

/// <summary>
/// 拦截商店房间的进入和离开事件
/// 控制商店奖励池的启用状态
/// </summary>
[HarmonyPatch(typeof(MerchantRoom))]
public class MerchantRoomPatches
{
    [HarmonyPatch(nameof(MerchantRoom.Enter))]
    [HarmonyPrefix]
    public static void Enter_Prefix(IRunState? runState, bool isRestoringRoomStackBase)
    {
        McpMod.Logger.Info("MerchantRoom entered: enable shop reward mode");
        RewardPool.IsShopRewardEnabled = true;
    }

    [HarmonyPatch(nameof(MerchantRoom.Exit))]
    [HarmonyPrefix]
    public static void Exit_Prefix(IRunState? runState)
    {
        McpMod.Logger.Info("MerchantRoom exited: disable shop reward mode");
        RewardPool.IsShopRewardEnabled = false;
    }
}

