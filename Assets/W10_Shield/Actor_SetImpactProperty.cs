using UnityEngine;

public class Actor_SetImpactProperty : MonoBehaviour
{
    [SerializeField] private Renderer targetRenderer;
    [SerializeField] private string positionProperty = "_ImpactPosition";
    [SerializeField] private string timeProperty = "_ImpactTime";

    private MaterialPropertyBlock block;

    private void Awake()
    {
        if (targetRenderer == null)
            targetRenderer = GetComponent<Renderer>();
        block = new MaterialPropertyBlock();
    }

    // 맞은 위치와 현재 시각을 셰이더에 전달
    public void SetImpact(Vector3 worldPoint)
    {
        targetRenderer.GetPropertyBlock(block);
        block.SetVector(positionProperty, worldPoint);
        block.SetFloat(timeProperty, Time.timeSinceLevelLoad);
        targetRenderer.SetPropertyBlock(block);
    }
}