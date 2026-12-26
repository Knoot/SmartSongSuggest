using HarmonyLib;
using IPA.Utilities.Async;
using SmartSongSuggest.Managers;
using SmartSongSuggest.UI;
using SongLibraryNS;
using SongSuggestNS;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SmartSongSuggest.Patches
{
    [HarmonyPatch(typeof(LevelCompletionResultsHelper), nameof(LevelCompletionResultsHelper.ProcessScore))]
    static class ProcessScorePatch
    {
        // Only the game thread queues results. Record them in completion order on the worker.
        private static Task pendingScoreWrite = Task.CompletedTask;

        static void Postfix(in BeatmapKey beatmapKey, PlayerData playerData, PlayerLevelStatsData playerLevelStats, LevelCompletionResults levelCompletionResults, IReadonlyBeatmapData transformedBeatmapData, PlatformLeaderboardsModel platformLeaderboardsModel)
        {
            var core = SongSuggestManager.toolBox;
            if (core == null || !beatmapKey.levelId.StartsWith("custom_level_")) return;
            core.log?.WriteLine("Processing Result Screen");
            
            //We respect score submissions being turned off
            if (BS_Utils.Gameplay.ScoreSubmission.Disabled) return;
            
            //A fail is a fail
            if (levelCompletionResults.levelEndStateType == LevelCompletionResults.LevelEndStateType.Failed) return;

            float maxScore = ScoreModel.ComputeMaxMultipliedScoreForBeatmap(transformedBeatmapData);
            int modifiedScore = levelCompletionResults.modifiedScore;
            int multipliedScore = levelCompletionResults.multipliedScore;

            //Avoid Lightshow maps with 0 notes, as it can give divice by 0 for acc. One should not record lightshows, one should enjoy them.
            if (modifiedScore == 0 || maxScore == 0) return;

            //Played hit 0 energy and failed during gameplay. This is leaderboard specific handling, for Song Suggest locals we only use songs that was completed without triggering NoFail.
            if (levelCompletionResults.energy == 0) return;
            
            //??Is this a check for speed FS/SF, or level failed with NoFail turned on??            
            //if (modifiedScore > multipliedScore) return;

            //Multiplied is "base score" and "modified score" is including modifiers, we record base acc, and further modifications should be done "elsewhere".
            float acc = multipliedScore / maxScore;

            string mapType = playerLevelStats.beatmapCharacteristic.serializedName;
            string mapId = beatmapKey.levelId.Substring(13).Split('_')[0];
            string difficulty = beatmapKey.difficulty.SerializedName();
            var songID = SongLibrary.GetID(mapType, difficulty, mapId);

            //Mod can only calculate with Normal speed for now.
            string speed = $"{levelCompletionResults.gameplayModifiers.songSpeed}";
            if (speed != "Normal") return;

            var m = levelCompletionResults.gameplayModifiers;
            var defaults = GameplayModifiers.noModifiers;
            var modifiers = new List<string>();
            if (m.noFailOn0Energy) modifiers.Add("NF");
            if (m.instaFail) modifiers.Add("IF");
            if (m.failOnSaberClash) modifiers.Add("SABER_CLASH");
            if (m.enabledObstacleType != defaults.enabledObstacleType) modifiers.Add("NO");
            if (m.fastNotes) modifiers.Add("FAST_NOTES");
            if (m.strictAngles) modifiers.Add("SA");
            if (m.disappearingArrows) modifiers.Add("DA");
            if (m.ghostNotes) modifiers.Add("GN");
            if (m.noBombs) modifiers.Add("NB");
            if (m.noArrows) modifiers.Add("NA");
            if (m.proMode) modifiers.Add("PM");
            if (m.zenMode) modifiers.Add("ZEN");
            if (m.smallCubes) modifiers.Add("SC");
            if (m.energyType != defaults.energyType) modifiers.Add(m.energyType.ToString() == "Battery" ? "BE" : "ENERGY_TYPE");
            string modifierText = string.Join(",", modifiers);
            string playerID = BS_Utils.Gameplay.GetUserInfo.GetUserID();
            bool recordLocal = SettingsController.cfgInstance.RecordLocalScores;

            var write = pendingScoreWrite.ContinueWith(
                _ => core.TryRecordPlayedScore(playerID, songID, acc, modifierText, recordLocal),
                TaskScheduler.Default);
            pendingScoreWrite = write;
            _ = UpdateRankPlateAfterRecording(write, core, playerID);
        }

        private static async Task UpdateRankPlateAfterRecording(Task<bool> write, SongSuggest core, string playerID)
        {
            try
            {
                if (!await write.ConfigureAwait(false))
                {
                    Plugin.Log.Warn("Skipped played score because the platform user ID is unavailable.");
                    return;
                }

                await UnityMainThreadTaskScheduler.Factory.StartNew(() =>
                {
                    if (ReferenceEquals(core, SongSuggestManager.toolBox) &&
                        playerID == BS_Utils.Gameplay.GetUserInfo.GetUserID() &&
                        playerID == core.activePlayerID)
                        LevelDetailViewController.persController.RankPlateChanged();
                });
            }
            catch (Exception ex)
            {
                Plugin.Log.Error("Could not process the played score.");
                Plugin.Log.Error(ex);
            }
        }
    }
}
