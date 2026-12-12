using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class Mid2WaterRoomLights : MonoBehaviour
{
    [SerializeField] private Transform[] mounts;

    private bool boundToScene;

    internal static void BindPlacedPistol(Scene scene, Mid2WaterRoomLights lights,
        Mid2TargetHitSetup effects, FinalEffectsEntry entry)
    {
        Debug.Log($"[Final FX 1.4] 배치된 권총 시작 | {scene.path}", entry);
        Install(scene, lights, effects);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void WatchSceneLoads()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        for (int i = 0; i < SceneManager.sceneCount; i++)
            Install(SceneManager.GetSceneAt(i));
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Install(scene);
    }

    private static void Install(Scene scene, Mid2WaterRoomLights template = null, Mid2TargetHitSetup assets = null)
    {
        if (!scene.IsValid() || !scene.isLoaded || !Mid2TargetHit.IsActivityScene(scene.name))
            return;

        GameObject[] roots = scene.GetRootGameObjects();
        Transform row = null;
        Transform hangar = null;
        Mid2WaterRoomLights room = null;
        foreach (var root in roots)
        {
            if (root.name == "TargetRow_4")
                row = root.transform;
            if (root.name == "Industrial_Zone_Hangar_Wooden")
                hangar = root.transform;
            if (room == null)
                room = root.GetComponentInChildren<Mid2WaterRoomLights>(true);
            if (assets == null)
            {
                foreach (var gun in root.GetComponentsInChildren<Usable_Firearm>(true))
                {
                    if (gun.BulletPrefab != null &&
                        gun.BulletPrefab.TryGetComponent<Mid2TargetHitSetup>(out var relay))
                    {
                        assets = relay;
                        break;
                    }
                }
            }
        }

        if (room != null && room.boundToScene)
            return;
        if (template == null && assets != null && assets.roomPrefab != null)
            template = assets.roomPrefab.GetComponent<Mid2WaterRoomLights>();
        int connected = 0;
        if (row != null)
        {
            for (int i = 1; i <= 4; i++)
            {
                Transform disc = row.Find("Target_" + i.ToString("00"));
                if (disc == null)
                    continue;
                var target = disc.GetComponent<Mid2TargetHit>();
                if (target != null && template == null)
                    template = target.WaterRoomLights;
                if (assets != null && assets.ConnectTarget(disc) != null)
                    connected++;
                else if (target != null && target.HasLiveEffects)
                    connected++;
            }
        }
        if (room == null && template != null)
        {
            Vector3 position = template.transform.position;
            Quaternion rotation = template.transform.rotation;
            if (hangar != null)
            {
                position = hangar.TransformPoint(new Vector3(-23f, 9.35f, 13.08f));
                rotation = hangar.rotation * Quaternion.Euler(0f, 180f, 0f);
            }
            room = Instantiate(template, position, rotation);
            if (room.gameObject.scene != scene)
                SceneManager.MoveGameObjectToScene(room.gameObject, scene);
            room.name = template.name;
        }

        int lamps = room == null ? 0 : room.GetComponentsInChildren<Light>(false).Length;
        string message = $"[Final FX 1.4] {scene.name} | 물방 조명 {lamps}/4 | 표적 연결 {connected}/4";
        if (lamps == 4 && connected == 4)
        {
            room.boundToScene = true;
            Debug.Log(message, room);
        }
        else
            Debug.LogWarning(message + $" | 권총 효과 참조 {(assets != null ? "있음" : "없음")}, 표적 그룹 {(row != null ? "있음" : "없음")}");
    }

    private void Start()
    {
        // The prefab carries the four measured corner positions. Where there is a ceiling
        // collider, seat each fixture against its underside, including sloping sections.
        var physicsScene = gameObject.scene.GetPhysicsScene();
        var hits = new RaycastHit[64];
        List<MeshCollider> measurementMeshes = null;
        foreach (Transform mount in mounts)
        {
            if (!mount)
                continue;
            Vector3 anchor = mount.position;
            Vector3 origin = anchor - Vector3.up * 6f;
            int count = physicsScene.Raycast(origin, Vector3.up, hits, 10f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float closest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.collider.gameObject.scene != gameObject.scene || hit.normal.y >= -0.18f)
                    continue;
                if (hit.distance >= closest || !IsCeiling(hit.collider.transform))
                    continue;
                closest = hit.distance;
            }
            if (float.IsPositiveInfinity(closest))
            {
                if (measurementMeshes == null)
                    measurementMeshes = MakeRoofProbes();
                foreach (var mesh in measurementMeshes)
                {
                    if (mesh.Raycast(new Ray(origin, Vector3.up), out var underside, 10f))
                        closest = Mathf.Min(closest, underside.distance);
                    else if (mesh.Raycast(new Ray(origin + Vector3.up * 10f, Vector3.down),
                        out var top, 10f))
                        closest = Mathf.Min(closest, 10f - top.distance - 0.06f);
                }
            }
            if (!float.IsPositiveInfinity(closest))
                mount.position = origin + Vector3.up * (closest - 0.67f);
        }
        if (measurementMeshes != null)
            foreach (var mesh in measurementMeshes)
            {
                mesh.enabled = false;
                Destroy(mesh.gameObject);
            }
    }

    // Some course ceiling tiles have render meshes only. Temporary lighting probes sample
    // those actual triangles once, without attaching colliders to the original architecture.
    private List<MeshCollider> MakeRoofProbes()
    {
        var probes = new List<MeshCollider>();
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            if (root.name != "Industrial_Zone_Hangar_Wooden")
                continue;
            foreach (Transform tile in root.transform)
            {
                if (!tile.name.StartsWith("Hangar_Wooden_Small_Room_Ceiling_Tile",
                        System.StringComparison.Ordinal) ||
                    (tile.position - transform.position).sqrMagnitude > 28f * 28f)
                    continue;
                foreach (var source in tile.GetComponentsInChildren<MeshFilter>())
                {
                    if (!source.sharedMesh)
                        continue;
                    var probe = new GameObject("Lamp mounting probe");
                    probe.layer = 2; // Ignore Raycast for other scene queries.
                    probe.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                    probe.transform.localScale = source.transform.lossyScale;
                    probe.transform.SetParent(transform, true);
                    var mesh = probe.AddComponent<MeshCollider>();
                    mesh.sharedMesh = source.sharedMesh;
                    probes.Add(mesh);
                }
            }
        }
        Physics.SyncTransforms();
        return probes;
    }

    private static bool IsCeiling(Transform part)
    {
        for (; part != null; part = part.parent)
        {
            if (part.name.IndexOf("Ceiling", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                part.name.IndexOf("Roof", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }
        return false;
    }
}
