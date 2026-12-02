using HarmonyLib;
using System.Collections;
using SmartSongSuggest.UI;
using UnityEngine;
using SmartSongSuggest.Managers;
using System;
using BeatSaberPlaylistsLib;

namespace SmartSongSuggest.Patches
{
    [HarmonyPatch(typeof(StandardLevelDetailViewController), "DidActivate")]
    static class LevelDetailPatch
    {
        private static readonly WaitForEndOfFrame EndOfFrame = new WaitForEndOfFrame();

        static void Postfix(StandardLevelDetailViewController __instance, bool firstActivation)
        {
            //Informs the SongSuggestManager a new assignment is needed.
            if (firstActivation)
            {
                if (SettingsController.cfgInstance.LogEnabled) Console.WriteLine("Level detail: First Activation");
                SongSuggestManager.needsAssignment = true;
            }

            //Only activate once on a new reload, and only after SongSuggestCore is done loading
            if (SongSuggestManager.needsAssignment)
            {
                SongSuggestManager.needsAssignment = false;
                SharedCoroutineStarter.instance.StartCoroutine(InitDelayed(__instance));
                SettingsController.cfgInstance.CachedPlayerID = BS_Utils.Gameplay.GetUserInfo.GetUserID();
            }
        }

        static IEnumerator InitDelayed(StandardLevelDetailViewController owner)
        {
            while (owner && owner.isActiveAndEnabled && !SongSuggestManager.InitializationFailed)
            {
                if (SongSuggestManager.readyForAssignment)
                    break;
                yield return EndOfFrame;
            }

            if (!owner || !owner.isActiveAndEnabled || SongSuggestManager.InitializationFailed)
            {
                SongSuggestManager.needsAssignment = true;
                yield break;
            }

            try
            {
                LevelDetailViewController.AttachTo(owner.transform.Find("LevelDetail"));
            }
            catch (Exception)
            {
                SongSuggestManager.needsAssignment = true;
            }
        }
    }
}
