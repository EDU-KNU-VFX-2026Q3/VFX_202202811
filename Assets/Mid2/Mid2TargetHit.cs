using UnityEngine;

[DisallowMultipleComponent]
public sealed class Mid2TargetHit : MonoBehaviour
{
    public Actor_Instantiate marks;
    public Actor_ToggleGameObject lamp;
    [SerializeField] private Transform hitPoint;

    private bool activeInMid2;

    private void Awake()
    {
        // Mid and Mid2 share the same target prefab. Only the Mid2 scene uses this activity.
        activeInMid2 = gameObject.scene.name == "Mid2";
        if (marks != null)
            marks.gameObject.SetActive(activeInMid2);
    }

    public void LightOn(GameObject bullet)
    {
        if (activeInMid2 && lamp != null && lamp.Target != null && !lamp.Target.activeSelf)
            lamp.Activate(bullet);
    }

    public void PlaceAtContact(Vector3 point, Vector3 normal)
    {
        if (!activeInMid2 || marks == null || marks.surfaceCollider == null || hitPoint == null)
            return;

        var surface = marks.surfaceCollider;
        if (Vector3.Dot(normal, point - surface.bounds.center) < 0f)
            normal = -normal;
        normal.Normalize();
        if (normal.sqrMagnitude < 0.5f)
            return;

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
            return;
        }

        // A contact on the very rim need not intersect a triangle in a second raycast.
        // Use that real contact and the same prefab, alignment and lifetime as the class actor.
        foreach (var entry in marks.prefabs)
        {
            if (entry == null || entry.prefab == null)
                continue;
            Quaternion rotation = entry.alignToSurface ? Quaternion.FromToRotation(Vector3.up, normal) : Quaternion.identity;
            GameObject mark = Instantiate(entry.prefab, point, rotation, marks.attachToThis ? marks.transform : null);
            if (entry.lifetime > 0f)
                Destroy(mark, entry.lifetime);
        }
    }

    public void PlaceAlongFlight(Vector3 position, Vector3 forward)
    {
        if (!activeInMid2 || marks == null || marks.surfaceCollider == null)
            return;
        float reach = marks.traceBackDistance;
        if (marks.surfaceCollider.Raycast(new Ray(position - forward * reach, forward), out RaycastHit hit, reach * 2f))
            PlaceAtContact(hit.point, hit.normal);
    }

    // Other Bullet-tagged classroom projectiles can use this same prefab without a relay.
    private void OnCollisionEnter(Collision collision)
    {
        if (!activeInMid2 || collision.contactCount == 0 || collision.collider.GetComponentInParent<Mid2TargetHitSetup>() != null)
            return;
        var body = collision.rigidbody;
        GameObject bullet = body != null ? body.gameObject : collision.gameObject;
        if (!bullet.CompareTag("Bullet"))
            return;
        LightOn(bullet);
        var hit = collision.GetContact(0);
        PlaceAtContact(hit.point, hit.normal);
    }
}
