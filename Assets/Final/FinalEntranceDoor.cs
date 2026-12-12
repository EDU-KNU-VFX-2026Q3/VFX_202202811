using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class FinalEntranceDoor : MonoBehaviour
{
    private const float OpenDistance = 1f;
    private const float OpenDuration = 0.7f;

    private CharacterController player;
    private BoxCollider panel;
    private Quaternion closedRotation;
    private Quaternion openRotation;
    private bool opening;
    private float elapsed;

    internal static void Install(Scene scene)
    {
        if (scene.path != "Assets/Final/Final.unity")
            return;

        Transform hangar = null;
        Transform character = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == "Industrial_Zone_Hangar_Wooden")
                hangar = root.transform;
            else if (root.name == "Shooter")
                character = root.transform.Find("Character_VFX");
        }

        if (hangar == null || character == null || !character.TryGetComponent<CharacterController>(out var controller))
        {
            Debug.LogWarning("[Final Entrance] 물방 입구 또는 플레이어를 찾을 수 없습니다.");
            return;
        }

        // The hangar contains a second, identically named door far from the water room.
        // Both positions are in hangar space and follow the building if it moves.
        Transform hinge = FindAt(hangar, "Hangar_Wooden_Small_Room_Door",
            new Vector3(-30.061f, 2.038f, 19.44f));
        Transform frame = FindAt(hangar, "Hangar_Wooden_Small_Room_Door_Frame",
            new Vector3(-30.16f, 0.018f, 18.19f));
        if (hinge == null || frame == null || !hinge.TryGetComponent<BoxCollider>(out var box))
        {
            Debug.LogWarning("[Final Entrance] 물방 입구의 문짝, 문틀 또는 Box Collider를 찾을 수 없습니다.");
            return;
        }
        if (hinge.GetComponent<FinalEntranceDoor>() != null)
            return;

        var door = hinge.gameObject.AddComponent<FinalEntranceDoor>();
        door.player = controller;
        door.panel = box;
        door.openRotation = hinge.localRotation;
        door.closedRotation = frame.localRotation;
        hinge.localRotation = door.closedRotation;
    }

    private static Transform FindAt(Transform parent, string partName, Vector3 localPosition)
    {
        foreach (Transform part in parent)
            if (part.name == partName && (part.localPosition - localPosition).sqrMagnitude < 1f)
                return part;
        return null;
    }

    private void Update()
    {
        if (!opening)
        {
            if (player == null || !player.enabled || !player.gameObject.activeInHierarchy || !PlayerAtEntrance())
                return;
            opening = true;
        }

        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / OpenDuration);
        transform.localRotation = Quaternion.Slerp(closedRotation, openRotation, Mathf.SmoothStep(0f, 1f, t));
        if (t >= 1f)
            enabled = false;
    }

    private bool PlayerAtEntrance()
    {
        // In the closed pose, local -X faces the starting room and local Z spans the doorway.
        Vector3 worldPoint = player.transform.TransformPoint(player.center);
        Vector3 localPoint = transform.InverseTransformPoint(worldPoint);
        var bounds = new Bounds(panel.center, panel.size);
        if (localPoint.x > bounds.center.x || localPoint.z < bounds.min.z || localPoint.z > bounds.max.z)
            return false;

        Vector3 nearest = transform.TransformPoint(bounds.ClosestPoint(localPoint));
        return (nearest - worldPoint).sqrMagnitude <= OpenDistance * OpenDistance;
    }
}
