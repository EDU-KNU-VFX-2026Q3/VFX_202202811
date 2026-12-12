#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class FinalConcreteWalls
{
    private const string SceneName = "Final";
    private const string ConcreteName = "Mat_Final_SoftConcrete";
    private const string RoomWallGuid = "7080c79ae38bcc548937d57802ba71be";
    private const string ExteriorWallGuid = "6512c99399cdd614fae61b480698fb51";

    [InitializeOnLoadMethod]
    private static void RegisterRestore()
    {
        EditorSceneManager.sceneOpened -= OnSceneOpened;
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.delayCall += RestoreLoadedScenes;
    }

    private static void RestoreLoadedScenes()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
            Restore(SceneManager.GetSceneAt(i), true);
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode) => Restore(scene, true);

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
            RestoreInPlay();
    }

    [MenuItem("Tools/Final/Restore Original Walls")]
    private static void RestoreActiveScene() => Restore(SceneManager.GetActiveScene(), true);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RestoreInPlay()
    {
        SceneManager.sceneLoaded -= OnPlaySceneLoaded;
        SceneManager.sceneLoaded += OnPlaySceneLoaded;
        for (int i = 0; i < SceneManager.sceneCount; i++)
            Restore(SceneManager.GetSceneAt(i), false);
    }

    private static void OnPlaySceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlaying)
                Restore(scene, false);
        };
    }

    private static void Restore(Scene scene, bool recordUndo)
    {
        if ((recordUndo && EditorApplication.isPlayingOrWillChangePlaymode)
            || !scene.IsValid() || !scene.isLoaded)
            return;

        var roots = scene.GetRootGameObjects();
        if (scene.name != SceneName && !HasMissionRoots(roots))
            return;

        var roomWall = LoadMaterial(RoomWallGuid);
        var exteriorWall = LoadMaterial(ExteriorWallGuid);
        int group = -1;
        int changed = 0;
        int unresolved = 0;

        foreach (var root in roots)
        {
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var slots = renderer.sharedMaterials;
                if (!System.Array.Exists(slots, IsConcrete))
                    continue;

                var original = PrefabUtility.GetCorrespondingObjectFromSource(renderer);
                var originals = original != null ? original.sharedMaterials : null;
                var fallback = FindOriginalWall(renderer.transform, roomWall, exteriorWall);
                bool restored = false;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (!IsConcrete(slots[i]))
                        continue;
                    var material = originals != null && i < originals.Length ? originals[i] : null;
                    if (material == null || IsConcrete(material))
                        material = fallback;
                    if (material == null || IsConcrete(material))
                    {
                        unresolved++;
                        continue;
                    }
                    slots[i] = material;
                    restored = true;
                }

                if (!restored)
                    continue;
                if (recordUndo)
                {
                    if (group < 0)
                    {
                        Undo.IncrementCurrentGroup();
                        group = Undo.GetCurrentGroup();
                        Undo.SetCurrentGroupName("Restore Original Walls");
                    }
                    Undo.RecordObject(renderer, "Restore Original Walls");
                }
                renderer.sharedMaterials = slots;
                if (recordUndo && PrefabUtility.IsPartOfPrefabInstance(renderer))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                changed++;
            }
        }

        if (group >= 0)
        {
            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(scene);
        }
        if (changed > 0)
            Debug.Log($"[Final] 기존 벽 재질을 복구했습니다. 렌더러 {changed}개");
        if (unresolved > 0)
            Debug.LogWarning($"[Final] 원본 재질 연결을 찾지 못한 슬롯 {unresolved}개에는 갈색 대체 재질이 적용됩니다.");
    }

    private static bool HasMissionRoots(GameObject[] roots)
    {
        bool hasWater = false;
        bool hasTargets = false;
        foreach (var root in roots)
        {
            hasWater |= root.name == "WaterMid";
            hasTargets |= root.name == "TargetRow_4";
        }
        return hasWater && hasTargets;
    }

    private static Material LoadMaterial(string guid)
        => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));

    private static bool IsConcrete(Material material)
        => material != null && (material.name == ConcreteName || material.name == ConcreteName + " (Instance)");

    private static Material FindOriginalWall(Transform part, Material room, Material exterior)
    {
        // Walk to the nearest named wall, including the three copies built for the exit.
        for (Transform wall = part; wall != null; wall = wall.parent)
        {
            string name = wall.name;
            if (name.StartsWith("Hangar_Wooden_Small_Room_Wall_", System.StringComparison.Ordinal)
                || name == "PipeDoor_Closed" || name == "PipeDoor_AfterWater")
                return room;
            if (wall.parent != null && wall.parent.name == "Final Mission Exit"
                && (name == "Wall Left" || name == "Wall Right" || name == "Wall Lintel"))
                return room;
            if (name.StartsWith("Hangar_Wooden_Side_Panel", System.StringComparison.Ordinal)
                || name == "Hangar_Wooden_Facewall")
                return exterior;
        }
        return null;
    }
}
#endif
