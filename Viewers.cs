using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Il2CppFishNet.Connection;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Storage;

namespace ContainerSort;

/// <summary>
/// Knows which co-op friends have a container open. The game remembers only the last player to open or close one,
/// so with two people inside it can say "nobody". Every open and close by a friend reaches the host through this
/// method together with the friend's connection, so the host can keep an exact list.
/// </summary>
[HarmonyPatch(typeof(StorageEntity), nameof(StorageEntity.RpcReader___Server_SendAccessor_3323014238))]
internal static class Viewers
{
    private static readonly Dictionary<IntPtr, List<NetworkConnection>> Open = new();

    private static void Postfix(StorageEntity __instance, NetworkConnection conn)
    {
        try
        {
            if (conn == null || conn.IsLocalClient) return;
            if (!Open.TryGetValue(__instance.Pointer, out var list)) Open[__instance.Pointer] = list = new List<NetworkConnection>();
            list.RemoveAll(c => c.Pointer == conn.Pointer || !c.IsActive);
            if (__instance.CurrentPlayerAccessor != null) list.Add(conn); // the game has just set this from the message
        }
        catch (Exception e)
        {
            Core.TurnOff(e); // never let an error reach the game's network code
        }
    }

    public static bool AnyoneElseIn(StorageEntity entity)
    {
        var last = entity.CurrentPlayerAccessor;
        if (last != null && !last.IsLocalPlayer) return true;
        return Open.TryGetValue(entity.Pointer, out var list) && list.Any(c => c.IsActive);
    }

    public static void Forget() => Open.Clear();
}
