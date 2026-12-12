using UnityEngine;

// The water switch activates this panel at the same time as the puddle.
[DisallowMultipleComponent]
public sealed class Mid2DoorSlideOnEnable : MonoBehaviour
{
    [SerializeField] private Vector3 localOffset = new Vector3(0f, 0f, 3f);
    [SerializeField, Min(0.02f)] private float duration = 1.4f;

    private Vector3 closedPosition;
    private float elapsed;

    private void Awake()
    {
        closedPosition = transform.localPosition;
    }

    private void OnEnable()
    {
        elapsed = 0f;
        transform.localPosition = closedPosition;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / Mathf.Max(0.02f, duration));
        transform.localPosition = closedPosition + localOffset * Mathf.SmoothStep(0f, 1f, t);
        if (t >= 1f)
            gameObject.SetActive(false); // The panel is now entirely inside the left wall.
    }
}
