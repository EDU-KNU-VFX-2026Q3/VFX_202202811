using UnityEngine;

// The blue projectile's existing Projectile_Bullet.OnHit calls OnProjectileHit.
// Keep its confirmed target and the physics contact independently: either callback may run first.
[DisallowMultipleComponent]
[AddComponentMenu("Mid2/Projectile Hit Relay")]
public sealed class Mid2TargetHitSetup : MonoBehaviour
{
    private Mid2TargetHit confirmed;
    private Mid2TargetHit touched;
    private Vector3 point;
    private Vector3 normal;
    private bool placed;

    public void OnProjectileHit(GameObject hitObject)
    {
        if (hitObject == null || confirmed != null)
            return;
        confirmed = hitObject.GetComponentInParent<Mid2TargetHit>();
        if (confirmed == null)
            return;
        confirmed.LightOn(gameObject);
        TryPlaceMark();
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (placed || collision.contactCount == 0)
            return;
        var target = collision.collider.GetComponentInParent<Mid2TargetHit>();
        if (target == null || (confirmed != null && confirmed != target))
            return;
        ContactPoint contact = collision.GetContact(0);
        touched = target;
        point = contact.point;
        normal = contact.normal;
        TryPlaceMark();
    }

    private void TryPlaceMark()
    {
        if (placed || confirmed == null || confirmed != touched)
            return;
        placed = true;
        confirmed.PlaceAtContact(point, normal);
    }

    private void OnDestroy()
    {
        // The class projectile is destroyed after OnHit. Recover a confirmed hit
        // from its flight line if Unity did not supply a separate contact to this relay.
        if (!placed && confirmed != null)
            confirmed.PlaceAlongFlight(transform.position, transform.forward);
    }
}
