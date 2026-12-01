using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BuildTweaks
{
    // A "New" tab in the build menu (the user, 2026-11-30): the pieces you learned most recently, newest first.
    // The game's own "Recent" tab mixes the pieces you just learned with the ones you just placed; this one only
    // has the learned ones. It is the game's own list type (RecentPieceList), fed only from Player.AddKnownPiece.
    // The list is kept per character in the save (Player.m_customData), so it survives restarts. Pieces you knew
    // before installing this are not in it.
    [HarmonyPatch]
    internal static class NewTab
    {
        private const string Label = "New";
        private const string SaveKey = "BuildTweaks_newpieces";
        private const int Max = 40;

        private static RecentPieceList _list;
        private static BuildUi _ui;
        private static int _index = -1;
        private static Player _loadedFor;

        // before the menu binds its tab buttons: one more tab, copied from the last one
        [HarmonyPatch(typeof(BuildUi), "Awake"), HarmonyPrefix]
        private static void AddTab(BuildUi __instance, RectTransform ___m_tabContainer, TabHandler ___m_tabHandler)
        {
            if (!Plugin.NewPiecesTab.Value || ___m_tabContainer == null || ___m_tabContainer.childCount == 0) return;
            Transform last = ___m_tabContainer.GetChild(___m_tabContainer.childCount - 1);
            if (last.GetComponent<Button>() == null) { Plugin.Log.LogWarning("[newtab] the build menu's tabs are not buttons, no New tab"); return; }
            GameObject tab = Object.Instantiate(last.gameObject, ___m_tabContainer, false);
            tab.name = "BT_NewTab";
            foreach (TMP_Text t in tab.GetComponentsInChildren<TMP_Text>(true)) t.text = Label;
            foreach (Text t in tab.GetComponentsInChildren<Text>(true)) t.text = Label;
            Button b = tab.GetComponent<Button>();
            if (___m_tabHandler != null && ___m_tabHandler.m_tabs != null)
            {
                TabHandler.Tab copy = new TabHandler.Tab { m_button = b, m_onClick = new UnityEngine.Events.UnityEvent() };
                ___m_tabHandler.m_tabs.Add(copy);
            }
            _index = ___m_tabContainer.childCount - 1;
            _ui = __instance;
            Plugin.Debug("[newtab] tab added at " + _index + " (copied from " + last.name + "), tabs in handler " + (___m_tabHandler != null ? ___m_tabHandler.m_tabs.Count.ToString() : "?"));
        }

        // after the game made its own lists: ours at the same place as our tab
        [HarmonyPatch(typeof(BuildUi), "Awake"), HarmonyPostfix]
        private static void AddList(BuildUi __instance, List<IPieceList> ___m_pieceLists)
        {
            if (_index < 0 || _ui != __instance || ___m_pieceLists == null) return;
            _list = new RecentPieceList(Label, Max);
            while (___m_pieceLists.Count < _index) ___m_pieceLists.Add(new RecentPieceList("", 0));   // never: the game has one list per tab
            ___m_pieceLists.Insert(_index, _list);
            _loadedFor = null;
            Plugin.Debug("[newtab] list added at " + _index + " of " + ___m_pieceLists.Count);
        }

        // a piece just learned goes on top
        [HarmonyPatch(typeof(Player), "AddKnownPiece"), HarmonyPrefix]
        private static void Learned(Player __instance, Piece piece, HashSet<string> ___m_knownRecipes, out bool __state)
        {
            __state = piece != null && ___m_knownRecipes != null && !___m_knownRecipes.Contains(piece.m_name);
        }

        [HarmonyPatch(typeof(Player), "AddKnownPiece"), HarmonyPostfix]
        private static void LearnedAfter(Player __instance, Piece piece, bool __state)
        {
            if (!__state || __instance != Player.m_localPlayer || _list == null || piece == null || piece.m_removePiece || piece.m_repairPiece) return;
            Load(__instance);
            _list.AddPiece(piece.gameObject.name);
            Save(__instance);
            Refresh();
            Plugin.Debug("[newtab] learned " + piece.gameObject.name);
        }

        // the character's list is read when the menu opens the first time for them
        [HarmonyPatch(typeof(BuildUi), "SelectPieceList"), HarmonyPrefix]
        private static void BeforeShow(int tabIndex)
        {
            if (tabIndex == _index && Player.m_localPlayer != null) Load(Player.m_localPlayer);
        }

        private static void Load(Player p)
        {
            if (_list == null || p == _loadedFor) return;
            _loadedFor = p;
            _list.Reset();
            string s;
            if (p.m_customData == null || !p.m_customData.TryGetValue(SaveKey, out s) || string.IsNullOrEmpty(s)) return;
            string[] names = s.Split('\n');
            for (int i = names.Length - 1; i >= 0; i--) if (names[i] != "") _list.AddPiece(names[i]);   // oldest first, so the newest ends on top
            Plugin.Debug("[newtab] " + names.Length + " new pieces read for " + p.GetPlayerName());
        }

        private static readonly System.Reflection.FieldInfo Names = AccessTools.Field(typeof(RecentPieceList), "m_recentBuildPieces");

        private static void Save(Player p)
        {
            if (p.m_customData == null || Names == null) return;
            List<string> names = Names.GetValue(_list) as List<string>;
            if (names != null) p.m_customData[SaveKey] = string.Join("\n", names.ToArray());
        }

        private static void Refresh()
        {
            if (_ui == null) return;
            int current = Traverse.Create(_ui).Field("m_currentPieceList").GetValue<int>();
            if (current == _index && _ui.gameObject.activeInHierarchy) AccessTools.Method(typeof(BuildUi), "SelectPieceList").Invoke(_ui, new object[] { _index, true });
        }
    }
}
