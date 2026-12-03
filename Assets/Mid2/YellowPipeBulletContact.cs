using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(WaterSwitch))]
public sealed class YellowPipeBulletContact : MonoBehaviour
{
    private bool waterStopped;

    private void OnCollisionEnter(Collision hit)
    {
        StopOnBullet(hit.collider);
    }

    private void OnTriggerEnter(Collider other)
    {
        StopOnBullet(other);
    }

    private void StopOnBullet(Collider other)
    {
        if (waterStopped)
            return;

        // Some class projectiles put the collider on a child of the bullet.
        if (other.gameObject.tag != "Bullet" && other.GetComponentInParent<Projectile_Bullet>() == null)
            return;

        waterStopped = true;
        GetComponent<WaterSwitch>().StopWater();
    }
}
