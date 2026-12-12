using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

[AddComponentMenu("Final/FinalLabel (Project)")]
[DisallowMultipleComponent]
public sealed class FinalSceneLabel : MonoBehaviour
{
    private const string SceneName = "Final";
    private const string GroupName = "Final Event Labels";
    private const int LensEvent = 5;
    private const int PuddleEvent = 6;
    private static readonly string[] EventNames = { "경보", "장비 파괴", "교전의 흔적", "돌파", "작전 완료", "조명 파괴", "잔여 물 흔적" };
    private static readonly string[] DefaultLabels =
    {
        "경보: 경보 구역 연출",
        "장비 파괴: 파이프 크랙과 금속 불꽃",
        "교전의 흔적: 파란 페인트 자국",
        "돌파: 가림벽 이동",
        "작전 완료: 출구 점등과 개방",
        "조명 파괴: 렌즈 피격 후 소등",
        "누수 차단: 바닥에 남은 물 흔적"
    };

    [SerializeField] private string label;
    [SerializeField] private Vector3 offset;
    [SerializeField, Min(1f)] private float maxDistance = 24f;
    [SerializeField, HideInInspector] private int eventIndex = -1;
    [SerializeField, HideInInspector] private Transform puddleAnchor;
    [SerializeField, HideInInspector] private Transform waterRoomCenter;
    [SerializeField, HideInInspector] private Transform runningStream;
    [SerializeField, HideInInspector] private Transform openedDivider;
    private CharacterController player;
    private Canvas roomOverlay;
    private bool drainObserved;
    private float puddleVisibleUntil;

    private static bool visible;
    private static int checkedFrame = -1;
    private static Font koreanFont;
    private static Texture2D[] cachedLabels;
    private static GUIStyle style;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetVisibility()
    {
        visible = true;
        checkedFrame = -1;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterScene()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallLoadedScenes()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
            Install(SceneManager.GetSceneAt(i), false);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Install(scene, false);
    }

#if UNITY_EDITOR
    [MenuItem("Tools/Final/Place Final Labels")]
    private static void PlaceInEditMode()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneName)
        {
            Debug.LogWarning("[FinalLabel] Final 씬을 열고 실행하세요.");
            return;
        }

        var created = Install(scene, true);
        if (created == null)
            return;
        Selection.activeGameObject = created.gameObject;
        EditorSceneManager.MarkSceneDirty(scene);
    }
#endif

    private static Transform Install(Scene scene, bool editMode)
    {
        if (!scene.IsValid() || !scene.isLoaded || scene.name != SceneName)
            return null;

        Transform group = null;
        Transform water = null;
        Transform alarm = null;
        Transform pipe = null;
        Transform row = null;
        Transform hangar = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            switch (root.name)
            {
                case GroupName: group = root.transform; break;
                case "WaterMid": water = root.transform; break;
                case "Zone_Alarm": alarm = root.transform; break;
                case "YellowPipe": pipe = root.transform; break;
                case "TargetRow_4": row = root.transform; break;
                case "Industrial_Zone_Hangar_Wooden": hangar = root.transform; break;
            }
        }

        Transform divider = hangar != null ? hangar.Find("PipeDoor_AfterWater") : null;
        Transform exitWall = hangar != null ? hangar.Find("Hangar_Wooden_Small_Room_Wall_Front (13)") : null;
        Transform puddle = water != null ? water.Find("PlaneWaterMid3") : null;
        Transform stream = water != null ? water.Find("CylinderWater") : null;
        if (pipe == null && puddle == null)
            return null;

        bool createdGroup = group == null;
        if (createdGroup)
        {
            var container = new GameObject(GroupName);
            if (container.scene != scene)
                SceneManager.MoveGameObjectToScene(container, scene);
            group = container.transform;
        }

        bool undoChild = editMode && !createdGroup;
        if (alarm != null)
            AddLabel(group, 0, alarm.position, Vector3.up * 1.95f, 17f, undoChild);
        if (pipe != null)
            AddLabel(group, 1, pipe.position, Vector3.up * 0.48f + Vector3.right * 0.55f, 20f, undoChild);
        if (row != null)
        {
            Transform second = row.Find("Target_02");
            Transform third = row.Find("Target_03");
            Vector3 targetCenter = second != null && third != null
                ? (second.position + third.position) * 0.5f : row.position + Vector3.up * 4.32f;
            AddLabel(group, 2, targetCenter, new Vector3(0f, 1.05f, 0.85f), 32f, undoChild);
        }
        if (divider != null && pipe != null)
        {
            Vector3 inward = Vector3.ProjectOnPlane(pipe.position - divider.position, Vector3.up).normalized;
            AddLabel(group, 3, divider.position, Vector3.up * 2.50f + inward * 0.70f, 19f, undoChild);
        }
        if (exitWall != null && row != null)
        {
            Vector3 inward = exitWall.right;
            if (Vector3.Dot(inward, row.position - exitWall.position) < 0f)
                inward = -inward;
            AddLabel(group, 4, exitWall.position, Vector3.up * 3.20f + inward * 0.65f, 27f, undoChild);
        }

        Transform roomCenter = pipe != null ? pipe : puddle;
        Vector3 lamp02 = roomCenter.position + new Vector3(6.25f, 1.5f, -8.75f);
        if (hangar != null)
            lamp02 = hangar.TransformPoint(new Vector3(-23f, 9.35f, 13.08f))
                + hangar.rotation * Quaternion.Euler(0f, 180f, 0f) * new Vector3(6.1f, 0f, -8.75f);

        var lampLabel = AddLabel(group, LensEvent, lamp02, Vector3.down * 0.48f, 20f, undoChild);
        var floorLabel = AddLabel(group, PuddleEvent, puddle != null ? puddle.position : roomCenter.position,
            Vector3.up * 0.52f, 18f, undoChild);
        BindWaterRoomLabel(lampLabel, roomCenter, puddle, stream, divider, editMode);
        BindWaterRoomLabel(floorLabel, roomCenter, puddle, stream, divider, editMode);
#if UNITY_EDITOR
        if (editMode && createdGroup)
            Undo.RegisterCreatedObjectUndo(group.gameObject, "Place Final Labels");
#endif
        return group;
    }

    private static FinalSceneLabel AddLabel(Transform parent, int index, Vector3 position, Vector3 offset,
        float distance, bool undoChild)
    {
        string name = "Label_" + EventNames[index];
        var existing = parent.Find(name);
        if (existing != null)
            return existing.GetComponent<FinalSceneLabel>();

        var obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.position = position;
        var finalLabel = obj.AddComponent<FinalSceneLabel>();
        finalLabel.eventIndex = index;
        finalLabel.label = DefaultLabels[index];
        finalLabel.offset = offset;
        finalLabel.maxDistance = distance;
#if UNITY_EDITOR
        if (undoChild)
            Undo.RegisterCreatedObjectUndo(obj, "Add Final Label");
#endif
        return finalLabel;
    }

    private static void BindWaterRoomLabel(FinalSceneLabel item, Transform center,
        Transform puddle, Transform stream, Transform divider, bool editMode)
    {
        if (item == null)
            return;
#if UNITY_EDITOR
        if (editMode)
            Undo.RecordObject(item, "Link Water Room Labels");
#endif
        item.waterRoomCenter = center;
        item.puddleAnchor = puddle;
        item.runningStream = stream;
        item.openedDivider = divider;
    }

    private bool IsInsideWaterRoom()
    {
        if (!player)
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (root.name != "Shooter")
                    continue;
                foreach (var controller in root.GetComponentsInChildren<CharacterController>())
                {
                    if (!controller.enabled)
                        continue;
                    player = controller;
                    break;
                }
                if (player)
                    break;
            }
        }

        Camera fallback = player ? null : FindGameCamera();
        if ((!player && !fallback) || waterRoomCenter == null)
            return true;
        Vector3 position = player ? player.transform.position : fallback.transform.position;
        Vector3 relative = position - waterRoomCenter.position;
        return Mathf.Abs(relative.x) <= 9.3f && Mathf.Abs(relative.z) <= 11.0f;
    }

    private bool IsWaterStopped()
    {
        return (puddleAnchor != null && puddleAnchor.gameObject.activeInHierarchy)
            || (openedDivider != null && openedDivider.gameObject.activeInHierarchy)
            || (runningStream != null && !runningStream.gameObject.activeSelf);
    }

    private void UpdateRoomOverlay()
    {
        if (eventIndex != LensEvent && eventIndex != PuddleEvent)
            return;
        if (roomOverlay == null)
            BuildRoomOverlay();

        bool inWaterRoom = IsInsideWaterRoom();
        if (eventIndex == LensEvent)
        {
            roomOverlay.enabled = visible && inWaterRoom;
            return;
        }

        if (!drainObserved && IsWaterStopped())
        {
            drainObserved = true;
            puddleVisibleUntil = Time.unscaledTime + 10f;
        }
        roomOverlay.enabled = visible && drainObserved
            && (inWaterRoom || Time.unscaledTime < puddleVisibleUntil);
    }

    private void BuildRoomOverlay()
    {
        // An overlay Canvas does not require a camera, a projected point or line of sight.
        var overlay = new GameObject("Water Room Label - " + EventNames[eventIndex],
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        if (overlay.scene != gameObject.scene)
            SceneManager.MoveGameObjectToScene(overlay, gameObject.scene);

        roomOverlay = overlay.GetComponent<Canvas>();
        roomOverlay.renderMode = RenderMode.ScreenSpaceOverlay;
        roomOverlay.sortingOrder = 32000;
        roomOverlay.enabled = false;

        var scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var body = new GameObject("Yellow Label", typeof(RectTransform), typeof(RawImage));
        RectTransform rect = body.GetComponent<RectTransform>();
        rect.SetParent(overlay.transform, false);
        rect.anchorMin = Vector2.one;
        rect.anchorMax = Vector2.one;
        rect.pivot = Vector2.one;
        rect.anchoredPosition = new Vector2(-32f, eventIndex == LensEvent ? -42f : -97f);
        var image = body.GetComponent<RawImage>();
        image.raycastTarget = false;

        if (label == DefaultLabels[eventIndex])
        {
            image.texture = GetLabelImage(eventIndex);
            rect.sizeDelta = new Vector2(44f * image.texture.width / image.texture.height, 44f);
        }
        else
        {
            image.texture = Texture2D.whiteTexture;
            image.color = new Color(1f, 0.84f, 0.30f, 0.96f);
            rect.sizeDelta = new Vector2(410f, 44f);
            var custom = new GameObject("Label Text", typeof(RectTransform), typeof(Text));
            var position = custom.GetComponent<RectTransform>();
            position.SetParent(rect, false);
            position.anchorMin = Vector2.zero;
            position.anchorMax = Vector2.one;
            position.offsetMin = new Vector2(10f, 0f);
            position.offsetMax = new Vector2(-10f, 0f);
            var text = custom.GetComponent<Text>();
            text.raycastTarget = false;
            text.text = label;
            text.font = GetKoreanFont();
            text.fontSize = 23;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.16f, 0.12f, 0.05f);
        }

        Debug.Log("[FinalLabel 1.9.10] 물방 UI 연결: " + EventNames[eventIndex], this);
    }

    private void OnDisable()
    {
        if (roomOverlay != null)
            roomOverlay.enabled = false;
    }

    private void OnDestroy()
    {
        if (roomOverlay != null)
            Destroy(roomOverlay.gameObject);
    }

    private Camera FindGameCamera()
    {
        Camera camera = Camera.main;
        if (camera != null && camera.gameObject.scene == gameObject.scene)
            return camera;
        foreach (var candidate in Camera.allCameras)
            if (candidate.cameraType == CameraType.Game && candidate.gameObject.scene == gameObject.scene)
                return candidate;
        return null;
    }

    private void Update()
    {
        if (checkedFrame != Time.frameCount)
        {
            checkedFrame = Time.frameCount;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.lKey.wasPressedThisFrame)
                visible = !visible;
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.L))
                visible = !visible;
#endif
        }
    }

    private void LateUpdate()
    {
        UpdateRoomOverlay();
    }

    private void OnGUI()
    {
        if (eventIndex == LensEvent || eventIndex == PuddleEvent
            || !visible || Event.current.type != EventType.Repaint || string.IsNullOrWhiteSpace(label))
            return;

        Camera camera = FindGameCamera();
        if (camera == null)
            return;

        Vector3 world = transform.position + offset;
        Vector3 fromCamera = world - camera.transform.position;
        Vector3 screen = camera.WorldToScreenPoint(world);
        if (screen.z <= 0f || !camera.pixelRect.Contains(new Vector2(screen.x, screen.y)))
            return;
        float distance = fromCamera.magnitude;
        if (distance > maxDistance || (distance > 1.1f && Physics.Raycast(camera.transform.position,
            fromCamera / distance, distance - 0.65f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)))
            return;

        float scale = Mathf.Clamp(Screen.height / 1080f, 0.55f, 1.5f);
        GUI.depth = -30;
        if (eventIndex >= 0 && eventIndex < DefaultLabels.Length && label == DefaultLabels[eventIndex])
        {
            Texture2D texture = GetLabelImage(eventIndex);
            float height = 39f * scale;
            float width = texture.width * height / texture.height;
            GUI.DrawTexture(LabelRect(screen, width, height), texture);
            return;
        }

        DrawEditableText(screen, scale);
    }

    private static Rect LabelRect(Vector3 screen, float width, float height)
    {
        float left = Mathf.Clamp(screen.x - width / 2f, 4f, Mathf.Max(4f, Screen.width - width - 4f));
        float top = Mathf.Clamp(Screen.height - screen.y - height - 8f, 4f, Mathf.Max(4f, Screen.height - height - 4f));
        return new Rect(left, top, width, height);
    }

    private void DrawEditableText(Vector3 screen, float scale)
    {
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label)
            {
                font = GetKoreanFont(),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            style.normal.textColor = new Color(0.16f, 0.12f, 0.05f);
        }

        style.fontSize = Mathf.Max(13, Mathf.RoundToInt(22f * scale));
        var content = new GUIContent(label);
        float height = 39f * scale;
        float width = Mathf.Clamp(style.CalcSize(content).x + 20f * scale, 80f, Screen.width - 8f);
        Rect rect = LabelRect(screen, width, height);
        Color previous = GUI.color;
        GUI.color = new Color(1f, 0.84f, 0.30f, 0.96f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
        GUI.Label(rect, content, style);
    }

    private static Font GetKoreanFont()
    {
        if (koreanFont == null)
        {
            string[] candidates = { "Malgun Gothic", "맑은 고딕", "Noto Sans CJK KR", "Apple SD Gothic Neo", "NanumGothic" };
            koreanFont = Font.CreateDynamicFontFromOSFont(candidates, 24);
        }
        return koreanFont;
    }

    private static Texture2D GetLabelImage(int index)
    {
        if (cachedLabels == null)
            cachedLabels = new Texture2D[DefaultLabels.Length];
        if (cachedLabels[index] == null)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.name = "FinalLabel " + EventNames[index];
            texture.LoadImage(Convert.FromBase64String(LabelImages[index]), true);
            cachedLabels[index] = texture;
        }
        return cachedLabels[index];
    }

    private static readonly string[] LabelImages =
    {
        "iVBORw0KGgoAAAANSUhEUgAAAaAAAABOCAYAAABmD8IfAAAVJUlEQVR42u2deXhU1fnHzzn33plJZskkmSSELGQlCQmJhLC4ILYo" +
        "xaW1ShUtULVYqVRRFIvWFapURMVi1Vpr3R+pVbQ/1IrggoIsgQiBEEgCIQESsieTmSQz995zfn/EJTNzMzNZZuYmvJ/n8Xl8LnMn" +
        "c8977vm+7znveQ9CAAAAABACsD8fyk81MGgqAAAAwF9Kq20+9QWD8AAAAAChECIC4gMAAAAECm9agv398IFPLumBpgQAAAB8UTBn" +
        "i86faMinAIHwAAAAAMMhRF4FqK/4gPAAAAAAwy1EfUWI9Bf5AAAAAMBw01drFJMQIPoBAAAAhov+NIVA9AMAAACEIgoiEP0AAAAA" +
        "oYiCCDQLAAAAEApAgAAAAAAQIAAAAAAECAAAAABAgAAAAAAQIAAAAAAAAQIAAABGLvxofrhNn9Vz7tdmz4iTtRrQXbARAIw8Xn+/" +
        "ll/z94pBj9sPLc0W512eKIMABYF7nygT3K+dWxhNtRoNVH4AGwFDwN4to9IjHaS51YGtNglFmgQUE61l2WlGZjTwA7ZdbV0XvvSm" +
        "b7Tu18s2XxyUjfHHau14Z0kraWjuwW0dItbpOJQ0JowV5plp3ngTxXhkPQ9EQF545pUq/liNfUguLiGYnVsYRa+7YvjV/Ks9zeSJ" +
        "FytcBsaMFAN95sF8cajfvWr9EWHPgVaXZ196Y4Y0e0asrKaOATYKro0amh34p/O/1gbTxpNyzfTNp4ucA7ln9/5W8s93avjiA21E" +
        "lKjHvws8QecVRtF5VyRKM6dZqNoHwK07GrlnXzvGV9XY+5WY1MRwdtsN6dKcC+NkBIx8Adp7sJ18W9Y+5DmW7XtbuEAMbrYuGVef" +
        "6nLpkOFhPB6O7z7T1OPx3VabqLqOATZSv42Gyrdl7aTHQZFO69vMVpuI//TkYeGLnU1ePyxKFG3b00y27WnWzJxmoQ8vzRHjLFrV" +
        "RbP2bhktX31Q89WeZp8PX32qC9/92EHhk20NZNWyHMlkEEL2PLmZJnrj3HHSYO/PTjOqyhYjegouIU4H0zRgI2CQaATil/jUN/bg" +
        "RfeWaGpOdw1I4LftbiYL79qreWVtoTMhLkw1/aDdKuKb7ysRyqs6B+RgbdneyNU19OCXHy8UBzPNOBxMzjPTyXlmOlr64IgWoKw0" +
        "A4VhBGwEDI7ICN+evFOk6I4/lwr9iY9OyyGzSWDtVhH3ODwD3dMN3XjBsr2avPEmr3+ruyc4s1uMIbRizaF+xSfOomWWKC1rbnXg" +
        "hmaHxzOXVVrJgruKNdnpRq/9uqtbHnQ03tYh4hffrg762HznTRmiPw7JiBegC6dE0+Sx/ntEsszQh5+f8ciWykwxsGtv26Mpq7RC" +
        "yhTYaERjNgls/cMFAZvn27G3hfz7o1Mu9ok2+070eGnDCb6swtN2086JoktvSJfyc0yUYIwoY2jfwXby7GvH+H2HXKduG1sc+POd" +
        "TVgN7bxh00lu+94Wj+cpyImg992aJU3MMv0gLAePWsnjfz/K7z/c4fL5qho7rqqxc4H6jZ12Eb3xfi0X7Lb5w4I0SaclQY3sQiJA" +
        "t1yfOqA5zOLSNqI0uE3Jj6RbdzTBwAY2GvFoNQTNOi8mYGHAyXrPCMYS5T3noaNTxK9vrPUYIy77yRh5zYpckfRJDSMYoyn5kfSV" +
        "tZOd9z1RJnz0xRlObW3sFCl66d8nPJ7n/KJo+tzKAqfAu3bTiVkm+traIucdfy7VfLkL+vCoEaCB8oWC8aMjNaxgQkTQpnfs3RLe" +
        "+W3rkDthm3XwTm7uz7bqlK6rIbUTbKRu2hWeKSbKewS0+atGYuty9UMskRr2yB05LuLTF45gtGpZjvhtWTupa+zBamqDz3c2ce7T" +
        "akY9jx6/J1d0F58fBkgeo9XLJ4iXL/pG09Yh4pFqf4wRwggjTPr8P0Y//IcQRgijoK9rqV6AnCJFHyl41rPOi6EEB68/nDjVhW++" +
        "t0QDPgvYaCSiNHiOifGeIPJVcbOHTa/62VhZH+Y9uNFpOTT/l0ny2n9UuowvGoGgm+elSP1FW2/992RAo6btxZ5Tb1deEi9H+ZiK" +
        "jDAK7FeXJsgvbXCNniKMArtounKqub1LRlt3NA7qeZLHhjN/nMq6xh78m7v3auq9CP34VAN7/ckiZ6iSJka8AH3waT3X3Ob0aOCf" +
        "/zReRgihJ+7NE3scygt+85cVa3ocsAYONgLqGro92t9XZlrlCZvHPVMLovwy1gVFFg8BcooU/ebqZMmo9xx2auu6Ai5ApUc6iNLv" +
        "9OfemVMt9KUNJ1yuEYLQ6uW5iuFybV0XHqwA+UKmDH342RluzYsVfEen96isotqGr7ltt2bVsgni1IJI1b1oqhagrm4Z/WODZzZI" +
        "0cRIWvhdKmJKYjhDSDl0xBjDyAM2AhBCpxs8veSEMd4joBYFpyI+xr89Pf2l37d1OLFRHxpvvLnNc8/td33TJ+nj9EwpqnSKFGmE" +
        "4CwPHau14y3bG7n3P63jTtV3K744cRYtc59mPFnfjW/64z7N5DwznTsnQZ45zULNJkEVEZGqBWjtSxWCUni5+NepEgwpYCPAPxjr" +
        "3cvjOfjqma/7Bgvt514aQh/c3i15tEGYzr8gRR+mLJpd3TLWCMObOSZKFNU39m6GPl5rJ4eOWvH+8g5ypsn7mtr8K5Pke27JFB9e" +
        "Vy78d6tnjcV9h9rJvkPthGCMcjKMdGKWiWWnG+m4hHCWFB/GYqK0jOeD6xCqVoA+/bqRe+ej0x6NOH1SFD2vMCro3Tg300Tf+dtU" +
        "51C/Z8mD+zXb/Nh9PRIAG40M6hq7sVOkbgMqhyyR3tc+oiIEVtfoOnVa3+TAqUl6nwNuf4NltDl0S3Qmg8Ba212juk6biCyRvn9T" +
        "h015qis8jBs28enqltH8ZcXayhM2PBDxH59qYPfcMl78/p1bfU+uOL0wiq57uYpvbPHcy0QZQ2WVVlJWaUUIIZf3d2pBJH15TaEz" +
        "WGu3qhSg4tI2smLNIY8ilUYDz/rOuUoSQzI9ezbaq6mQIdho5FBZ7bmWMy4h3KeDkJIYztwz2fYcaCX+OBc79rUohhY/6afeHQtC" +
        "F4mzaD0E6MhxG0lN0vtcBzpS1Yk9oyIO7SxRzrpsanUMeAQPD+PQn5ZkiYtWlGhkHw1CMEZTz4mkv/5FkvyTcy2yu2D8Yla8PPuC" +
        "WPm/W+u5DZtO8RUKfUApGnxoaf8ZjmeFAH21p5ksX31Q4+6xIYTQQ7fnSH3rSt3/VJmgtPcEABsBP1JRbSNK4uLrvvOLouk3bgPs" +
        "xs113O+uS5W8ZcKJEkVKkTFCwat4oMTkPDMrr+p0ubZleyO5dKbvIqObv/ZMKLB3y2jJQ/uHNaSbkh9J77gpXXr65SpeSSCm5EfS" +
        "C4qi5UsuiKWx0d7X43RaDs27PFGed3mifLzWjrfsaOR2lrSS/Yc7FAvJPnh7tpjq55rYqBMgxhB69b0a/ul/VvFUQf0XXTtOuuwi" +
        "qEYLNgIGHAEpZLNlpBh8DjQ/mxEnr/tXFS9JP360pc2JH/lrueC+EbUvjz13VKg+aVdddsmFUyzymx+4Ztpt3dHIVZ6wSZle2qO2" +
        "rgsrnVsVKH57TYpUUW3D9Y09OH2cnmWnG+nErAiWlWqgHDe4Zk1L1rPFyanS4utTkVOkqLyqkxyqsOKKahupqrHhrFQju/Li+KC/" +
        "u6oQoIpqG165vlxwL3nxPQuvSpbvWpQJi9pgI2AQlB71LKUzPsV3jb74WB275tIE+e1NriV8Pv7iDNfS5sR3LcqQ8sb/WLrmeK0d" +
        "/+WFo8I3Ja2qXD87b3I0zRinZ32PXpBlhu75yyHNq2snO5Uyw6w2ES979KDgcAZvSRNjhNasyAvYbmiNQFBBTgQtyIlACKGQOowh" +
        "FaATp7rwq+/V8Bs313GyrOyAzL8ySb739+NFGEbARsDAaW13YqWU3QmZJr+mWpbemC5t39tCTrp9x+79rWTe7Xs0ZpPAos0a1GmX" +
        "kNKCN0K9G14fu3uC6C1duaHFgZevPigEemC//YZ06Y5VpYJ7hHj1rbs0SxakSRdNj6FRZoG1tYt4255m8twbx3mlhApfqdeM9U5F" +
        "+gNlDD3yTLmgtr6z/HeZAT96IugCJEoU7SxpJf/5+DT/5a5mQvtZbNNpOfTQ0mzRW1i4/HeZ0u+9pPtecfPOYTvgy+GUsdJUxkCx" +
        "d6t/hgpsFHgbyTJDw1E2yBeHFKKf8DAOVZ6wKbbV5Dwz7ZuabDII7NlHCpy/XVGicV/AR6j3aIN2L6WLTAaB/WP1JGd6svfMudq6" +
        "rqBM2V18fqx87eUJxH2NqqHZgR9+plxAqNznd/zq0gR55Z05oq/nUToRVVGsKELvfVKnunXSPyxMl0yGURIByTJDq549Imz+uoF0" +
        "2iSvnS01Sc+eeTDfmTHOe6eNidKymKjgHCJZVWPHv1y8S4tGMWCj4NHVLePF93+rCdHfRv397Q//ea7DPc06M8XA3n1umnPZo6XC" +
        "gfIOv0WzMM9MH71rgjguIVxVaZD33ZoltraLgyqVc+FUC33o9myI9oeJoM3VchxG2elG6m1g02oI+sPCNGnjC9McvgY2AGwEBI84" +
        "i5a9tW6Kc90D+WJBToTXGn/Z6Ua6atkE8fUni5xqEx+EeqfP1j04UVx0bYrk76I+RzBasiBN+tvKAudgEwGAEEZACCF0/c8T5cpq" +
        "m8e5JBqBoLlzxsq3XJ8q+UotDAbBrg6jpnI0YCP12yiUbT57Rqw8e0as3G4V8YEjHbi51YmtNhHrNISNidGxCZkmpsYjuD08b4zR" +
        "XYsypKtmx8svvn2C/3JXE9dplxQdrpnTLPLN81Lk3ExTQDIROA4PaY/fZ980cUtXHvBYQ/rgxemOTD+yHc8aAUIIoT8tyRKPn7Tj" +
        "4tI2kjgmjF09Z6x8zWUJclSERjUNNSbIL1BSfJiqOgnYSP02CjVmk8BmTrWM+DZJTdKzx/+YK4oSFQ9XdpLGFgdu6xCRTkdQYlwY" +
        "y8kwUn/L9QAjQIB4HqN1D+SLx0/acWGumQ7WsWTMtxes5IkRPyYdJ+Wa6Zdvz3DY7L6zihuaHXiRwhEAL62e5IyP1fl8QQ16HsVE" +
        "qctjBBsF3kZGA8+G4vVu+qyeu/eJMhevNyvNyDa+MM0xMqMrjDgSuihT4HtTk0ESRrkAIdR7Fv3kCLPPF9rWJaGdJa3cwaNWXFVj" +
        "IzWnu7C1U0L2bgk7nBTptBzSh3Ms0iSg1CQ9TR+nZ5MmmOmU/Eiq1RD0+VszBv0y+rt4rtEoj5aJ8WEseWz4iPUQwUZAsCPM0v/N" +
        "6oGW6OWDT+u4+586PKTUbH8Tcswmgb26drIzFNN1qivFwxhC23Y3kTc/OMkXH2wjfXdhu9PjkFGPQ8YtbU5UVWPntmzvva7TcuiC" +
        "omj5hquT5e+PBBgNqOVEVLDR2UnJoXay8O69QcncwxihC6dY6PN/PscJLR9Y2q0iPnjUSjJTDGdnJYTvKa/qJPetLROGupejx9F7" +
        "GuHWHY3clPxI+tjyCaKvw7cAsBGgLkf0q+LAVyTff7iDvL3ppFtF6Cg6d87Ys6qkFA1RwWDVCNDGzXXcqvVHBH93D/tLcWkbmXvr" +
        "bu3TD+Q7Q3FEwGgCbAQEW4QCzcn6LuxeLFer6c34DOWzZ6UZ2eLrh/9MLadI0Svv1qhm3FfFD9m6o5F7eF25oLTj3mQQ2OwZsXTy" +
        "RDNNT9Kz+DgdC9fxTBAwcjop6rRLuK6xBx851ol3728lX+5q5tyrNHfaJXTnqgOa158qcmanG2GAAxsBgKrJyTDSnIzhfw86bRIG" +
        "AepDW4eIH3jqsMfAxvMY3To/Tbpx7jhJp1WOxMN0HArTcSw2WsvOyYlA112RKLdbRWndv6r4d//nWmrD3i2j+9aWCRtfmO6ALR1g" +
        "I2DgjE8z0DeeKgrImkxHp4hue+SAZrS0lVEvoIVXJUNleLUL0P9trVfcAPb0/fnirPNiBmxAs0lgK+/MEcN0HHrj/VqXAa6i2oaL" +
        "S9vI1IJI8LDBRsAAMYTzKFAJI81tzlHlckRGCGwoBXorqm34huX7NNZ+TmIFARomSsraPRp4Sn4kHczA1pdb56dK7oPbd3/PZXDr" +
        "tEl4+twvh71+mL+FCPtDqSZXqE5EBRv5byMAGA7Kj3WS0S4+CAWxFpyX0FvpuOAhv9QRRoEpndrYYYU6gmAjAFA3LMhZaZbI0FQ5" +
        "CXkEZDLwHg9+5FjnkJX/eK0dK5XVjzAK0LvBRgAwInn8j7li5DCXxDLqeZSfHZoqECEXoIKcCPbZN00u1w5VWMl/Pj7NXXNZwqCm" +
        "eHocMnrkr8oHPBVMgHIbYCMAGJlMLYiiI6HY64gRoCt+Gi8//+ZxvsfhOuasXF8uHD3eSZYsSJOizP4r/u79reQvL1QobpRMT9az" +
        "aee4Lm6H6Ti27oF81c35xFp0qulkYCP12wgYPk439OBPv24MSAVSnZawC6dawMFSiwDFWbRsxeIsceV6V2+YMYTe3nSKe++TOm7m" +
        "NIt8/uRompVmYIljwpg+vHePSU8PRW1WJ6453Y0PlLeTrTuayJFjnYrrWvowDq1ZkSe6n2PC8xjNnhEL6ZJgIwBACCG069tWsitA" +
        "p9XGWbRsKPUP//WfE7w+jA+I43PJBbEB2XukagFCCKFrL0+Qm9sc+Pk3j/Pu+xydIkVbtjdyW7YP3iMxhPNo/cP5zmA37mgCbAQA" +
        "oefND04G7GyI5LFhYk6GMajPQ9TSsEsWpEkvPjrJOdzzmwU5EfTd56c5pp0DJV7ARgDgiloPGsTk7NiJrapipOcXRdPNr53v2PTZ" +
        "GW7Dh6e4w5VWMph6UFoNQecWRtOFv0ySpk+CQQ1sBKgdjmCUmhj8ozHSkvVMH8YhpWzMUJKVamBGPY867dKotjtGCKH81B/PgTjw" +
        "ySWqOZOjpc2Jd5S0kIrjNnzidBc5faYb27tk1NUjIVFkWKclLDyMRxFGniWPDWcpieEsPzuCFk2MpP2VhgHARgAAhIaCOVt+OFKm" +
        "tNqGeTX/2OhIDfvFrHgZzQLDgY0AABhtgAsKAAAAgAABAAAAIEAAAAAAAAIEAAAAgAABAAAAAAgQAAAAAAIEAAAAAEMToL4bhQAA" +
        "AABgOFDSFoJQ745UaB4AAAAgGHyvOcRfpQIAAACA4Yp+XAQIoiAAAAAgWNEPQt8VI+1L38KkCKmrOCkAAAAwciMf90DHpwCBEAEA" +
        "AABDER6/BciXEAEAAADAQOhviYcM9AYAAAAAGKr4eI2AIBoCAAAAAiE8AAAAABBS/h/uiV5yNXAdcwAAAABJRU5ErkJggg==",
        "iVBORw0KGgoAAAANSUhEUgAAAqYAAABOCAYAAADy89RZAAAiw0lEQVR42u2dd3RU1dr/9z5lSmaSTHrvMRAIBCEEQVAQC+JVLuq1" +
        "cF97w94VK1b0imLBggpXkOtFUVR8FVFEBQXphEgIEEIKqaRnMplyyv79EXl/yTlnkkmmnZk8n7VYwKypu373s5+CEAAAAAAAAACo" +
        "AOzKk8ZmGAk0FQAAAAAAADBUiiu6BtSdGAQpAAAAAAAAoAaBSoEoBQAAAAAAAHxFfxoTu/rkAxvPs0FTAgAAAAAAAIMlf9YmndLj" +
        "UuvpgMIUBCkAAAAAAADgDYHarzDtLUpBkAIAAAAAAADeFqi9xSmlJEoBAAAAAAAAwBf01qCKwU9gLQUAAAAAAAC8hTOtSUmVKgAA" +
        "AAAAAAD4klNalHJVwQIAAAAAAACAp1DSnBQ0CwAAAAAAAKAGQJgCAAAAAAAAIEwBAAAAAAAAAIQpAAAAAAAAAMIUAAAAAAAAAECY" +
        "AgAAAAAAACBMAQAAAAAAAMAZDDSB7+F4Ee0sapMdCqYWRImB9lt+39Mi+x1njIsUGQar+jsWjIkQddrhcy4L1H6aNC5CZBk4Pw9H" +
        "zBYeIYL6DNBQI+PXYjA//naSlj4288wYgaYwdFh/fdnF430l7bJGGpkVSuKitaop8CMIBPFC36/DMBh5on8FkSCel7w3jRFNw9gZ" +
        "NsK0/qQNz52/Qyt9fMeX0/1eQKDDzOPbntivkT5e8sO5AVfcQOl3/L72bHtEOEvU/B1//PhMe1KcfthUPAvUftry6Vn26AgNVKYL" +
        "MtZvqqc5vu85/PILk4Te/58x7zed1Saoao28/4ViVvrY7q9nCCF62iufV3K006ensuhIrVeE4vETFnzH00Wy+f3yI6O5i2cmCGoZ" +
        "l4s/LGNXf1XdpzPvvi6Lnz8vg3f3vT/6vIp5/d/H+miuy2YlCs/dP4ob6LXl1RZsswkuK1iaxigrzSCyDIWOVnRhjhMHrX4jTRqS" +
        "EKvzy9rrF2F6oLTDo5MtPzdcZmkUCek5cQ+S3cVyS+bEsRHiUF43Ps8kwkkaCEYqTljwd7800tv2tlANTTbc3snhiHCWJMTqyLSJ" +
        "0eJFM+KFlATvC3+bXUB7/mz3uUl1Qp5J1OvoYdfvL713hBUGea9DYYQK8yPEc8+M/T8B8vzbh1mp6JQK0+GOIBB0xd27NL78TJrC" +
        "aP2Hk+0ZySEenbtSK2Tv3wgMzMMvHdQcOW4elJg4f1qs8PqTY7k7ny7S1J20DVqIUBijtW8XOnKzQ31+k8v4Y7LNu2+3RyebJ0/R" +
        "1z+8d0iWTKXX7f56hs1bJ+mBGHvhZp0gemfSe6q9X152VHY6dQe9jkZvPjXWcWYAuUQEQj/1xmIV0JLlZexn39XQRPK1G5vtuLHZ" +
        "josOdVDvfHyc+Z+5Kfy912fxOq335sDJFrvi7YO3+Xb5ZHtGisFru+ru4jbK7vDNMGZojMaMDBcNLqxVa76poYcyXtdtrKP3fhPr" +
        "NeH59OuH2HUb6zw20CJNGrL6tQJHuocFmurFsEhQa7sDe1qYNjQpC6OmVgdYbrxEazvnVtuKhKCGJhvKzQ71+XcHH1MgaLDaBLSv" +
        "pJ06MwB9dQOB5jYHvu6hPZrKmu4BFzyREPTxl9XMjv2t9EevTHCYwlgwjQyCxxeXsEOxcgyVmVNihLcW5nPeen+bPbCMoa3tDlxa" +
        "bqbSk0OGnRU3yuR515lte1sUbzW272uhbrkqXdXtsbOolRIE4rZW2lfi25udpDj3r+H9dSsEwhQIKlgWAmW8QXsnh294ZK9LorQ3" +
        "Ryu68M2P7WNXLp7gMIbAcqPmQwe0Ql80w3Qt8bSPaW2jFW/c0qiocHYdaKP+PNJJjRkRplpjwq4DbdSuA20BNxgSPRBDYfDTmg07" +
        "BRBU6LU0NIIXWPhGKXO82oKVNu9pE6OE+Bgdqqm34t/3tlBSv7HSY2Zq0TtH2EUPj+agJQNbhF06K1EQB7jKd3AE/e/mejrw1xLK" +
        "r1Z+msZox7rpdm+9f32TDUkDhCPCWeJJK5ndIaKHFh1k+3NLeeyVg+wnb0x0hIfCrYozPn+n0I76aZ05t/6hrZAYDbLTe1yNNq46" +
        "s9/XnqJw7i86m71vPxkNzPAIfqJp3K/v29X37tYUH+4bHHXe1FjhjafGwqY2CF56ZDR3agPZXdxGSf2vJo6NEC+blSi7pnpzZTlT" +
        "L7lCvPOaTN4bgSxXXpTETy2IGvJV2eOvlrAtEkuPTkcR6CfPWwx+2iZPkzMyK1Rc+kw+l9grcvN4tQXf/nSRpqbe2ue7rf+pnp43" +
        "J0XIy/GsZSQ1MYRI1xOlNWTxY2O42dPjBhxrX3xfSy98o7RP5PX0M2LEd57NdwTzeqHVuCZMn7k3d8B1uK2Dw74WptdemsafPy1u" +
        "SGuJKBJ0+1PyiHGtCg653kyPVdtIKKX55Kn353gRPba4hJXORSkVNd349qeK2BUvj3cMx4BCl3RTP0HUNruIquussieMHdkTFO5K" +
        "ALYgEiQVpQghFBnO+uX3qs5iquRYT+AcNWgumhEv9LZgSAVPSoKeKKXpWLG2SjYmpk2MFr1x1ZKRYiDuBJAoTTdPBdqMvuAnndLj" +
        "ng4oCoR++vfnlbLPijRpyPKXxnPSdFOZqQay4uXxjr/ftkMrjbpe+UUV/erjY7x+Zae0DhMXFxFRVNoUkM9XoE2rp3rNUrZkRRkj" +
        "HT+Bbq3KTjOQ7LShrSXdVmU9G+x5jhuabMhbwrS13YHvea6Y3a/gVzkuN1wskmTmOVDaQc27b7f29SfHqi7gzFPpopZ/VilLF+UJ" +
        "Sso6Kaluio7QkMRBpHpSmgM0hVGY0T/rgupmXlu73Nepw8x5zP/pj/2tlPSP0kkhmKAo5LLYJwF0CrBz8n4L5Kt8NfZTWweHt+1p" +
        "lX2ze67L4p3lQE2O15ObrkiTLeSbtzfRzkSAJ8EKytTV5iIKGpQKspRvdoc8p2GkSYOGKzaHcn5IvZYOapNIdZ1VNq/Tkty7cSEE" +
        "oa9/rKPn3LpDoyRKzzg9Uvx4SYHj/GnyDA1HK7rwFXft1K79rpYWwRrlMlt2NsvauTA/YlCiptsqnwPRkRqC/bT0qcpi6uBERSf8" +
        "2garx5rn5gX7ZCvw9x9NsXvyCkNtYMUNWBkl9zGs0n3ZobDBhvm5Mkyw9dO2vS2UdJMwhjBooKTYV8xOFt77pILp7W/q4ES0o6iV" +
        "OmdyjFdPgko6UnTLYhp0wlT2mBoKLVxxV9+cnXYfGQycfU6oMbhDMKrr5fvqaenGIY0DQhDauquZen9NBeMsT/npo03iWwvzHTSF" +
        "0cuP5HHd1gNYWu3NYhXQs2+Vsp9+W8M8eFM2BxlWBubn7XI3q+lnxIg1DVZ8+R07ZUWGvlp2hl2aOL+5zS4bC/7URKqaeXsPtlMO" +
        "BStY3Ukbrq7rxsEsHr0qeLCSBUm5KYkYGE1MSI/QkRIeykI/eZCiQ3Krx1mFUcJA15xRERoyIc8kSqNZD5R2eF+YumExVXoiFWQl" +
        "A5WEWGyUa5HYiz8oY4qPdFD9tedQk6aXlHX65QbPWSqrYA/GOVbZJRvYORnGQc3NljYH/n5LI/X5hhrmWJXF6UQ5b2qssOih0dyp" +
        "vN5aDYXefjbf8eI7R9jPN9TKhNWR42Z86xP7NTkZRnLtpan8+dPiBIOfcoIvXVXOLF1VrspTSlFpByUNeqIpjKYWRIkdZk6xyJDS" +
        "Ib1eITVdWhIIU4QQQht+aXA68r76sZ6+9/os3h/f6+sf6wLbI3sQpjhFS5wKf5LZwmGlzTE8kPNlqrCfjlbIN69xo0wubV7jFYRp" +
        "WUWX18WHkuXYVSGv9LRgK97W1c3LflF8zMD+aDxP0Mp1VUFnRuzskreHTksFfbqocomQ1OtolJLQvxghBKGyyi78x75W+vc9zdTO" +
        "ojaqv4ILOi2N7r0hi792bqps72YZCj1zby5XmB8pLnr3MNPWIXfZO1rRhZ987RD7/NLD7NSCKOHsSTHihDyTONwKHzhj3fdyUT9p" +
        "XIQYHsqSwbhAKh0qQJiinlxn3/QTyfnf9SeYa/6eIkSafF83+4nXDrGBPHgxdm0DRqgnQjUQlGmHmQ86K4ca+6lGwY0mJ8O1674R" +
        "GaGy5yldH3oaRYupi69VOuwE21X+yRZ5XFW8C7krBTE4tYCSVSnYraXNbQ7c2tHXbW5EhlEcyB3ocLmZ+p8H9mhcKZgwc0qM8Oj8" +
        "HD5pgHyas6fHCVPGR4pvrjzGrNtYRytZ3O0OEW3e3kRv3t5E67QU+s+SiV4plUn5ONCRduM2xtzF4627mqlQQ18Zd/G5CYN25D9R" +
        "b8XS98lKM/jNjUIVwlQkBC18vZTledLfKR89+koJ+8GLpzvc8aXzRplGtUMN5orYA9Ny6hVbZH4t18xNFRbMz/FYyi+l0yDLUMhT" +
        "1z3+GCdq7KcWhWBEV6xrCClXHmlpc/igHZWEvMtrEXZF6AYyTa1yf7KEWJ1XN2RXxszo0/pmlCg9ZqZ8EQTTqbCWBLJLkCsUH+6Q" +
        "/eZRp4UN2Ni52aHikifHOO5eeECjdFChMEZnTYoWb7s6nT+VrgihHneJD9bIs3vMm5MiREdoiCmMJQvvyeVuuDyN/2BNJfPdLw20" +
        "kqsWhTF6ZcEYzlv122ecESOWHDWLSp/taTQshWadFTfkaNBQI0O2fHqWR7J3vPjgKO7FB0epJiWnKoTpO6uPM3/s7xv5yzIUEkXS" +
        "55S+fW8L9dSSQ+xzD+RyFIZCJa6ieLU5CEsc9nFblyn4PqUnhxCWoXpvJrLXebpiyXDvJ4tVQEqHRVfLi0ZFyG83TrlgeHNIKUfl" +
        "uzY0iOhZq4baIERe5SkmUkvcSbO2dmmhY6D+SIkfONp77dt936dgzi86acoxb9DRJbeYRkdogtpiWnRIHqCU52KqubMLo8Wn7xnJ" +
        "9c73mxyvJ7NnxAuXXZAoJCvkUrbaRPz+mgqZ3jh/WqzYu61TE0PICw+O4h64KZv/8oc6+n8319O9r5kX3J7DzZwS47VBMXFshLjq" +
        "1QmqyFlc2+je7VJjs13x9Y1N9iG/b3yMjvjiBsnvwvT9NRXMsk/kA/bqi5N5lsWyfI1f/VhHt3Y48AsPjuIiwzXgZ+LKRq20QTnb" +
        "uFx8vTf5+207ZJY8aeaEVgV/JFctedBPrqGU9QAh1/M7ajW0ojDieNGr/nsYuS7w5e2qlC7Kt+PAYhVQS5vrmwchPS4fRCSIFwji" +
        "OBE7OBFZbQLqtPC408yj1nYHrm+y4bpGK5ZelaYmupciaHSOOstJWm0COvea32VrybbPz+5jZWrvlN8KxET6/pArCASNnb1Z56/2" +
        "enxxCfv44hKZqfjnT6bZpYf+yy9MEv4aY3jK+CjR0xbMSJOG3HxlOn/zlen8sSoL3rqrmUYIoX/OSRHQMEAQCDr/2m1ab7z3NQ/u" +
        "GXJuOKWxEFTC1GYX0aJ3D7PShOKnTk13XZfF6zQUKqu0UFt39c3TtWVnMzXn1h2aB27K5i+ZmSB426LhyrWus4Ts6lA8ChYkJ/5i" +
        "YoD4kSmdBuNjAttiqrZ+cmZldHW+MQwmyt/du99b6erdnXRRvr6d2fRbI+1Lv/ZgzXZCCELtnQMHgDQoWJBiolxfSyb+/RfZ2v/o" +
        "/BzFgJ9gYt4lvhGJfxVP8HhbCiJBM+b9plVbu657d5JjuBvd/CJM9x5sp557q5RVigQLD2XJ0mfyHad8BZcuzHc8+1Yp++UPfQVs" +
        "a7sDP/naIfaDNZXMNXNT+NnT40VTGNTaVd6olRdtZ4u5C3qpX66+OFnQavompy4YY/KoHDnZYvO5n9xw6yeGUX5Dh0N0qcKWza6c" +
        "uFyj8a7QG4xLhCvPCzYfUylZaYZhvW7WN8nXktgoLewlwQ7pSXeltq8lQuZW3wrTI8fNeNl/K5gffzupuKvFRGrJe8+P43qXlmMY" +
        "jJ5/YBSXkWIgb/z7GCN1uK6u68YvvnOEfWtVOVn//mRHoPsZemWjVp6TTiaF+8135zXOqwJ5isZmhcjiYXSV74t+0uuUK990WwWs" +
        "c6EqjqVbblDRaWmPWSBFQlBpmZly5XPrGq245OjAeTIbFERKe6cDKb0297RQMRh83UdkuncNK03z4+BE1NXNI7OFxxYLj9o6OVzb" +
        "aMW1DVZcWdON33vhdIeafn/DSUVhChuHBCXff1cxK6TkQqgnGpymhz6JMlMMhKYh3gSE6RAQBILufb5Y88sfTU43hgl5JvGVBXmc" +
        "M3Fx4z/S+En5EeJji0vY8mqLLKHsyw+P5kCUOhE8g4j2dlJRSHXt2tSiEFkc6MJUZf10KsuBRVJGtLHZjl1J26ZkiYr04IHFZhPR" +
        "FXfvcslfasXaKmbF2qohfc6GXxvpDb82yg7Tu7+eYQvRqy/FMU1jZApjSZRJg6JMGpIQqyPZaUaSnWYQX11exkpz047IMLrVJ0rZ" +
        "Hfo9UAhEVUpCyS0oOV7v87WEojB6a2E+p7bxZApjiSAQRd9/d7nv+WK3XFZ85fPojzm8+rUCh9q+V6TJN7fSjK8a+e5rM7lDZZ0a" +
        "6SJA0xjd8c9M/par0/mBor1G54SJX7w7yb7skwpm5boq5lRpvcfvHMFNPyMGDOBOBY/C5uCktZSEEFahVai2Mfiu8tXYT3ExOnJc" +
        "chCsbbTi3OzQAV9bo5CzNND7yBfMnBIrjs4J6zcNDE1hxLIUYhmMWKYnGTzLYsKylNO8q4JAUHVd3z6JNGlIVMTw9Wfr7OJwV7fc" +
        "fTE5Qe/yfnLLVel874whCCGU3ytV0mDmvzcjzt1hqNW81C7+3EkLWNtoxUoBSp4qcT4+zzRsNY3PrvJHZIaSNW8WOm5/qkhz5LgZ" +
        "I4RQwZgIccH8HH4wEX0alkL3XJ/F/2N2kvDhp5VMhIklV/0tWUDAoASPU2tGAEwFBycq1vaNj9FCP3mY9KQQmTAtPtyBzz0zdsDX" +
        "FinUzM5IMYAwHYBQI0NCjUaPv29ZZRclTYw+GGtpMGboq22QH3BNYSyRJhvvj1uvyuDVaDkHgh+REPT2quNu6TiKwuiuazNVFajn" +
        "Ux/TuGgtWb2kwL7o3SPs9EnR4nlTY4csKBNideTpe0ZyMDRd2VB8m7jd25yot8rKkep1NAozsgT6ybOMzgkTf5a44OwsahvQV5MQ" +
        "hHYVtcqeJ02iDviO4sOd8ipemcZBGQViIrVEKUG/FJrCKPwvd4KYSA2JjdaR+BgtSYnXkxA9rZp5Wl3XrYprfAAYCkTsSbnpznvQ" +
        "w12YIoSQQU8jNVUYGB7CVO57SIhy2kuiUPlGbZaS+BgdkSb1ZlmKQD95/jtNyo8Ql0oeO3i0k6o4YcH9WT/3/NlG1SkElRTmR3hM" +
        "mOp1NPr5k2l2f/WXXhdYVrI/j8gt2EplY/tj48op9ubWvyKZcc+YozDu+ZvCiGEw0mpoEqKjA8LCOm6USVz+8vg+a0lkuLoOuGYL" +
        "jzq7OK+3ZngoS4whypKApjH6dvlku9r6z9OFEDb80kC7KvR4J+4N858s0rDMwN0VamTJc/flcpmpcIvkd2E6WI5WdOGSsk7qeLUF" +
        "V9Z0Ux1mDnXbBGSzCVirpUmInkahIQxKTQohmSkGcUSmkeSNCBOT4vSkeMNMG3Sx96K9/WVdNehp1Sb1DrZ+GpsbLkZFaIg0rcq7" +
        "n1QwixfkOT1gvrNafr2UlWog6cmey5mJceBX+/IlBxUyC7ha7ecUOi2NlCr7BCpx0Vqi5jF0vNqC596+Q9tfuW5PoWEptPbtQvtp" +
        "6cruHcPBDafdzCGlNJaDoaq229XX4y27munMVAOPAPUL06MVXfiT9SeY33Y3U87KajnZy+mekwhDpoyPEi+7IFGYMiFKHG7VSzvM" +
        "HO7oVbKzWSFXW7dVQNV13VgUe3w2RZFgju9bAvYUn6w/wei0NGppd6C2dgduaXfg2gYr/vCl8Y5gbUNnBRPccZYPxH6iKYwum5Uk" +
        "fCCxImz4pYE+uzBa/Ns58TJ3nBVrq5jdxfLr/isuSoYF2I9rwrHKvhtumJElmX4SG3vWz7B54jnBzokGK/aFKEWoZ305VmWhTks3" +
        "QsyGj3A3qMzdAC4Qpi6eNBa9e4T9fU+LW0UAzV08/mFrI/3D1kY6M9VAnrxzBDdpXOSQLWyqruqkwKp11QNeR+wsaqUuvGG7S9FC" +
        "n2+oDUjPfqtNQGouZBUo/XTdpanCmm9OMGZLX135+OIStvSYGf9jdpIQH6MjNQ1W/J+vqxml7xEXrSWXX5gEG56f2FnURkmrX40b" +
        "FU7cObRX13Xjw+VdPinYSlEI5eWEif7IVSwSguoabNgvlmIff+Jgbld2F7dRpzLjeJtQA4Pyc8PBP32YoBph+sX3tfRL7x1hbXbP" +
        "jr3j1RZ804J9mhsuT+MfvPk0sNiogJMtdiyNDh6I2kYb5niCbDYBd9sEZLbwyNzF444uDneaedRh5nBbhwO1dnC4td2Bm9vsqK2D" +
        "wy8/Mhr8md3EFMaSx+4YwUnraAsiQSvXVTEr11X1u45gjNAz9+ZyOi0Fjekn/tgvP+yPH+1eOppfdzbT/1p21Gd7SGpiCPn+oyl9" +
        "/BwdnIg6nSRvt9kEp+uPgxNRt1VAXRYemy086ujisLmLR+2dPetHa4cDtbZzuLHZhhua7FgUCSr+HlzDpAdTJT9yb/HKgjzuohnx" +
        "Xj3czrskRfBGqdXf97RQtz2xf8g16n/87SR9uNzs87vfkVmh5PxpsT43KKhCmH71Yx39zJulrNJpLTyUJedMjhEnjDGJmSkGkhSv" +
        "J8YQmmg0FHI4RGTpFnB9kw1XnLDgfSXt1ObtTZTUH44QhP79eRVDURjdf2M2iFM/89jiEnbH/tZBqZSbF+zTQMv5jznnJgj1J214" +
        "6aryQa8ZT909kjurMBqsHf4Upvvk882TgWi+QCkbwK87mun7Xxhckvah1EenVVSWNifDSJZ5oHrW468Ofh32J/U+FMFqY/P2k9S3" +
        "Pzf4/Obyb+fEC8NSmB6vtmAlURpqZMh9N2Tzl81KFKTJi0+h09JIp6VJVISG5OWEoYtnJghP3jkSffdrA/3ah2WM1Gdv+WeVzKT8" +
        "CHHKhCinC7IpjCXtne5HQBr0NNLpAttCpNPSKNTAEKOBQZHhLImO1JLoCA2Ki9aS2Cit3/zTAP/00/x5GbxWQ6E3PypnOH5gTaPX" +
        "0ejxO0Zwl16QCFf4fqTupA2fkBQ7MOhplJcDqbsCEZahPBKwpWXhBkOKSAjaU9xOmS28R0Vw6TEz1E0NJGH68VfVjNS5W6+j0cev" +
        "FjhyhlAqj6YxumRmglAwJkK8+p5dGqk4/eiLKmbKhCinp83P3ip0VNV2Y3dmPUYIpSWHEH/V0Z43J0U4f1psn02HojChKIxoqqeN" +
        "ev6NEU33/E1RGDE0RjSNCcv2VJMBoJ+k3HB5Gn9WYbTw2vIydtveFkopMEPDUmjG5BjhgZuyeU/nhBREgsoqulQ3ODNTDaJmiBs9" +
        "zxO0ZVez16whew+2yRaipHg9+XVn/585+fRIARLHA8OJH7aepB9a9CcLLTHMhemuA/Lo3SsvSuZz3KzfnBirI9dfnia8+mEZ03eR" +
        "bqdEQpAz0ZicoCeBng4lOkJDooO0zCBNY2TQM8QYQiOjgUFGA0PCQ1kUGc6SSJOGRIZrUNRfvz82SkuS4vVkwSslg15ofBHpGKj9" +
        "lJVqIO8+N87R3snhnUWtVEOTHbebORQRzqLEWB054/RIwVk+RHfp7hbwZXfsVJ1bx7fLJ9uHmk7HahPwPc8e8OlmeLSia8DP/Hb5" +
        "ZLG/33Tt3FT+2rmpXnGNclbu0ePrCYWRXkcjo4EhYUYGhYeyxBTG/t86EhetJfExOpIESfdlbFo91Wt5Ta9/eK9GKbOHt2nr8G2i" +
        "GVdtV/96NI/716N5A8ZL1NRb8dX37da0tjucvrNBT6PVSwrsIzJDVTum/S5MWxUGQlaaZ64e05NCZFdV9h6/VDSYknOAZ1kwP4cz" +
        "KwQsnErS3fOn58pKq6FQzx8ahehpotWAJVctmMJYcsFZcXBND/iNCXkm8f0X+/pbYoQQpjBimf9/28DQGDEMJhqWOuUCBusJ4HdS" +
        "Ez2X1/nIcTO+4+kD/YpShBCyWAV004J9mqUL87nT3QyADFphGmZgkbmr76G79JiZQhcgtze80nKzbNVhGIzgesq//JXAGSwQAAC4" +
        "RVSEhkwtiIK1BPAqT9w5gptaEOVREReiZzxSuUoQCFr1ZTXzzupyRimr0bjccLGotG/Vt7YODl//yF7N7f/M5G++Ip1nGHW5wPpd" +
        "mObnhom1jdY+SvGL72vpWWfHCRPyhq7myyq78MdfVcsU6JgR4aKaIiwBAAAAAFAv0RFaj1o3PYHNLqBvfmqgl39WydQ2WhVFzc1X" +
        "pvP335jNL1lxjFmxtrKP3uN5gpauKme++amevvf6LP7cqbGCWrSR34XpVRenCBt+bewjIB2ciG55rCf36HWXpQphRtdrFzs4Ea37" +
        "vpZ+c1U5o3Rd7I0cZQAA+AajgSG/rz1bdTW7w0KZIW9aoUaGBGP1FsA7WKw8/sMDaZ7aOiHFc6AhEoKKSjqoH35rpL/5qYHq7FLO" +
        "IKTT0ujpe0Zyc85NEBBC6IGbsvmUBD156b0jrLQoQlVtN37gxT/ZpDg9c/mFicKss+MEf4twvwvTCXkm8Zar0vkPP+2r5u0OES37" +
        "bwWzcl0VM31SjDBpXKSYk2kkyfF6YgxhiEaDkcNBULeVx3Unbbi8yoL3/NlGbd7eRHWYlTtrzrkJwuzp4BMHAIEKxghFhLNwdQsM" +
        "WyprujHkdfYtb3x0jPnoiyqv+ADef2M27yyncHsnh7ftbaGqarvxwaOd1IHSDjxQOsvC/AjxuftHcSmSIO5/zE4SCsaYxKdeL2X3" +
        "l7TLDja1jVb85spy5s2V5UxaUggZNypczM0KFZPi9aRgjIkMxkAY8MIUIYTuuyGbJwShFWsrGWk+U5tdRBu3NtIbtza6NSgumZkg" +
        "PP/AKDgiAgAAAADgMlW13Rj1xNV5nP6EZqiBIet/qqe3uVCmPSfDSO6+Los7Z3KMUxfIjBQD+c+SAsem30/S7/7nOHO0ogs7+71V" +
        "td30+k31dGF+hDhtYpRP0xWoJjT9/huz+bMKo8WFb5SyFScsHhsA8TE68uhtObw/qhcAAAAAwJDxscsfNcyTFGCsrvgTmsbojSfH" +
        "Oq57aI/m0DF5MDdNYzRtYrQ47+Jk/sxBBGedNzVWOG9qrLDvYDu15tsaetNvJ2mloimnpRvJWwvzHb7Ol62qnEkT8kzi+g/OsP+w" +
        "pZH+alM9vbOolRKEwVuPdVoaFYwxiXMvSBTOOzNWoGkIdgIAAAACi8wUA/FUNcKBCA9lSU66cVhXA8vNCiUGPY0sVvXYsUL0NFr2" +
        "wuncvPt2a2oarDg8lCUFY0zitInR4swpMWKkaeiR/ePzTOL4PJPYOt/B/7C1kdq+r5XeV9KO2zs5HBetJcteGOfwR2pNjBBCY3sl" +
        "sz+w8TzVOOF3WwV05LiZKq+24Mqabnyi3orNFh53W3lkd4hYq6GIXtdTjjEpTk9SEvXktHQjyc8NH3IVFgAAAMC/dHZxePlnfX36" +
        "NCyF7ro2k4fWCX5KyjqpTkkaybSkEJIYqxu2/uVNrXbM8QT5og1aOxyYiD3p2Hzx2/JnbdKd+ndxRRdWtTAFAAAAAAAAghepMAWz" +
        "IgAAAAAAAKAKQJgCAAAAAAAAIEwBAAAAAAAAAIQpAAAAAAAAAMIUAAAAAAAAAECYAgAAAAAAACBMAQAAAAAAAMBlYdo7nxQAAAAA" +
        "AAAAeAMlzUkh1JPQFJoHAAAAAAAA8AentCjlqoIFAAAAAAAAAE/gTGtSUqUKAAAAAAAAAL6itwaVidGxGUbS+/8HNp5ngyYDAAAA" +
        "AAAA3EVqKZUaRgcUpiBQAQAAAAAAAE8KUpeF6UACFQAAAAAAAADcwZkLKTXYFwAAAAAAAACAp0UpQv1YTHsD1lMAAAAAAADAW4IU" +
        "AAAAAAAAAFTF/wNDqWjZw5vxxgAAAABJRU5ErkJggg==",
        "iVBORw0KGgoAAAANSUhEUgAAAkoAAABOCAYAAADfLTmmAAAgcUlEQVR42u2dd3hUVfrHzzm3zKRMJpMMSQgpBAKkQAhNQEFQQUGx" +
        "YlnbqqyiC+pP7FKsrOgCdrCysAsqIliQxUWwgDRpAUJvSUhISEifZNot5/dHjE65k8wk0/N+nscHnpGZuXPuued8z1sRAgAAAAAA" +
        "ABTB7vyjvIxoCkMFAAAAAEA4cbCoqV0dhEEgAQAAAAAAgkkZAiIJAAAAAICuTFuaB7v7jw/8b7wZhhIAAAAAgHBg4ISNaqXXHa1L" +
        "7QolEEgAAAAAAHQVwdSmULIVSSCQAAAAAADoioLJViwRJZEEAAAAAADQVbHVRIrB3GBNAgAAAACgK+FK+xBH5QQAAAAAANDVadVG" +
        "xF1FBQAAAAAAEM4oaSACwwIAAAAAAKAMCCUAAAAAAAAQSgAAAAAAACCUAAAAAAAAQCgBAAAAAACAUAIAAAAAAAChBAAAAAAAEDyw" +
        "MASAI1v31DgJ6OH5Oplj/aerv91UwWzfW9PhL7zuiu7SJUPj5WAfa1GkqOBIvdPvHJank7vyfBuRHyezLIaH0cfsPVRPTGbJ7rVR" +
        "IfDcAJ3HKsjol53VjOPrV45OkGB0QCgFBXUNAh5162aV4+uHN4zrVMFPShFqNokoMoJBBHdso3lwVgHv+NrmlZda9DrebxXcC483" +
        "knU/nWc6+v7cvjE0FISSoVnE9z61l/f2PAgllObb1lVjLDotF/COAblXbVI7vrbvu8vNKj50jPHT5uy3G99u8Sr60mPZAkIIzVpw" +
        "mCutMOHOzD2jSUKFxxvIhVorbjAISBPNIr1ORQf0jaGaaNbje2ixymjwtT+pu/Iz4Q8am0Q8Y+5BTmGc3RJKh080+vUh0MepaKJe" +
        "FZA1ISBCiVKEHE8xvgRjhCLUjFvXtXN/rVdv/shBcT7drM0WCX2/uZLZuruGFBypJzX1ViyKFBGMUWwMR3P6aOjoYXrpmsuS5GDY" +
        "eEIBmVK08ONTXn02npraR4SR9S5TFQSWpxCM0GUju0m3XZMStqfozbuq7da01O4RXlkH9hTWkX+tKmF3FNQSq+C8zLEsRhfl6eS/" +
        "3pQujh7mv0PL2XIjLq80Y38sdlm9NLQrrquSRNGtj+zi/fmdDMFo7ccjLT1TIv0+3gERSqUVRjzxvu0qf35nSvcIuvajkZa2ToKy" +
        "TNH9z+7z6s331SlIphSt+KaU/XhlMVNbb8VK/7+2wYq37qnBW/fUkLeWnkJ3Xp8qTrurlxhKp+GACHkZoWVrSrq8UMqb+KNakn2z" +
        "Jnnjudi2p8YrE/nA0UYcDEJp3vvHue83V3rlN21ZeanFV9fZZBTRnDeOcD/8WtXm6VMUKdq+r5Zs31fLjxoaL7/+TH8hNsa3oqKu" +
        "QcCT7t+hkiT/7KWLX863jhmu9/qXKVkyO8uIQXHyktcGW0NWnMkU1dRbcZcRSoGgrMKE6xqsOKmbOuTVf2OTgJ+ad4jb6sFGYTJL" +
        "6JMvitnte2vI2y8MFJITgnscZk/vJ8ye3k8A2Qb4GkGUgyIYytAsopo6a1AHZlXVWPDUmQX8yeImj65z654acueM3fwn8wZbu/tw" +
        "7alvtCJ/iSTA/8TF8gG5uV3KtKDVhL6JVBQpeuTFgx6JJFuOnDKQ+5/dxzc2CRApCwCARyf6x/9RyLUlktoKwC8uM+LHXjnIiSII" +
        "GaBjJHWlGKVAwHPErTilYOedf59i9xTWOYmkmGiO3jwxWRrSP1aO1fKouVlEhScayZrvzzHlVWa71avknBHPXHCEe+/FgQEzw54t" +
        "97/71Zbvl15sSUtWNuFi0mKmdvXeY6cNuL7RXmhqolma2ycGdgA/MunypA65yzqTJNCVWba6hC047JyhmZygptPv7iWOHdFNjo3h" +
        "qKFZRL/urmEWLz/NFpUZ7Z6TQycayYefF7HT7+4FMXshDMNgtHPNWJ+5dysumNGND+202x90Wo4Gag8PiFBK1Kvp8oVDfbZJ7zpY" +
        "R97992m73+aONYlhMNrchm9/1oLDTpackYPi5Nee6e8XF9H5C2a8/OtSp3uWn6OVF72U7+T/v2RovDzllnRx9sIj3H9/tt8cft5x" +
        "gew+WEe6Uhq6uxCMUVu+/KmzCvhte2rsNoCsXhoayv5/JeY9nSvIv8co7T5YR9b8r9xuDg3L08mTJyQ7iZW3l51mKxzE+fS7e4ne" +
        "CiJu5fUOPnfBKpSuHpsk9ekZTRFC6JMvihlHMT774SyB/L767CmsJ+sdnunLR3aTB/eP9cnzbLZIaOnqEqdx6983Rv7ktcFWTdSf" +
        "y5ImikVXj02ULh/ZTfr7nAJ+1wH7g93yr8+yf70pTbR9j685uP4KM8OEjhG9vf3xwdkFvNFk/+jdfl2qdPWYRJeHh45kILaFtz/P" +
        "ltLz1EmQpyRFBOwgGhChpOIJ8tUD3TLIJqcnIjaGc+u9baXA8xxRfM1fafOr/nuOccwu0et4qiSSbK9v3lO5wtlyIy48bp/O+Z+v" +
        "zrLD8nRhtbn7AyXXga+Cnl3hKtjTm8kD11z2p8XGKlDkKJRSu0fQa6/o7rQwL1nlHAg/epheHtAvBkR5G4waGi+31jD6cv05pr7R" +
        "XgfePDFZaq1lJksUOQqlEYPipDuvT/VJUPqGLVVMXYO9cFOrGPTmnDzBleBRqwhaOHOAMOn+HXyD4c/3GppFtO7HCub261KhXo8L" +
        "2tsfGeIs+nokqqkv91V/UlXtvIx5+6AV9ELJ1yiVHvBGfJIoBXaD/HnnBacT3X23pEvtZZIwDEaP3pspPvCcfUbf9n21xGyRkVrl" +
        "/1C1qAi2w64Tb31/R6lrcA64ddxE7MTLiUbiKq7DaA6NvYIoTBHqYtZRCh7Izo+383SRbbZApREmPjSY7ChwLpsy6fIkqb2kkLhY" +
        "nt48MVlyFM9b99aCUAJccq7S7DSb03pEglDyslByGmRv1Lqoqbe69VorX20oZzZtVU6hFTzMzJAkipQ228tGdHNrsRk+UCdHRjDI" +
        "1lxrtkjoTGkzycnU+P0UEq/jqaeuE1GkyGSRkNUqY0GUEcsSpOIIUqsJ9VfVcJlSVHHB+bRTWW3GkkSRknl//S+VxNvlBvyN0h5M" +
        "XY6RwvshdcAzoYTbFqCywhNLfOhaOqRQXHDscL1ba8+lF+nlJatK7F47cLQeZkQnCPezyLlKZ69QZno0CCUvCyWkIJQ6PTHLFW5e" +
        "eaUZy5QqVsE+XdKMHYu9dZTqOit2fDgwbqkP5c77GQaj5AQ1PVXSbHeh1bUWhJAmqO6fJFG0+2AdOXCsgRw+0YhLK0ykqsaCHGM2" +
        "bNFqOJqoV6G05Eg5p4+G5mdr5aEDdLK34xKOnjIQQ5Po9KFGk4QOHG0g4WL6dhY6uM2N2+51P1lZm4xiy/MnU79uuotXnGEdXR83" +
        "TUiWvBlDoTRvJdlOsGNnceW7YahVOBD2To9y6/e2xl3ZUt8ouDxYAB3b4yyW8Fl6ThY1EWehFBWwHxiWQsnQ7JxQEaftXBzRiSID" +
        "VnKvNBgEfPBYI8nP1vr0JsoKmw9G2KOTOsMQtz43UNTWW/FHK4vZ736sIG2JIiUaDAJuMAjoRFETs2lbFUIIodgYjl49Nkl+4C89" +
        "xYR476SVbtp2waXw/e6nCiZchZInJiVFi5IPLunGB3eqHDM6/cEnXxQ7rZsjB8fJ3hRKhGDqOGy2zyqVlcSs735zs8n5cBDppvs6" +
        "OtI56JdShJqMIvZXyZa8q39U++Jzv/lwhEVJCPoSo0lSDPloNoVPIuHxInvvCctilJESFbDNKizrKDUobLKdrQj7w1bXVWjX/Vjh" +
        "8yyaeIWAcZlSdP6Cxa3lkVKEyqtMTq/r41RBcc82/1ZNJty7TbX867OMpyLJFfWNAv5sbSkz8b5tqrVeuEdNRhF9/l2py8/5ekMF" +
        "E4iN2y86CbsniFyKbx+MSriONUIuXW/Y9tl3PghhZLbIqLLagm3/88b1aKKcxU5Ts3sbs6FZVLR+RUexEMzWsXUIe/J6qFFbb8WO" +
        "hVcz06MD2iQ7LC1KShttXGzHO5OYLRJa+V2Zyw1y9fflzJRbe4qOgY1qFUGuMkJ+P1G5fQ08R1D3BDV1TLv+dXc1caf9woGjDU4u" +
        "I4ZglJYcEfDF6ugpA3nkxQO80imJYTAaPlAnD+mvk9NTIqlex9PICAZxLKGiRLHJLKHaeisuLjPi/UcbyI59NcRilR3un4ye++dh" +
        "Tqvh6JiL9B22+Ly19DSn5HZrRRBlNHP+YW7J64Ottq6Zx/+WKT56b2/R1Vy9/M5fPVar/m4QSjxxvXlhRik1jL77xjTp2Yf6Ct7/" +
        "bUEolBQuSpJsxajyPdqyq5pRanTaWfQ6FaprsB/6k8VNpGdKZLtrj1JspS6WowwBt1tHKKswKQ6cUgB0KHLoRKPT78jJ1AR0nwpP" +
        "oWRwXks7U/r8/U+L2LasHIIoo7nvHuMWv5Jv58h/5J7e4iP3KG+QdQ0CVtoM2uLSYXr5i//aC7Zlq8+y149LltrLXHv/0zNO93pQ" +
        "bqwcEx34auX/+rKYURJJ+dlaecHMAUIbLQ+o0rg+/+YR7qcdzi6yDz4tYsdcpO9QOYQft19gPl9b2q5VavfBOjLv/ROcbfsVhsEu" +
        "YzGUSk6EikWJemBRwn6K5va0Ng/GmHrasFXpO7y96SsJJVthqiRSiQ+n0sBsrXyyuMlu/m/aVkXGj0poVyht2uZsjR+UEwulIjrI" +
        "yRLlDNpTHraV8RSlAGtfsPugc0HlpG5qqvT9Sd3UfhHcXcailNjBGJXC441k6ZftZyxt3lVNlq0pYe+dnO4zR/GNVyVLjkLpbLkR" +
        "z3njMPfa0/0FV5vx4hVnWKWWJzddlRwU6bnFDtV7W3nwjgzR075QOi1Hn7i/j/DTjgtOIrSotLlDW8nOglry9GuFTqf07EyNHB/L" +
        "I8exbRVUM6f1FUiYpHt5kvVG3Xy/L/jp09HmyAjfesI3r7zU7OvG0kqix1Z/KolR4sMNY8SgOHn19+fsBnbDlirmoTuaxYxU17Ej" +
        "ldUW/NWGcqcbcsmQeL8KpWXzh1h9saEGoraPUqBz61g3GIROx30p1Wj7y6QUaeW6soAVal284gy7eIXzYf+nT0dbEv3Q1iRohFJ5" +
        "lRk7npIS49XU1i9paBJxY7O9tShCzTgFais1lkzowGCWnTfhR148wDlaO3okRtDYGI4ePmmfMrvg45OsWsXQv0zyTSfyAf1i5PGj" +
        "EqSNDvFS63+pZIrKjHjKLT2lYXmxsi6Gp01GERceb8QrvjmrKJL6ZkTTa8clBYVQSukeQY+cMji9/tWGcmZ4fpzsyaYkU4ocxaTN" +
        "oubx4rxhSyUzc8FhzuyQUcIwGM2eniUmJ6rpbY/s4qtq7GNBPl9bypwqbsKvP9NfSAxQfyJfm5RcZbcFU4JAqKLseqOKounPW+Q7" +
        "oTTukm5SQryKtZ3ngiijx/9RyP9nwVCrUpVms0VCT84r5BwrSGs1HPV3DbXBubFyuGTYKdW0amXb3lpy9dhEqE8VrkLpminbVY5V" +
        "px0zCpauLmE+/LzI7prHj0qQ3pqT94d6Mpokp9ifyAgGRUd69lPLzpvwA88V8BdqnYMhZ/wtU+ydFiXf8dhulW2aJqUIvfLuMa6s" +
        "woRnTMkUffFgPv9olnj0lIGUOVQfP3rKQJ6aV+iWotBEsWjhzAHWYLF23DM5Xdq4tYpx9CZs3FrFFBzeSsZdkiD37xcjpyRFUJ2W" +
        "p2oVQSyDkSRTZLHIqL5RwOVVZnzkVCP+cfsFxpUPf8qtPd1eQMwWGb219BS3/OuziqLr6al9hfyclkzHj14dZJ06s8BJLO0+WEcm" +
        "3b9dde/kdPHem9PFqIjQbTHmWcFJt3RWm9x+bYqk4hm7Txo6oOu4a5h2XG9KZjuGtFRnvn68fbX0bzd2PpGBYwn62609xXnvH7ez" +
        "rJ4oasI3/n0nP/3uXuLoYXo5LpajDY0i3rGvhixacYZVshZPuSVdioyAdnsdsiYVN2FXFniEEPp5RxUIpXAWSt7i/AVzp91uuw7U" +
        "kRlzD3JKLrxJlydJE3/vp/Pm7Dzr/718gHcMHl66uoTdU1hHZj+cJfbv6922DXFann4wN9/60Jz9vCtB0BaxMRx9+/k8oVdaVNAc" +
        "+/OztfI/n+kvzFp4hHMUy9V1VrxyXRmD1qEOr6wEY/TwPb3EiWPcW0A2batiXv/gBOsqq2raXb3Eu274s6pwn57R9NO3hlmnzizg" +
        "i0rt61QZTRJavOIMu3R1CXvVpYnSrGn9hFDcJDwqOOkFi9L0u3uL3igSG6q0l2UoU2XXW27fGPnVJ3NlbwslhBC68/pUacvuamab" +
        "g4W6osqMZy884lYA+bA8nXzfLenQELeD/PBrVZv3cvNv1YyhWRT82UcPhFIoCiWFdNgEvXtxLoZmEb297DT3xXdljNJClJ+jlV+e" +
        "kfOH9Wr0sHh50cv51odfOMCbLfZ7cOHxRvKXR3fx40clSHdclyp5s/lsRmoUXf3ecOvcRcfY9T9XKl6rEhcPjpNfnpEjeBr34w+u" +
        "vixJys+Nld9fcYb9fnMlY/JCaw+GYDRmuF5+6M4MMbdP24JVphRt2FLFLFlVzBw9ZSCuPu/JqX3Ev96Y5rTQJyeo6WdvDbW++PYx" +
        "dsOWSqfFzGSWUHxsS8ZeaG7c7me9uajMHXRzTqYU1dULuKrGgqtqLKiqxoLPlhvx6bPNZOgAnTwlgBu6kkVJltquzO1rAzHGCM1/" +
        "tr8wbc5+bv/RBo+DtHL7xshvzB4gQLZbx2gv+xohhJpNEvp8bSk79faMDs9dpTjbwf1j6S1X9+jworzg45Oso8swL0srv/BoVqee" +
        "sfhY//RZDTuhVFntbAVIaidGxGiS0Kr1ZezSL0uYaoX4plarx4f/GGR1jJcZOShOXvrPwdYZcws5R2sWpS0ngONnmsjKd4ZZvZlh" +
        "polm6evP9BceuiND/OK/59hte2vImbPNztY0vYpeMiRenjyhh9TqKgpWkhPU9JXHc4RZ0/sJW/fUMHsP1eMjJw2kqKwZ19Y7VyZ3" +
        "JDaGo2nJkTS7t4YOytXKo4fpZU/qZ+0trCOuRFJCvIrOf66/MHSAa8EbE83RN2YNENaN7CbPXXSMtS0lMH5UgjRjSmbInqQVLRwu" +
        "RkJJQPkr623mgsMcq1jVmiKLRcbNJgnVNVhxXYOA6hsF7OqQkZESFdBnBSsJpXay3piWIpU+Ravh6JLXh1jnvneM+2ZjOeNuKYhr" +
        "r+guvfBolhChDsxB4dgZA/GFQFOrGNozxT89yD7/roytbbC2+yP+8/VZ5s4b0jrs6n9qah+vr1NKNbMiIxiU1VsTEu70sBNKjrE7" +
        "CLXd5kOmFD04u4Dfd6je5QnpxiuTpTmPZAmugorzsrTymsXDrc/NP8xtcWhZEhvD0Q/m5lt9lYafkRpFW2vLGJpFVFtvxY1NIo6K" +
        "YKhOy6NQdF+oVQwad0mCNO6ShD9eE0WKquss2GSWkMUqY0GkiBCEeI5QTRSLYmNaYpc6CsEYzX44S4iL5emi5fbZFWOG6+W5T+QI" +
        "7lZ3n3R5kjR6WLz8ry9LmM/WlrK9UqPk157uL4RyApwn1y4HcOnbuLUqLIJfGNL2uCpZ7YifLDVqFUFzn8gRbpuUIi1ZVcxs3VOj" +
        "aAFWqxg0ami8NOWWdGlgdmAPabc+vIv3xefm9omRV713kdXX119bb8VLVhU7ze0rRydIW3bVMLYejboGAb/+wXHO1vsBgFCyQ8mq" +
        "0lYKJ8EYvfP8QGHqzH3cEQdrAs8RNGt6P+Hmie2bHGNjOLr45XzrNxvLmUXLz7AVVWbMcwS99+JAIS3ZPycOTRTbWkE37GI7WBaj" +
        "pG5/uAx99vum3dVLjNfxdO67x7n0HhH0qQf7Ch0pUqnVcHTGlEzxnslpUuvmEspgPxec7OooJVrYxn4p16ry7zUO6BcjvzUnT7ZY" +
        "ZeHIyUZyodaKGwwCiolmUbc4Fc3pEyOH+rwPFp5/6yjn2EKLIRj9372ZYo/ECLp0tX0JmzX/K2euuDhBGjNcD/WqQCg5U1RqdHoy" +
        "03u0LVR0Wo7+659DrA/NLuD3H2nxvQ/M1sovPZYteNLHB+MW69M1lyVJn68tY5O6qeigXCis1ookU3TpbVtUwXZd33w4wtot7k/3" +
        "7G3XpEgD+mlp356dL5vf2R6DwSOUkFK/LqwslJwbtvpiE2dZjETRO8OriWJRol5FeyRF0IyUKHn86ISAPreEUXK9tS1SAxX7o+IJ" +
        "Cpp1Dodf/NPKdWXMzwoFdG+akCz1TImkD92ZIa776TzjmKH99GuH+GXzh1izMzWwB4FQsl1IKCo555w6mZHafryBJopFn8wbbH3p" +
        "nWPcqKHx8jWXJUkdfeZ4jqB7JqdBZofTDqpcDDTg80ZhduT4aXGJjeHozjVjLUEvlJRvp4vxdF+8dMb69NQDfYUDR+uJ42dg3OKG" +
        "4liCOA4jniNIxRPKcwyKjmKQTsvTOC1P47Qc0sW2/D3YLB9EQZjaW5QU7pGNUDI0i6grZj7pdTyNimBQsyk8MuQ3/1ZNXl10nFM6" +
        "3Le2RYqOZNFLj2UL057fb+debDKKaOqsAm75wqFWf8VRgVAKAaprrdixd5lOy1N3F4wINYNeezq3y/p1bQvaAfYcO20gRj8svoRg" +
        "1NuN0g1K1XMR8l4PuAaDgBtsWgEpJTkYTRI6W27EsoyQVZCRLFMsiFSxs/mn35ayahWDauqtqK7eimvqrfjceRP+eN7gDsd33HVD" +
        "qmRbpiGUMTSL6INP/6wRd6rEuYr8stUlrE7LU5lSxTYPry46xiGEUE29gBqbBOzvfoDBgCaKRb+uGmNuahaxP1Yz1odFLPcU1pHH" +
        "/1Go2ANz1vQs0dZaPWa4Xr53crq4bI29C6623orvnLGbf/v5vDYTUTw+81KEftpxwe14wAs1ztnotfVW/ON29z4jJpqlQwfo5EAZ" +
        "DMNKKCXEq+i3H4306umcUoRKK5ytVD0SI2goVnq1Ci3dxSuqzLiiyozPVZpwcZkRnyltxqdLmsmq9y6yIMCJmQuOcMfPGPxyw3un" +
        "RdG1H48M6H3495qzTsVdHfltfy2ZeN92t1ypX64/BxUG28BokrDjJufIt5varodU1EYhQl9QVNqM1/9iXwojq7eGXnFxt4CKVxVP" +
        "kIoPbZf3+l8qmVkLDjvVlUMIockTkiWlmnBPPJAplpQbiaObrr5RwPc/W8A/+/e+gre6RsgyRY++dKBTzZdPFDVhTz7j1adyhevH" +
        "dQ/I3IKqVG4IC6XN4If/XGLpkeifPj8r15UxVKZIkhGSZYolmSJZpkiSKJLlltgfWaZ//ClKFFkFio0mETU1i6i+UcC1DQKua7Ci" +
        "BoOAAxVsyzAYdcVTrqcoZW4C7fPZ2lLGaJLsxm7siG5SZnoUmEp9wJlSI3Hsv3X9+O5SoIVSKCPJFH30eRG7aPkZVmmdzs/WyjOn" +
        "ZSl6PQjGaOHMAdbHXjnIO2ZfC6KMXnn3GPfDr1XMy49lCykB6FHXWZSsUiCUgD945d1jHIxC1wGyxjrGB58VsY59HhP1KpqZHgUb" +
        "NxD0lJwz4pnzD7ss5pmdqZE/mDtIaCueTsUT9M4LedYnXz3EbdrmXCrjt/21ZNP2KsaXzdvDERBKAULFEzp5QjIs4EBYo1YxSBPF" +
        "0ugoFsVpOaqPU1G9jkeJehVNiFfRXqnBbe1RquhOfBD3zTIYOVq+WksytMZlsAymPEcQ1xKcjlQ8oZERLIpUMygqkqFRkSyKiWap" +
        "TsujbnGh63piCEYdKckR6ny5/hzjSiT1SouiH786WFBqPuwIxxL0xuwBwgtvHkVf/1DO/DmfEJo1rZ9w+3WpsO+AUAoNIiMYFOiC" +
        "YARj1D1BTXulRdK+GdFyTp8Ymtrdv9kRS1YVs//+yr7xbKyGQ4GO0XHkq/eH++R6zlWa8JV/3RZ0JRPuuD5VutIhRZ4QTAnBiCEt" +
        "btSWv2PEMC1/EoIRy2DEMJhyXEvWWajjj2KCCCEUr+O9Hl8ZspsSi9HiV/LbHXdJomiXQlB7oBmUo5XVKs9D8p58oI/Yp2c0ffnd" +
        "o5zZ8uejl5+tld95YaDgSfFghmA094kcIbePRp7/8UlOFCma+2SOcN0V3onx8XUYxbQ5+/nNDu7DsBdKhiYRj5j8i8ebwQ0P7mz3" +
        "PRu3VjG5V23qUKDouk9GWjJSQzd+gWCMCNPyUPAcQRxLqEpFkFrFoEg1QyMjmJYilNEsjY3haHysCul1PE3Qq2hygpp2T1BTngvs" +
        "XGw2SsjRXSJJ4HxqD1/Heul1PNXreLgPQNBiNEn4/mf38cF2XZ3ZV64f313qmxFNH3vlIFd23oRvuipZev7RLKGjh47br0uVhufH" +
        "yecqzXj0sHiopxTMQgkI7k0RAAAACA6yMzXyqvcusm7bU0Ouviyp0xagXmlRtFcaJDR0yigBQwAAAAAAwYNWw1FviCQAhBIAAAAA" +
        "AIBP8YvrLULN0Ddn5wVdxesEvbrD5shfd9eQOK1v3ONXjk7o8icJX1bBJgQjaNbZNTh0opGoeO/XuhyaFyuHSx8/b1JeacY//Frl" +
        "k+KiDIORbY0mTTRLISwBCBuhxLI47DZ/X9Y2OrxhXJcWSvWNAh52w89qX31+ZnoUZBh1EVZ8U8qs+KbU6xv3svlDrHF5IJQc2X2w" +
        "juz2USZahJpBe769DNxRgN+BYzUAAAAAAIALIOutHTA0k4DxBUJjLsEQKOIr9xTGCCxqQJcALErtwHMEZfXWQP0JH5GdqQl4LScg" +
        "POjfT0tBePuPjJRI6k6laAAIi0NYXkb0H5P9wP/GQ3AcAPgJs0VGv+2vtVOKhGAExeEAAOiqbN9bQ8qrzHbHnrwsrdzXRqv4koET" +
        "Nv4RI3uwqAmD6w0AAohaRdCY4XoQRQAAAL9z8ZDgOiiCzwMAAAAAAACEEgAAAAAAAAglAAAAAAAAEEoAAAAAAAAglAAAAAAAAEAo" +
        "AQAAAAAAgFACAAAAAAAIPaFkW2gJAAAAAACgq6CkgQhCLZUnYXgAAAAAAABaaNVGxF1FBQAAAAAAEK640j7EUTkBAAAAAAB0ZWw1" +
        "kZM4ynNoOgdNcgEAAAAACFccLUmOhqN2hRIIJgAAAAAAwl0guS2U2hNMAAAAAAAA4YarECTi6RsAAAAAAAC6gkhCqA2Lki1gXQIA" +
        "AAAAoCsJJAAAAAAAAKAd/h83fNRL4U2fngAAAABJRU5ErkJggg==",
        "iVBORw0KGgoAAAANSUhEUgAAAWwAAABOCAYAAAAEjCwwAAAS3klEQVR42u2deXQUVb7H771V1d1ZOvtKErYQICxJCBBQBNwXdEQc" +
        "zTsw43MUHziiKM4DRZ8683gCPmZ0FFEHQdAngjjOjDogM4IITxh2EiCEPRACJIQsnU7SXV1V984fMWO6qzrpTrq7utO/zzmcQ/r0" +
        "euveb/3u7/4WhAAAAICQAHvypLwB0QyGCgAAwH8cqWjuUo8xCDUAAEBoCDcBsQYAAAgeOtNe7OmTS7fcZoehBAAA8D35d35j8sTa" +
        "7lKwQagBAAD0Ee5OBbujWINQAwAA6C/cHUWbuLOsAQAAAP3pqM2ah45gXQMAAOiHOw0mYF0DAACEhpVNwLoGAAAIDSubwLAAAACE" +
        "BiDYAAAAINgAAAAACDYAAAAINgAAAACCDQAAAIBgAwAAhAM8DEFg+f5AneomOb4ggfI8DqtxUChD23bVcq6P3z4xRYFZ4hml5RbV" +
        "XModZKYGgfSatTGuIJ4KPNiVINg6MfvFwwbVRN04WYyPFcIq21QUKZr3P0cE18fL/nZr0Aj28Du2qkpefr3merFvn8hOr1WrTf0T" +
        "IiO4Lj/P29fNeGa/ai79/aMJYkZqBOsta2PHhkliUryhy99zqqIZW6xSQKye9BQTy0zTZ4x1E+yy003k0QWHDM2tcmAmw/QB8txf" +
        "ZMsICGkcEkUvLCsTevo+mGA0Lj+ePnBXhk9vEKKDorH3bTdp3Ii6zCDu7uv0oOJiC960vYbbdbCOVNfacWOThONjBZaeYmITxybR" +
        "u29KU7LSAyNquw7UkVkaYt8btUQ3wT5zvgUHSqw9Ie+ubSaF+md+Beui64wJD+4wNjb13GIpyI2lH78x1oF9ZPvIMkNf76jhfPFe" +
        "3/z/Vc7Xgt3babEp6PVVp4VPN1VxzGW51FwTcc01EZcct5AVH53jfz4tS376F9myycj59TvV1oth40/UzTnEGNSbCgdKyi3ELgan" +
        "JkoyhQvkBdcaHLj4yb3GDX9Vi7UrlDH00Z8q+elP7/fJjR/Q2cLWguMwiovxjy83KpKDq60D0ZE8ijDB2Ic6jU0SfmTBQcP5qlav" +
        "xPdURTN+bOEhYe2y0Y7oSDgy61WCPXSgmW58u8gBl6X3kJpk9OkNWBAwmlncv1u+tNUbz4ecYvz82QOGYPger/y+nD9X2aISa4NA" +
        "0MSxiUpasglVXbHh7w/WEUVxvuTlZ6xk8YqTwuL5w6VAfd/hOTF0/Ztj/aIlWMegFbjl/cCSBcMl+oMPe/+RBvL5lstOZuHYvHj6" +
        "0zv7qPb2b649y1+5aneayHMeGigH6sDFX7z6q2GSQ2JeWVPrvrjIHTja4DSdU5NNvhVsnqBnZw4KG8E+XNaoe0zbvtIGsnXXVdU2" +
        "aWi2mS7/db7UJ+XHa3yusgX/8uUSQ9UVm9Pc+WLrFW7G1CxlxOCYgPmhOK73eWJAsH/g7pvS/iXGDokhV8HOSo9gP7klXVGLwAXV" +
        "GE4cm0RHDvH9xNQKM0PIP4eaN45P9vr7f7qpSrWo03xsYYcqo+751hSq3/2Dz9Q3uoQ4A1u1pFByDUcd2DeKrV5a6Lhv9h6jze68" +
        "XNb+8QL32xdGwsFBD4CIdK1B0RgVd4cscHj6I647DYQQyukP3YzajADa5b9gpMEi4V0H6lUrYu7D2bK73IHMtAg2s7ifahe0bXct" +
        "pxVrDoSohV12uom4syJ7SlyMwHZ9Nln05LlaGyl3qqMVCYjD8EycMYSqa9WCnZ8b63MlOlvZgs9VtpBwuFe+OGeIW7/vqytOCv7+" +
        "/F0H6wh1GejoSB5p7TY7UjwlU3l3XQXf0Z/tkCjaU1JPbr4u2e93J5uo4LJTTX4xSHkesyEDzeGVOBPMYA3FdWdJMwoGJEIInbnQ" +
        "jEWH8zoUeIJyB5l9ujgVylDxk/uMwRoq6Gtm3Jul6CnYJcfVPvRJRYmKydi5FibGG9joEXF0X6nzmUZpuSUggn2usgUXP7XPLwe2" +
        "3hh/vUawcTCboV6Y2JoWdhgK9t6ShoDUtRBFikJRrFctLewyYuGx5w8Zgu17n6poVk3ngmFxHgluoYZgn65oBjdsKAr24AHRLCne" +
        "wFpsSpf6xhhDdlE9R0xG4rHwR3oRC6z1lu4MaQqKjRBCaF9pvWbhnmD+zoEsknTdqISQPGyrqrZhrbXryWuHDFC7DSqv2Hy+OnAY" +
        "+SB1E+zcQWa6Y8Mkj7YVpeUWolXoZsNbRaI/DrWINy4RH3z6DcU7jK6PPTStr/L844Od/JfBmuJuFxW0t6RBdUeccmNawEzh4ru9" +
        "SzHHCKP8YbFBL6LvfVKhq9uyrtGhWgxpHoZqZqSqn1fX4PvQ6Ox+Ucxk5FA4uMnAh+2hhc28sLBxmJ06btpew7nWhcnuG8U8tcR8" +
        "wStzc6XeOLbLPzyr2xptsSlIltWX0NNs5ESNKnvWFgkz5tuD+RGDY+jBL2+yuybsaHHmQjO+/5d7VQbSx6+PceQN9fAGruPyBsH2" +
        "8Hq4mwosuK6nLnz6V3X89ZSbumddv776jGpO3jAmkRblx0P8boBxOKjmVO7qwLEdo4HTNHwkmfrFHeVJogwh2O3joZBoExDBVhSG" +
        "8qZs83m43n2z9xh78vpv100UNVOntVwibpzYNMyjRA4dayRlp53DpzgOo3tvTe+WYGtlI0ZGcHKgBLvBImFCEIo1C2Ef/uPODeip" +
        "sPE8ZtprBm6GYGH7EO8SZ5Anet8p03+SqRgNnNM7jRkZF/TTmjKGlr53SjWHpt6arnRMVw4E9RYHZrQt7I9ShihDiCrM6W+Hg2LR" +
        "QVGrXUEWq4QbLQ5U1yjhyzU2fKnGji9casW19SJetnCkNOXGVJ86RMff/123DJbJRUlu58GOfdf8emrqrguSw0GRJyVT7aJ2QIHB" +
        "AMX7QLB1con4wsKe85D7rLFg5k9bLnMq65pgNGv6gIAXOp9YvNMYzGNlbenekLyzqMDtKZ2/kszaiTBxmnOy1aZgk5Hrcr62tCoa" +
        "7hRO81Dfc6u/LZmnu6+/XGPX/PDSExbS3WuEEEJF+fEBac0Ggq0l2F5EibjJdOz12+naehG/uUZ9IHbPLYHrNAL4F4EnKCqCQy0u" +
        "6eQ110ScENd1264rGpmvCT00TChlmq3EesprGjtFb3DrXg1FweY4jL5ec70YbBMyKUF70mnGYVN3d/zwixKRZYaeWXREqLc4h3xF" +
        "R/Jo7sM9a53UVeiiv4c2wsShmGi+2wtPEDASeOKT5gjmKP3tqdRkE3Mtq3qpxoZzB5m7fG2VRsx1eoBdZeAS6SZdNS4NLgvbmzt+" +
        "+E2ape+dFEqOqzt2z5+VI6Ul+3dBmowc6pNiYpev2rGn19Jo4FBUJMciTRyKjuJZdCSPYs0Ci48VUGKcgSUlGFlGqon1y4hkWX0i" +
        "WE+27ARj9MFrhY6Kqlbck8JgGGM0NFv/wln9MyJVgn3khAXfOiGly9eWaHR1H5AVBYINLhH9XCLhVqxv9cYL/Pqv1GF8E8Yk0kD0" +
        "R8QYoS0fThCtzTJ2HXuM2w6MMcaMIxjxPA5oNmM7hSPiaOGIuF5xvYcPjqHf/qPWaRC1yhBorYt9Jers1+E5MRAjEoqC/cmXF7lA" +
        "FK9p36q/u6jAUTjCs8gLLR80Y9rh1Yypi/z3Vo/Ie59U8FqJHHExAls0b1jAElc44r9Wch2Zeps6NDHc2lyNy4+ny10eO3aqiVRc" +
        "bMGdWcsHjjYQrV1QT8MzOQ6HZFNrsLC9oLlVRoePNxKPBVtLmN26RDzXjVC1xhlD6O2PzvJaadJGA0ErflMgpfbCRgWL/3N4UGdP" +
        "BkK48nJjaWK8gdU1OJ9XvLOugl/2/Ai347Pi/86p5kp23yjWPzMSXCIg2D0TS4tVwhbrj3PvWoO6fkKrTUGVl1sxpW11fSllWJLb" +
        "4nxdWffFRd5k5FBdowM1NDpwXaMDX6q24feXFPaokEIgO860Y22W8cLflgnbXbbF7TuJpQtGSAU61+R47PlDhj0l9X6vjz0020w/" +
        "favI4S4+WYuzlS24uUX2+54LY4Sy0iOZr8NDOYLRT+/MUFaud75Zb95ezU0uSqL33Jym2YVp/xG126T47syAhntSxlD5GSspP2PF" +
        "lZdtuKrahusaHNgmKshuV7AotWVcRhg5ZjISlBhvYFnpkSwrPYINyzGz3EFmSoJsu6ybYEeYOM1aAz1Fkhhqapa8GuUPP6/k/rC+" +
        "8yI7e0vqyV2P7PYo1vezzZd6RZvwE2et5JlFR4SLbiqszf+PwfLtE1N0r7iz/2hDQJoZnDhrJdW1dpzpRdjiouUnBC3x8gcx0QLb" +
        "+elEUeB9+3EP399XWf/lRd41TvmFZWVC+RkrfnBKhpKWbGJV1Tb88V8qea35n5pkZIE440AIoZLjFrLuy4vc7oN1pLHJIy3QfE6s" +
        "WWATRifQGfdmKaOGB0cim26CPe32Psq02/v4/AJ+f6CO+CNOM5wQHRS9v+E8v3rjeV6rdRXBGC18YrDUWXH9gO6eAriUaBD7tZqa" +
        "JdxklbGvDaG4GIEtfGKI9MKyMqczJ4UytPbzC/zazy/wXVn/v346V/K0Bkl3OV/Vil9+47hw8JhvGhdbrBLe/F0Nt/m7Gm7U8Di6" +
        "aF6upHeUCxQTB5zYfaie3Dd7j/Hddec0xdogEPS7F0cGjVgDLjcvP73v1FvTlae6GWP/0lNDpUmdpNj7gq27rnIPzNlr9JVYu3K4" +
        "rJE8MGef8W87a3TdPetmYTc2SfiDz85zVh/796prRd2cTiYjh8xRPIuO4lFCrMCSEowsKd6AUpOMLCXRyAYGeQyqLDO0cVMVV3m5" +
        "Fbvbcr/1Sp40Ni+4K+fFxQhs9dLCHh8Y/mzefoNW44xw5fEZA2SjgaA315zlPUkMijBx6IUnhkj339HHrzf3knILWbD0mODaoq7d" +
        "us/PjaU3jEmkw3JiaEZqBEtOMCCjgWMGA0aSxJBdVPDVOhFdrrHjY6eayPcH6siRE+oYcruooOdeKxMS4gxMrzWgm2Bv3XWVrN54" +
        "ISgOPWdMzVJun5jidAEIwYwQjDjSFkrU9v+2Eowcafub5zDiOMzas9tCHZ7H6Pcv5Ukr11ew5R+e4ztu/0ePiKOvPTdCCoVMNY7D" +
        "aGh2z3tJ+iJjde2y0Q5//U5/1xLR4pEH+smTipKU3606Lew6WEe06mUbBIJuui5ZeXbmIDkzzf9lCha/c5LXEuui/Hj60pNDpYF9" +
        "3RtKRgNGRgNhsWYB5fSPZpPHJdE5Dw1Ep88348XvnBRcW5xJMkWvrjgp/Pm98aIe55G6CabWdtufdDa4SfEGluSHA1BfE6j401nT" +
        "B8jDcmLo/CXHhBabjJ/42UB51oz+MsFQZQ1oC897578LHI1NEt5bUk+qa0XcaJVQfKyA+qSY2PhRCUqg4tVPnLUSre7o+bmx9P3F" +
        "hV5F9HQkp380W7Wk0PHoc4cMB4669KU834xLyy1Ej+iosAjrMxk5lDsIMqy84YYxiXTj20WOBosDe9yJAwgr4mIEdsekVF3PMlzT" +
        "5tt5cEqG0l2x7rhTm35vpuIq2Ai1hWsWDIsNHwvbHW/8V54UDKFiAEJZ6REMKu8BwYziJnHNV7tBd+8jK/rYMBAlAgBAyOKuqNxX" +
        "265wPY3AZAyhP//9smZUSD+ditlB8Seg10EpQ+4iXbxdsEBwM3JoDO2fGcnOVzlf738crifzlxwVnnt8sJyc4H3ZhCtX7fh/V57i" +
        "d2p09UlPMYVflIg7Fi0/wS9becov3+vlubnSxLGJ4I/t5TRYJOxpVioQ2hCM0a8ey5Hm/qbU4HqD/XpHDbdtdy03flQCHVcQT4cM" +
        "NNP0ZBNLjDMgo5Gw9rrlokjxtQYRXaqx4xNnrWT3oXpy4GgDcdeF/dmZObJeDXuDTrBdi+L7EptdgTAHAOhl3HxdMl0we7C87A+n" +
        "eddMVIdE0c5918hOH/S/xBiheY/myL7u9+nVDUqvD8YQIgb4ai4FcBZDaGNw8u/T+sqrlo5y+CtPIC3ZxFYuLnTMLO4n6/k7dbOw" +
        "c7PNTKtfHAB4y6hhcTQQBZb6ZUSy5EQjeLaDlHEFCXTLmgni5h3V3IavqrhjJ5uI0oMm2QRjNHJoDP23ezKVu29M63GYoE+ME4QQ" +
        "yhvwYyui0i232eHSA0Dwo1Wf/OH7+8oRJg4GB7WVBt53pIGUn7HiqmobvnilFdc3StguKsgmKkiSKBYEwiKMHDIZOZQQJ7DMtAiW" +
        "mR7BcrPNbFx+AjX3oL+nL8i/85t/ZbMeqWjGECUCACHK4zMGyDAK7jFH8+yW65OVW65P7jW/CeKwAQAAQLABAAAAEGwAAAAQbAAA" +
        "AAAEGwAAAADBBgAAAMEGAAAAglewOwZqAwAAAPqgpcUEobYMGhgeAACA4KRdo4mnyg4AAADoZ107CTZY2QAAAMFrXSP0Q/GnjnQs" +
        "BIUQFIMCAADQy7J2NaS7FGwQbgAAgMAKtceC3ZVwAwAAAP7FnYuaePsCAAAAIPBi3amFDdY2AABAcAg1AAAAEGL8E76Svo+E173+" +
        "AAAAAElFTkSuQmCC",
        "iVBORw0KGgoAAAANSUhEUgAAAiQAAABOCAYAAAAQAw1lAAAiCUlEQVR42u2dd3RU1fbHz7ltSjIpk4QkpJCQRmgJoSuCKBYsWHkq" +
        "9gY+URQVRcWCgh0BFRTRh4oNlYcoYkH8WeidQCANEkhISCB1JpmZW875/ZGHJjN3UqfchP1Zy7UkKzdz59xz9v2efXZBCAAAAAAA" +
        "wM/g9vzS4MRACkMFAAAAAEBnyC6ytqk3MAgRAAAAAAD8LUwYECMAAAAAAPiC1rQFbu8v7//pIjsMJQAAAAAAHSHj0g16tZ87e0va" +
        "FCQgRAAAAAAA8LQwaVWQNBcjIEQAAAAAAPCmMGkuShg1MQIAAAAAAOBtmmsP1aBW8I4AAAAAAOAN3GkMxlmhAAAAAAAA+IozGoRp" +
        "r3IBAAAAAADwBGpag4FhAQAAAADA34AgAQAAAAAABAkAAAAAAAAIEgAAAAAAQJAAAAAAAACAIAEAAAAAAAQJAAAAAAAA11O/mEMk" +
        "KDu3zkVwDR8cSuCxI0QoRXlHrEx+sRXX1Uu4wSajQCNHQ4J41D8liCTFB7SrWJ6iULQnp9ZlnIcNCiUYwzh7gk/WHOdefS+/02v1" +
        "2Rn9pBsuj1VgJH2LLFO091At2KAO8stflazzzy48N0Jhme5rUP7YfppxiKTFF7j4vF5+XZOEUtTQoLgMqimQ81uh1B4rSE7XOPAd" +
        "s3YLzj/P+XmCJgq/1dRJeMy//tD5+v6KShvxJ/89xv34ewVraZDd/p45WKBXXRSt3HJ1nBIVoXc7QRttiuo4Z6+/0M6yoEiAsxdL" +
        "g9wlG5RfZMV1Fskniyg2ykCje+k1UbF75rxs3vlnO78drxgNrGaf9f3P7GvxnCPCdHTuw+nSmX8/s/AQX1UjYqd54FdBUl5pxxff" +
        "ttnn7yBNCRJCKVqwvNCjnztraorsib9DKULb9lV79Bhr9BCzJnZDCqHovc+KuGWfF3EKadvuVNeJeMU3x7jP1pZwj96TIt18VZzi" +
        "DY9HnUXCB/LqvW50MUIoIc5IYyIN0Cahg1ScduALbv5L58vPHDIghHz65jDxbLI/zdm8q4qZ+vRewWci4K5k+Z4bEmSY7Z30gOw4" +
        "3eK9ERfdNTtzxd1bXNbbF4tHiG15LyZP3y7Y7C29Hus+PMfRXcbR54KEEoQ+Wn1MkwaBEIrumb3Ho0ZACx4ZRaHokfkH+F83V3Z4" +
        "iyFKBL38bh5feMzKPP/QP4rfU+QXWfE0HxlevY5Fm74aazfoWdSdGJASRO64rk+n53i/vqZuJ8L25tQydgdBep1nw9y0bH+ac6ra" +
        "oTn34rMLD/Grfyrz2OIxhwh05YJhYkKs0efz09ooo0fmH+iU3QkN4uns+9Lk0GDea/ddVNro8vxlhbbnOsZm776nsz32yAb4h5ff" +
        "y3crRhJijbR/sokEGDlkscroYH49U3rS5rIYvl5/gk2INdKuvBj9jd2hoHqrjA16tlu9oIcODCFDB4acVXEHAs94XIwA2qK6VsSH" +
        "j1iYhFijz9+gkkTx5l1VnZ5gY4aFkSsvjIa4LBAkQEc4XGhhVn1f6iJGkuID6AuP9Jcy04NdXnRb9lQzzy08xJdV2lsIk3c+Ocpd" +
        "dn6U0itMB8ceHqamTsLLvijy+Xp8+M5kSYsvfm/uPgFtCc/uSHfzsoIgcQNmEBrVSlzFwbx6xtrYchNuDhFo6v/aEwMd46v1pSyh" +
        "LYcuJtJAV745TAw2qRv9c7LMZOWbw8Trp28Xaur+Caqz2RW05pcydtpNiXDW7GEsDRJauea4z63c9Fv6ynod0+raCgni6VvPZUje" +
        "uofNu6qYVT+0FM1hIQL1lv25YHSEW/uz71Adrq5rGXxoDhFoZnqw3+3PgJQg8sXi4aI3/jbjpwwWQxtzT6u4s51ANxMkDMbow1ey" +
        "3C6qmx7aKTin6w4dGEIWPTNY8va9sSxGf3w51m0A0NNv5PCbnNx8o4eYyStPDJS0+oD/2unqlvz3LYlyWwsqKkJPb7+2j7JoRcsA" +
        "wN+3nWam3ZTosfsbPjiUeCvO5qqpW3WFxxog1aeL6AQGXXhOhNfc0yXlrufl4Wad1+zP289nuLU/d8/eI2zbW93iftKTTbS1a3yJ" +
        "PzPXbru2j3zxeZGdmgeEUPRvp0wUhBDS6fzjaTDoGXr/LX3btbH6ePUxrsGm+F2QnDxlx4321m+ZdnOZpLkjm4ZG2WXFOedve5Pw" +
        "UPc7MzX3osAzrV7jTwilqPK0a3DcyMz2Zf6ck2Umi1a0/JlafElPZMAlv+rVfq6VtPF2eQMwQhhhhJlm/4/R3/8hhBHCyO9zt7be" +
        "Vc9HmP2zpuwO1/etKELZEIQQSu4TQJP7BHTquTTa1HWMv44L9ToWTb+1fYJELQg62MT7/J6vn75d6OlzTHOCpKbO1ThV1Xhuc7Iz" +
        "u8ZlBaQnm0igse2hUItybk8Krb9otCmq9xfQznx+vUrwp8Uqg8fBC8T3NtL2iJ2ySju+7dFdQrlTfE9zUhMD6SdvDBP9WeCog2ve" +
        "5bu0VvvGm1TXut5LVa3odqx//KOCralTt0/O6ZdnM3ZRfSwMOm0HmEsycRFTAs+gcLPQY49sNqkE+2YNCCG+qAOjKUFScdrhcn6L" +
        "EEIFxVbG7lCQ3gPuPbVCRZ8vGi5mqAR3qhimdv3sDP/9uYz9dZN6doukeH8+Bxg4xLIYKU6fdbzMhgelte1yPHbC1ZUebOLg7NQP" +
        "KISidRtPsq8uy+faKpaVX2TFkx/YLrwws780IkP7VUHLKly9bv6oF2N3KEhN6JWW27DNrqgGMi7/spjLO2oB4dEGDof6NDQFajuv" +
        "orbeda0lxBppd64a2xZqZRi+XTbKkZLg/ThOTc2GzbvV07BEiaAte6qZ1oLRvA2l6oazrMKOCaWIUakaduRYA3YumONLMEYouU8g" +
        "dTaY3/x4gh2UFtTmWK5aV+oyP9KSTCBIfMiR4w14w6ZKds0vZWxpufpxWWS4jlY4Hc2VlNvwnY/vFoYODCHXXRqjjBsZTkKCtBmI" +
        "d6LCVQTERPneQ7LrQC0jyUTV/uzYX8OMGxnuV3GXU1DPuDtK7Cq9e+nphpVjvFZAS+0orGmDo+3g0JIy1zWXFB8AZ3hngyD5cl2p" +
        "WxfIx6uPcxeMjvBbYFl+kQWruZbrLBLOzq1nMtvhYfEH40eFK3lHLS2e8+qfTrD9U0zEXX8TShFa/FEhp+a6Gz+qfcGNa38td9lE" +
        "jB0RTsxO2RP1Vglfc9924eQp+1m9y5Rkgsor7biotBEfPd7AHMyrx/sO1zFtjcvNV8Ups6amSM8tPMyv/bXcZf3sPljL7D5YyzAY" +
        "o/RkExmUFkT7JZlInxgjjYs20AizjnKc/4aeUqTqlUiIDfD5i2rNz+6Lfn26toQbNzJcRECnqFc56tXrGM2n/R4+4ur9SuoT4BcR" +
        "9fmi4WJQG8ew10/foXMn/kCQdIBNu6qYnPx6xv3upYbZuOUU681o/9b4ZZP7KqfrNpazWhUkUybFKR+tPsbZm7lMKUXohbdy+Z//" +
        "rGSvvjha6dfXRAKMLKqzyDj3iAV/8V0Je6jQ4vIswkMFes3Fvds1/s+8ecgl6mvlgmGisyApKbfhs1mMNNoUdPPMnbqCYivuSIR8" +
        "amIgnTU1VTonqylA+aVZA6RRWWay8MNCrrLKNZCZUIpyCuqZnIJ6hBBqMZdHZISSD1/NEhk/dEMsq7RhUWq5dAIMrM8DxYtLG7Fa" +
        "U7czbNldxWzfV804B4QHGFlqClBXdJQ2VQQFEFLrm9UdUmcPq9jBgan+sfXxvY20rfo83b2hqSYESYNNQXMXH24zbPn5xYe5galB" +
        "JDK884W5Pl/kmsefkhDY6gSzOxT05ffuvTff/FjG3vWvBLm3U3MqvY5BpgAO+dNYhYUKdPZ9adLzKuO7fV81s72dvXsYjNHLswZ4" +
        "voiWRk2Sr7JpjAYWPXV/mnT3E3sEpQ1FwmCMRmSGkimT4pTxo8MVZwEx6cJo5eIxvZS1v5azX35fyuUXWds0TwY9i56dkS4xfrJk" +
        "BSr32CfG6FODrxCK5rx5iCdtjP+Tr+fwq5eOEpu/FFYucN9vx10DzfYQbu5ZxQfrVeKe/JGp0lH2OXVr5jkGDRvUdtVkQppiIv82" +
        "c93okOesaq6ntnObsyDHpSoozzGIENoiS6S6VsR3z94jfLJgqGgO7twOKqMTnox3Pyvi1IKbziDJBM17O5df+mJmC+P04O1J8oO3" +
        "J8meNlYdZfJlMcqpagdesvJop543x2E0/9EB0jlDw7r12alex6AgDWaeDB8cSh66M0l+80PXpm8GPYuGDw4lY4aFKReN6UXaqpKr" +
        "17HohstjlRsuj1WOHm/AGzZXslv3VDP7DtWpxkc882A/KdEPvUTOkF9kdVG4vu5tsnhFIbc3p+WLRycwiGMxal5/ouK0A099ag+/" +
        "/OUsydvxOGOGhZHvlo92WBt8k9Xm7aOTOqurGdRquYQzFB5rwM49ZTLSg0l7qrSeqLD5vCFlT8CvgoRShOYuzuXVXKU3XBGjBBg4" +
        "6lxOu6ikAU95aKew+NnBYpoPmoYdyKtnVnzddjOuP3acZj5afYzTaq+X+2/pK6cnmci8JXl8R45IBqYGkWdn9JMHpAT5TIwkxhrp" +
        "CzP7e7TYHMYI9Y40UK2WfL5rcoKcX2TF5ZV2nNQngPZLMpFBacE0LTGQdLYYVt/4ADotPlGedlMiEiWCDhdamIP59Ti/yMoUHrPi" +
        "tEQTvWqCf/txFBS7ekiSE3xXlfndz45yH37lur5vvipOjos20rlvtfQsHiq0MLc+uktYOGewmOzlWIKk+ACKNOtDbMJmV9CEWze5" +
        "vHg3fz2uRYBsbb1r9mSExr1AGzZVuBiL0VlmCGjtiYLE0iCj2a/lCL9vO+UizfvEGOmMO5p6bOQesTDOmSol5TY85eGduvum9JVv" +
        "uzZe1gneUfelJ234wef38861PGIiDTQkiKc5BS1jXt5YXsDpdSy98YpYTUYVjR8dQc4bHu7YuKWS/XVzJbMzu5ZR6yqamhhIhw4M" +
        "IRPPj1I629Tto9eHis5Rral9A9v1t4wGjmadZc3kMEboVS9W/BV4BmWkB5OM9GCEENLM/MzOc40bS00I9PqztzsIevGdXP7bX1wD" +
        "WZP7BNDptybJeh2DDubXMc4dbo8eb8D/emC7bvqtfeVbrvae/ekOUKqeGuvMyVOudiaiAz2xhl/9fy7ZRU/clyrfdk28VzaAhFL0" +
        "w28nXebGhHN7+W3tbN9fzQQaW/fwEtK9T/r8Iki27a1m5r6Vyx8vc61zERrM0yVzM8QzxbsWPjNYfOiF/YJzCXS7g6BFKwq5L9eV" +
        "srdfF69MujBa8aQbtfSkDd/75F5B7YU98+5kOSk+gEx5eKeueatnShF68e1cvrTchmfelSz7s8yz2wfOYXTJ2EjlkrGRysYtp9gZ" +
        "c/e7HOSueW9Ul9P/sgaEEC1+f61AKEXPLzqsuUP0x+5NkYMCfRNsWF0rYrVU5v4pQV79/J3ZNcy8d3J5tbYCkeE6+u68IeKZWKnn" +
        "HkqXRImi7ze2zGByiAS9+WEh99naEva2a5vsj7kL/XeKSrTX4iC+t5F6ag2Xq3hltdykc+PmU6zzcc3gfsEk2U8ZNggh9Oj8A9oP" +
        "uulOguTo8Qa8ZOVR7qc/K1T95mGhAn1//hApMe6fh64TGLRkbqb48rt5/BcqgaUnT9nxq+/lc0tXHuXWvj/a0ZWA1zPs2F/DzJyX" +
        "zasp/ysuiFImjmvq57BwTpNYcjiVll7xzTFu14EaZs4D/eSBqUHg4gNcd5YEIeedtxaYfmuSHGCgaOveaq9v+w+qeEeMBhYVFFux" +
        "2lHO0IEhpCtHbrlHLMyyL4pYd9k08b2NdPnLQ8Tmweks0xTMnRBjpEs/Pco5e0srTjvw6+8XcF98X8quXTbK0ZnijYpC0RX3bNVc" +
        "vMFvn53nEXuKEEInK1UFiWbX5/JVxS4P8tpLerfbO8KyGEU2E1wnTzkwoVDCSROCRJYpmvXKAX7DpkrW3TNJTzaRRXMGS7HRrhUa" +
        "WRajOQ/0k8aOCFeeX3yYdy4ChTFCzz+cLnV18VgaZLT4oyP8qu9dO+QihFBm/2DSPLbhvOFhZMkLmeIDz+0XnHO/D+TVMzfO2CFc" +
        "NKaXMmVSnDJ8cGiPECaKQtHJ03Z8vMyGS8pseOK4SBBcPYxGm4LVqjX66LORu89e98FoR/PNSkfsz0MvZqseD59h3Mhw8vKsAZJa" +
        "KirGCN13c6J87rAw8uTrObyzNyPAwKK3n8sQ9TpoSe+OCpWeWrFRBk2+oX/+s4J1LkFh0LNo4vntbyzYu5ee/vTRuX97msfe+Keu" +
        "qkYEl7EWBAnHYXTTlXHK5l1VbINKk6Ubr4hVnrgvVWor0nvsiHDy3fLRjkUrjvBfry9lZblpPj9yd4p86djITp/tNdoU9NX6Um7F" +
        "18fY024mTWZ6MFk2f4jofF48eoiZrHgtS5w574BLsCilCP3yVyWbd9TKfPnWcNFXrvCcgnqmoB0pn2q1RhBC6P0vijhJpqjRpqA6" +
        "i4TrLBKurhVR+Sk7Pl0t4jO7RFMAhyaOi/R4dUdRIljtOM9TxEQZenTpZ8DV/ky/ta98IK+Od34psCxGD92RLN81uY/cVubzoLQg" +
        "snrpSMf7XxZxH68+ztnsCmIZjN54apCYmhgI21831FslrFbiIDba0O7NzL03Jsg819JcZfTzfD2QequE5y/Nc3kv3nJ1nNyefmee" +
        "YmBqEDnYSl2u9tLdNsI+G+ERGaHkozeGidOe3stX/69ZVUykgT7571RpfAdKwgcaOTRnepp0x7Xx8jsrj3KBRhbdNbnzmS2EUjRt" +
        "zl5hz8Fatw//mot7K8882E9yF7w2uF8wWb10pPjk6zn8n04BuCFBPH1vXqbPxEiTwq9kPvyquNPPdvFHR/yafVVQbMUT79ziNX+u" +
        "J13RnYVlcZfy/d3F/3ii50RPbKDYP9lEPl84XJz69F7hTI+mwf2CyZwH0jqUQaYTGPTgbUnylCvjlHc/L+KS4oxk7Ihw8BK2womT" +
        "rsc1IUE8dVejSY2pNybKvmju9sp7+ZyzaDUFcvTuyQk+DWZd9faIs7IqMOdro/Dpm8PEGXP3CxPHRSl3Tu7T6Qj12GgDfeXxAV3O" +
        "SmAwRm89myFNfWoP7+wxEHgGPT09Tbp+YkybkzEkiKdLX8gUv91Qxi5ZeZQrr7RjgWfQO89nSPG9jbB7AgA/ExttoJ8tHC4++fpB" +
        "fsK5vZTrLo1ROlsPLixUoHOmp3kkK4plMdr01TiH1sYrOMgzNXvUvJ1aPK75ev0Jdu0G1/YLd09OULpL52wQJB2kT4yRrn1/tKYW" +
        "X2gwT//z2lDxvjl7hX2H6hiEmgrgzH04XerIbhPjJm/K5eOjlC++K+WiInR0yIAQ2D21OmgwBFrDFMjRrnhvvt9Yzs5+LaeF9yat" +
        "r4n+992RDi2s9ffmDfHJ7jM4iKO/fXaeo7331VPnU2b/EPLBK1ktxtysse+7bW818+I7uS4ex4RYI731mjio/99TBYmviO6lp9tW" +
        "n99uA2gK4NAHL2eJc9/K5ccMCyOXj4/q9O5J4Bl0+3Xx3XYSY9zkmg40cjQ0WEAhQTwNDeZphFmHeoXpaGS4jsZGGagnPD+R4XrK" +
        "cwxSqyJ6tvHtL2Xs0wsOdSm17+pp29p11BUSxNOPXh8qpiRA7ANCTQHtFacdmHoxE4JhMIqJ1J914x0Z3mQztHp/Ofn1zMPzsnlF" +
        "aXmLHIfRa08MlHpqsDLHMiguWlueKr8LkvwiK1ZrBuZxY4ARSu1roqZWfsegZ5EnjoH8zR3XxyvXXNJbYXCTEcS4SWQwGLv8GzMI" +
        "YYQRwyDEspgKfMc6cHY13iA8VKB/rRrrqLVI6MzLYMf+GuY5pxodg9KCyGuz3RcO27Sripm/JK/FNSMyQsnch9Ndrgk3t10vwl2b" +
        "d3/2efAktfUSPpBXz6QkBCroLEeSCbrotk06X8TOJMUH0O+Wd95DTChFhwstzOFCCz5eZsOlJ224qkbENoeC7HYFOySCBJ5BBh1L" +
        "9ToGhYUKNC66qbNz/xQTTU82EQaDW/IMO7NrmOnP7hPUki2m39JXHqDxsg219RLeureaOVxYj4+WNDLHTjTieouEGu0KdjgIEgQG" +
        "GQ0sDTRyKDbaQBNijDQ1MZCMyjST2GhDi0wgECQIoQ+/KubWqVTE8wZREXq68dMxHXoAlCJUUu56BhoTaaBaLfxlDhaoOVjoNkbB" +
        "FMhRU+A/U7GopNFFMOh1LGrNIxMeanUVmG1cc7bT3as6eop6i4x9Fch75HjnCqDtO1THfPZdCbtldxXTnsqoyM1haLCJp+cONZMp" +
        "k+IULR0nE0pR2Uk7jvXhjn3Dpkr2iVcP8s51pBBqKulwz40JmvRyO0SC1v9+kv16/Qn2QG4901p9E5tdQTa7gqtqRHTsRCPevKsK" +
        "of91+46LNtCrL+6t/OuymC4V9etRgsSXdKbNvSgRpJbx8csn5zpiIg1g0QGPkdbXRKfdlOhxIyhKBK345hgHI+xm06HheysubcTP" +
        "LjzE724lC7Aj1FkkvP73Cnb97xXskAEh5MWZ6VJbtV1EiaB6N4LNbld3sFVWObAoEdRoU5C1QcaWBhnVWSVsscqotl7C1bUirq4T" +
        "UXWthCtO2/HJUw5MCEXZP17odQ+kJBO04INCfuWa46ob4cz+wWTRM4NFLXqSvt9Yzr62rICrrut6TZOScht+++Mj3LLPi7hpUxLl" +
        "e29I8Ht1cTBSZxEfrCrmnDv+ThjTS3l99kAJRsf/pCebSHqyyeO7VotVxiBIuh+/bq5kZ7+Ww9vs3jlV25tTy1w/fYfupcf6S5e0" +
        "Usfp922n2ZnzsjsU2zR+Ssc73fqiNpDNrqA7Zu0W3NX4SEkIpO++mKm5uBFFoejxVw7y7qqcd3XD8vbHR7hNu6qY9+cPEX2RXg2C" +
        "RGPoBIZed2lvn57fywpFotTyfSdJEEwKAM4IPIP2rrugS7t1h0hQ1pW/6Ttz7b7Ddczjr6gfJ2DclAU4ZlgY6Z8SRGIiDTTCLCCd" +
        "wFJBwEiSKLI7FFxZ5UBlFXZ8ML+e2bSrisnOrXN5CdsdCnri1RzeHCLQnlJNujUMehY9dm+KPGfBIb70ZMs+SgNTg8jSFzIlX9aM" +
        "ai+zX3MvRmKjDfSC0RFKRnowTYgx0l7hOmrUc1QQMBLFf+bC8bJGJju3Hv+29RSr1jtpb04t8+Dc/cL7Lw0R/VU40u+C5LkZ6dLs" +
        "+9I87qYuKmnAtz66S7OBFEYDi5qXoe+uBASw9JdPXAOjoLFex8kvsuLbH9st1FslGLyznJeW5nFqYmRERih55oF+Ut9498csOgEj" +
        "ncDQYBOPUhIC6biR4WT6rX1RQbEVv7Q0j9+xv6aFMJFkguYvyePXvDfKcTbEuw4fHErWvDfK8cbyAn7VD0390S4ZG6m89NgA6UxT" +
        "RS3x6+ZKdv3vrmIkNspAn5qeJo1rpTCfXoeRXsfQkCAepSYGKhPO7YUeuTtZ3rKnmnnhrcN8iVNzy217q5k1P5ex7am91SMFidHA" +
        "IqOB9bgiPV0Dzh9fwGCM2htLQylCv2091aY/MCe/3sUs1tSJeOMW99cezK9zueZ0rYhau+YMo4eYFWc3pT+yaQ4fsTAgRoDcIxYm" +
        "R+VIISM9mCx/KUvkuM5NkZSEQPrBy1niXU/sEXYdaClKCoqteP/hOiazv+fLsbMMRgY9iwIDOBoUyKFgE09DgnhqDhZQWKhAI8N1" +
        "NCpCT2N8WCzNaGDRszP6SRPG9FIO5tUx996YKGtVjP33Z9cmnOZggX6+aLgYFtq5YNRzsszk80XDxUlTtwo1dS1tzlktSICzB0Io" +
        "Uit33h4KjzXgjl6bk1/PzJi7v80tz7oPRpPONG3zNNTHWS/hoQIEZWuQo24ycSZfFqN0Voz8LQ5YjG6aFKs4CxKEmjKAMvsHu1wz" +
        "dGAIWTa/ZTE5jBDCDEY8hxHLYMSyGHEsRhzXVDpAr2ORXte02exsNW5fcE6WmZyTZdb0UdWRY67z4fILokhYF9evOUSgl46LIl98" +
        "V8I6iVO/PTAQJACgcV55fIAUGuxZ8WAK4NBgLzQnA7qO4kaYeirrw93fkRX16RAWKtAxw8JAvPpro6Iy8qLomaUritoqQwSCBAA0" +
        "zogMM9FypUvAs7irnfP9xnJ20oRopSu6hFKE1vxSpnqM2Qdq9miSxDgjPVHRMtZj3W/l7G3XxssJsZ1/ZgXFVvzD/7nGpiTEBfht" +
        "owKCpJP8tbOK8VbxsYvP6+Uz2VpWacffujFQXWX86AgSbOLByAHdcleq1hSuI0hy56b+oH5BJCHWSItLW37+1r3VzKyXD/BP3Jcq" +
        "R5g7LlDLK+34tffzOeeO5Ag1tdo4G7JsuiMTx0Uqm3ZVtXhmDTYFTXl4pzBraoo8aUK00pGsGFEiaPWPJ9jFHx/h7A7XV80V46NA" +
        "kHQ3Xnw7l/fW3875eYLPBElOfj3z9IJDXjkzXL10pNhckLAs7jGl133Jf74u5gIM3uk2etGYXl6pfdLdkWT1goi+gMEYPXpPijRj" +
        "7n7B2V3/4x8V7MYtp9hRQ8xkZGYoSetrItERehoWIiCdjvm7L5TDQfDpGgc6UWHHuUcszJY91cyuAzWMc7+WMzxyd4oMmXHa5MoJ" +
        "0cq3G8rZndkt437qLBKes+AQv/A/hdyF50SQrAEhpG98AI2O0FOj4Z+0X2ujjMsqbLiguAHvPlDD/Lb1FGtpUE9szUgPJjdNivVb" +
        "hVoQJACgcT79tsRrlYriexuk9GQTDLLGuGB0BHl8Wqr8+rICzrk0uCgR9OeO04yap6OjYIzQzLtS5MvOj1Rg1LUJy2C05IVMcepT" +
        "e/7uRt+cqhoRf/XDCfarH050yU4MSAkiy+YNkXjOf0HIIEjasWDhuwA+eT4MPCD/eCS0uQZvuyZeTksMJE8vOMSXV9o9fpdREXr6" +
        "4iP9Ja1nmXQHvO35DTCw6OPXh4nLVxVxyz4v5jzZHZ1lMbprch/5/lv6yh1prAqCxA8IPIP6JZlI7hEL092/S78kE9EJDHKIYH+0" +
        "SFpiIDUFcMidOxXwDsEmnibGBVC16pWeZtigjsVpjMw0k59WnOtY/8dJ9svvS9mDefWM0oX0cAZjNKhfELnhiljl8vOjupxGDPjw" +
        "Zc1h9O+b+8qTL4tVvl5fyn67oZwtdSps1hHiog30ygujlesnxihaCZrHCCE0ODHw75vZ/9NFPeKMv8GmoF3Zrrn240aGw9sYAIBu" +
        "icUq4x3ZNczhQgsuPWnDJeWNuLpWwnaHgmwOBUkSwTzPUMP/6oCYQ3gaG2WgsdEGmp5koiMzzMQUyEGgeQ/hRIUN79hfwxQUW/Hx" +
        "MhtTVmHHDY0yarQrSBQJFgSGGvUsCjByKCZST+N7G0lKQgAdkWkmvXvp/T4PMi7d8HdrhewiK+6xggQAAAAAAO3iLEgYGBIAAAAA" +
        "APwNCBIAAAAAAECQAAAAAAAAgCABAAAAAAAECQAAAAAAAAgSAAAAAABAkAAAAAAAALgIkuZ5wQAAAAAAAJ5GTWswCDUVJIHhAQAA" +
        "AADA15zRIEx7lQsAAAAAAEBXcacxGGeFAgAAAAAA4Auaaw8XEdK8rw1C0NsGAAAAAICu4+wZcXaEtClIQJgAAAAAAOApIdJuQdKW" +
        "MAEAAAAAAOgs7kJEmI5eAAAAAAAA4EkxglArHpLmgLcEAAAAAABvCBEAAAAAAADN8P/x0XjXSUjtswAAAABJRU5ErkJggg==",
        "iVBORw0KGgoAAAANSUhEUgAAAjAAAABOCAYAAAA+Riz3AAAhD0lEQVR42u2dd3RU1fr3dzlnSnrvhTRa6F1AwOtFRbCCIiiIwCso" +
        "VxQLoqL3Wig2vFhpNhThhwUBL6CACNKktwAhBFJIJX0mycxp+/0josnMmUmblvB81nIJyTBz5pxdvvupCAEAAAAAALQxcFNe1CPB" +
        "h8GtAgAAAADAFZy6bGxUn2AQLgAAAAAAtDUhQ0C8AAAAAADgidjTIripLz65baQJbiUAAAAAAM6k523bdWo/t7TGNCpgQLgAAAAA" +
        "AOBuIWNXwNQXLyBcAAAAAADwJCFTX8QQNfECAAAAAADgadTXKqpBvGB9AQAAAADAE7ClSYilogEAAAAAAPBUrmkW0lSlAwAAAAAA" +
        "4A7UtAmB2wIAAAAAQFsDBAwAAAAAACBgAAAAAAAAQMAAAAAAAACAgAEAAAAAAAQMAAAAAAAACBgAAAAAAAD7cHAL3MPF7GosSUqD" +
        "XlRJ8d4Kz7UtTbn3SKnVBQ/qFaRwHPboa+zXPVDRaUG/A64dd31SAxQvPfWI6ztwvMzq+gb0DFQowfDwABAwgG2mPn9UU1ouNFgp" +
        "tn4+2BwX5dWmqiLPeOm4xmrhXj/cHOjPM0++xl9WDzFHh+vbZQXqrbuLqCQpDX52x82R8l/i7a5dulqT3OD3aT//EwpYumDc/bh8" +
        "kDmlg2dUPp8+75jV9R3+8SaTqwRWeaWIh96/W9tqoehh640lksRQhUG0UoX+vhxz1oH1wmUjrlT5TGcQE6FnkWE6t9x/twmYw6fK" +
        "iVlQXPZ5PIfRwF5BjX7g1t1F9NT5SswYavHDxxixQb2ClOEDQxQEAE1gxdrLnNKMJYBghPp2D1T6dguwGmMvLznLWwqU+gKmJfx+" +
        "uJTUmmSXHc31Ospu7B98Xc6fNRtz6cVsY6t2NoLr1rtbbgyTYXa5l7SMKjLxqcNWYnHV4j7CDb2DHD7G9x0pJY+qiGdnMWdqsjR9" +
        "fAfpuhIwL76dxucXm1y2IAb48Wzft8PNTbkuQWz9mPphWz76Y8MIt51qe4zaqZMV54hiR53WFy+7wH+1Icdhxz29jqKlL/cQhvRr" +
        "exvfh6svcc19Xr7eHDr4g2vG2Gvvn3PpfI0K07HtXw01O/p9U2/doXPWNTvKqrf7UAndp+J+ai4bdxRQEDDXH1fLzNeNDxBcSBY4" +
        "QrwghJDlCRhwPrUmGR1LqyBtUcC0BEO1BA8dsElIoMajXaQYI6ThiUPeB7g+AQHjRHLya2xOLUWBBuDOgOchMBcAEEIo2UNibWwR" +
        "4Mez4z/9o93HXtla6xlsASBgnA2lGA1qgp/S0uQrKwyNemS/Fu6ga9FraZu87j7dAhRJtr2iSZKCTqdXgTq7DuiW4tdsC6Kayykx" +
        "1lt59f1zvDu/C2PutUbrddTtFhpbltKaWsllV5aa4qesXdpfcMZ7EzdmrblNwDTHv715ZwGd91aa1UR8ZXZncfzoGKfODi8dRSsW" +
        "9G70wTvTt94SFs1NFa8p/8Onysn32/Ib7Oz9ewQqY2+Lsrp3S7/I5AosYh1mTUqUYiMdn7EzfnS0NLRfcIuf34vvpPGWmVw6HWmT" +
        "55ov3u5rd4yVlAt4+AN7tDBfW8fiuanitT+v2ZhLLUXhPbdEyQN7BVoJiNU/5NCzFw0NXjtlbLzUOelvK0eQv2NcNrOnJDXLN5iZ" +
        "U43vPHLAamx07+THnnr9lFsPqaUV7h23u9cNM7vblZadp26Jz8mvdenOT2n787W1CQuMrWwls6CA99MGo2+K+GujEESGLAVMbKSe" +
        "qWWmfLo+22pM3Ng/ROneyc/hcSUJsd4sIda7xYuL2sPXOcgCY0uQQrpx4wii+iMVBPeHJtUf87sOlpDT6VUNN/3OforavNi2p5ie" +
        "vWho8LOBvQKVYQPcn2l46GQ5UZsHg/sGywghHkakezl6poLY+vnU++LhBrWCNmGSLriqnv2QX2QCAdOUh6zylG35X1kbcsyaVQKu" +
        "26oLqT1RUq6eBVFU4lnZEWqW7+bMC+IhBd9+3V9sNeiH9guWdRrwOLqb6loZ7TtaqrooHThWSqqMIuxhraBNWGCO2VCwaicPT4ES" +
        "jE5tvdnmaX3YA3u0lu4PZ6H2IbZkilq8madG+QsqFjg/H+66Co0rvGrCF7OrG9wHdweIn7ERq3MsrcKj5ituhoBRmzCeMC0yc6rx" +
        "/mPWFXVvHxGuYILQmH9E2HTZ/fRrIah9J7P+f1e4mlr1R2AWFLRmYy597MFESCdsrwImt6AWHzmlvvClXzLg0+lVxBnujfYEVlmp" +
        "bVlaWBvJjmJMPeXd37dtWsxNZgVdLTNjW8+lvFL9pLb7UAl57f3zHvOlDUYJ7z+mXsPk1PlKknWlBneI8Yxq07gZCoY1UQC5mlXr" +
        "sqzW8IQYLzbyxjCZYIzefL6b6E4BExKoYder27WsUsDLv7lsd49d9X/Z3L23RsvhIVqnzom0jCrirDhNZ9VsahcC5u0VFzjFjltj" +
        "8bJ0bvU7/YT2GKDkuJW6iSsysmGB8cCvZKgWsdqw8Pfj26QFZvS0/drCq23fJfr5d9nUZFZsis6lX1zk3pvfQ/SEa1VzAdk0wDDP" +
        "M03uP1ZGNu0ssBIhj05MkEgbK46SnVeDL1w2kvwiEy68akLVtRI2mRVkFhSk0RCk0xCk11EUEapjUeE6lhzvoyTFeTNP/prvrMjg" +
        "GqvVZDLLaOHH6dzSVzxjToAFxoF8symX7tx/1e4p4cTZSvL+l5ncnKnJHmWGY6yuWRpTGFJY3d8VxhBTmE3rgfNOmk0TKgjZcD94" +
        "4CJRaVB/3P6+bU/ACKKC2oN4ScuoIqvWZ9ldU375vZhu21Ok3DYs3O2VHpsTA6M2LdwZAlNWKeB/v3fWyvKW0sGH1Q/g92SOnakg" +
        "323Lo3uPlJKWuNP9fXk2uE+QMnZUtDyoV5DiSWJm9YYcbuMOa3HZJdlXOWeRzbZjXzFdvvYymzEhAVxJ7UXAbN9bTN9anmE1QXmO" +
        "INGiUd2n67O4yDAde2BMjMdMXIUx1WZp7lmom+FCcsD2r9agbdI9cfK8mR0ddspQa1TGcwR5O6gRnSvN3i295560YJdVCHju4jO8" +
        "LDf+Zf6z9BzXIdqLdU7ydavrF6tZYFjTn5G77n91rYxmvnTCqrUDzxH05vOpgqd3k76YXY3f+PA8f/hU62IYKw0i3rq7iG7dXUS7" +
        "dfRT5v+rs+QJ4QQ79hXTd1ZkWO2tsZF6tvqdfsL42Ye0l3Iaxq198GUmFxvpxW4f0XphHxKkvW7iAD1SwKzdfIUu/Cidt3Qd6XUU" +
        "ffZmH+HRl47zBuPfRYAYQ+j1D87zlQYRg4pt2kLLmmGBwS5eqTOyjFYf2CHGq0Hn1iqDtRZyth/Z1fh6c3aeKWYDegYqI4eGKd1S" +
        "/BrUkJn87BGNLTeOs8TLlOeOarKuNKx3QQlG8//VWXztg3N8/fFmMEp4+gvH+M/f6iu4szOzugWm6QoGu0HBlFUK+MnXTvFpGdaB" +
        "0rOnJEmdEn3/utDHXj6hScuo8ig1c/B4GZn175Mak9mxZ80zF6rIg3MOaxY9lyq60wK1dvMVuujjdN6yrxnGCL0yu4vopafo9ae7" +
        "ig8/e0QjSazB8Jr35hneUC2i1tZKGtovWNm08gazsdo1hfI0bqx+7lECpqRcwK8uPcf/euCq6h2ZP6uT2KOzv/L6nK7S02+cthI4" +
        "73+RyR1PqyCvzekqhgVroVDztcmjth7bsgY08d87k7tnHLSy4Gz9fLA5Lurv4M8ylaDWiFBdu3rmTW3UaFlAzZUb68lzleS5RWf4" +
        "vCLrolxTxsVJ94+OljOyjOSbTbkNTGPllSJ+aM4R7atzuojuciepCnsbw90TLDDnMw3kif+cVG2qefPgUHnKuLgGh7eKKhG5KtOx" +
        "KVRUifip10+pihedlqLbhofLg/sEKcnx3kposBZ56znG8xhJEkM1tTIuKRdQZraRHDpZTv73WyGpf4hFCCFZZuiFt9L4rsm+Smvq" +
        "S7UEs6CgJZ9m8F//mKtqAp4xIUEa3KeuonuvLv7K8zM6igs+Sm/gYZAVhl57/zyfX2TCs6ckSa2xpCXFeTM7yzxYYBxJrUlGazdf" +
        "4Vauy6K28uJnT0mS7r6lrnLsyKFh8kv/6oTe+PA8b7mw/H64lNz16EHN4w8lSOPHxMitVYeGaqnFVXZ7pwbYPAafTq8k9RW4q1dq" +
        "W9lGbaVHk1pNkYhQEK2uXLA/+zaL+2TNZU7NbTS0X7Dy5CN1cWnzZnYUc/Jr8F6LcvfGGgk9s+A0f+BYGXl6WrLk6vglbEPBqM4L" +
        "NwoYs6CgFesuc5+tz+bUYucG9AxU3prXXfT0wN0ffs6nakGtyfHebOWiPoKtQ6eGx0jDExbgx6PkeG/51mHh8lNTk9HsV09qLEtp" +
        "yApDX23I5V6Z3dllQbHH0yrIy0vO8pevqFfcHX1ThDxrcsNU6Yl3xsolZQJevtY6S2nV/2Vxh06Wk4XPpYoJHpKxBwJGheJSM/7x" +
        "l3z61Y+5tKxC/aRACUYvzuokWsa3PDAmRg7049GL76TxlubyKqOIFy+7wH/+XTY3fXwH6Y5/RCq+Lq4PQglGXy/pZ7M8vCvrwDSv" +
        "kF3rF+oJd8TIWg1t8E79ugcojh071qfQyDAdTHYnIysM/bSzkL7/ZSZnK/B42IAQ5b353f+KxaAUo/f/3VOYu/gMv2OfddG177bm" +
        "0V9+LyazJiVK48dEy/VdhZ4zL1zvQpIVhn7eXUSXfpnJXSlQLzs/fGCI8t78HoK2DRStu5xbrfodHh4bLzXXYu7rzaHHH0qUDp08" +
        "ahVneMnG5ziaSznVePnay9yWXUXUVqbs7SPC5UXPpaqKy9lTkiSMEVqmkmp96nwlGff4Qe3U+zpIk++Jk+3tX5dd9H2bQ1yUF3NF" +
        "ZrDLBUxpuYD3Hi0l23YX0X1HSols58QfGaZji55LFfv3CFTd/G4dFi4nxHorcxef0ajFTRSVmPGCj9L5d1ZmoJuHhMmjhofLA3oG" +
        "Kj5e11cPy2YVsnOABWbWpCQp0N+5p+miEuuyA+3NheRJXC0z4++35dPvtubRgmLbGVMP3hUrPz+jo2i5eGk1BC2Z313872cX2eff" +
        "ZXOW632VUcSLPknnV6y7zN13e7Q8fnSM7Gw3sGpwO2p6cLuzlmdDtYQ27SigX36fw6m55q4dKqaP7yDNnpJkM2V6ztRkqaLKdqXX" +
        "OW+ccmn9oFAbwaUnzlaQe2+NarYb0VZhxFAnjhuFMXToRDlZvyWPbv+92KZwwRihmRMTpVmTEiV7OveJh5OkyDAde+2D81YB8Caz" +
        "gj7++hL31YYc7qG746Rxo6JkyzVOlhkaM/2AxzUN/nXNjWZXxCS6bCdnDKHnFp3mt+0poo1lXRCM0X23R8tzpiWL9gIZEUKoY4IP" +
        "W//hAPPKdVnc599lc2qdT82CgrbsKqRbdhVSSjEaPzpGfmlWJ1UTo58PzxxR3jkkSOMxm2lzCtnZMJV7nDC4WmrtQoq8DgSMICrI" +
        "WC1hQ7WEyqtEnFdYi3MLanH2lRr8yuzOol7nuNpkVwpr8a4DV8mugyX0yOlyYi/DKCJUx/49u7NorzcQJRg9Mz1F6tstQHl5yTm+" +
        "rNLaAllaLuBlay5zK9dmcX26BSgjBoUoNw0KleOjHW9KV8tCUpTmzCvHXs/Pe4ro/3YVkt8Pl1J7ZRYiw3Tsjae7ioN6B9m92gE9" +
        "Axv7Ni4VMLcND5dXrsuyquv1/bZ8WlYp4ofuipX6dAtQ7Ln9JYmhU+crybdb8qhaDRyEEBrjpCDeb7fk0U/WXOIaa4kRHqJlC55N" +
        "FW9o5PlcY9yoaLl7Jz/l5ffO8WkXrIOzDdUS+mTNJW7ZN5e4Hp39lZkTEyRP6MHlCbhMwGCM0NPTU6RjaRXE3gAY2i9YmTM1WWpO" +
        "iqWGJ2jWpETp/tHR8oerL3Ebfs6ntiw7ESE6NmOi7Uylbz8aIFwpqMWtWS0JrmtU6DkCBjV5oWYekm3RGHlF7d+FNOje33SWQtze" +
        "xvbi450k5MDAvZ/3FNEln160u0botBRNvS9emnZ/vNTURpojBoUqm1cFCIuXXeA229iEZIWhw6fKyZHT5SQ4QMPio70cvimR1mbn" +
        "OThd+fwlI7ZX90rDEzT53jhp5sQEyZFC1VV0TPBhsyYlSh+szrQaU7sOXCW7DlzVUIpRdLiehQRpmLeeIo4jSJYZqqmVUWm5GecW" +
        "1mJ7sYMT7oyVhw90zuY+bECIsnJdls3fU4rRA2Ni5CcmJ0nNDVnolOjL1i7tL6z+IYf7cPUlTi3QmbG64PdunfzA0uxqAYNQXcnh" +
        "VYv6CJOfPaKpXxpdp6Xon0NC5cn3xMmpHVuexx8apGWvPtVFnHRPnPTRV5nczv1Xaf1TY4Afz1Ys7C3Ya68eE6FnMRH6djVAmqM/" +
        "lDag6wVRUW0YGBGqbVeTs7Eqns5m2v0dJGONjFaoBBpijNDtIyLkp6clSy1x3QX48Wzx3FTxgTti5HdXZXC2+p09Mz1FUusO7RAB" +
        "Q5ruXHVFdt7sh5Ok7Lwa/POeImopXO65JUp+dEIHqa27SWc+mCCFBGnYu6sucmqWbllmKCe/Bufk1zTr9nrpKXpicpI0+d44p02a" +
        "8BAt+/TNPsJDcw5rSurFL2KM0M2Dw+TZU5KkP7N/WgQlGD0yLl4aOSRMXvLZRc7SRRUUoGErFvYWLLMOQcC4kMQ4b7Z8QW9x2rxj" +
        "fNdkP3bnzRHyLTeGy152CpBVGkR8x/87YBWstXZpfyE63FpsJMd7s/fm9xCLSszSj9vz6Y69xeRSbg35+LVeYofrMKobu7iQnbPJ" +
        "Lai1aiOg11Hk58PDxHYwT05JkqprJLxmY116qIYnaPRNEfLU++KlxLjWWxl7dfFXvnq3n3D4VDn5+sdcuuvA1b+sp5PviZMeGRfv" +
        "tA0Jq+gSdxaywxihhc+mivlFtfh0ehWJDNOxsbdFyeNHx8hBAe1n0xo3Klr+55Aw5ZtNufT7bfm0NVWow0O07K6RUfLEO2PkUBcU" +
        "cIuN1LOVi/oIDz97VCOIMr5teIQ8ZWycZK+ekbFGQk8vOG21fy16NlUMVjlMx0Tq2ZKXuouXcqql1RtyuG17iogkMbzs9V5ibGTD" +
        "/Y5SjPauH272tGfs7+eapBm3RLOmpvgpe9YNMzc1xVlRkGo9g8aqfoaHaNmMCQnSjAkJyGSWUVNN3K2FMc+qkqoWw8KYrXoXDDt7" +
        "oW4tEaE6tv6DAQ0yvHietNkFXsMTpNMS1JLic/6+PIsM07GYCD1z1j144bFOok5LWWiQht1xc6QS4IR+U/17BCr9ewQqpeWCtGN/" +
        "MSkoNuEnpzi3PQj2wCwknZagD1/tJV7MMuKBHlYe35EE+PHs8YcSpZkPJkjnM43k6OlyfC7TQPIKTbig2ISNNRIyCzIWBIZ4HiOd" +
        "ljJfbw5FhulYdISedUnyVfp2C2CdknwUV6ePd0zwYWuX9heCAvgmHZpEkeF9R6wbnJoEudHD/n+e7CK+8FgnVHjVhG3FgTk7YQIs" +
        "MDYWbVfiaPFSUGzC+46WkvOXjCQz24jzCusmXXWthGWZIS8dRd5eHAsO1LDEWG+WFO/N+nUPVHp19VcowWjlwt6CJDUUC84yDzsr" +
        "C8ld1hpvPUWtcTV6Ghgj9NWS/sKlnGrVbtSEYMTRuloYXnqKfLw45OvDsbBgLXOFKMcYoaenuabXWHCghrW2EmlTaW2LDWdV7A8J" +
        "1LCQwCCnzy5P6BJNMEZdk32Vrsm+CCEkt5U560pLvlZDkDOC2EHAXGfU1Mrou2153Pdb8+jFbPu599W1MqqulXFxqRmfu2j46+e+" +
        "Phy7eXCYMmVsnJTa0Tm9YCoNIq6sV2q/RMV6VVMro5z8GqwodTElisKwKDGkFvy8ZmMup9NSVFohoPIKAZdWCDivsBavXNRHaK/P" +
        "2lbxQmct+vUWccBJlFUK2FgvrshYY11qvbhMwOcz/262xxhCoqSgapXXbvgln/78exGpNEi4okpEJeVmXFxixuPHxMjTx3dwiOAr" +
        "qxBw1pUap5sYCMEoKd5baSzrE2i7KIyhcxcN5NxFA87Jr8VXCmtxabmAa80yMplkbBYVpOEJ0msp02kJCg7UsNhILxYbqWddU3xZ" +
        "l2RfxdOKJcJobSLfbc2j76zK4CzLVzcXg1HCP/6ST3/8JZ/eOixcfuWJzpKjTfJffp9D1So81uePE2Vk1CP7mxT1+u2WPNoWn1mt" +
        "SUYKnFuAP/nvZxe577fl2x3Lazfl0rWbcps03tduvqL6Okl23KDbc6iEvPTuWZekO3dM8GEblg1qdTyFLDPU4/adOk97/q6qTeJp" +
        "nDhbSdZsyqX7j5YSe3WB6qH6Gn9fng3pG6RMvDNWtldlHgSMByFJDM198wxvmRngCH7eU0SPnakgn7zeS+yS7Hvd5PUXl5pxc5u5" +
        "5RWZsCgxZDLJuMYkI0O1hAxGCVcaRVxlkFClQcTllQIqqxRxWYWAS8rNqLxSxIvnpopt8R5duGzExRa1bqLCdMwRgbMAoMaVwloM" +
        "d6H9kHWlBr/y3ln+qI0Mv+ZSaRDxlt+K6Jbfimjv1ADl9TldRHeXCwEBYwfGEHrp3TSb4iU8RMtGDg1T+qQGKAmx3kp4iBbpdZRR" +
        "ipHZrKBKg4jzi004LaOKHDxWRvYeLbUqBna1zIxnzD/Of/Pf/kJ7S9+2xQtvp/EHj5c1a1JNn3dMcz2NvS++z+Y2bm9YI2XCnbHy" +
        "fBsFGAHAEesd0D7Ysa+YznsrjVcr7OoIjqdVkHGzDmkXPttVvNVNzVhBwDTCpp0F9KdfC63Ei58Pz557NEW6a2SkbKtjqJeeIi89" +
        "ZZFhOta3W4Ay+Z44VFRixos+See2723YD6a0XMCvvHeO/+xNz4op0Wkp8vXmmI83h4L8eRYSpGUhgRoUHqJlYcFalhgL1gBPZPPK" +
        "G8yKnd0oPETLnLWwtXc0PEFaLWHeeg75+XDI35dnQQEaFhqkQRGhOhYbqWfdO/lDlVTAbZw4V0nmLj7DmwXrYYgxQj27+CtD+wUr" +
        "XVP8lOhwPQsN0iCthjKNBiNRZMhklnFxqRnlF5nwmQtVZO+RUnLqfKV1FpVZRs+/mcYHBWiYrXY/IGDcyNcbcqzEi15H0ep3+wr2" +
        "8v7tbRzvze8hzl18Gm35raFV548TZSQjy4hb8r6WTLwrVr7lxrAGA4oQzAjBiJK62gF1f8aI0rr/X8t0oRQznsfIVQ31AMfTWEXi" +
        "/3062G6cg6wwlHHZ6HEDIDHOW2lN9uJTU5MlteBajHGd0x+jv+YFIXWFxTgOI0oJ47m6OeHqGMa7b4mS774lyuFqMye/Bjc1Bq65" +
        "UIrRN//t36rD2NTnj2osywrMmpQoDekb3OKNMijg+kg3XvhxOqcmXgb0DFRe/ldn0Z4bWqvBSKshzN+XRykdfNjwgSHKrEmJKCPL" +
        "iBd+nM5bdv8WJQUt+Cid37BskNkd8b0uETAGo4QHjf3N4ZOltRPwp1U3mG358GpNMjpXLxvhGveNipZaIzIwRuixBxMlSwGDUF1z" +
        "spQOPq1erOrSMNtntUZKMfLWc8zHiyIfbw75eHPM35dHQf51J+Egfw0K/vP7hwVrWXSEns17K63ZQZCekGLqLmpqZDz28T88zmVn" +
        "b742aQPzrxsfgPPp2aV1Vii1GjuxkXrW2vf1pP3rlsn7HL5/nc80ELV+Sj27+CsrF/YROK5lKiOlgw9btaiPMPX5Y5ojpxuKmIws" +
        "Iz55rpL06ur6ZwMWGBtUGSWsZoWPc0A+flS4+gm5iRHibZ55MzuKatlc+M8TMPnzBMxzhGk1BNX9V+eS02rAMgQAAKDGpRz18h73" +
        "3R4tt1S81D88TrgzRrYUMAghlJlTjXt19W+fFpi2iK+3einkP2tEtMpKcjq9SnUX9ve9Pkycf1qwIH4GAADAgdhqYuyo+i223keS" +
        "3RP2BcdZG3jpKVJzFW3cXkBbk5ZmMEp40ScXVF0avbtC8B8AAADQMuKi1D0Em3cW0NZmmTFWV7xR7XfxUe6pFOwSC4yXnrLlC3p7" +
        "XNXWxkr3jxsVLS36JL2B2BAlBT364jHNjAkJ0kN3x0n2mlBaPvzfDl4li5df4K8UWNdb6Nc9UOmU6AtWCcAmufk1+Jffi51SVFCr" +
        "IWz4wBAFIYR8vDnmiQ3i/Hw5mB+AOw6zbWb/6t7ZT+kQ48UsqzcfOF5Gnlt0mn9+ZkepJU0vC4pN+K0VF7g9h0qsDu+RYbr2nYVE" +
        "KUZD+wW3OevCA2Ni5F8PXKV/nGhYs8RkVtDSLzK5z77N5m4eEiYP7BWoJMf7sKgwHfPS19WBqTXJf5UBP3qmguzcV0wv2ygJHhyo" +
        "YQue6Qr1PQC77D1SSvaqNIVzBMGBGrZn3TAzQnWxSNdzgzgAaKv7F8EYPTM9RZz96kmNpcVl6+4iunP/VTqod5AysFeg0inRV4kM" +
        "1bHgAA3SagnjOYJESUFms4JLys0or8iEz2cayP5jZeTI6XJiq3ny09NSJErdE74JMTD2bg6H0dJXeggzXzquOXHOOg/eUC2ha20B" +
        "WvoZIYEatmJhbyEmUg8bBgAAANAq/nFDqDJ3Rkfp7eUZnGU9KEFU0J5DJUTNktJcMEZoztQU6fYR7itkBzEwjeDrzaHV7/YTHn8o" +
        "UXJ0B+0Rg0KVDcsGCeA6AqwXB6jqDgBAy5h8T5y0anFvobGaUC0lIlTHVizsI0y7P15y5/cEC0wToBSjWZMSpQfGxMhfb8ylG7fn" +
        "06ISc4t2GG89RSMGhcoPj42TU1P8IGgXUKVbiq+yeSemsgzaFgCA5jOwV5Cy7fMh5i27C+m6zVfomfQqIreiuy3BGHXv7KeMHxMj" +
        "jx4R0eq0bIcc9BBCqEfC39k2J7eNNMGjb5yL2dX40MkycimnmmTn1eCiEjOurpXrOiArDOt1lHnpKQoK0LD4KC/WIcaL9erqr/Tu" +
        "GqC4y18IAACAEELGGglt292wmCbPEXTXyEjoMdFOMRglfOhUOTl30YCvFNbi3IIaXFYhYpNZRrVmGYmignmeML2WIp2WoqAAnsVE" +
        "6FlMpJ51SfJlA3sGKb4+7g2k73nb9r+6nJ+6bMQgYAAAAAAA8HgsBQzEwAAAAAAA0OYAAQMAAAAAAAgYAAAAAAAAEDAAAAAAAAAg" +
        "YAAAAAAAAAEDAAAAAAAAAgYAAAAAAKCZAqZ+njUAAAAAAIC7UdMmBKG6gjBwewAAAAAA8HSuaRbSVKUDAAAAAADgamxpEmKpaAAA" +
        "AAAAADyR+lrFSrTU74uEEPRGAgAAAADA9VhaXiwNLY0KGBAyAAAAAAC4S7g0WcA0JmQAAAAAAABcha0QF9LcfwAAAAAAAOBO8YKQ" +
        "HQtMfcAaAwAAAACAJwgXAAAAAACANsv/B2/Ra1x5Rt8mAAAAAElFTkSuQmCC",
        "iVBORw0KGgoAAAANSUhEUgAAAlcAAABOCAYAAAANfTP+AAAeyUlEQVR42u3dd3hUVfoH8PfcMjMpk15ICCkQAiEhhBKaUm1YcFF2" +
        "FV1/yuoKu4ruWkAF1gYKKCou6yIguhaKujZkVRTRVepSEogBhBACCYT0npm55ZzfHzGYmbmTNjXJ+3mefZ59YkgmM/ee872nvAcA" +
        "IYQQQgi5DOnIN2UkBTJ8qxBCCCHU2x0909BudiIYqhBCCCGEXBeyOAxWCCGEEEKd01ZOIh395iNfXWXGtxIhhBBCvdWwad8YtL5u" +
        "O4rVbrjCUIUQQggh5DhktRmuWgcrDFUIIYQQQh0LWa0DFqcVrBBCCCGEUMe1zlGaC9px1AohhBBCqG2O8hJnm7YQQgghhFDnteQp" +
        "rqMpDCGEEEIItZ+bOHxbEEIIIYRcB8MVQgghhBCGK4QQQgghDFcIIYQQQhiuEEIIIYQQhiuEEEIIIQxXCCGEEELdnYBvAXLWroOV" +
        "diF9/MgwyhHi1dd1qrDB7gX0jw9gPEd61ecjKxT251TbfUaXjwqnePV2/TrXiRyMHhbaLd9DVbWvG83zzt8X9Q0K2ZtdxZ0qbCCn" +
        "zzWS4hITaWhSSJNJBbNFJXodxwL8BQj0F1jfPgY2ID6QpSQFsnHDw6gxUMBi1m702Y4Sfs+hyi4PqNx4RYx6WTdpMxSFQfaxGru/" +
        "NSvDc/er18JVQ5MCjU2q1d0c4M+zQP/ulfeqa2Vy9EStXas0eICRRUfofaqxOHC0mps9/5CuM//m3ZdGSSPSQ9q8IOcuyrb7mYc/" +
        "n2rW67wbYmbM3ae36yA/mGQJDRZ7VSNeW68Qrc8ob/uVPlEweOKsH/SV1ZLVxfLp2rGWgYldPzlCURgwYCAKHe9LHlp6VLRYqNXr" +
        "+OeSTMnRdR4eqmM/bJloceV7QRmDQ7nu7xQyrvvWYPu1/26ZaIkI1bGuvOavvi/lP95+gT+QW80piuMfUd8IpKJaAgAgeafqAKCs" +
        "uSMSCGQNDaU3XxOrTpscrXr7wawnyv25jtu28yLf1X+flhLEuku4qm9UiFZf58k2z2tJ5s0PzgprN5+x+v333JKoPHxPstKdLtgT" +
        "BfXkvidz7D7E5QvS5OlXxKh4S2v7fl85l3uyjmMuuFXvmNFPDQvRddvAdOCo/ajSyKEh7Y78af27Eekh1JUjcz8X1JMTBQ0co86/" +
        "vVeMj3Lr6MSZokay8bMi4bt9FVxZhYUwYBAVrmdTx0XSO2bEK4lx/m3+7h8PVPIms3dvWVlm4O1OoTN2HazkVqw9KRaca3TqolMU" +
        "Bnuzq7i92VXcmk1nhAVzUuQJWZ7pyHfuLefmL8vVmS3u/3UGPQcrHkuXr7wsqtf1DZQxeGl9vkszx/w5A302L+C0IPKKR57/SWe2" +
        "uKZ9uXZytBoWouu274VWZ9qRkT+tf3fg0ylmfz/eZa/trvmHdPUNikvSWlpKkMUYGOiW93DLtmJ++ZqToqxYd5ClFRay+fNi/uPt" +
        "F/gFc1PkWTfE4QOPCzAG8I93TwtrN50RmIvjcsG5RvLnv2Xr7rklUfnLHwYo7h7FyjtZx3kiWAEAmC0UDuXWkCsvi+p91wwF+NdH" +
        "ZzFcoY5paNTueKprZRzXbrORwT6uO3BVsHKntz86J7yw7mSbbZlForBk9QmRUga339gPLz4nrX77tN3MQwu9joOJoyPUcSPC6MCE" +
        "QBYX48eMAQLT6TiwWCjUNyrk3IUmcvJMA9mXXcXvOljJSTK1C29vvF8oKApzewfKPDzmzQC8ck8tvn+QvPj+QTJevRiuuoUzRdrD" +
        "4SVlvjeKP3RQMP3yrfGdWiMSHWHARabIZx04Ws299MapDrdjy9ecFEemh9BB/Y14XXfR/pwqbt0W+2DFEQJ33NRPmTMrSXW0rtHf" +
        "jwd/P55FR+hZVkYo/P43/dSqWoms31LIv/dJkUBtks6/PjorZGWE0MljIz261sfP0Pw6nX6INKuk0YRZHsMV6rT//q9Cc8Xsd/vK" +
        "+QVzUxRfWpdp0HMQH+vvs51KSFDXFpoLPA4SepIxoGvNhqt3aVLG4Jm/nxBVm/VgBj0P0yZFqwAAX35/kbdIv/bLKmXw7OoT4sZX" +
        "siT8JLvmjfcL7aYCOUJg5cJ0+ZqJ0Z1OEmHBOvbY3BRl+JAQ9shzuaJtwFr/fqEweWykRz+v22/s55L1v+98ck5Y8fpJj/Sz5y40" +
        "kWv/sEfvreviy7fGW9rqXwgHMHZ4mMOQfOJ0Pamps57xMQYKLG1gULd8EMJw5YTDP9VwOcdqNcNVUYmJ7D5UyeF2947buXGCRa/D" +
        "0ms+/0CxZaLZFz6nnXvKeduRY38/Hja+kmVJSWreaXjb9Dj1zkcO6loHrJxjtVzeqToubWAQ3put7D1cyQUFWj/gZAwOZq1HoUxm" +
        "FfYcrrL78KdNilK7Eqxau3pClDr9ij7cZztKrBYN5hyr5apqJRIWrMPRxm6MIwQ2LB/hMCTPWZSt232w0up+HtzfyNr6NxiueqC6" +
        "Bpk88WKe2Nb3PP3qcfGTNWMlb9RvYQxgtxM1TdrSGwJj2jU7DFpf99VdW73R1h0ldtf3vP8boLQEKwCA9JQgOmdWkrL6ndNWbd3H" +
        "X13gMVxZe/wF+/bsjeUjpHHDwy69n8UXTUS7TYhwyXs5aUwEtQ1XAADFJSYMVz2cVgkPlXbfjxzDVRc0mVR4eGmu6KihaVFSZiZ/" +
        "XXpU/PtTw6QAF+7g6ghKmWb9KVfAgIHc7aElR3U6nfU988g9yXJLnR1FYbDncJXVNxj0PPz2ur52Uzm33Rinvr7pjNB6J6HW6Avq" +
        "OuKid9NRIVOCda/aFeAnwA1T+6je/P3OqK6ViP3XHG8MyztZx2kVigYAaDJ7f50bhqtOKq2wkPufyhGP59fbNSdTx0XSnXvLrb6+" +
        "L7uKu/ORg7p/PD1MjonCxeHeVl5lAUm2LhQZEiQynI70LWeKm+wazdpWOxePn67nbGtSjckMpVoPMcFGkY1ID6H7c34NVOcuNJGK" +
        "aol0pWhmb9Y32k/z/dpzqIq70QV1/fYc0g69fft4tu3c+Nk54aOvzjv9RGyRqMdSYXiojq14LL1TuwEVhYHJooIkUSIrFASBA73I" +
        "gcHAsc4U4HV6MIAxKCk3a/S3ZqKqTDN0f/F9Kefq0g4YrryAMgYf/Oc8v+rNfLG+0X6d49UTotRXFmfI85flil98X2p1U544Xc/d" +
        "OGev/sG7Bsi/n9EPqw970U1/sq/a/s9nM6VJYyJwiqgb+bmg3u4mGpnuuIr5SJtwBQBw7FQdmTg6AsNVJ/j78ZCVEUptC9h+8d1F" +
        "/qrLo+gV4yO7HLB2HazkPtpuH2gyBgdTT08Jmi0UzBbaYxpqVWVw4Gg1d+RELZd3so4UlZi4skoL2C4gt30oiY7QQ3ysPx0y0Mgy" +
        "U4PpqKGhlHfDBqLj+fWcVtmXJpMKR47Xcu2dEoLhqptelF/9UMq/+eFZ/sTpes0on5URSpcvaH5iWPpImlxeJRHbxqfJpMLy10+K" +
        "H35xXrh3VqJy3ZQ+am874w513LOrT4g8DqY5dPa8/chWcmKAwwa49TqsFufbmdbvbbauH2cJC7ZeSWAMsF8vOntmvHLgaLXVN6qU" +
        "wUNLjoqzfxtP7v5dotqZnb+19TJ5699n+bf+fVbQWncze2a8W+d4PP2sSwA8FhSraiSybkuh8Pm3JVxbQcrR51JbL8PJMw38jt3N" +
        "xxSFBInsusl96L2zEpWocNcd77Zjd7nD1u7znSU8hisXNJjf7il32+KkQf0DaVwfvw5dEKcKG8iX35fyn+0o4S+Wmx1elFdeFqWu" +
        "eCxNbplW0us4eH1ppvTEi3ni1z+W2f0tp881ksdfyBNXv10g3HRNjDr9ihi1o6+pM3iewIFPp7S5Nuq+J3N0tiEwMzWYrl82Arep" +
        "e9mnX1/ge/PfP/2KGDUkyHp9dVKr42suVljs7snYNqbdY6Pt/9v5UnOvCFeUMTh33kSOn67nAvx4NnG09ihtsFGEjpy7OXlsJJ11" +
        "Q5y6ZVsxbxuwNnxwVnj3kyLh8lHhdExmmDqofyCL6+PHAgMEZtBzYJEoNDQqpKjERE6eaSD7c6q4XQcrrcpltDZzWqzTuxDbk5wY" +
        "yESBA9vq/u6gEzkYOjjYI+Hqv/sruPnLcnWurLNVUyeTTVuL+I+3n+ef+kuq7Iqp4IYmBTZ/XuSwvftkewl/76wkJbabLavxqXC1" +
        "Y3cZv2N3mds6lUX3D5IdVWc2W1Q4mFvD7Tlcye06UMmfbuesLJ3IwQN3DVD+8NsEu1pWBj0PLy/KkDd/XkRf3pAvap1Xdr7URP7x" +
        "ToHw2rsFwrDBwfTyrHA6fkQ4TR8U5LKz4do7BkVreJdwBPz9enW/DgC4aN/b7rklQWnr4Gatp3DbUZfWIkLtn7Lf/0+xsP2HX6fw" +
        "ffnUgCaNDlJWKDFbKEgyBZNZhepaiVTWyKSqRoLyKgspLjGRwvNNpLC48dLxLrfd2E91FK4644k/D5IlmcLH2+0fAiSZws695Zzt" +
        "+tPOuunqWPVvDwx2e0XxaydFq9dOiu5RlT6P59dzDzx9RKe1247nCYwZFkpHpofShDh/FhGqY/5+PIgCxxSVEZNZhaoaiRQWN5Gc" +
        "47Xc3sOVnG34NVsoPPFCnhhsFNkkJ6+nVW+dFts6CUJWKCx8MU/csGKE1LpvfPieZOXB2QMUR+3D1N//qPfmZ4DTgr84nFfL3f9U" +
        "jq6tE91bXD4qnD42N0XuHx/guGAaAbj9xn7qlLGRdPU7p4Vt317ktS50xgByjtdyOcdruTfePwvvvTxKSk02emQIVGvtWJNJ7dFP" +
        "88sWpMm2u1rSU4J65bqbF9fZVzafkBVO2yr05yp1DTKprpUhoW/Xito2NtlfuwH+jitqa01vNZnUbnO9Z834zuBTT+UCgSUPD5FH" +
        "DQ2lL204JVRWSy57H8NDdezhu5OVGVfHYmnzLnrzw0LN/iYzNZiuXDi0rc1Vdl+vrpXJk68cE7XC8usbzwiTRkd0eabj2z3l/Oat" +
        "Re0+zR84Ws0tW3NSbH18D88Th7tLdaL311R4LVz52pru8SPC6POPpsmPrfhJdHTW1PiR4fTeWxOV0cNCO9z5xEQZ2POPpslzb0tS" +
        "3v3knPDpNyW81kgWIQDL5qfJngpWAM1z6naBq8E1D4qLXz4m2g7ATR4bST3xhGi2qGDQa9+vE0ZF0I5MfXhb5pBg2t728+y8Gqda" +
        "EK2dNsZAQXEmXDHWvA26ulYiVTUSqaqRoKJaIhdKzeRCmZmcLzWRs+ebSGW1RK66PEpd9beMLl1wsmz/Etva3eQLjW1P9JurYtRr" +
        "Jkapm7YWC599c4HPP9vY5ZY9OSGAzbg6Vr1tepzi6P51hQoXBkFXCQsRmSs3OhVq7LYFAJh7e5LS2V3rocEie+SPA+Wde8vtRoLO" +
        "FDV2+cbal13FLViea1dbLTXZSMNDdLDroHWdxpYQtvC+FLk7bArzWrhKTTYynciBJPvOOrXrp/RRK6slsmLtr8cVRIbp2fVT+qg3" +
        "T4tVB7QxUtWehL7+bPG8wfJf706Wt/9Qxn/+bQl/MLeaawlyD941QLl6QpTHntQkmUJpuf26lZJyM6lvVLp8xEmLL767aNc6RkcY" +
        "2LWTop1+7bJCobxKImUVFnKh1HSp0y4sbiL5ZxvJlLER9NmHhnTrA0rfXDFSaq88hKNCp+42bfZuPaUMKANgjAGlzet6FIURi4UC" +
        "9cBJuFq/oa1aSxzOdAMAgJ+ec/mHY9DzcPfvEpS7f5egFJeYyO7DlVx+YSNXUNRIzl80kUaTCiazSiwWCjodB/5+PAvw46FvHz/W" +
        "v18AS04MoONHhNN+MX5uv3BUlcGkWT/ofe1z2blxgiU6wnULxONi/Nix/Hq7r3+8/QI/JjOMdqb0DGUM3v9PseYd1C/Gr0sd+PYf" +
        "SvmFK/PElunq1qNRi+8frMRGG9itD/xPV1Zp3Udt3lrE5xc2kBWPpcuufL96VLi68rIoNXvbVJ8b9r3z5njFZFGhsUmFyWMiaGZa" +
        "MHVlSg70F2DmtFh15rRYtaJaIjv3lHPlVRYy57YkxZN/57H8ek5rASdjALknarnxIz1fhX3xS80Vols6a0oBKGVEVig0mVSoa1BI" +
        "RXXz9mGGG+i9xrbB80rDpTEdIMsM9DrtlyZpLJgmpPlIjksdrw9UgxYEAhwhTgfUAD8eYqIMLC7Gnw2I96eD+xtZRmowdcfmGdtO" +
        "/dbr41QAwCk9L7prZoL6za4y3vYy+mZXGZ+dt4u78rIomj4oiMb18WOhwTpm0HMg8ARUysBioVBTJ5MLZWZyLL+OfLunnC8u0d5Z" +
        "e/ctiZ36nM0WCqveyhff/eScZlhbMCdFzhwSTAEA1j0/XJqzMNsuYB04Ws3d8Mc9+tkzE5TZv01QAnx0jTCuudIw10NBJyJUx265" +
        "vq9XGqF92Y4rVH+9q4z3RriyrQ+GejbOiY0bWtNGFkklep32yIzJbF+zaOq4SPXvTw27NMI56jffGUxeruzMcwSWPJwq559ttHqA" +
        "IOTX/wk8B34GHvwMPDPom/+/Qc9DsFFgkWF6FhmmZ7gppXfLTA2mLzyWLi966ZhoOztUUS2RLduKedgGXb5IOEJg3l39lc4s89ix" +
        "u4xf8fpJ4UKZ9i7d++7or9wx49cNZwMTA9nGVVnSnIXZOtszRJtMKvzzvQLhrX+fFa6ZGK0uum+Q7GvXPIarXoixtrf6f/l9Kf/4" +
        "n1Jkd657QN7XkR2RBj0HtkP3nQtBHESE6llMlIH17ePH+kYbWHysP0tOCGDJCYFd/sHBRvt1czV1MgQFah/3WVVrv+Y2PFTnk58L" +
        "LuRGrnDdlD5qZloIXfNegfDlf0t5Vzw48ByBSWMi6J9+n6R05GxOyhhs/6GM3/BBIa91qknLz3x0zkDlzpvi7QY1YqMMbNOqUdLT" +
        "r56w2tn760OTCuEhOp98mMBw1Qv9eKCCKypxXECxoUmBLduKhdkzE7o8gnf486nmtub1XTH10SLQX4C4GD/av58/G9TfyCaOjsDO" +
        "yUVeXpwhtRTP5Ujz7hxRIIwQ0jytxhEQheav60UOAvwFFmwUISxEZGEhOhbo754mJjLMPhhVVEkkPlZ796HWVGZ4iB4nl9uhqgwy" +
        "rvvW4Guva9sb4yxJ/Tq/BpbniVNlVppMqubOzU/XjrW0VTrEW2KjDGzJw0PkRfcPkncdrOQP/VRDjp2q584UN5KqGqnd5RUhQSKL" +
        "j/VnqQOMbHhaMJ2QFUE7UyAWAOBQbjXnKFhFhevZi0+ky6OGOt4kFhQospcXDZW3jYukS187IbQu23DV5VHqQ3cnK75473gsXLVV" +
        "x8JbAn/Znr37UKXPbSUaPSyUumOHk6oyWLn+lNje963bXMjPnNZXcXZhuyNXTYhSc47Z73bjuF86cJ6AKHJg0P8y9aHnISRIZJHh" +
        "ehYdoWdR4XqIiWweDenszY46btLoCDpptO8dDdRXY+1QQVEjGZEeovn9+RoHvGoVFkWoJzLoebjysij1ysuiLn1NURhUVFuIyayC" +
        "RaJEVhhwHIBO5JgxQICQoOa1WM7gCIHF8wbLYSE69tq7BVadyaQxEXTpI0Pkjh5tdMPUPuqErHD65odn+U1bi4T+/QLo8gXpsq9u" +
        "HPRIuFJVBmNnfu+TOzQiQnVs7qJsnS++Nnfshnj743OCbYFUwy/BpXUl+tp6maxcf0p85q+pbtl19/KioTIg1EUDE+2nFI+dqufg" +
        "Wu2F1MdO2T85pw4w9tpwhUVykSAQ6BN56QHDrffCfXf0V8JDdWzp6p/FhL5+bP7cFLkrD23BRpE9dHeyctcvRyI5G/66fbhCvuFg" +
        "bjW36q18u8/81hv6KukDg9j85T9ZjWj9+8vz/NRxkSoeaozcacrYSFpbb5212xsxHTY4mPE8AVX9tU+wrYvTgjGAPYet/5socJoB" +
        "zdfICoWb/7xfX3Cu0a3P56nJRrrl1dGSIPS+4xY3bS3in3vtZ9GZnzFj7r4ODR4YAwRYsyRTGp7mmrPyVMpg4q2+V1ri07Vjpcgw" +
        "68GBW6+PU4cOCmYpiYHU2evM0wd5Y7hCDp0pbiIPP5crtu6MAJrn1OfelqQGG0W28bMiPud4rVUn9NgLP4nvrBwlaR18i5ArdGV0" +
        "1BgosBFpIbT12ZjnS01kX3YVZ1sE9ft95Zxt4cisjBDaHYJERZVE3B2sAJqPS7lYbiZxNrWmOI7A2ueG+9xZo61GXLqV+kYFDufV" +
        "cq4KV8C0j4LyNurgrxvioSLZIUEi2/fRZAuGK+RWp881krsXHNJpHVGxYG6K0rLz6rlH0+RbH/ifvqHV0SL1DQq594nDun+tHCW1" +
        "Pji3p3NUoLO3TqdYJAojpu/0yMLmAfEB7IN/jLG0N+Q/dVwktT14/OUN+cKmVVmXRmDMFgqvvJlvNypx7eQ+3WLTA/VgQTet30VI" +
        "83Ff2Iq6DsMifZecOF3PNZncfytyHAFnioD7bLjieQKbVmU59fRz+18P2K2LeuHxdNmZonhhISJzdvcIgHZ9nE2rsqRhqcFeb5T2" +
        "HKrk5i//SdR6urluSh/1N1f+eqp5Ypw/W7YgTXrwmSO61vd/RbVEbnvwf/rn56dJU8dFuvxvskgUHn0+1+7zXXjfIDkmqncuOvZU" +
        "kPHVh4HzpSbSXmN40zWxyj/fKxBan5GZd6qOm7MoWzf3tkSFMYDX3iuwW2MYFCiyqy6Pwh2lCAAA9LrmNaeu/rmKwkhDk4JvcBsW" +
        "rjwm/lxQ75GRtwHxAWzr+nEeG83y2MiVO4JGSlIg9cXtr75ApQzWby4UXnu3QNB6Ik0bGESXPGQ/HTN1XCT9y+xkxXZtVn2jAg8+" +
        "c0Q346pYdd6d/RVXDsurKgOtQ0EfnD0AP8heinagWroxQIA7ZsQrazZa70Lan1PF7c+pcrhJ5c93JKnu2gXrCWHBOvbqkxlObQiZ" +
        "9/QRUets0d6o5cQMV//cXQcrOXdvlnLF4EBvUXzR5NHrHacFe6Dj+fXcU68eF/JO1mnOqyTF+bPXl2Y6LBJ676xERaUMVr992ur6" +
        "YAzgk68v8D8cqOC2rhsnYQkE5G1zb09Udh2s4HJ/ruvQtqGsjFB6+/R+3Xo4QRQJjEh3bs2OM+vNduwu4+cvs978MmSgkW58JUvC" +
        "KxL5Kk/PxmK46mFq62Uy7+kjYuuyCq0NTAxk654fLoWFtL3b4k+3JymRYXr27OrjoqIwq9GC157JlLtDsOouT3TBRpG5YhQhwI8H" +
        "g8E9W5NFkcDyBWluKZ/x+At5Xd6pJQocvPrkMPneJw7rTrez8DttYBBd/dQwuTfuiHMlSpsPfm9Nlrvvc1ZNnUze/LCQr290bS3G" +
        "i+UWvNB6MQxXPUywUWSbX82S5j19RLQduRqTGUZX/W2oHBTYsWA0c1qsOiAhgD289KhYWmEhxkCBvbFshJyeEoQLXF3og9WjpbPn" +
        "m4gz3RMBgIQ4f8a5qaIeRwhMvyLGLeuUnAlXAADREXr2/urRlpfeOCV++k2J3TEfgf4CzJoep8y7s78iChxecMjKjt1l3IYPzvaY" +
        "vnDDB4XC2x9bH4wcYhTBk+uNOurjNWPc8prOl5rI1Xfu9mqJCgxXPVBUuJ69s3KUtGhlnvjVL+cx3XlzvPLoHwcqPN+5zjczNZh+" +
        "8vpY6YV1p4Tbp8epab0kWHly1Csuxo/ZboFHneNn4GHxvMHyQ/cMlA/lVnMth8PGRhnY6GGhFM/JRI7YjsK5m7srijc2qWC7M1xV" +
        "cYsihivkEgY9BysXDpVTk41sUH8jnZAV7tQhuc89MgQrqiOfF+DHw8TRWPQW+Wq7zMOQgTjyj+EKdWuEAPzx1kTcC4wQQp30yuIM" +
        "+eoJWLIDdQ0uQEAIIYQQciEcuUI+a+/hKv5MUZPL1wqMygih3eFsKoS0yAqDE6frnXowtj0Gy1m1DTL5+scyty1sCw/VsZHpITid" +
        "5gR3VkLnOOLThyhjuEKolRVrT7rl+vzXiyOlsAwMV6h7qqqRyMz79ut86TUVl5jIQ0uPiu76+WOHh9ENy0d4tI7WktUnhBfXuacN" +
        "mj8nRfHklGNNnUyyZnzntlMfkhMC2GfrfG83IoYrhBBCyJdCbK3ktn19TSZcCovhCiE3I1hqD/mAg59N8bmis5wHb46O/q6edr+S" +
        "HvYHYXvqI/cuvgXI2/wMPKQk4RmRCNkKD9WxhL7+br83kuL8WVSEvkO/p398AO3OZzPaSh1gZAF+PacOWmqykelE7Nq9HnIBADJa" +
        "dWxHvroKD4FECHmM1hmYyYmBVK/DDgIh1HlmC4X9OVVWDQjHEXCm3mN7hk375tKatqNnGghOCyKEvCoNj1NCCLmQQc/BpDHeLSaM" +
        "j4YIIYQQQhiuEEIIIYQwXCGEEEIIYbhCCCGEEEIYrhBCCCGEMFwhhBBCCGG4QgghhBBCjsNV60JYCCGEEELIMa3cxAE0VxPFtwch" +
        "hBBCqOta8hTX0RSGEEIIIYTaz0ucbdpCCCGEEEKd0zpH2QWq1oc4A+BBzgghhBBCrdmOWNkOULUbrjBkIYQQQgg5ngZsN1y1F7IQ" +
        "QgghhJDjJVVcZ/8BQgghhBAGK8c5qUMBCkexEEIIIYRw8AkhhBBCyOP+H96szSgjI57MAAAAAElFTkSuQmCC"
    };
}
