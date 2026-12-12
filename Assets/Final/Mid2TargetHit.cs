using UnityEngine;

[DisallowMultipleComponent]
public sealed class Mid2TargetHit : MonoBehaviour
{
    public Actor_Instantiate marks;
    public Actor_ToggleGameObject lamp;
    [SerializeField] private Transform hitPoint;

    [SerializeField] private Mid2WaterRoomLights waterRoomLights;
    internal Mid2WaterRoomLights WaterRoomLights => waterRoomLights;

    private bool hitEffectsEnabled;
    private bool reportedFirstMark;

    internal void ReportPaintCreated(UnityEngine.Rendering.Universal.DecalProjector decal, Mid2PaintRun paint)
    {
        if (reportedFirstMark)
            return;
        reportedFirstMark = true;
        bool projector = decal != null && decal.isActiveAndEnabled && decal.material != null;
        var light = lamp != null && lamp.Target != null ? lamp.Target.GetComponent<Light>() : null;
        bool spot = light != null && light.isActiveAndEnabled && light.intensity > 0f;
        Debug.Log($"[Final FX 1.4] {name} | 페인트 생성 | 데칼 {(projector ? "켜짐" : "연결 확인")} | 표적 조명 {(spot ? "켜짐" : "꺼짐")}", paint);
    }

    internal static bool IsActivityScene(string sceneName)
    {
        return sceneName == "Final" || sceneName == "Mid2";
    }

    private void Awake()
    {
        // The practice and final scenes share this target prefab.
        hitEffectsEnabled = IsActivityScene(gameObject.scene.name);
        if (marks != null)
            marks.gameObject.SetActive(hitEffectsEnabled);
    }

    internal bool HasLiveEffects => hitEffectsEnabled && marks != null && marks.isActiveAndEnabled
        && marks.surfaceCollider != null && marks.prefabs != null
        && marks.prefabs.Exists(entry => entry != null && entry.prefab != null)
        && hitPoint != null && lamp != null && lamp.Target != null;

    internal bool Connect(GameObject targetAsset, GameObject paintAsset)
    {
        // Work on the actual scene instance, including an unpacked disc or a prefab override.
        var surface = GetComponent<Collider>();
        if (surface == null || paintAsset == null)
            return HasLiveEffects;
        Transform rig = transform.Find("Mid2_TargetHitRig");
        if (rig == null)
        {
            Transform prototype = targetAsset != null ? targetAsset.transform.Find("Mid2_TargetHitRig") : null;
            if (prototype == null)
                return false;
            rig = Instantiate(prototype, transform, false);
            rig.name = prototype.name;
        }

        var spot = rig.GetComponentInChildren<Light>(true);
        if (spot == null)
            return false;
        marks = rig.GetComponent<Actor_Instantiate>();
        if (marks == null)
            marks = rig.gameObject.AddComponent<Actor_Instantiate>();
        marks.surfaceCollider = surface;
        marks.attachToThis = true;
        if (marks.prefabs == null)
            marks.prefabs = new System.Collections.Generic.List<Actor_Instantiate.Entry>();
        if (!marks.prefabs.Exists(entry => entry != null && entry.prefab == paintAsset))
        {
            marks.prefabs.Clear();
            marks.prefabs.Add(new Actor_Instantiate.Entry
            {
                prefab = paintAsset, alignToSurface = true, lifetime = 0f
            });
        }

        lamp = rig.GetComponent<Actor_ToggleGameObject>();
        if (lamp == null)
            lamp = rig.gameObject.AddComponent<Actor_ToggleGameObject>();
        lamp.Target = spot.gameObject;

        if (hitPoint == null)
            hitPoint = transform.Find("Impact Point");
        if (hitPoint == null)
        {
            hitPoint = new GameObject("Impact Point").transform;
            hitPoint.SetParent(transform, false);
        }

        hitEffectsEnabled = true;
        rig.gameObject.SetActive(true);
        return HasLiveEffects;
    }

    public void LightOn(GameObject bullet)
    {
        if (!hitEffectsEnabled || lamp == null || lamp.Target == null)
            return;
        if (!lamp.Target.activeSelf)
            lamp.Activate(bullet);
        var light = lamp.Target.GetComponent<Light>();
        if (light != null && !light.enabled)
            light.enabled = true;
        FinalMissionComplete.ReportHit(this);
    }

    internal bool PlaceAtContact(Vector3 point, Vector3 normal)
    {
        if (!hitEffectsEnabled || marks == null || marks.surfaceCollider == null || hitPoint == null)
            return false;

        var surface = marks.surfaceCollider;
        if (Vector3.Dot(normal, point - surface.bounds.center) < 0f)
            normal = -normal;
        normal.Normalize();
        if (normal.sqrMagnitude < 0.5f)
            return false;

        // Feed the W06 actor a direction into the confirmed face. Its backwards
        // trace then projects the blue mark on the disc with local +Y facing out.
        float reach = marks.traceBackDistance;
        Vector3 sample = Vector3.MoveTowards(point, surface.bounds.center, 0.001f);
        var ray = new Ray(sample + normal * reach, -normal);
        if (surface.Raycast(ray, out RaycastHit hit, reach * 2f) &&
            Vector3.Dot(hit.normal, normal) > 0.5f && (hit.point - point).sqrMagnitude < 0.0016f)
        {
            hitPoint.SetPositionAndRotation(sample, Quaternion.LookRotation(-normal,
                Mathf.Abs(normal.y) > 0.95f ? Vector3.right : Vector3.up));
            marks.InstantiateAtObject(hitPoint.gameObject);
            return true;
        }

        // A contact on the very rim need not intersect a triangle in a second raycast.
        // Use that real contact and the same prefab, alignment and lifetime as the class actor.
        bool spawned = false;
        foreach (var entry in marks.prefabs)
        {
            if (entry == null || entry.prefab == null)
                continue;
            Quaternion rotation = entry.alignToSurface ? Quaternion.FromToRotation(Vector3.up, normal) : Quaternion.identity;
            GameObject mark = Instantiate(entry.prefab, point, rotation, marks.attachToThis ? marks.transform : null);
            spawned = true;
            if (entry.lifetime > 0f)
                Destroy(mark, entry.lifetime);
        }
        return spawned;
    }

    internal bool PlaceAlongFlight(Vector3 position, Vector3 forward)
    {
        if (!hitEffectsEnabled || marks == null || marks.surfaceCollider == null)
            return false;
        float reach = marks.traceBackDistance;
        var ray = new Ray(position - forward * reach, forward);
        return marks.surfaceCollider.Raycast(ray, out RaycastHit hit, reach * 2f)
            && PlaceAtContact(hit.point, hit.normal);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!hitEffectsEnabled)
            return;

        var body = collision.rigidbody;
        GameObject bullet = body != null ? body.gameObject : collision.gameObject;
        var relay = bullet.GetComponentInParent<Mid2TargetHitSetup>();
        if (relay != null)
        {
            if (collision.contactCount > 0)
                relay.ApplyContact(this, collision.GetContact(0));
            else
                relay.OnProjectileHit(gameObject);
            return;
        }

        if (bullet.GetComponentInParent<Projectile_Bullet>() == null && !bullet.CompareTag("Bullet"))
            return;

        LightOn(bullet);
        if (collision.contactCount > 0)
        {
            var contact = collision.GetContact(0);
            PlaceAtContact(contact.point, contact.normal);
        }
        else
            PlaceAlongFlight(bullet.transform.position, bullet.transform.forward);
    }
}
