using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class FinalMissionComplete : MonoBehaviour
{
    private const string ScenePath = "Assets/Final/Final.unity";
    private const float DoorWidth = 2.4f;
    private const float DoorHeight = 2.75f;

    private readonly HashSet<Transform> hits = new HashSet<Transform>();
    private readonly Transform[] targets = new Transform[4];
    private readonly List<Material> materials = new List<Material>();
    private Transform waterExit;
    private Transform slider;
    private Light corridor;
    private Light statusGlow;
    private Material terminalScreen;
    private Light terminalGlow;
    private Trigger_OnInteract terminal;
    private bool ready;
    private bool breached;
    private bool gateOpened;
    internal bool GateOpened => gateOpened;
    internal Transform MissionTerminal => terminal != null ? terminal.transform : null;
    internal Vector3 DoorLabelPosition { get; private set; }
    private GameObject beamStation;
    private ParticleSystem impactSparks;
    private Trigger_OnHitPoint pistolHit;
    private Trigger_OnHitPoint beamHit;
    private Material statusMaterial;
    private Material corridorFixture;
    private Texture2D completionLabel;
    private AudioClip completionTone;
    private float bannerUntil;
    private bool completed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= Install;
        SceneManager.sceneLoaded += Install;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallLoadedScenes()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
            Install(SceneManager.GetSceneAt(i), LoadSceneMode.Single);
    }

    private static void Install(Scene scene, LoadSceneMode mode)
    {
        if (scene.path != ScenePath)
            return;

        Transform row = null;
        Transform hangar = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == "TargetRow_4")
                row = root.transform;
            if (root.name == "Industrial_Zone_Hangar_Wooden")
                hangar = root.transform;
        }
        if (row == null || hangar == null || row.GetComponent<FinalMissionComplete>() != null)
            return;

        Transform wall = hangar.Find("Hangar_Wooden_Small_Room_Wall_Front (13)");
        Transform waterExit = hangar.Find("PipeDoor_AfterWater");
        Shader metalShader = Shader.Find("Universal Render Pipeline/Lit");
        if (wall == null || waterExit == null || metalShader == null || !TryGetWallBounds(wall, out var bounds))
        {
            Debug.LogWarning("[Final Mission] 사격장 출구 설치에 필요한 벽이나 셰이더를 찾지 못했습니다.");
            return;
        }

        var targets = new Transform[4];
        for (int i = 0; i < targets.Length; i++)
        {
            targets[i] = row.Find("Target_0" + (i + 1));
            if (targets[i] == null)
            {
                Debug.LogWarning("[Final Mission] 사격장 표적 네 개를 확인할 수 없습니다.");
                return;
            }
        }
        var mission = row.gameObject.AddComponent<FinalMissionComplete>();
        targets.CopyTo(mission.targets, 0);
        mission.waterExit = waterExit;
        GameObject beamPrefab = Resources.Load<GameObject>("FinalElectricBeam");
        if (beamPrefab == null)
        {
            Debug.LogWarning("[Final Mission] 돌파용 전기 빔 프리팹을 찾을 수 없습니다.");
            Destroy(mission);
            return;
        }
        mission.BuildExit(wall, bounds, metalShader, beamPrefab);
    }

    internal static void ReportHit(Mid2TargetHit target)
    {
        Transform row = target.transform.parent;
        if (row == null || !row.TryGetComponent<FinalMissionComplete>(out var mission) || mission.completed)
            return;

        foreach (Transform required in mission.targets)
        {
            if (target.transform == required)
            {
                mission.hits.Add(required);
                mission.UpdateBreachReadiness();
                return;
            }
        }
    }

    private void Update()
    {
        UpdateBreachReadiness();
    }

    private void UpdateBreachReadiness()
    {
        if (ready || beamStation == null || hits.Count != targets.Length
            || waterExit == null || !waterExit.gameObject.activeSelf)
            return;

        ready = true;
        beamStation.SetActive(true);
        Debug.Log("[Final 1.9.18] 표적 4개 · 전기 빔 사용 가능", beamStation);
        SetStatus(new Color(1f, 0.77f, 0.09f));
    }

    public void CompleteFromTerminal(GameObject player)
    {
        if (!gateOpened || completed || player == null || player.GetComponentInParent<Player_State>() == null)
            return;

        completed = true;
        StartCoroutine(PlayCompletion());
    }

    private IEnumerator PlayCompletion()
    {
        // Gather at the screen, release a green pulse, then let the trailing particles fade.
        var face = terminal.transform;
        Vector3 center = face.position + face.up * 0.05f - face.forward * 0.22f;
        SetTerminalColor(new Color(0.20f, 0.80f, 1f));
        EmitRing(center, face, 0.43f, -0.78f, 0.53f, 32, new Color(0.20f, 0.87f, 1f));
        yield return new WaitForSeconds(0.52f);

        SetStatus(new Color(0.18f, 1f, 0.32f));
        SetTerminalColor(new Color(0.18f, 1f, 0.32f));
        corridor.intensity = 6.5f;
        ShowBanner();
        PlayTone();
        Debug.Log("[Final 1.9.18] 단말기 조작 · 작전 완료", terminal);
        EmitRing(center, face, 0.07f, 1.13f, 0.68f, 52, new Color(0.28f, 1f, 0.58f));
        yield return new WaitForSeconds(0.35f);

        for (int i = 0; i < 6; i++)
        {
            corridor.intensity = Mathf.Lerp(6.5f, 3.2f, i / 5f);
            EmitRing(center, face, 0.15f, 0.27f, 0.84f, 7, new Color(0.32f, 1f, 0.65f, 0.68f));
            yield return new WaitForSeconds(0.14f);
        }
    }

    private void EmitRing(Vector3 center, Transform face, float radius, float speed, float lifetime,
        int count, Color color)
    {
        if (!impactSparks.isPlaying)
            impactSparks.Play(false);
        var particle = new ParticleSystem.EmitParams
        {
            startColor = color,
            startSize = 0.035f,
            startLifetime = lifetime
        };
        for (int index = 0; index < count; index++)
        {
            float angle = 2f * Mathf.PI * index / count;
            Vector3 radial = face.right * Mathf.Cos(angle) + face.up * Mathf.Sin(angle);
            particle.position = center + radial * radius;
            particle.velocity = radial * speed;
            impactSparks.Emit(particle, 1);
        }
    }

    private void SetTerminalColor(Color color)
    {
        terminalScreen.SetColor("_BaseColor", color);
        terminalScreen.EnableKeyword("_EMISSION");
        terminalScreen.SetColor("_EmissionColor", color * 2.3f);
        terminalGlow.color = color;
    }

    private void ShowPistolImpact(Vector3 point, Vector3 normal)
    {
        EmitSparks(point, normal, new Color(1f, 0.59f, 0.19f), 13, 0.15f, 2.4f);
    }

    private void BreakThrough(Vector3 point, Vector3 normal)
    {
        if (!ready || breached)
            return;

        breached = true;
        Debug.Log("[Final 1.9.18] 전기 빔 · 방벽 돌파", slider);
        EmitSparks(point, normal, new Color(0.25f, 0.86f, 1f), 42, 0.49f, 4.5f);
        StartCoroutine(OpenBreachedGate());
    }

    private void EmitSparks(Vector3 point, Vector3 normal, Color color, int count, float lifetime, float speed)
    {
        if (!impactSparks.isPlaying)
            impactSparks.Play(false);
        var particle = new ParticleSystem.EmitParams
        {
            position = point + normal * 0.035f,
            startColor = color
        };
        for (int i = 0; i < count; i++)
        {
            var direction = (normal + Random.insideUnitSphere * 1.35f).normalized;
            particle.velocity = direction * Random.Range(speed * 0.4f, speed);
            particle.startLifetime = Random.Range(lifetime * 0.55f, lifetime);
            particle.startSize = Random.Range(0.025f, 0.068f);
            impactSparks.Emit(particle, 1);
        }
    }

    private IEnumerator OpenBreachedGate()
    {
        SetStatus(new Color(0.18f, 0.87f, 1f));
        corridor.enabled = true;
        corridorFixture.EnableKeyword("_EMISSION");
        corridorFixture.SetColor("_EmissionColor", new Color(0.7f, 1.05f, 1.45f));

        Vector3 start = slider.localPosition;
        Vector3 end = start + Vector3.right * (DoorWidth + 0.25f);
        const float duration = 0.85f;
        float startTime = Time.time;
        while (Time.time - startTime < duration)
        {
            float travel = Mathf.SmoothStep(0f, 1f, (Time.time - startTime) / duration);
            slider.localPosition = Vector3.Lerp(start, end, travel);
            yield return null;
        }
        slider.localPosition = end;
        slider.GetComponent<BoxCollider>().enabled = false;
        gateOpened = true;
        terminal.gameObject.SetActive(true);
        SetTerminalColor(new Color(0.10f, 0.79f, 1f));
    }

    private static bool TryGetWallBounds(Transform wall, out Bounds bounds)
    {
        // Calculate face size in wall space from the project's existing render mesh.
        bounds = default;
        bool found = false;
        foreach (var filter in wall.GetComponentsInChildren<MeshFilter>())
        {
            if (filter.sharedMesh == null)
                continue;
            Bounds mesh = filter.sharedMesh.bounds;
            Matrix4x4 toWall = wall.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3((i & 1) == 0 ? mesh.min.x : mesh.max.x,
                    (i & 2) == 0 ? mesh.min.y : mesh.max.y, (i & 4) == 0 ? mesh.min.z : mesh.max.z);
                Vector3 point = toWall.MultiplyPoint3x4(corner);
                if (found)
                    bounds.Encapsulate(point);
                else
                    bounds = new Bounds(point, Vector3.zero);
                found = true;
            }
        }
        return found && bounds.size.z > DoorWidth + 0.7f && bounds.size.y > DoorHeight + 0.2f
            && bounds.size.x < bounds.size.z * 0.5f;
    }

    private void BuildExit(Transform wall, Bounds bounds, Shader shader, GameObject beamPrefab)
    {
        Vector3 origin = wall.TransformPoint(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z));
        Vector3 outward = wall.right;
        if (Vector3.Dot(outward, transform.position - origin) > 0f)
            outward = -outward;
        var gate = new GameObject("Final Mission Exit").transform;
        SceneManager.MoveGameObjectToScene(gate.gameObject, gameObject.scene);
        gate.SetParent(wall.parent);
        gate.SetPositionAndRotation(origin, Quaternion.LookRotation(outward, Vector3.up));

        float center = bounds.center.z;
        float half = DoorWidth * 0.5f;
        float top = bounds.min.y + DoorHeight;
        CopyWallStrip(wall, gate, bounds, "Wall Left", bounds.min.y, bounds.max.y, bounds.min.z, center - half);
        CopyWallStrip(wall, gate, bounds, "Wall Right", bounds.min.y, bounds.max.y, center + half, bounds.max.z);
        CopyWallStrip(wall, gate, bounds, "Wall Lintel", top, bounds.max.y, center - half, center + half);
        wall.gameObject.SetActive(false);

        var frame = MakeMaterial(shader, "Exit frame", new Color(0.24f, 0.27f, 0.29f), 0.55f);
        var steel = MakeMaterial(shader, "Exit steel", new Color(0.32f, 0.35f, 0.39f), 0.55f);
        var trim = MakeMaterial(shader, "Exit corridor lining", new Color(0.39f, 0.43f, 0.46f), 0.18f);
        statusMaterial = MakeMaterial(shader, "Exit indicator", Color.red, 0f);
        float front = -bounds.extents.x - 0.09f;
        float back = bounds.extents.x + 0.12f;
        Box(gate, "Jamb Left", new Vector3(-half, DoorHeight / 2f, front), new Vector3(0.15f, DoorHeight, 0.31f), frame);
        Box(gate, "Jamb Right", new Vector3(half, DoorHeight / 2f, front), new Vector3(0.15f, DoorHeight, 0.31f), frame);
        Box(gate, "Top track", new Vector3(0f, DoorHeight + 0.025f, front), new Vector3(DoorWidth + 0.16f, 0.19f, 0.32f), frame);
        slider = Box(gate, "Sliding steel door", new Vector3(0f, DoorHeight / 2f, front - 0.13f),
            new Vector3(DoorWidth - 0.08f, DoorHeight - 0.02f, 0.16f), steel, true);
        BindGateHits(gate);
        for (int i = -2; i <= 2; i++)
            Box(slider, "Panel rib", new Vector3(i * 0.17f, 0f, -0.54f), new Vector3(0.022f, 0.98f, 0.20f), frame);
        Box(gate, "Indicator housing", new Vector3(0f, DoorHeight + 0.34f, front),
            new Vector3(0.50f, 0.23f, 0.19f), frame);
        Box(gate, "Status indicator", new Vector3(0f, DoorHeight + 0.34f, front - 0.11f),
            new Vector3(0.34f, 0.115f, 0.035f), statusMaterial);
        statusGlow = AddLight(gate, "Indicator glow", new Vector3(0f, DoorHeight + 0.34f, front - 0.25f), 1.6f, 0.5f);
        SetStatus(new Color(1f, 0.09f, 0.045f));

        const float depth = 3.4f;
        for (int side = -1; side <= 1; side += 2)
            Box(gate, "Corridor wall", new Vector3(side * (half + 0.10f), DoorHeight / 2f, back + depth / 2f),
                new Vector3(0.2f, DoorHeight, depth), trim, true);
        Box(gate, "Corridor ceiling", new Vector3(0f, DoorHeight, back + depth / 2f),
            new Vector3(DoorWidth + 0.4f, 0.16f, depth), trim, true);
        float floorDepth = back + depth - front + 0.25f;
        Box(gate, "Corridor floor", new Vector3(0f, -0.045f, back + depth - floorDepth / 2f),
            new Vector3(DoorWidth, 0.16f, floorDepth), frame, true);
        corridorFixture = MakeMaterial(shader, "Exit light diffuser", new Color(0.33f, 0.36f, 0.40f), 0f);
        Box(gate, "Corridor light fixture", new Vector3(0f, DoorHeight - 0.11f, back + 1.0f),
            new Vector3(0.64f, 0.12f, 0.46f), corridorFixture);
        corridor = AddLight(gate, "Exit corridor light", new Vector3(0f, DoorHeight - 0.25f, back + 0.9f), 9f, 2.6f);
        corridor.color = new Color(0.91f, 0.95f, 1f);
        corridor.enabled = false;
        DoorLabelPosition = gate.TransformPoint(0f, DoorHeight + 0.17f, front - 0.47f);
        BuildBeamStation(gate, frame, beamPrefab, front);
        BuildTerminal(gate, frame, shader, back + 2.45f);
    }

    private void BindGateHits(Transform gate)
    {
        var effects = new GameObject("Gate contact sparks");
        effects.transform.SetParent(gate, false);
        impactSparks = effects.AddComponent<ParticleSystem>();
        impactSparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = impactSparks.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0f;
        main.maxParticles = 300;
        var emission = impactSparks.emission;
        emission.enabled = false;
        var particleRenderer = effects.GetComponent<ParticleSystemRenderer>();
        particleRenderer.renderMode = ParticleSystemRenderMode.Stretch;
        particleRenderer.lengthScale = 2.7f;
        particleRenderer.velocityScale = 0.25f;
        particleRenderer.sharedMaterial = Resources.Load<Material>("FinalGateSparks");

        pistolHit = slider.gameObject.AddComponent<Trigger_OnHitPoint>();
        ConfigureHit(pistolHit, false);
        pistolHit.RequiredTags = new[] { "Bullet" };
        pistolHit.OnHitPositionAndNormal.AddListener(ShowPistolImpact);

        beamHit = slider.gameObject.AddComponent<Trigger_OnHitPoint>();
        ConfigureHit(beamHit, true);
        beamHit.OnHitPositionAndNormal.AddListener(BreakThrough);
    }

    private static void ConfigureHit(Trigger_OnHitPoint trigger, bool beam)
    {
        trigger.AcceptProjectile = !beam;
        trigger.AcceptBeam = beam;
        trigger.AcceptArea = false;
        trigger.AcceptMelee = false;
        trigger.OnHitPositionAndNormal = new UnityEngine.Events.UnityEvent<Vector3, Vector3>();
    }

    private void BuildBeamStation(Transform gate, Material housing, GameObject beamPrefab, float front)
    {
        beamStation = new GameObject("Electric Beam Station");
        beamStation.SetActive(false);
        beamStation.transform.SetParent(gate, false);
        beamStation.transform.localPosition = new Vector3(1.65f, 0f, front - 2.10f);
        Transform station = beamStation.transform;
        Box(station, "Pedestal", new Vector3(0f, 0.47f, 0f),
            new Vector3(0.66f, 0.94f, 0.88f), housing, true);
        var beacon = AddLight(station, "Electric beam pickup", new Vector3(0f, 1.18f, -0.27f), 2.3f, 2f);
        beacon.color = new Color(1f, 0.72f, 0.13f);
        Vector3 pickupPosition = station.TransformPoint(0f, 1.27f, -0.16f);
        Quaternion pickupRotation = station.rotation * Quaternion.Euler(0f, 90f, 0f);
        var beamObject = Instantiate(beamPrefab, pickupPosition, pickupRotation, station);
        beamObject.name = "Electric Beam";
        // The course grab code restores dynamic physics when the player drops it.
        beamObject.GetComponent<Rigidbody>().isKinematic = true;
        beamStation.AddComponent<FinalBeamStationPickup>().Bind(beamObject.transform);
    }

    private void BuildTerminal(Transform gate, Material housing, Shader shader, float depth)
    {
        var stand = Box(gate, "Mission terminal stand", new Vector3(0.32f, 0.48f, depth),
            new Vector3(0.24f, 0.96f, 0.24f), housing);
        var body = Box(gate, "Mission Completion Terminal", new Vector3(0.32f, 1.18f, depth),
            new Vector3(0.44f, 0.44f, 0.22f), housing, true);
        var terminalCollider = body.GetComponent<BoxCollider>();
        terminalCollider.size = new Vector3(1.20f, 1.24f, 1.38f);
        terminal = body.gameObject.AddComponent<Trigger_OnInteract>();
        terminal.InteractionStarted = new GameObjectEvent();
        terminal.InteractionStarted.AddListener(CompleteFromTerminal);
        terminalScreen = MakeMaterial(shader, "Mission terminal screen", new Color(0.03f, 0.04f, 0.045f), 0f);
        var screen = Box(gate, "Terminal screen", new Vector3(0.32f, 1.23f, depth - 0.13f),
            new Vector3(0.32f, 0.18f, 0.03f), terminalScreen);
        terminalGlow = AddLight(gate, "Terminal glow", new Vector3(0.32f, 1.18f, depth - 0.25f), 0.8f, 0.55f);
        stand.SetParent(body, true);
        screen.SetParent(body, true);
        terminalGlow.transform.SetParent(body, true);
        terminal.gameObject.SetActive(false);
    }

    private static void CopyWallStrip(Transform wall, Transform gate, Bounds full, string stripName,
        float low, float high, float left, float right)
    {
        var strip = Instantiate(wall.gameObject, wall.parent);
        strip.name = stripName;
        Vector3 scale = new Vector3(1f, (high - low) / full.size.y, (right - left) / full.size.z);
        Vector3 center = new Vector3(full.center.x, (low + high) / 2f, (left + right) / 2f);
        strip.transform.position = wall.TransformPoint(center - Vector3.Scale(full.center, scale));
        strip.transform.localScale = Vector3.Scale(wall.localScale, scale);
        strip.transform.SetParent(gate, true);
    }

    private Material MakeMaterial(Shader shader, string name, Color color, float metallic)
    {
        var material = new Material(shader) { name = name };
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", 0.28f);
        materials.Add(material);
        return material;
    }

    private static Transform Box(Transform parent, string name, Vector3 center, Vector3 size,
        Material material, bool solid = false)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = center;
        box.transform.localScale = size;
        box.GetComponent<MeshRenderer>().sharedMaterial = material;
        box.GetComponent<BoxCollider>().enabled = solid;
        return box.transform;
    }

    private static Light AddLight(Transform parent, string name, Vector3 position, float range, float intensity)
    {
        var lamp = new GameObject(name);
        lamp.transform.SetParent(parent, false);
        lamp.transform.localPosition = position;
        var light = lamp.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = range;
        light.intensity = intensity;
        return light;
    }

    private void SetStatus(Color color)
    {
        statusMaterial.SetColor("_BaseColor", color);
        statusMaterial.EnableKeyword("_EMISSION");
        statusMaterial.SetColor("_EmissionColor", color * 2.3f);
        statusGlow.color = color;
    }

    private void ShowBanner()
    {
        // Embed the rendered Korean label so the game needs no OS font or TMP asset.
        completionLabel = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        completionLabel.LoadImage(System.Convert.FromBase64String(BannerPng), true);
        bannerUntil = Time.unscaledTime + 2f;
    }

    private void OnGUI()
    {
        float remaining = bannerUntil - Time.unscaledTime;
        if (Event.current.type != EventType.Repaint || completionLabel == null || remaining <= 0f)
            return;

        float height = Mathf.Clamp(Screen.height * 0.108f, 38f, 132f);
        float width = height * completionLabel.width / completionLabel.height;
        Color old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(remaining / 0.22f));
        GUI.DrawTexture(new Rect((Screen.width - width) / 2f, Screen.height * 0.14f, width, height), completionLabel);
        GUI.color = old;
    }

    private void PlayTone()
    {
        const int sampleRate = 24000;
        var samples = new float[7200];
        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / sampleRate;
            float localTime = t < 0.12f ? t : t - 0.12f;
            float frequency = t < 0.12f ? 660f : 880f;
            float decay = t < 0.12f ? 0.12f : 0.18f;
            float volume = Mathf.Min(1f, localTime * 180f) * Mathf.Pow(1f - localTime / decay, 2f);
            samples[i] = Mathf.Sin(2f * Mathf.PI * frequency * localTime) * volume * 0.21f;
        }
        completionTone = AudioClip.Create("Mission complete", samples.Length, 1, sampleRate, false);
        completionTone.SetData(samples, 0);
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.PlayOneShot(completionTone);
    }

    private void OnDestroy()
    {
        if (terminal != null)
            terminal.InteractionStarted.RemoveListener(CompleteFromTerminal);
        if (pistolHit != null)
            pistolHit.OnHitPositionAndNormal.RemoveListener(ShowPistolImpact);
        if (beamHit != null)
            beamHit.OnHitPositionAndNormal.RemoveListener(BreakThrough);
        foreach (var material in materials)
            Destroy(material);
        if (completionLabel != null)
            Destroy(completionLabel);
        if (completionTone != null)
            Destroy(completionTone);
    }

    private const string BannerPng = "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";
}
