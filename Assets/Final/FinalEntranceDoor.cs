using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class FinalEntranceDoor : MonoBehaviour
{
    private const float OpenDuration = 0.7f;
    private const float LaserDistance = 1.05f;
    private const float LaserDepth = 0.22f;

    private Trigger_OnTriggerTag alarm;
    private BoxCollider alarmVolume;
    private FinalAlarmScan laser;
    private Quaternion closedRotation;
    private Quaternion openRotation;
    private float elapsed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterEntrance()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallLoadedEntrances()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
            Install(SceneManager.GetSceneAt(i));
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Install(scene);

    internal static void Install(Scene scene)
    {
        if (scene.path != "Assets/Final/Final.unity")
            return;

        Transform hangar = null;
        Trigger_OnTriggerTag trigger = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == "Industrial_Zone_Hangar_Wooden")
                hangar = root.transform;
            else if (root.name == "Zone_Alarm")
                trigger = root.GetComponent<Trigger_OnTriggerTag>();
        }

        if (!FindEntrance(hangar, out var hinge, out var frame, out var panel)
            || trigger == null || !trigger.TryGetComponent<BoxCollider>(out var volume))
        {
            Debug.LogWarning("[Final Entrance] 입구 문짝 또는 경보 트리거를 찾을 수 없습니다.");
            return;
        }
        if (hinge.TryGetComponent<FinalEntranceDoor>(out _))
            return;

        float width = panel.size.z * Mathf.Abs(hinge.lossyScale.z);
        Vector3 position = GetLaserCenter(hinge, frame, panel);
        Quaternion rotation = Quaternion.LookRotation(frame.forward, Vector3.up);
        trigger.transform.SetPositionAndRotation(position, rotation);

        // Keep the existing Player-tag event and its siren listener.
        Vector3 scale = trigger.transform.lossyScale;
        volume.center = new Vector3(0f, 0.60f / Mathf.Abs(scale.y), 0f);
        volume.size = new Vector3(LaserDepth / Mathf.Abs(scale.x), 1.2f / Mathf.Abs(scale.y),
            width / Mathf.Abs(scale.z));
        volume.isTrigger = true;
        if (trigger.OnEnter == null)
            trigger.OnEnter = new GameObjectEvent();
        for (int i = 0; i < trigger.OnEnter.GetPersistentEventCount(); i++)
        {
            if (trigger.OnEnter.GetPersistentTarget(i) is Actor_Instantiate
                && trigger.OnEnter.GetPersistentMethodName(i) == nameof(Actor_Instantiate.InstantiateAtObject))
                trigger.OnEnter.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);
        }

        var door = hinge.gameObject.AddComponent<FinalEntranceDoor>();
        door.alarm = trigger;
        door.alarmVolume = volume;
        door.laser = FinalAlarmScan.Install(trigger.transform, width + 0.26f, 0.48f);
        door.openRotation = hinge.localRotation;
        door.closedRotation = frame.localRotation;
        hinge.localRotation = door.closedRotation;
        door.enabled = false;
        trigger.OnEnter.AddListener(door.OpenFromAlarm);
    }

    internal static bool TryGetLaserCenter(Transform hangar, out Vector3 position)
    {
        if (FindEntrance(hangar, out var hinge, out var frame, out var panel))
        {
            position = GetLaserCenter(hinge, frame, panel);
            return true;
        }

        position = default;
        return false;
    }

    private static Vector3 GetLaserCenter(Transform hinge, Transform frame, BoxCollider panel)
    {
        Vector3 position = hinge.position + frame.rotation * Vector3.Scale(panel.center, hinge.lossyScale)
            - frame.right * LaserDistance;
        position.y = frame.position.y;
        var physics = hinge.gameObject.scene.GetPhysicsScene();
        if (physics.Raycast(position + Vector3.up * 0.9f, Vector3.down, out var floor,
                1.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && floor.normal.y > 0.45f)
            position.y = floor.point.y;
        return position;
    }

    private static bool FindEntrance(Transform hangar, out Transform hinge, out Transform frame,
        out BoxCollider panel)
    {
        hinge = FindAt(hangar, "Hangar_Wooden_Small_Room_Door", new Vector3(-30.061f, 2.038f, 19.44f));
        frame = FindAt(hangar, "Hangar_Wooden_Small_Room_Door_Frame", new Vector3(-30.16f, 0.018f, 18.19f));
        panel = hinge != null ? hinge.GetComponent<BoxCollider>() : null;
        return hinge != null && frame != null && panel != null;
    }

    private static Transform FindAt(Transform parent, string partName, Vector3 localPosition)
    {
        if (parent == null)
            return null;

        foreach (Transform part in parent)
            if (part.name == partName && (part.localPosition - localPosition).sqrMagnitude < 1f)
                return part;
        return null;
    }

    private void OpenFromAlarm(GameObject player)
    {
        alarmVolume.enabled = false;
        if (laser != null)
            laser.Fade();
        enabled = true;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / OpenDuration);
        transform.localRotation = Quaternion.Slerp(closedRotation, openRotation, Mathf.SmoothStep(0f, 1f, t));
        if (t >= 1f)
            enabled = false;
    }

    private void OnDestroy()
    {
        if (alarm != null)
            alarm.OnEnter.RemoveListener(OpenFromAlarm);
    }
}
