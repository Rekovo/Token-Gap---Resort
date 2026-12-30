using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
internal static class ResortHudPreview
{
    private static TopBarDatabaseUI[] huds = Array.Empty<TopBarDatabaseUI>();
    private static bool refreshScene = true;

    static ResortHudPreview()
    {
        EditorApplication.update += UpdatePreview;
        EditorApplication.hierarchyChanged += QueueRefresh;
        EditorApplication.playModeStateChanged += HandlePlayMode;
        AssemblyReloadEvents.beforeAssemblyReload += ClearPreviews;
    }

    private static void QueueRefresh() => refreshScene = true;

    private static void UpdatePreview()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        if (refreshScene)
        {
            refreshScene = false;
            huds = UnityEngine.Object.FindObjectsByType<TopBarDatabaseUI>(FindObjectsInactive.Include);
        }

        var mainStage = StageUtility.GetMainStageHandle();
        foreach (TopBarDatabaseUI hud in huds)
        {
            if (hud == null) continue;
            if (hud.isActiveAndEnabled && StageUtility.GetStageHandle(hud.gameObject) == mainStage)
                hud.RefreshEditorPreview();
            else
                hud.ClearEditorPreview();
        }
    }

    private static void HandlePlayMode(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.ExitingEditMode) ClearPreviews();
        else if (change == PlayModeStateChange.EnteredEditMode) QueueRefresh();
    }

    private static void ClearPreviews()
    {
        foreach (TopBarDatabaseUI hud in huds)
            if (hud != null) hud.ClearEditorPreview();

        huds = Array.Empty<TopBarDatabaseUI>();
    }
}
