using UnityEngine;

// The class projectile invokes OnProjectileHit just before destroying itself.
// Either that event or the disc's physics contact can complete the hit first.
[DisallowMultipleComponent]
[AddComponentMenu("Mid2/Projectile Hit Relay")]
public sealed class Mid2TargetHitSetup : MonoBehaviour
{
    [SerializeField] internal GameObject roomPrefab;
    [SerializeField] private GameObject targetPrefab;
    [SerializeField] private GameObject paintPrefab;

    internal Mid2TargetHit ConnectTarget(Transform disc)
    {
        var target = disc.GetComponent<Mid2TargetHit>();
        if (target == null)
            target = disc.gameObject.AddComponent<Mid2TargetHit>();
        return target.Connect(targetPrefab, paintPrefab) ? target : null;
    }

    private Mid2TargetHit FindTarget(GameObject hitObject)
    {
        var target = hitObject.GetComponentInParent<Mid2TargetHit>();
        if (target != null && target.HasLiveEffects)
            return target;
        if (!Mid2TargetHit.IsActivityScene(hitObject.scene.name))
            return null;
        for (Transform part = hitObject.transform; part != null && part.parent != null; part = part.parent)
        {
            if (part.parent.name != "TargetRow_4")
                continue;
            string n = part.name;
            if (n == "Target_01" || n == "Target_02" || n == "Target_03" || n == "Target_04")
                return ConnectTarget(part);
        }
        return null;
    }

    private bool handled;

    public void OnProjectileHit(GameObject hitObject)
    {
        if (handled || hitObject == null)
            return;

        if (hitObject.GetComponentInParent<YellowPipeBulletContact>() is YellowPipeBulletContact pipe)
        {
            handled = true;
            pipe.OnProjectileImpact(gameObject);
            return;
        }

        if (hitObject.TryGetComponent<Mid2LampLens>(out var lens))
        {
            handled = true;
            lens.HitLens();
            return;
        }

        var target = FindTarget(hitObject);
        if (target == null)
            return;

        target.LightOn(gameObject);
        handled = target.PlaceAlongFlight(transform.position, transform.forward);
    }

    internal void ApplyContact(Mid2TargetHit target, ContactPoint contact)
    {
        if (handled)
            return;

        target.LightOn(gameObject);
        handled = target.PlaceAtContact(contact.point, contact.normal);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (handled || collision.contactCount == 0)
            return;
        var target = FindTarget(collision.collider.gameObject);
        if (target != null)
            ApplyContact(target, collision.GetContact(0));
    }
}
