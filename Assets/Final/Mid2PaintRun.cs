using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.VFX;

[DisallowMultipleComponent]
public sealed class Mid2PaintRun : MonoBehaviour
{
    [SerializeField] private DecalProjector splat;
    [SerializeField] private Material trailMaterial;
    [SerializeField] private VisualEffectAsset surfaceBead;
    [SerializeField] private VisualEffectAsset fallingDrop;
    [SerializeField, Min(0.1f)] private float flowSpeed = 0.85f;
    [SerializeField, Min(0.008f)] private float trailWidth = 0.047f;
    [SerializeField, Range(0.025f, 0.4f)] private float dropSize = 0.11f;

    [SerializeField, Range(0.12f, 6f)] private float dripInterval = 1f;

    private const float Step = 0.045f;
    private const float FaceOffset = 0.004f;
    private const float RimPause = 0.23f;
    private const float Gravity = 9.81f;
    private const int DropsToFillMark = 3;
    private DecalProjector floorMark;
    private VFXSpawnerState dropState;
    private static readonly int IntervalId = Shader.PropertyToID("DripInterval");
    private static readonly int SizeId = Shader.PropertyToID("DropSize");
    private static readonly int LifetimeId = Shader.PropertyToID("FallTime");
    private static readonly AnimationCurve Width = new AnimationCurve(
        new Keyframe(0f, 1.32f), new Keyframe(0.26f, 0.94f),
        new Keyframe(0.78f, 0.72f), new Keyframe(1f, 0.83f));

    private IEnumerator Start()
    {
        var target = GetComponentInParent<Mid2TargetHit>();
        if (target == null || target.marks == null || target.marks.surfaceCollider == null)
            yield break;

        target.ReportPaintCreated(splat, this);

        // The classroom impact actor places the mark with local +Y facing out.
        Vector3 normal = transform.up;
        Vector3 down = Vector3.ProjectOnPlane(Vector3.down, normal);
        bool hasSlope = down.sqrMagnitude > 0.0001f;
        down = hasSlope ? down.normalized : Vector3.ProjectOnPlane(Vector3.forward, normal).normalized;
        var frame = new GameObject("Paint flow").transform;
        frame.SetPositionAndRotation(transform.position, Quaternion.LookRotation(normal, -down));
        frame.SetParent(transform, true);
        var points = TraceFace(target.marks.surfaceCollider, frame, hasSlope);
        var line = MakeTrail(frame);

        if (splat != null)
        {
            splat.transform.Rotate(Vector3.forward, Random.Range(0f, 360f), Space.Self);
            Vector3 size = splat.size;
            float scale = Random.Range(0.91f, 1.09f);
            size = new Vector3(size.x * scale, size.y * scale, size.z);
            const float revealTime = 0.095f;
            for (float elapsed = 0f; elapsed < revealTime; elapsed += Time.deltaTime)
            {
                float amount = Mathf.SmoothStep(0.32f, 1f, elapsed / revealTime);
                splat.size = new Vector3(size.x * amount, size.y * amount, size.z);
                yield return null;
            }
            splat.size = size;
        }

        float speed = Mathf.Max(0.1f, flowSpeed) * Random.Range(0.9f, 1.1f);
        float beadOffset = Mathf.Max(0.013f, dropSize * 0.24f);
        float pathLength = 0f;
        for (int i = 1; i < points.Count; i++)
            pathLength += Vector3.Distance(points[i - 1], points[i]);

        Vector3 head = points[0];
        Vector3 lift = Vector3.forward * beadOffset;
        var bead = SpawnParticle(surfaceBead, frame.TransformPoint(head + lift), frame,
            dropSize, Mathf.Min(60f, pathLength / speed + RimPause + 1f));
        line.positionCount = 1;
        line.SetPosition(0, head);
        int next = 1;
        while (next < points.Count)
        {
            float budget = Time.deltaTime * speed;
            while (budget > 0f && next < points.Count)
            {
                Vector3 goal = points[next];
                float gap = Vector3.Distance(head, goal);
                line.positionCount = next + 1;
                head = Vector3.MoveTowards(head, goal, budget);
                line.SetPosition(next, head);
                if (budget < gap)
                    break;
                budget -= gap;
                next++;
            }
            if (bead != null)
                bead.transform.position = frame.TransformPoint(head + lift);
            yield return null;
        }

        yield return new WaitForSeconds(RimPause);
        if (bead != null)
        {
            bead.SetActive(false);
            Destroy(bead);
        }

        Vector3 release = frame.TransformPoint(head + lift);
        float life = 0.85f;
        bool hasFloor = FindLanding(release, target, out RaycastHit floor);
        if (hasFloor)
        {
            float distance = Mathf.Max(0f, floor.distance - dropSize * 0.28f);
            life = Mathf.Max(0.025f, Mathf.Sqrt(2f * distance / Gravity));
        }

        // One emitter per finished mark. The graph repeats the pipe's one-drop burst.
        // Parenting to the mark stops the source when that mark leaves the scene.
        var emitter = SpawnParticle(fallingDrop, release, frame, dropSize, life,
            Mathf.Clamp(dripInterval, 0.12f, 6f));
        if (hasFloor && splat != null && emitter != null)
            yield return WatchDrops(emitter.GetComponent<VisualEffect>(), floor, life);
    }

    private static bool FindLanding(Vector3 release, Mid2TargetHit target, out RaycastHit floor)
    {
        floor = default;
        float nearest = float.PositiveInfinity;
        // Check once per paint run. A player crossing the stream must not become its floor.
        foreach (var hit in Physics.RaycastAll(release, Vector3.down, 32f,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.distance >= nearest || hit.normal.y <= 0.1f
                || hit.collider.transform.IsChildOf(target.transform)
                || hit.collider.GetComponentInParent<CharacterController>() != null
                || hit.collider.GetComponentInParent<Projectile_Bullet>() != null)
                continue;
            nearest = hit.distance;
            floor = hit;
        }
        return floor.collider != null;
    }

    private IEnumerator WatchDrops(VisualEffect effect, RaycastHit floor, float fallTime)
    {
        // Read the existing graph's periodic burst so an impact cannot precede its drop.
        var systems = new List<string>(1);
        effect.GetSpawnSystemNames(systems);
        int systemId = systems.Count > 0 ? Shader.PropertyToID(systems[0]) : 0;
        if (systems.Count > 0)
            dropState = new VFXSpawnerState();
        float lastBurstTime = -1f;
        float earliestNext = float.NegativeInfinity;
        int previousAlive = 0;
        int drops = 0;
        while (effect != null && floor.collider != null && drops < DropsToFillMark)
        {
            bool burst = false;
            if (dropState != null)
            {
                effect.GetSpawnSystemInfo(systemId, dropState);
                burst = dropState.spawnCount >= 1f && dropState.totalTime != lastBurstTime;
                if (burst)
                    lastBurstTime = dropState.totalTime;
            }
            // The live count also catches a burst between script frames. Ignore
            // the delayed GPU count if the CPU already reported that same drop.
            int alive = effect.aliveParticleCount;
            if ((burst || alive > previousAlive) && Time.time >= earliestNext)
            {
                earliestNext = Time.time + Mathf.Clamp(dripInterval, 0.12f, 6f) * 0.65f;
                StartCoroutine(SpreadOnLanding(floor, fallTime, ++drops));
            }
            previousAlive = alive;
            yield return null;
        }
        ReleaseSpawnState();
    }

    private IEnumerator SpreadOnLanding(RaycastHit hit, float fallTime, int dropNumber)
    {
        yield return new WaitForSeconds(fallTime);
        if (hit.collider == null || splat == null)
            yield break;

        if (floorMark == null)
        {
            // The classroom decal root's +Y follows the surface normal. Its child
            // projector points inward. Copy that child only, without the drip script.
            Quaternion surface = Quaternion.FromToRotation(Vector3.up, hit.normal);
            Quaternion twist = Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up);
            Quaternion projector = surface * twist * Quaternion.Euler(90f, 0f, 0f);
            floorMark = Instantiate(splat, hit.point + hit.normal * 0.002f,
                projector, hit.collider.transform);
            floorMark.name = "Floor Paint Splat";
            floorMark.size = new Vector3(dropSize, dropSize, 0.12f);
        }

        float from = floorMark.size.x;
        float to = dropSize * (3.4f + 0.8f * (dropNumber - 1));
        const float spreadTime = 0.09f;
        for (float t = 0f; t < spreadTime && floorMark != null; t += Time.deltaTime)
        {
            float diameter = Mathf.SmoothStep(from, to, t / spreadTime);
            floorMark.size = new Vector3(diameter, diameter, 0.12f);
            yield return null;
        }
        if (floorMark != null)
            floorMark.size = new Vector3(to, to, 0.12f);
    }

    private void ReleaseSpawnState()
    {
        ((System.IDisposable)dropState)?.Dispose();
        dropState = null;
    }

    private void OnDestroy() => ReleaseSpawnState();

    private static List<Vector3> TraceFace(Collider surface, Transform frame, bool hasSlope)
    {
        var points = new List<Vector3>();
        Vector3 origin = frame.position;
        Vector3 normal = frame.forward;
        float phase = Random.Range(0f, Mathf.PI * 2f);
        float bend = Random.Range(0.016f, 0.035f);

        bool Sample(float distance, out Vector3 local)
        {
            float sideways = bend * (Mathf.Sin(phase + distance * 7f) - Mathf.Sin(phase))
                * Mathf.Clamp01(distance / 0.16f);
            Vector3 probe = origin - frame.up * distance + frame.right * sideways;
            if (surface.Raycast(new Ray(probe + normal * 0.09f, -normal), out RaycastHit hit, 0.18f)
                && Vector3.Dot(normal, hit.normal) > 0.65f)
            {
                local = frame.InverseTransformPoint(hit.point + hit.normal * FaceOffset);
                return true;
            }
            local = Vector3.zero;
            return false;
        }

        bool startsOnFace = Sample(0f, out Vector3 start);
        points.Add(startsOnFace ? start : Vector3.forward * FaceOffset);
        if (!hasSlope || !startsOnFace)
            return points;

        float limit = surface.bounds.size.magnitude + Step;
        for (float distance = Step; distance < limit; distance += Step)
        {
            if (Sample(distance, out Vector3 point))
            {
                points.Add(point);
                continue;
            }
            // Refine the last step against the mesh, including shots near the curved rim.
            float low = distance - Step;
            float high = distance;
            Vector3 edge = points[points.Count - 1];
            for (int i = 0; i < 9; i++)
            {
                float middle = (low + high) * 0.5f;
                if (Sample(middle, out var edgePoint))
                {
                    low = middle;
                    edge = edgePoint;
                }
                else
                    high = middle;
            }
            if ((edge - points[points.Count - 1]).sqrMagnitude > 0.0000001f)
                points.Add(edge);
            break;
        }
        return points;
    }

    private LineRenderer MakeTrail(Transform frame)
    {
        var line = frame.gameObject.AddComponent<LineRenderer>();
        line.sharedMaterial = trailMaterial;
        line.useWorldSpace = false;
        line.alignment = LineAlignment.TransformZ;
        line.generateLightingData = true;
        line.widthCurve = Width;
        line.widthMultiplier = trailWidth * Random.Range(0.90f, 1.10f);
        line.numCornerVertices = 3;
        line.numCapVertices = 5;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = true;
        line.positionCount = 0;
        return line;
    }

    private GameObject SpawnParticle(VisualEffectAsset graph, Vector3 worldPoint,
        Transform parent, float size, float lifetime, float interval = 0f)
    {
        if (graph == null)
            return null;
        var emitter = new GameObject(graph.name);
        emitter.SetActive(false);
        if (emitter.scene != gameObject.scene)
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(emitter, gameObject.scene);
        emitter.transform.position = worldPoint;
        emitter.transform.SetParent(parent, true);
        var effect = emitter.AddComponent<VisualEffect>();
        effect.visualEffectAsset = graph;
        effect.SetFloat(SizeId, size);
        effect.SetFloat(LifetimeId, lifetime);
        if (interval > 0f)
            effect.SetFloat(IntervalId, interval);
        emitter.SetActive(true);
        return emitter;
    }
}
