using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public sealed class Mid2LampLens : MonoBehaviour
{
    [SerializeField] private Light spot;
    [SerializeField] private Renderer lensRenderer;
    [SerializeField] private Material unlitLens;
    [SerializeField] private Material sparkMaterial;
    private bool hit;

    private void OnCollisionEnter(Collision other)
    {
        // The collider is on the lens itself. A housing or neighbouring fixture is a separate solid.
        if (other.collider.GetComponentInParent<Projectile_Bullet>() != null ||
            other.collider.CompareTag("Bullet"))
            HitLens();
    }

    public void HitLens()
    {
        if (hit || !isActiveAndEnabled)
            return;
        hit = true;
        Vector3 normal = transform.up;
        Vector3 center = transform.TransformPoint(Vector3.up);
        EmitSparks(center + normal * 0.018f, normal);
        StartCoroutine(FlashThenOff());
    }

    private IEnumerator FlashThenOff()
    {
        spot.intensity *= 1.65f;
        yield return new WaitForSeconds(0.055f);
        spot.enabled = false;
        lensRenderer.sharedMaterial = unlitLens;
    }

    private void EmitSparks(Vector3 position, Vector3 normal)
    {
        var flash = new GameObject("Lens flash");
        flash.SetActive(false);
        flash.transform.SetPositionAndRotation(position, Quaternion.identity);
        flash.transform.SetParent(transform, true);
        var particles = flash.AddComponent<ParticleSystem>();
        var main = particles.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.4f;
        main.maxParticles = 28;
        main.startSpeed = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.gravityModifier = 0.19f;
        var shape = particles.shape;
        shape.enabled = false;
        var emission = particles.emission;
        emission.enabled = false;
        var fade = particles.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.18f),
                new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = sparkMaterial;
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = 0.035f;
        renderer.lengthScale = 1.3f;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        flash.SetActive(true);
        particles.Play(false);

        Vector3 tangent = Vector3.Cross(normal, Vector3.right).normalized;
        if (tangent.sqrMagnitude < 0.1f)
            tangent = Vector3.Cross(normal, Vector3.forward).normalized;
        Vector3 across = Vector3.Cross(normal, tangent);
        Color32 yellow = new Color32(255, 243, 175, 255);
        float angleSeed = Random.value * Mathf.PI * 2f;
        for (int i = 0; i < 21; i++)
        {
            float angle = angleSeed + i * 2.3999632f + Random.Range(-0.12f, 0.12f);
            Vector3 radial = tangent * Mathf.Cos(angle) + across * Mathf.Sin(angle);
            Vector3 direction = (radial + normal * Random.Range(0.15f, 1.25f)).normalized;
            var particle = new ParticleSystem.EmitParams
            {
                position = position + radial * Random.Range(0f, 0.035f),
                velocity = direction * Random.Range(1.4f, 4.8f),
                startLifetime = Random.Range(0.12f, 0.29f),
                startSize = Random.Range(0.019f, 0.046f),
                startColor = i % 2 == 0 ? (Color32)Color.white : yellow
            };
            particles.Emit(particle, 1);
        }
        Destroy(flash, 0.42f);
    }
}
