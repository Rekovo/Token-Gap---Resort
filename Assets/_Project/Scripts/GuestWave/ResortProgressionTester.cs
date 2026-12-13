#if UNITY_EDITOR
using System;
using System.IO;
using SQLite;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal enum ProgressionTestAction { StartPreset, StartFreshResort, CopyRegular, SaveCheckpoint, RestoreCheckpoint, ReturnToRegular }

internal static class ResortProgressionTester
{
    private const string SlotKey = "Resort.ProgressionTester.ActiveSlot";
    private static readonly string Folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ResortProgressionTester"));
    private static string Checkpoint => Path.Combine(Folder, "checkpoint.db");
    private static string SlotPath(int slot) => Path.Combine(Folder, $"test-{slot}.db");
    private static int ActiveSlot => SessionState.GetInt(SlotKey, 0);
    // Keep resume tests separate from the two disposable progression presets.
    private const int ResumeSlotA = 3;
    private const int ResumeSlotB = 4;
    private static string ResumeKey => SlotKey + "." + Folder;
    internal static bool IsResumeTest => IsTesting && (ActiveSlot == ResumeSlotA || ActiveSlot == ResumeSlotB);
    internal static bool IsTesting => ActiveSlot != 0 && Application.isPlaying;
    internal static string ActiveTestPath => IsTesting ? SlotPath(ActiveSlot) : null;
    internal static bool HasCheckpoint => File.Exists(Checkpoint);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void StartPlaySession()
    {
        int slot = EditorPrefs.GetInt(ResumeKey, 0);
        if ((slot == ResumeSlotA || slot == ResumeSlotB) && File.Exists(SlotPath(slot)))
            SessionState.SetInt(SlotKey, slot);
        else
            SessionState.EraseInt(SlotKey);
    }

    internal static void Run(ProgressionTestAction action, GuestWaveController controller, int nextWave)
    {
        if (!Application.isPlaying || controller == null)
            throw new InvalidOperationException("Open the resort in Play Mode first.");
        bool betweenWaves = controller.CurrentState == GuestWaveState.Ready || controller.CurrentState == GuestWaveState.Completed;
        if (!betweenWaves && (!IsTesting || action == ProgressionTestAction.SaveCheckpoint))
            throw new InvalidOperationException("Save or copy progression between waves.");

        Directory.CreateDirectory(Folder);
        int previous = ActiveSlot;
        int next = previous == 1 ? 2 : 1;
        switch (action)
        {
            case ProgressionTestAction.StartFreshResort:
                next = previous == ResumeSlotA ? ResumeSlotB : ResumeSlotA;
                ResortDatabase.CreateTestSave(SlotPath(next), controller.PlayerId);
                break;
            case ProgressionTestAction.StartPreset:
                if (nextWave < 1 || nextWave > 8) throw new ArgumentOutOfRangeException(nameof(nextWave));
                ResortDatabase.CreateTestSave(SlotPath(next), controller.PlayerId, nextWave, startingCoins: 15000);
                break;
            case ProgressionTestAction.CopyRegular:
                if (IsTesting) throw new InvalidOperationException("Return to the regular save before copying it.");
                CopySave(ResortDatabase.RegularSavePath, SlotPath(next));
                break;
            case ProgressionTestAction.SaveCheckpoint:
                if (!IsTesting) throw new InvalidOperationException("Start a test before saving a checkpoint.");
                CopySave(SlotPath(previous), Checkpoint);
                return;
            case ProgressionTestAction.RestoreCheckpoint:
                if (!HasCheckpoint) throw new InvalidOperationException("Save a test checkpoint first.");
                CopySave(Checkpoint, SlotPath(next));
                break;
            case ProgressionTestAction.ReturnToRegular:
                if (!IsTesting) return;
                next = 0;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(action));
        }

        // Connections in the old scene keep their original file until OnDestroy.
        // The new scene opens the prepared slot with fresh wave, UI and building state.
        SessionState.SetInt(SlotKey, next);
        try
        {
            EditorSceneManager.LoadSceneInPlayMode(controller.gameObject.scene.path,
                new LoadSceneParameters(LoadSceneMode.Single));
            if (action == ProgressionTestAction.StartFreshResort)
                EditorPrefs.SetInt(ResumeKey, next);
            else
                EditorPrefs.DeleteKey(ResumeKey);
        }
        catch
        {
            SessionState.SetInt(SlotKey, previous);
            throw;
        }
    }

    private static void CopySave(string source, string destination)
    {
        using var db = new SQLiteConnection(source, SQLiteOpenFlags.ReadOnly);
        db.Backup(destination);
    }
}
#endif
