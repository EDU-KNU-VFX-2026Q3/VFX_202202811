using UnityEngine;

[RequireComponent(typeof(Usable_Beam), typeof(Grabbable_Handheld))]
public sealed class FinalBreachBeamHit : MonoBehaviour
{
    private Usable_Beam beam;
    private Grabbable_Handheld handheld;

    private void Awake()
    {
        beam = GetComponent<Usable_Beam>();
        handheld = GetComponent<Grabbable_Handheld>();
        if (beam.OnBeamHit == null)
            beam.OnBeamHit = new GameObjectEvent();
        beam.OnBeamHit.AddListener(ReportBeamHit);
    }

    private void ReportBeamHit(GameObject target)
    {
        if (target == null || !target.TryGetComponent<Trigger_OnHitPoint>(out _))
            return;

        foreach (var receiver in target.GetComponents<Trigger_OnHitPoint>())
        {
            if (!receiver.AcceptBeam || !receiver.isActiveAndEnabled)
                continue;

            // The course beam already confirmed this object. Recover the surface coordinates for VFX.
            Transform muzzle = handheld.MuzzlePoint;
            var surface = receiver.GetComponent<Collider>();
            Ray ray = new Ray(muzzle.position, muzzle.forward);
            if (surface.Raycast(ray, out var hit, beam.MaxDistance))
                receiver.ReceiveHit(hit.point, hit.normal, HitSource.Beam);
            else
                receiver.ReceiveHit(surface.bounds.ClosestPoint(ray.origin), -ray.direction, HitSource.Beam);
        }
    }

    private void OnDestroy()
    {
        if (beam != null)
            beam.OnBeamHit.RemoveListener(ReportBeamHit);
    }
}
