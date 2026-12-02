#if UNITY_EDITOR
using System;
using System.IO;
using SQLite;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal enum ProgressionTestAction { StartPreset, CopyRegular, SaveCheckpoint, RestoreCheckpoint, ReturnToRegular }

internal static class ResortProgressionTester
{
    private const string SlotKey = "Resort.ProgressionTester.ActiveSlot";
    private static readonly string Folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ResortProgressionTester"));
    private static string Checkpoint => Path.Combine(Folder, "checkpoint.db");
    private static string SlotPath(int slot) => Path.Combine(Folder, $"test-{slot}.db");
    private static int ActiveSlot => SessionState.GetInt(SlotKey, 0);
    internal static bool IsTesting => ActiveSlot != 0 && Application.isPlaying;
    internal static string ActiveTestPath => IsTesting ? SlotPath(ActiveSlot) : null;
    internal static bool HasCheckpoint => File.Exists(Checkpoint);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void StartPlaySession() => SessionState.EraseInt(SlotKey);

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
            case ProgressionTestAction.StartPreset:
                if (nextWave < 1 || nextWave > 8) throw new ArgumentOutOfRangeException(nameof(nextWave));
                ResortDatabase.CreateFundedTestSave(SlotPath(next), controller.PlayerId, nextWave);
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
