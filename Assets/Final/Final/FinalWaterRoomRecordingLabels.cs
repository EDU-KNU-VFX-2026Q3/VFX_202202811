using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
public sealed class FinalWaterRoomRecordingLabels : MonoBehaviour
{
    private const string CanvasName = "Final Water Room Recording Labels";
    private Canvas overlay;
    private RawImage lensLabel;
    private RawImage puddleLabel;
    private Transform puddle;
    private Transform stream;
    private Transform divider;
    private bool waterStopped;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallLoadedFinal()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
            Install(SceneManager.GetSceneAt(i));
    }

    internal static FinalWaterRoomRecordingLabels Install(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded || scene.name != "Final")
            return null;

        Transform water = null;
        Transform hangar = null;
        Transform oldLabels = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == CanvasName && root.TryGetComponent<FinalWaterRoomRecordingLabels>(out var existing))
            {
                HidePreviousWaterLabels(scene);
                return existing;
            }
            if (root.name == "WaterMid")
                water = root.transform;
            if (root.name == "Industrial_Zone_Hangar_Wooden")
                hangar = root.transform;
            if (root.name == "Final Event Labels")
                oldLabels = root.transform;
        }

        var go = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(FinalWaterRoomRecordingLabels));
        if (go.scene != scene)
            SceneManager.MoveGameObjectToScene(go, scene);

        var labels = go.GetComponent<FinalWaterRoomRecordingLabels>();
        labels.puddle = water != null ? water.Find("PlaneWaterMid3") : null;
        labels.stream = water != null ? water.Find("CylinderWater") : null;
        labels.divider = hangar != null ? hangar.Find("PipeDoor_AfterWater") : null;
        labels.Initialize();
        if (oldLabels != null)
            HidePreviousWaterLabels(scene);
        Debug.Log("[FinalLabel 1.9.11] 녹화용 Canvas 준비 완료", labels);
        return labels;
    }

    internal static void ShowPuddle(Scene scene)
    {
        var labels = Install(scene);
        if (labels != null)
            labels.ShowPuddle();
    }

    private static void HidePreviousWaterLabels(Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name != "Final Event Labels")
                continue;
            var oldLens = root.transform.Find("Label_조명 파괴");
            var oldPuddle = root.transform.Find("Label_잔여 물 흔적");
            if (oldLens != null)
                oldLens.gameObject.SetActive(false);
            if (oldPuddle != null)
                oldPuddle.gameObject.SetActive(false);
            return;
        }
    }

    private void Initialize()
    {
        overlay = GetComponent<Canvas>();
        overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        overlay.sortingOrder = 32001;
        overlay.targetDisplay = 0;

        var scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        lensLabel = MakeLabel("조명 파괴", LensPng, -42f);
        puddleLabel = MakeLabel("바닥 물 흔적", PuddlePng, -103f);
        lensLabel.gameObject.SetActive(true);
        puddleLabel.gameObject.SetActive(false);
    }

    private RawImage MakeLabel(string objectName, string png64, float top)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(RawImage));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(transform, false);
        rect.anchorMin = Vector2.one;
        rect.anchorMax = Vector2.one;
        rect.pivot = Vector2.one;
        rect.anchoredPosition = new Vector2(-35f, top);

        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        texture.name = objectName;
        texture.LoadImage(Convert.FromBase64String(png64), true);
        const float height = 50f;
        rect.sizeDelta = new Vector2(height * texture.width / texture.height, height);
        var image = go.GetComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
        return image;
    }

    private void ShowPuddle()
    {
        if (waterStopped)
            return;
        waterStopped = true;
        puddleLabel.gameObject.SetActive(true);
        Debug.Log("[FinalLabel 1.9.11] 누수 차단 확인 · 바닥 이름표 표시", this);
    }

    private void Update()
    {
        if (overlay == null)
            return;
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.lKey.wasPressedThisFrame)
            overlay.enabled = !overlay.enabled;
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.L))
            overlay.enabled = !overlay.enabled;
#endif
        if (!waterStopped
            && ((puddle != null && puddle.gameObject.activeInHierarchy)
                || (divider != null && divider.gameObject.activeInHierarchy)
                || (stream != null && !stream.gameObject.activeSelf)))
            ShowPuddle();
    }

    private void OnDestroy()
    {
        if (lensLabel != null && lensLabel.texture != null)
            Destroy(lensLabel.texture);
        if (puddleLabel != null && puddleLabel.texture != null)
            Destroy(puddleLabel.texture);
    }

    private const string LensPng =
        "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";

    private const string PuddlePng =
        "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";
}
