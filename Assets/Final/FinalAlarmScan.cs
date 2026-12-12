using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public sealed class FinalAlarmScan : MonoBehaviour
{
    private static readonly int VisibilityId = Shader.PropertyToID("_Visibility");
    private Material lineMaterial;
    private Mesh lineMesh;
    private float fadeRemaining;

    internal static FinalAlarmScan Install(Transform zone, float width, float depth)
    {
        var shader = Resources.Load<Shader>("FinalAlarmFloorScan");
        if (shader == null || !shader.isSupported)
        {
            Debug.LogWarning("[Final Entrance] 초록색 레이저 셰이더를 불러오지 못했습니다.", zone);
            return null;
        }

        var line = new GameObject("Green Entrance Laser");
        line.transform.SetPositionAndRotation(zone.position + Vector3.up * 0.13f, zone.rotation);
        line.transform.SetParent(zone, true);
        var visual = line.AddComponent<FinalAlarmScan>();
        float x = depth * 0.5f;
        float z = width * 0.5f;
        const float beamRadius = 0.082f;
        // The vertical quad keeps the bright core readable from a standing view.
        visual.lineMesh = new Mesh
        {
            name = "Green Entrance Laser",
            vertices = new[]
            {
                new Vector3(-x, 0f, -z), new Vector3(x, 0f, -z),
                new Vector3(-x, 0f, z), new Vector3(x, 0f, z),
                new Vector3(0f, -beamRadius, -z), new Vector3(0f, beamRadius, -z),
                new Vector3(0f, -beamRadius, z), new Vector3(0f, beamRadius, z)
            },
            uv = new[]
            {
                Vector2.zero, Vector2.right, Vector2.up, Vector2.one,
                Vector2.zero, Vector2.right, Vector2.up, Vector2.one
            },
            triangles = new[] { 0, 2, 1, 1, 2, 3, 4, 6, 5, 5, 6, 7 }
        };
        line.AddComponent<MeshFilter>().sharedMesh = visual.lineMesh;
        var renderer = line.AddComponent<MeshRenderer>();
        visual.lineMaterial = new Material(shader);
        renderer.sharedMaterial = visual.lineMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        visual.enabled = false;
        return visual;
    }

    internal void Fade()
    {
        fadeRemaining = 0.26f;
        enabled = true;
    }

    private void Update()
    {
        fadeRemaining -= Time.deltaTime;
        lineMaterial.SetFloat(VisibilityId, Mathf.Clamp01(fadeRemaining / 0.26f));
        if (fadeRemaining <= 0f)
            Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (lineMaterial != null)
            Destroy(lineMaterial);
        if (lineMesh != null)
            Destroy(lineMesh);
    }
}
