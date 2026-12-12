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

namespace FinalEffects
{
    [AddComponentMenu("Final/FinalLabel")]
    [DisallowMultipleComponent]
    public class FinalLabel : MonoBehaviour
    {
        private const string SceneName = "Final";
        private const string GroupName = "Final Event Labels";
        private const int LensEvent = 5;
        private const int PuddleEvent = 6;
        private static readonly string[] EventNames = { "경보", "장비 파괴", "교전의 흔적", "돌파", "작전 완료", "조명 파괴", "잔여 물 흔적" };
        private static readonly string[] DefaultLabels =
        {
            "경보: 초록색 레이저선",
            "장비 파괴: 파이프 크랙과 금속 불꽃",
            "교전의 흔적: 파란 페인트 자국",
            "돌파: 전기 빔 방벽 개방",
            "작전 완료: 녹색 파동",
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
        private FinalMissionComplete mission;
        private Transform missionRow;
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
            bool hasLaser = FinalEntranceDoor.TryGetLaserCenter(hangar, out var laserPosition);
            if (hasLaser || alarm != null)
            {
                Vector3 anchor = hasLaser ? laserPosition : alarm.position;
                var alarmLabel = AddLabel(group, 0, anchor, Vector3.up * 1.08f, 17f, undoChild);
                if (alarmLabel != null)
                {
    #if UNITY_EDITOR
                    if (editMode)
                    {
                        Undo.RecordObject(alarmLabel, "Move Alarm Label");
                        Undo.RecordObject(alarmLabel.transform, "Move Alarm Label");
                    }
    #endif
                    alarmLabel.transform.position = anchor;
                    alarmLabel.eventIndex = 0;
                    alarmLabel.offset = Vector3.up * 1.08f;
                }
            }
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
            if (exitWall != null && row != null)
            {
                Vector3 towardsRange = exitWall.right;
                if (Vector3.Dot(towardsRange, row.position - exitWall.position) < 0f)
                    towardsRange = -towardsRange;
                Vector3 gateCenter = exitWall.position;
                var mesh = exitWall.GetComponentInChildren<MeshFilter>();
                if (mesh != null && mesh.sharedMesh != null)
                {
                    Bounds bounds = mesh.sharedMesh.bounds;
                    var center = mesh.transform.TransformPoint(bounds.center);
                    gateCenter = new Vector3(center.x, exitWall.position.y, center.z);
                }
                Vector3 gateLabel = gateCenter + Vector3.up * 2.86f + towardsRange * 0.58f;
                Vector3 terminalLabel = gateCenter + Vector3.up * 1.57f - towardsRange * 2.25f;
                var gateLabelComponent = AddLabel(group, 3, gateLabel, Vector3.zero, 22f, undoChild);
                var terminalLabelComponent = AddLabel(group, 4, terminalLabel, Vector3.zero, 17f, undoChild);
                MoveMissionLabel(gateLabelComponent, gateLabel, row, undoChild);
                MoveMissionLabel(terminalLabelComponent, terminalLabel, row, undoChild);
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

        private static void MoveMissionLabel(FinalLabel target, Vector3 position, Transform row, bool undoChild)
        {
            if (target == null)
                return;
    #if UNITY_EDITOR
            if (undoChild)
            {
                Undo.RecordObject(target, "Move Mission Label");
                Undo.RecordObject(target.transform, "Move Mission Label");
            }
    #endif
            target.missionRow = row;
            target.transform.position = position;
            target.offset = Vector3.zero;
        }

        private static FinalLabel AddLabel(Transform parent, int index, Vector3 position, Vector3 offset,
            float distance, bool undoChild)
        {
            string name = "Label_" + EventNames[index];
            var existing = parent.Find(name);
            if (existing != null)
            {
                var attached = existing.GetComponent<FinalLabel>();
                if (index == 0 && attached != null
                    && (attached.label == "경보: 경보 구역 연출" || attached.label == "경보: 붉은 스캔선"))
                {
    #if UNITY_EDITOR
                    if (undoChild)
                        Undo.RecordObject(attached, "Rename Alarm Label");
    #endif
                    attached.label = DefaultLabels[index];
                }
                if (attached != null && ((index == 3 && attached.label == "돌파: 가림벽 이동")
                    || (index == 4 && (attached.label == "작전 완료: 출구 점등과 개방"
                        || attached.label == "작전 완료: 단말기 조작"))))
                {
    #if UNITY_EDITOR
                    if (undoChild)
                        Undo.RecordObject(attached, "Rename Mission Label");
    #endif
                    attached.label = DefaultLabels[index];
                }
                return attached;
            }

            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.position = position;
            var finalLabel = obj.AddComponent<FinalLabel>();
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

        private static void BindWaterRoomLabel(FinalLabel item, Transform center,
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

        protected void OnDisable()
        {
            if (roomOverlay != null)
                roomOverlay.enabled = false;
        }

        protected void OnDestroy()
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

        protected void Update()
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

        protected void LateUpdate()
        {
            UpdateRoomOverlay();
        }

        protected void OnGUI()
        {
            if (eventIndex == LensEvent || eventIndex == PuddleEvent
                || !visible || Event.current.type != EventType.Repaint || string.IsNullOrWhiteSpace(label))
                return;

            Camera camera = FindGameCamera();
            if (camera == null)
                return;

            Vector3 world = transform.position + offset;
            if (missionRow != null && (eventIndex == 3 || eventIndex == 4))
            {
                if (mission == null)
                    mission = missionRow.GetComponent<FinalMissionComplete>();
                if (mission == null || mission.GateOpened != (eventIndex == 4))
                    return;
                if (eventIndex == 4)
                {
                    var terminal = mission.MissionTerminal;
                    if (terminal == null || !terminal.gameObject.activeInHierarchy)
                        return;
                    world = terminal.position + Vector3.up * 0.43f - terminal.forward * 0.21f;
                }
                else
                {
                    world = mission.DoorLabelPosition;
                }
            }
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
            bool isAlarm = eventIndex == 0;
            GUI.color = isAlarm ? new Color(0.03f, 0.26f, 0.13f, 0.96f)
                : new Color(1f, 0.84f, 0.30f, 0.96f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
            style.normal.textColor = isAlarm ? new Color(0.52f, 1f, 0.65f)
                : new Color(0.16f, 0.12f, 0.05f);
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
            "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" +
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
            "iVBORw0KGgoAAAANSUhEUgAAAX4AAABOCAYAAAAn133lAAASdElEQVR42u2deXxNZxrH3/ecu4ZEVm0STIklBCGU2lp7RNROlS6CxFL70iqjGkERKTKlH0M6ojWtMZailqJiENRQISKW2rOHLLLc7Zx3/jC57p57c7dz7n2+/3A5555z3+ec3/s8z/u874sQAAAA4FZga07+IkNGoAkBAAAcz4pwSZ312+ITQewBAAD43QmYfTAIPgAAgGt0AGYdZEr0tw4Nr4LmBgAAcBxTD2Z4WCP+tR5gSPRB7AEAALjbCdQm/tgS0QfBBwAA4EcHYEr8KRB9AAAA/qOr0aZS9Lg20QfBBwAA4K/3b8jzp2rz9AEAAAD+YkjTKVMHgLcPAADAP2pL+1DmnggAAADwV/wNCj+keAAAAFwXTY2nwNsHAABwL6+fgqYBAABwLyjdEAAAAABwTWq0njI3NAAAAAD4hyFNh1QPAACAmwHCDwAAAMIPAAAAuDICaALr6TOgP03TtPrzyWPHGWiVutN/UKS6MRmGQadPnIT2BGxG9LChat0rKysj59LOuN3zBcJvA1YlJYqlUqn6c8cWobwfIP/jbrZ6kafq6mrUvX1Hh/2mxL9tEtvq2n4B/uoFqghL0PNnz4g1x6Zdviht4O2NuWrrfx85LNH8PHrwEJkjr7/70AEJTQucdv0aXnv9dbWNFAoFKnn+XG3LlevXiWr+fic7m3WE8DvbLpwT/i7du9GbU7aJBQLb3sr8GTPl7uIprtn4tbiu5144e475ee8+lau2zcn0c+oeuay0lPR+861qWxxrK/YePSyRSj3UIjW4d1+j19y+63tJUHCwyWNDWjS3KH2bdvmi+jeXlpSi4QMHVZtzbGFBIRk7ZKieeDVv0YKiNKJfZ3HsbJr6Xm9kZLAfjX5Pxie7uLzwBzdqhG0t+pZ4s3WlsKCARPZ8p5oLRoyMHlznN620pIT8vHdfna+9NCFeNHrcexYbsLioiIyKipaVl5W79RySwOBgSjNaNO3FvoYDg4OwLa+vGb0ghIi5x8rlcru3TUxcrNC/YYBZv7cwv4DsTPlOSQhxCbtAqgdwSfwDAnADb29UXlYOjQEYJHr4MNoST/k/p9OYB3/+yULL8VD4jxw8pFq1bLnC2u+ROcAj4QrpZ8/ppbR8fHxw67Zh6pdGpVKh3y9c1Dvu/j3nvSgF+QUwY5yneHp54aUJ8SLdf8eU8zIaMlk1PE98FX5GxaCqKvuOl61YukzxMpwLwrEzpgtr/v1W5k12z48/aeW7l61cIcL4ZRSnUCjQmvgEBUIIVVdVceYh+2TSFL1ervvbvejNKdvUuf/Kigpi6Dhr+XnPXtW1/16ptfN4o1kzPGXGNHVbl5aUEIWDO2eJRILnL/5MyOUXcsLEj42+k/U9Pe16bYqiUKvWrc1SbqlUiuqS4rOEP65cYQvy842+Z527dqFFold9T3lpmUvaxS2E3xHs/9ceFUIItW4bRmkKf25uLqn5P03h1/Sadf/f4ofZwPiCPSpDaEo77Y+xfTyxzOvX2czr12sV/qh3h2g9azlPnjq84xRLJOjDyTGcFv6FSz8XOdOL/+ngfglX2qK2yP98xlWPGuFXqVSosrKSuKJd3EL4RSIh9vbxsXqgRCGXk1ojB52BIEMXrfH2Xx5OeBNK+vhqt6GnlycWCARIpdLut1Z/vV70RtOmdo/PGzVujHU7DAi47Y+uo9E5NKyKYawvdpPLZCjt1G96XzRwcBSt+c7YTbgEAuTh4eFUR4KLduGt8EcOiaYjh0RLrf2eQ/sOqL74bLHCAt1Hug8sRfF3YnPL1qGU7m9r2TqUyrqRqSW4IS2aUy1DQ+3+Q1uEttK6xvU/rjlc+BmGQVmZmUav2y483OkGLywwPu7h7++PuVAqidDLiU+L587Xy9UNGBTpgR1wj/4B2tU+9+/dY8EuPBZ+R6LrwOsKv57nwhOHH2OMevXurfckDogaROsKvyOgKAp16faWrvA7fI5FxYsXxFQ9ty3KfK12fEyUCB869au0UZMmdnOny8rKyKioaKPtoznPwemOjY4jYe8iBWfaxSWFP/dpDmEYBtFO6DH1hF/Hw6+rxz970QKtPPL+f+1RPXn02GG9xtt9+9BN3viL3oM4dsJ44fcp/1Bpzki9m32bNVSTbUvvNzSsDaVZA343+zb79MkTqMBwAItmzdEyLsuyJkPgZ0XFZtmFpgXojWbNnBYhtWrTRuvaN2/cYF3WLq4o/JfS05nOoWEmk/Gbv9su7t6rp7pn2LJhk3Lblm+VVgs/qsXj1xF+c1P8MXGxWsJ/6fwF9smjxwxC9p/iL5VK0cIliw0ORHl4eKBlK1eI5k3/RP3Q/XXRZwp7e7/DR4/Ses6OHv4F1t5xEPZaN8rP3w/vP37EaQPBb/XoptYDlmHQ5YuXjCpnYFAQ56q5nL2el3tP4NJL9SCTHQHXx3YxxmjZqgSRZthZWFBA/AMCcE300rt/P3rOpwuFm9atVzrinurVr4+jhw8TaLbh8cO/qBAA1BFfPz/cISJC7ZXdzMxkK168MJ6DDwjAXK/mcgvht9abnDFvjnDGvDlmGzIvJ5cYWj9DV8gpnZJHCvMnbUfRNPp8+TKRbtnkmvgERcdOnSjNB39i7BSht7c3/io+QWHvWvoPYiYKNKsvfjtxksnNyXFKD+rVoAE+eeG8lMt27DOgP208mrPvEIRQJMIjxo7hvDMYGT2Y1hxMPX3iFOPKdgGP3+YOv+lUD0VR2ESAYBRHr9joF+CPVyauE73Vo7vWw7nnnz+qTp84yZz57TTjF+CPBw99V23v4WNGC8IjOlLrV69Rpv/nrF1enOBGjfCkqdppr+2bv1U6y94YY+Tn78fp3vzrLd+InXVtDw8P9MWqBLPq1YuLisi4YSP0BoJ/PXtGas8KF5qm0YeTXjkxLMOgw/sPqFzZLiD8Nhd+PWXQ/sjxck6RWIxGj3tPMH3OLGF9T0+tmz91/Fdm7YqVipqXY9mizxSVFRVozPj31TZvGhJCbU7ZJr6Tnc3Ojp0mNzVL0uIIhKLQ0oR4kUj86n05c+o3Jjsry6GjWHUtHFAqlQgw3a7mDgTbkndHjhBoLoh24dx5pqiw0OR9PHn0mGzeuEk9lrVmQ5LY3e3nFOH/aMx7Dl2LWqkw/BLrjqRTelU9Ojl+xJ0cf1BwMN65Z7dEcw35Gv6ZulOV9NVaBasxIYRlWbR6ebziRkYGu+TLL0US6atxufSz5xhbij5CCM2cP1fYrWcPteJWVVWhtQkrFY5upwWfzJIHBgVa5OUTgtD9e/ccYuynj5+wLVq1tNjDePjggU060Pv37rGNmjSx7PqEoLvZtx1eRePj64vnfrpQK4LcmfJdrd5+aWkJOa5RULBmQxLn7eKSwn/jWgY3GqfWwV3uevy5OTlkY+J6ZfxXq0Q1oXVlZSVJWLpMcfyXI0ZTN4f2HVBlXP2Dmb1wgahf5ED6xNFjTHJikk3d2yEjhgtipsZpvaAb1yYq8nJyHd5znjEwu5RLGFrT3pGMinLuhiCWsHj5MpFmWfCl9HTG0MKDrmAXl0/1TJj4scDW62CUPH9OJowcLatNaIiO8mPErwlch/cfUMmqq8mqpETx8cNHVMnrk5TFRUW13uTjh4/Iwpmz5aFt2lD3//yTtWW10qhxYwVL4r/UsufZtDTm3zqL3/GV6D79ZXye0c1XYqbGCQcOjqI1I9i/JW2AfBxfhd9eIWHTkBAqLyeXMe3w663ZYDL1w0VOHjvO/H7hQnVdNjSxZb6doig0efo04Yy5s7U8/Vs3s9jFc+bLuVAK6+vnh5uGNMPYRovJPHrwkH1R7rj9BAQCAapXrx6WSKVIoVCgqqoqIpdpO6bXrlx1ajTdqZY5OXVh4OAoetaCeVrPVer2FOXN69yYtMUHu7iF8JuiZWgoJZa8HNvR3JcToZerE7brEE4JBUIkEAmxj6+v1rkSiQTPnD9P6O3jg/0bBuDGTRrjhTPnWJS3tsfqnJqiLxQKUWjYq1mNKqUS3bpp3wFVXz8/vCopUa+qKDcnh8yKjZPbe5ltc4lfs1rUs/c7Nis5KXn+nPTt2t1uu7C16xBOde/Vi+7QKYJqGtKM0n1ea2z/6OEDcivzJnsp/QIzbeIkma7omENgcBBuGhJiU0/n/t17bH5enlU9/tCRIwTLV68UafbV2VlZ7Lcbk53m7TvSLi4r/Lt/2KWydqnj0DZtqJQffzBrFuHa5A1GV6NsHdaG2rlnt9HvEUskaPL0qVqeB01zKyrw9fPDmr/hWfEz0r9bD7uIE8YYDRkxTDBn0SKhbpnkvTt32ZmTY+XOqPwwhtTDw6alnD6+vnYpDR0yYrggJm6KoFnz2nef8mrghduFh+N24eHU2AnjBeVl5WTv7t2qbd9sUVZXm2/2vgMG0LZOuebn5ZGot/vU6dmjKApNnjZVOH3ubKGm6D8rKiaLZs2VO6Pqyhl2cVnhV6lUeksFW4pM7tLjMJzEq4EXTv77VnF4REe9l+DyxUvM/BkzFaZmUwL6SKQSlJi8SWxNVOLVwAvHxMUKBw6OEkyfOEnmyDWiDDkhdTnPz98Pr1yvH0G+KC8nMyZNkT997Njf5Gp24YTwd+zciVoS/6VIIKz7rYhFYrtPylHI5aiiooKUl5WRosIiUpifT/Lz8klRYZFLilvXtuGv8jMG8vPlZeVk145UZYvQVuKambmEELRrR6oqOTFJwYc6+HFDR8hu37plURos7fJFqc4G5TZjzYav9cTl4f377NFDvzDXrl5lnzx6xJY8f04UcgUSCIXI08sTBwYG4bD27aj+gyLpzl27qM8NbtQIb03dIRk9eEg1V1Jt5keSFFIqtTOopSUlZHbcNPmd7GyH58pd0S5OF/7WYWFU85YtHJYvmT5xklwofJWtISxBKkaFWIZFDMu8/JNRIYZhEcswpCYi4dEeLDbr6GrjxNFjzN3bd2RJm5NFHvXq4S8+Xay4fPESLMBWByI6d6be6ddXS1ySE5OUqdtTlIZWblTI5ehZkZw8Kyommdevs7t/2KXq1bs3vX5zsrhmV6rA4CA8Zvz7wtTtKbX2wrt2pKp27Ui1uvLqSvZND2tn7hYXFZHZsdPkw0aNFCxc+rmwqLCQzI6dJnfGiq7OtovLCr89duuRVctQgZFBpfzcPKcquKOXc7A3D+/fZz8YOUZGCwQYUjt1J7xThJa4ZGdlsf/4+zaLhOFsWhpz9NBh1bBRI9XvdYdOEVTq9hRetsnPe/epLp5PZyorK5Gzni1XtQsnq3p6hEdU8S08dWf+P1gFom+VA6T9WSQSIYyxxZGmWCzGrtQutp5RDnbhsPBTNI1pmrbK4AS9XKPG3RGLRSh62FCr7VxUWEjsNUvSWbRqHUp51LNsZUV7bRikuzNas+bNqQVLFos2rVtv1ngJxhiNfn+cQHOSE0L826CEa7iqXTgp/GevXrZ66dyKFy9Ir4g3q939wa3v6YlXrl9ndZle+tlzjKsJf/zar0RcuZeL59OZa1eush06vVpnfsLEjwX9IgfSRw8eUl25/F8292kOKS0pIeVlZaR+/frY29cHBQUHU9169qTe6ddXoLvrWlFhIfnp+12w9wHYhR/CDwDuyLzpn8i3fLdd3LptmFpkXg8MxDFT44QxU+Ms+q78vDwyI2aKHMZdwC6cFP7cHOftueuKvCgvJ2VlZaRBgwYYWkObJ48fs526vGmzCrJHDx7a9OUtLSkhH44eK/sgZqJw/MSPBA1few3Xxf4H9uxVbf1ms6qyosJtRV9zBeCqykqwiw4YIYS+yJCpb2Tr0HAYVQUAJ0PRNHqza1e6a49uVNv27anGf2lCNWzYEGuWShJC0LPiYvLk0WOSnZXF/n7hInPh3HnGmUsDaJZzKhQK1DWsfRXYxfl2mXowQz2YtSJcgiHVAwAchGUYdCk9nbmUnq41riKWSJBYLMIKhYLIZXLOzS8ZFTVEVlMKQwhLwC7cBIQfAHiEXCZDcpmMs6rCl41I3M0uepELvEoAAADuBQg/AAAACD8AAAAAwg8AAACA8AMAAAAg/AAAAAAIPwAAAMB54dec4QUAAADwG0OaTiH0cgovNA8AAIBrU6P1kOoBAABwMyhzQwMAAACAXxjTcko3BAAAAABcD02NpyztKQAAAAD+evt6wq/r9YP4AwAA8F/0dbWdMhUOAAAAAPzGkKYbFXnNXbkQgp25AAAA+O7pG/X4jZ0AaR8AAAD+i75Jj9+Y5w/ePwAAAHcFvzbRN0v4jYk/dAIAAADcEXtzRd9s4a9N/AEAAADnY25xjsUVPNABAAAA8FPw6yz80AkAAADwT+wBAAAAN+Z/hxXQe9uNS5oAAAAASUVORK5CYII=",
            "iVBORw0KGgoAAAANSUhEUgAAAVYAAABOCAYAAAB7XT7BAAAVHElEQVR42u2deUAT1xbG70xmkoAgi0VFEFwQq+JO1bpbFcXynkrrXncUrUsRwaq1inWlxaXutu5Wn61abYvCc0NFrVjXR12rqIACgkhYQpJZ7vtDiZksEEhIIpzfP4hkmblz5rvnfvfcOwgBAAAAZoUw5c0zcSyGJgQAoCqyjgiqsD6W+40gpgAAgMiaSVhBUAEAAIE1TmCNelFporqv8cwiaG4AAKoSox6tq2GKuJb5An2iCmIKAEB1FtmyxJUoj6iCoAIAAAJbtriSIKoAAABlo62BpVmkRFmiCoIKAABgOHvVl7mSZWWqAAAAgGH0aSYJw38AAADz2gKksW8EAAAAjNNIEiwAAAAA81oCJGSrAAAA5s1aSWgaAAAA80KCDQAAAGBeO4AEGwAAAMC8dgBYAQAAAJVhBQAAAAAgrAAAADYLBU0AAIA56Na3m0hEUep182fjElgQ1irAb0m/22v+PrDjv+WW/P7ERxfUGzMo5ArUt2Ufs00E+rX1Izv1+pDybeFLOrs4EYggkOyVDN//+z7/Z8Il9vaN27yh90YsjZSIJWL178sjlymrU5D36NeDmjgrhFZfpxPnuR9X/6iy5WP27+Iv0ogl/PeNv3mEEFq6camkrqe7eqQZMnBisa0c88LVi6RSe+lboW3cFYTVGsyKChdX9L03r9zgE44Le0TX91yNftRM1LrFkop+95XzV7jjh45ZJGi8G3uTc6PnSfza+um1bTr16CQaO20snXwtmYuet1L19NFTHYHtN7AfpRnwxgir63uuRKsPWovMeS6P/3nMP334hLd0nDk610QNmzRUt9+95HsWPwbX91yJI5eOCjr+Pn69ixgVo/f1a/asVV+w1JRUflTfkcUIIdTQtxHp1cirSlh47T5sL4rZGSOladqsnzt/yjxF4slErtoKa/DoYFNalEk4nlDhN/f+uHeFz12WK8PHDx2r9Pbxa9dStHr3aomdvV2ZHUbL9i1F237bbhc+dpYi+VqyyUHVpHkTcsmGJRJznk+BrAAPaBcoR9URAiFSJNRDgiCsekiaI6yKkp2VjYM7D67QNa3nVY8wt6hCxgqUipOzE7Hyx5UCUS3ML8TxR+LYh3cf8hgj5NPMhwwMDqQcajoQCCEktZOi5VtWSEb0Hl5cmF9oc4s+HJ0cCbiyAFgBlczNpJs6mZXLey6Ed2NvddfOqBh0+8ZtndelP0kzSTiunE/S+UwnV2eiqV9T9XezLIuuX7qm87onDx9XumgNnTCUdnJ2UgtRduYLHBocWpydlS347v0/7GO2HNpqV6deHQIhhJxdnYkh44ZSO9ftYCC8bQeJVDf5p2maUClVsOrxDdcvX+cO7TpoctzeuXWHt/a5WFVYZ4ycrtD+v36D+1ELYr5WR+HL7JdY3+tMZfb42Tqf2bF7R1HMzlVqb6uosAjre50l6PxRF4G/uWnlJpW2qCKEUE5WDt60cqNq8bpv1G3WPaC7ycKadD6J69a4q8mTb/tO7rerKp6gKdRwqKGTrddwrIGKCq230DF6frQSIYTqetQlx04bqx6T3//7Pn90/1FB/MxZNkdSYl0wKgatjlqtRAghhdx8c2dZz7Owtb3RKmsFONasKQhAB0cHi303KRLO1ZCE9fTA3bOuoB2u6cmcS7h68argbx7eHu/kkFuf52cOcbcFPBvU1wkmr0Ze5IuMF1YTktif/2ARQqipX1OBsGY+y+RL/qYprBojOaz9d8DGhdWzgadQWGs6EC61XIhXL1+Ve8ikXX41rOdQuaLYcALq7Oqs890URSGWFcbQwjWLJJWehWlNbJQ20cEywuMjEAFeZikEBgdSgcGBJsf+lfNJnLEjGt/mTXTixa+tH6ndKertZOu7k3vi99qV/Nvc7YEx1o41QjccCYOvB94BYe3QrYNOic+HvTqLKlLepF1+9SZgDEaFTzMfUjuYfJr5kNrlOQ2bNCS1X2tunj19hn1b+KqP37/rB6ITR/+rtw38u/gLjuVZ6jMeQtu26Nq3m05c9wzsRe3asKtMy4amaUG5mPmFFZXaiZOkZUZu5urw4n6NY61dq21Twtqxe0dR/Ya6Q6bhIcPp+CNxLM9Vnl4QBIE69+qsE/y9BvSi7iXfs3gxeeLJRNa3ha+6znfa3GniOzdu8+lP0wWN4OntSYYtChPMjFw4faHULGjQyEGC637s4DGWYYT3t6e3J7kjdqfUmFIvW0dZrLDq9zdr3ZzUJ4yN329M+nfxFxmTtVYuuLTBko7QQsb6DgkrLabR53M/17tgoGGThuToKaPp3Rt3l2tC5qDWDCPLsAYjokvvLiLPBp46wT/4s2DqwLYDjKYV8ejeI16l1NXa5m2am61r/3XvYXbwqMG0q9vrrNvVzZXYHbfH7mz8Wfbh3Yf863ZpQPYO6kNprqrKy83DZc2szl4SIRDiU7GnOIZhBG3jVteNqAqiihBCCccT2MxnmZiiDIf7iMkj6Q97fqjuWI/uP8qeiT1d6igpX5ZvlMKEhE00uBBmxlczxCGDQooNLRRACCGGYVBGWgZfYgWYu/ZT1wogzZKxTpkzVXDesT//wWomBipF1V0AaDPCOnPBTHGjpo3VV1CpUApKVCaETRSnP32GT8eeMtoSWLfke6MyTam9FE3/aobe4LeztyPmLJ8jmRc6T532LI1YojcizFFwrb5p8/LxgmlfKb/bESMpmVEWS8QoYGAAFTAwQO97FMUKtGjGQmVebp5NphTKMm6kypqoYlkWlbVoImBQP8G98Dz1GX8j6YbJmWTgJwOoDt07qgU7/Uk6n5uTi1v5txIhhFCjpo3J8KhwSckMvT4y0jLUK68qo8pCj8cq/J0kSvcODDAqdJSgB7h68S8u/Wn62w4vLoF9mf2y1A5v3MzxYs1Vh6f+OMXG/xpXqgZkZ+VYPf6tLqwEQaDQyCniQaMGCy7Cqq9jlD3696S69H5ddkSSJFq4eqGkXn134qctPzHmGo4QBIHmLPtS4uHlQb69MNm4llstoqSn7tqnm2jql1PFm6M3W9QSSL6WzE0ePEkRtmiW+IOuH4jKem3M1zGqlPuPKsUvuZF0gzuw7T8mlXBlPc+qVmPIFm1bkOFR4YLRwZbvtjCpj57y237bblcy0gga9i+KZVm8dvFaFcdZ3hXQ9VjLsgLM872Miim12gUhhAaNGoS1OjycpKcGHTJWDRydHIm5K+dJugd0F4jGyd9PsnG/xrHnT5zn1uxdK23WqhmJ0OslgZMjQsXd+najNkdvVpmaUZAiEs2KCpf0/XdfQTusWbRa2cq/tWh4yHC12I+cPIqu6exErIlardRnA1QWqSmpfPjYWQqvRl5kh24dRV8s/EKQWe/asIs5p2EPGEPv5h8JMkNjzic7MxtfOnOJQ4BRtPJvJVqxdaVEc4+Gc/Fn2XPxZ1mEEFo5d4Vy4ZpFkrcCMphu6NuIjJ63UpX2OM2yk4/aGavW0F8nYwVsU1hFIhEK/HQAFRoRKtYucTode4pdFrFUidDrAv1Zo8MUUesWSzr16KQW32atm5Pr9q+XpjxI4SPGzVboK5wvC1c3V2JBzNcS7Uzw6L4jTOLJRO7imYucq5srETAwQN1GQUODqJbt/Mj1y9arLN1rpqak8qkpqby2sB47eIzJTM8o1/lbsmOwFp+M+aRcRmSDJg0EatKyfStRedqpqKAIxx+JZwmCQMGjg+lp86eLNb3QrOdZOHp+tEozeXB1q0VMnz9dfT1bf9Ba9P1P30s/C/jMojtWlWUFkFrKauxoUZ+14+TiVC6VprT8ZIlUUq7P4HkeFcgKLD5Ssriwutd3J9bv36BegqnJz9sPMJuiN6k0Z/+LCovwnImRiuDRn9BTIqeINTOAS2cuceUVVbFEjAaOGEhPDJtI13B0EBzDufiz7NrFa1UIIcRzPFoWsVQpLyzCmjaFt08DMmbnKunDuw/5OSFzFNmZL2xqeOvo5EjUcqtF1HavTdTz8iAL8vKr5RRu2KJZYlPe361vN1E3PSVShsh8lonjj8SzQ8YNoWcsmCn47vy8fBwxfrZC+wb/efsBpkBWgCOXRUooikKyPBmOmBCpkBfJLXrNdIRV2y4zY7lV7NVj9qa8f9jE4fSwicPp8lyXId0/tfjGPxYX1oy0DLx7425VxJIISYmHKcuT4RVzlisvnr7IGbrwh/ccYi6euciGRoSKewf1phKOJ7A/xGwtV+pV19Od2Hpoq13JTLsmB3cdZDYsXy8QdZ7n0aqFq1R3bt7hw7+ZLZHavRX1K4lJXGWIaszOVVKJxPhNpdbsXiMlSAI5ODoQDjUdCJHW6rETv50wywoZZxcnokXbFibfYUUFReiJFbYOtBS/7PyFocU0mhwRKiZJEsnyZDhyQqTC0DkfP3SMffwghZ+9JELy7fxoZWV55OUSVlK7KgDKrd4JK+CPA7+z+Xn5aEHMAsnxQ8eZ7Wu3MflGZFaZ6Rl4cViUcu/mvUz6kzS+vBc4Mz0Db47epJoXPV9SsoWbvEiOv50XrTp9zHBpTdyvcWzy9WR+SuQUukf/nlTC8QR2y7dbKmU83dq/tUgzKy8LfSVilUGH7h1FHbp3tDP1c5KvJXOfD52qqMo31b6t+5hH9x7xY6aNpZfOXqJ8nva81EC9+7+7vDU3rDbCCgClfBeEtWTYfeV8ElcsLy5392dKrx5/JJ5VKJRo4eqFklOxp9it321RvXzxssxjSH+Szi+YtkDZpLkv8/TRE97We22e41F2VjZOf5JeLVdhWXuPgcvnLnOXz11+Jyb7yhJWbW8Ao4rH/syRMyzaqapU1tk9zKpVARURVXPcTGfjEthrl65yFTG1/7nzoFKF6uj+owwtphDPY4R5/vVPXPLzzf9hjHiOQyzLYUalQopiBSqQFeB8WQHOe/kK5+bk4tycXFxia4ycNLLcfqPslQxjjK2+GXN1xVAsl9SzVq6wIi0rwHwZqzlqgyFjLcdwtk3HtmYdbzy88w9f2iM4NEWVpmnk6+cr2AP2we0HVsn0Nq7YYBNT9ikPUvgg/4/lEulrWyJoaBA14YsJaoH+z4/7mYO7DunUtXYP6E6FLQpTvy72l1h2x/c7VG/b1vDpVdbuVnb2doSIMutTZpBCrsDam/OURvM2zcna7nXMGuOpj57yKQ9SKhSnPs18yJIFOG51awuOy6GmI9GibQuSoiiCoink7OoikFqpVEpMnj1Z7OTqTNRyq0V4eHsQC6YtMHkZlVsdN6J95/ailv6tRB5eHoR7fXeyhmMNJJVKCVpMI5VShZQKJZa9kuHnac9x2uM0/taVm/z1y9c5a8z827ywtmzfivxy+ZdmfQxIUUEh7t+mv1Gzgc61XIgth7aq/cPcnFxs6QcRGqKGowPRrtPbTic/Lx/d+uuWRXr91753fkl7arVvEdY3eVeQLwzwYnkxtnblxNq930vNudy45LzGBI4pNrbUbeiEYbQpjwPSh7xIjgPb9pdXZA+Nxeu+MbhDm28LX1LzftBGIpWg0Z+PEczMi0zIat9v+T45dvo4ceePOotKy46ldlIktZMSTi5OhFcjL9SpRyfRkHFDEKNi0MnfT7C7NuxSZaRl2ITAVtlHs2iXUr2r1KvvTizfskI9m/Vm8gcK9a2Mnb0d4entQWamZ1jtWtjXsCcoikIq7t2tSx4xaQQdGjlFrF3NUh5oMY0GfPox1TOwl2h55DLVuf+es/pesfDMKzOiuaIJSlKAqohKqUJFhUU4Py8fv8x+ibMzsvGLjCxszASwNv0H96c+nztN4P+zLIsunExkk84ncQ/vPuSzs7KxvFCOWIbFtJgmajrXRHXq1SGb+jUlu/TpKmrXqZ1Is6OJWrdYMmPEDPz39eTq+5TWEuIOH2fjDh83qZcRS8To9J0zNawddLZI35Z9iqqzGPy4+geVk4uzySOY8TPG0d4+DSo05o2auUgZNXORyT5k7LVj9prPQqso4WNnKWiaVn8Oz/OY4zjEczzi+Dc/3/6OOYZDLMuaLWEgSRJNmj1ZIKrPUp/xEeNnKw1VsjAMg+VFcpT5LJO79dct7pedvzBtOrYRrdy6UlIyQqUoCoXMCqHDRn8BwgrYBuXZnSskfJI4JHxSmdUGQ8YNoYeMG6J3pYwsT4aD2n+s9rIrq0TKXPudDho5iPL2qRrX+s2GOFYbVtXxqEPUdq8t6CB2rN3OlLc88GbSTe7wnsPsGI1Hy/i18xMRBGHVUSNU/gIAYHFEpEgn6+bYivV/vJaAkiRp9TJByFj1IJGIdfbnrAg5WTn4+p/XzDokcXnPhQga9i+Tjk1ZrEAnfz8JD4MDrEZGegYveyXDmhuqjJs5nr75102uPH6tbwtfcvBngwX3w/3b93met+66GBBWPdRwdCC+XvW1yeVfV84nceYWVk9vT5NL03JzcrE+YV0ye4lFt3SvDrtsAfrhOA79tGUvM23e2929Gvg0IA+c/tn+VOwp9urFq9zjfx7zL7NycFFhEeY4DlE0hRydHIk69eoSvs2bkJ0/6kJ16tlJUKKFMUZ7Nu6xemCBsAJqDD2sEAAqgwPbDjDunvWI4NHBan9Uai9FQUODqKChQeXWJo7j0Pql61V/Jlh/32DwWBFChfkFKN9Gt9d79fIVNvfSXwCwFdZErVbNC52nMHWp+NWLV7mpQ6YWH95ziLGF86oyGSvGGCnkFdvfoVhejD9uP0Bui+eVk5WDA1r2lcMtaH2ys7Kx5qPFFcVKaBQNKlrWd+FUInfhVGJxU7+mpH8Xf5FfOz9RPS8Pwt3TXe8DLQtkBTgjPQOnPUnj//fXLf5K4hXO1jYbIhBCaCaOVWdE+xrPLIIQAQDbRGovRYTGNilVfTRDkiQSS8WIpmmCUTFYqVDa5OKbUY/WqUsV1xFBBHisAPAO8WZUVm2sIZ7nkUKuQAqkeKfOGTxWAAAAEFYAAAAQVgAAABBWAAAAAIQVAAAAhBUAAACEFQAAAKiYsGoWugIAAAClo08zSYRerxSA5gEAADCNEi0FKwAAAKCyrQCwAwAAACpuAwiEFewAAAAA022AUq0AyFoBAADKn63qCKt21griCgAAULaoamsnWVo6CwAAABhvAZRgUEQ1N79GCDbABgAAKCtTNZixgi0AAABQcVEtNWM1lLlC9goAQHUW1LJE1ShhNSSuILIAAFQnMTVWVI0W1rLEFQAAoDpg7OR+uSsAQGABAABBNbOwgsgCAABiCgAAAFiU/wMnRCKepMMpRAAAAABJRU5ErkJggg==",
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
}
