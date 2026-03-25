using HarmonyLib;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace McpMod.McpRewardInjector.RoomPatches;

/// <summary>
/// 拦截战斗房间的进入和离开事件
/// 控制战斗奖励池的启用状态
/// </summary>
[HarmonyPatch(typeof(CombatRoom))]
public class CombatRoomPatches
{
    [HarmonyPatch(nameof(CombatRoom.Enter))]
    [HarmonyPrefix]
    public static void Enter_Prefix(IRunState? runState, bool isRestoringRoomStackBase)
    {
        McpMod.Logger.Info("CombatRoom entered: enable combat reward mode");
        RewardPool.IsCombatRewardEnabled = true;
    }

    [HarmonyPatch(nameof(CombatRoom.Exit))]
    [HarmonyPrefix]
    public static void Exit_Prefix(IRunState? runState)
    {
        McpMod.Logger.Info("CombatRoom exited: disable combat reward mode");
        RewardPool.IsCombatRewardEnabled = false;
    }
}

