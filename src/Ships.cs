using HarmonyLib;
using UnityEngine;

namespace BuildTweaks
{
    // Taking ships apart with the hammer. The game's ships (raft, karve, longship, drakkar, and any mod ship built with
    // the hammer) have Piece.m_canBeRemoved = false, so the hammer can't remove them: they can only be broken, which
    // gives back nothing. Here every ship piece can be removed like any other piece, giving back its materials.
    //
    // What is in the cargo hold drops in a box, as when a ship breaks (tested by the user 2026-11-29, who wants it so).
    // The game's Piece.CanBeRemoved looks at the cargo first and never gets to the ship's own "nobody on board" rule
    // when there is a hold, so that rule is added back here: nobody may stand on a ship that is being taken apart.
    [HarmonyPatch]
    internal static class Ships
    {
        private static bool _done;

        [HarmonyPatch(typeof(ZNetScene), "Awake"), HarmonyPostfix]
        private static void MakeRemovable(ZNetScene __instance)
        {
            if (_done || !Plugin.RemoveShips.Value || __instance == null) return;
            _done = true;
            int n = 0;
            foreach (GameObject prefab in __instance.m_prefabs)
            {
                if (prefab == null || prefab.GetComponent<Ship>() == null) continue;
                Piece piece = prefab.GetComponent<Piece>();
                if (piece == null || piece.m_canBeRemoved) continue;
                piece.m_canBeRemoved = true;
                n++;
                Plugin.Debug("[ships] " + prefab.name + " can now be taken apart with the hammer");
            }
            Plugin.Debug("[ships] " + n + " ships made removable");
        }

        // nobody on board, also on ships with a cargo hold
        [HarmonyPatch(typeof(Piece), "CanBeRemoved"), HarmonyPostfix]
        private static void NobodyOnBoard(Piece __instance, ref bool __result)
        {
            if (!__result) return;
            Ship ship = __instance.GetComponentInChildren<Ship>();
            if (ship != null && !ship.CanBeRemoved()) __result = false;
        }
    }
}
