using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
[RequireComponent(typeof(WaterSwitch))]
public sealed class YellowPipeBulletContact : MonoBehaviour
{
    private const float ProbeDepth = 0.23f;
    private readonly Queue<int> recentProjectileHits = new Queue<int>(24);
    private readonly Queue<GameObject> marks = new Queue<GameObject>(8);
    private bool waterStopped;
    private Material hotSpark;
    private Material crackEdge;
    private Material crackCenter;

    private Trigger_OnHitPoint pipeTrigger;

    private void Awake()
    {
        if (gameObject.scene.name != "Final")
            return;
        pipeTrigger = gameObject.AddComponent<Trigger_OnHitPoint>();
        pipeTrigger.AcceptProjectile = true;
        pipeTrigger.AcceptArea = false;
        pipeTrigger.AcceptMelee = false;
        pipeTrigger.AcceptBeam = false;
        pipeTrigger.RequiredTags = new[] { "Bullet" };
        pipeTrigger.OnHitPositionAndNormal = new UnityEngine.Events.UnityEvent<Vector3, Vector3>();
        pipeTrigger.OnHitPositionAndNormal.AddListener(PipeHit);
    }

    private void OnCollisionEnter(Collision hit)
    {
        if (pipeTrigger != null)
            return;
        if (hit.contactCount == 0)
        {
            HandleCollider(hit.collider, null);
            return;
        }

        HandleCollider(hit.collider, hit.GetContact(0));
    }

    private void OnTriggerEnter(Collider other)
    {
        if (pipeTrigger == null)
            HandleCollider(other, null);
    }

    private void HandleCollider(Collider other, ContactPoint? contact)
    {
        if (other == null)
            return;
        var bullet = other.GetComponentInParent<Projectile_Bullet>();
        if (bullet == null && other.gameObject.tag != "Bullet")
            return;
        ApplyImpact(bullet != null ? bullet.gameObject : other.gameObject, contact);
    }

    internal void OnProjectileImpact(GameObject projectile)
    {
        // In Final, the course trigger on the pipe reports this same collision at its contact point.
        if (pipeTrigger == null)
            ApplyImpact(projectile, null);
    }

    private void ApplyImpact(GameObject projectile, ContactPoint? contact)
    {
        if (projectile == null)
            return;

        StopLeak();

        // Both collision listeners can report one shot. Only count it once.
        int projectileId = projectile.GetInstanceID();
        if (recentProjectileHits.Contains(projectileId))
            return;

        var surface = GetComponent<MeshCollider>();
        if (!TryGetImpact(surface, projectile, contact, out var point, out var normal))
            return;

        var pipeRenderer = GetComponent<MeshRenderer>();
        if (pipeRenderer == null || pipeRenderer.sharedMaterial == null)
            return;

        if (recentProjectileHits.Count >= 24)
            recentProjectileHits.Dequeue();
        recentProjectileHits.Enqueue(projectileId);
        DrawImpact(surface, pipeRenderer.sharedMaterial.shader, point, normal);
    }

    private void PipeHit(Vector3 point, Vector3 normal)
    {
        StopLeak();
        var surface = GetComponent<MeshCollider>();
        var pipeRenderer = GetComponent<MeshRenderer>();
        if (surface != null && pipeRenderer != null && pipeRenderer.sharedMaterial != null)
            DrawImpact(surface, pipeRenderer.sharedMaterial.shader, point, normal);
    }

    private void StopLeak()
    {
        if (!waterStopped)
        {
            waterStopped = true;
            GetComponent<WaterSwitch>().StopWater();
            FinalWaterRoomRecordingLabels.ShowPuddle(gameObject.scene);
            Transform splashLight = transform.Find("Point Light (2)");
            if (splashLight != null && splashLight.TryGetComponent<Light>(out var light))
                light.enabled = false;
        }
    }

    private void DrawImpact(Collider surface, Shader shader, Vector3 point, Vector3 normal)
    {
        LeaveCrack(surface, shader, point, normal);
        StartCoroutine(EmitSparks(shader, point, normal));
    }

    private static bool TryGetImpact(MeshCollider surface, GameObject projectile,
        ContactPoint? contact, out Vector3 point, out Vector3 normal)
    {
        point = contact.HasValue ? contact.Value.point : projectile.transform.position;
        normal = Vector3.zero;
        if (surface == null)
            return false;

        Vector3 incoming = projectile.transform.forward;

        if (contact.HasValue)
        {
            normal = contact.Value.normal;
            if (Vector3.Dot(normal, incoming) > 0f)
                normal = -normal;
            if (surface.Raycast(new Ray(point + normal * ProbeDepth, -normal),
                    out var snapped, ProbeDepth * 2f))
            {
                point = snapped.point;
                normal = snapped.normal;
            }
            return normal.sqrMagnitude > 0.1f;
        }

        float reach = surface.bounds.size.magnitude + 0.2f;
        if (surface.Raycast(new Ray(point - incoming * reach, incoming), out var hit, reach * 2f))
        {
            point = hit.point;
            normal = hit.normal;
            return true;
        }
        // From some angles the projectile centerline misses the contact made by its collider.
        // Probe the near side of the pipe around the position reported by the event.
        Vector3 near = surface.bounds.ClosestPoint(point);
        Vector3 side = Vector3.Cross(incoming, surface.transform.up).normalized;
        float best = float.PositiveInfinity;
        for (int i = -1; i <= 1; i++)
        {
            for (int j = -1; j <= 1; j++)
            {
                Vector3 sample = near + side * (i * 0.12f) + surface.transform.up * (j * 0.12f);
                if (!surface.Raycast(new Ray(sample - incoming * reach, incoming),
                        out hit, reach * 2f))
                    continue;
                float sqrDistance = (hit.point - projectile.transform.position).sqrMagnitude;
                if (sqrDistance >= best)
                    continue;
                best = sqrDistance;
                point = hit.point;
                normal = hit.normal;
            }
        }
        return normal.sqrMagnitude > 0.1f;
    }

    private void LeaveCrack(Collider surface, Shader shader, Vector3 point, Vector3 normal)
    {
        var mark = new GameObject("Pipe Impact Crack").transform;
        mark.SetParent(transform, false);
        if (marks.Count >= 8)
            Destroy(marks.Dequeue());
        marks.Enqueue(mark.gameObject);
        if (crackEdge == null)
            crackEdge = MakeMaterial(shader, "Exposed steel around crack", new Color(0.44f, 0.40f, 0.32f),
            new Color(0.19f, 0.13f, 0.067f));
        if (crackCenter == null)
            crackCenter = MakeMaterial(shader, "Dark crack", new Color(0.045f, 0.031f, 0.024f), Color.black);

        Vector3 up = Vector3.ProjectOnPlane(transform.up, normal);
        if (up.sqrMagnitude < 0.01f)
            up = Vector3.ProjectOnPlane(transform.forward, normal);
        up.Normalize();
        Vector3 across = Vector3.Cross(up, normal).normalized;
        TraceBranch(mark, surface, point, normal, across, up, new[]
        {
            new Vector2(-.13f,.13f), new Vector2(-.045f,.065f), Vector2.zero,
            new Vector2(.041f,-.051f),new Vector2(.026f,-.101f),new Vector2(.082f,-.164f)
        }, .024f);
        TraceBranch(mark, surface, point, normal, across, up, new[]
        {
            Vector2.zero, new Vector2(.060f,.016f),new Vector2(.094f,.065f),new Vector2(.142f,.078f)
        }, .016f);
        TraceBranch(mark, surface, point, normal, across, up, new[]
        {
            new Vector2(.041f,-.051f),new Vector2(-.028f,-.083f),new Vector2(-.084f,-.076f),new Vector2(-.121f,-.104f)
        }, .016f);
    }

    private void TraceBranch(Transform mark, Collider surface, Vector3 point, Vector3 normal,
        Vector3 across, Vector3 up, Vector2[] path, float width)
    {
        var positions = new List<RaycastHit>();
        for (int segment = 0; segment < path.Length - 1; segment++)
        {
            for (int sample = segment == 0 ? 0 : 1; sample <= 3; sample++)
            {
                Vector2 delta = Vector2.Lerp(path[segment], path[segment + 1], sample / 3f);
                Vector3 probe = point + across * delta.x + up * delta.y + normal * ProbeDepth;
                if (surface.Raycast(new Ray(probe, -normal), out var hit, ProbeDepth * 1.8f)
                    && Vector3.Dot(hit.normal, normal) > 0.25f)
                {
                    positions.Add(hit);
                    continue;
                }
                DrawCrack(mark, positions, width);
                positions.Clear();
            }
        }
        DrawCrack(mark, positions, width);
    }

    private void DrawCrack(Transform mark, List<RaycastHit> points, float width)
    {
        if (points.Count < 2)
            return;
        DrawCrackLayer(mark, points, "Scuffed paint edge", crackEdge, width, 0.003f);
        DrawCrackLayer(mark, points, "Crack line", crackCenter, width * 0.57f, 0.007f);
    }

    private static void DrawCrackLayer(Transform mark, List<RaycastHit> points, string effectName,
        Material material, float width, float lift)
    {
        var layer = new GameObject(effectName);
        layer.transform.SetParent(mark, false);
        var line = layer.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.sharedMaterial = material;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.generateLightingData = true;
        line.numCornerVertices = 2;
        line.widthMultiplier = width;
        line.widthCurve = new AnimationCurve(new Keyframe(0f, .25f), new Keyframe(.43f, 1f), new Keyframe(1f, .12f));
        line.positionCount = points.Count;
        for (int i = 0; i < points.Count; i++)
            line.SetPosition(i, layer.transform.InverseTransformPoint(points[i].point + points[i].normal * lift));
    }

    private IEnumerator EmitSparks(Shader shader, Vector3 point, Vector3 normal)
    {
        if (hotSpark == null)
        {
            hotSpark = MakeMaterial(shader, "Hot amber metal sparks", new Color(1f, 0.43f, 0.07f),
                new Color(5f, 1.65f, 0.24f));
            hotSpark.SetFloat("_Cull", 0f);
        }

        var effect = new GameObject("Pipe Metal Sparks");
        effect.transform.SetParent(transform, false);
        Vector3 start = point + normal * 0.045f;
        const int count = 16;
        var streaks = new LineRenderer[count];
        var velocities = new Vector3[count];
        var lifetimes = new float[count];
        var widths = new float[count];
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Spark");
            go.transform.SetParent(effect.transform, false);
            var streak = go.AddComponent<LineRenderer>();
            streak.useWorldSpace = true;
            streak.sharedMaterial = hotSpark;
            streak.positionCount = 2;
            streak.shadowCastingMode = ShadowCastingMode.Off;
            streak.receiveShadows = false;
            streak.generateLightingData = true;
            streaks[i] = streak;

            Vector3 direction = (normal * 0.76f + Random.insideUnitSphere * 0.8f + Vector3.up * 0.30f).normalized;
            velocities[i] = direction * Random.Range(2.2f, 5.6f);
            lifetimes[i] = Random.Range(0.20f, 0.43f);
            widths[i] = Random.Range(0.011f, 0.020f);
        }

        Vector3 gravity = Vector3.down * 7.2f;
        for (float time = 0.018f; time < 0.43f; time += Time.deltaTime)
        {
            for (int i = 0; i < count; i++)
            {
                var streak = streaks[i];
                float life = 1f - time / lifetimes[i];
                streak.enabled = life > 0f;
                if (life <= 0f)
                    continue;
                float tailTime = Mathf.Max(0f, time - 0.056f * life);
                streak.widthMultiplier = widths[i] * Mathf.Sqrt(life);
                streak.SetPosition(0, start + velocities[i] * tailTime + gravity * (0.5f * tailTime * tailTime));
                streak.SetPosition(1, start + velocities[i] * time + gravity * (0.5f * time * time));
            }
            yield return null;
        }
        Destroy(effect);
    }

    private static Material MakeMaterial(Shader shader, string name, Color baseColor, Color emission)
    {
        var material = new Material(shader) { name = name };
        material.SetColor("_BaseColor", baseColor);
        material.SetFloat("_Metallic", 0f);
        material.SetFloat("_Smoothness", .24f);
        material.SetColor("_EmissionColor", emission);
        material.EnableKeyword("_EMISSION");
        return material;
    }

    private void OnDestroy()
    {
        if (pipeTrigger != null)
            pipeTrigger.OnHitPositionAndNormal.RemoveListener(PipeHit);
        if (crackEdge != null)
            Destroy(crackEdge);
        if (crackCenter != null)
            Destroy(crackCenter);
        if (hotSpark != null)
            Destroy(hotSpark);
    }
}
