using UnityEngine;
using UnityEngine.Events;

public class Trigger_OnCollisionPoint : MonoBehaviour
{
    [Tooltip("비워 두면 모든 충돌에 반응")]
    [SerializeField] private string requiredTag = "";

    // 충돌 지점(월드 좌표)을 넘겨주는 이벤트
    public UnityEvent<Vector3> OnHit;

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.contactCount == 0)
            return;

        // 태그가 지정되어 있으면 그 태그만 반응
        if (!string.IsNullOrEmpty(requiredTag) &&
            !collision.collider.CompareTag(requiredTag))
            return;

        OnHit.Invoke(collision.GetContact(0).point);
    }
}