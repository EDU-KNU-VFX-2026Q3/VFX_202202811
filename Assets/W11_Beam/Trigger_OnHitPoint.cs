using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;

/// <summary>공격의 종류. 표적이 무기별로 다른 반응을 내는 데 쓴다.</summary>
public enum HitSource
{
    Projectile, // 총알, 볼트처럼 부딪히는 것 (충돌)
    Area,       // 검기처럼 Trigger 콜라이더로 된 것
    Beam,       // 빔 (Usable_Beam이 알려 줌)
    Melee       // 근접 타격 (GrabbablePart_MeleeHitbox가 알려 줌)
}

/// <summary>
/// 맞으면 맞은 위치(와 법선)를 이벤트로 알리는 통합 트리거. 표적·실드 등 "맞는 대상"에 붙인다.
/// - 모든 무기에 같은 반응: 이 컴포넌트 1개, 받을 공격을 모두 체크
/// - 무기별로 다른 반응: 이 컴포넌트를 여러 개 붙이고, 각각 받을 공격을 나눠서 체크
/// 이벤트 (받는 함수의 칸 수와 이벤트의 칸 수를 맞춘다):
/// - OnHitPosition(위치): 위치만 받는 액터 (예: Actor_SetImpactProperty.SetImpact)
/// - OnHitPositionAndNormal(위치, 법선): 둘 다 받는 액터 (예: Actor_Instantiate.InstantiateAtHit)
/// 콜라이더는 일반 콜라이더(Is Trigger 끔) 하나면 된다.
/// </summary>
[RequireComponent(typeof(Collider))]
public class Trigger_OnHitPoint : MonoBehaviour
{
    [Header("받을 공격")]
    [Tooltip("총알, 볼트처럼 부딪히는 것")]
    public bool AcceptProjectile = true;
    [Tooltip("검기처럼 Trigger 콜라이더로 된 것")]
    public bool AcceptArea = true;
    [Tooltip("빔")]
    public bool AcceptBeam = true;
    [Tooltip("검 직접 타격")]
    public bool AcceptMelee = true;

    [Header("필터")]
    [Tooltip("총알·볼트, 검기 중 이 태그들만 반응한다. 비워두면 전부 반응한다. " +
             "빔과 검 직접 타격에는 적용되지 않는다.")]
    public string[] RequiredTags;

    [Tooltip("빔과 검은 무기가 직접 알려 주며, 이 간격(초)으로만 반응한다. " +
             "빔은 매 프레임 알려 주므로 필요하다. 실드 고리는 0.6~1.0 정도")]
    public float NotifyInterval = 0.2f;

    [Header("이벤트 — 위치만 (예: 실드 고리 SetImpact)")]
    [Tooltip("맞은 위치")]
    [FormerlySerializedAs("OnHit")]
    public UnityEvent<Vector3> OnHitPosition;

    [Header("이벤트 — 위치와 법선 (예: 이펙트 생성 InstantiateAtHit)")]
    [Tooltip("맞은 위치와 법선(맞은 면이 바라보는 바깥 방향)")]
    [FormerlySerializedAs("OnHitSurface")]
    public UnityEvent<Vector3, Vector3> OnHitPositionAndNormal;

    private Collider myCollider;
    private float nextNotifyTime;

    private void Awake()
    {
        myCollider = GetComponent<Collider>();
    }

    // 총알, 볼트
    private void OnCollisionEnter(Collision collision)
    {
        if (!AcceptProjectile || !TagMatches(collision.gameObject)) return;

        ContactPoint contact = collision.GetContact(0);
        Raise(contact.point, Outward(contact.point, contact.normal));
    }

    // 검기
    private void OnTriggerEnter(Collider other)
    {
        if (!AcceptArea || !TagMatches(other.gameObject)) return;

        // Trigger에는 접촉점이 없으므로 추정: 내 표면에서 상대에게 가장 가까운 점
        // (볼록하지 않은 MeshCollider는 ClosestPoint를 못 쓰므로 상대 쪽 점을 씀)
        Vector3 point;
        MeshCollider mesh = myCollider as MeshCollider;
        if (mesh != null && !mesh.convex)
            point = other.ClosestPoint(transform.position);
        else
            point = myCollider.ClosestPoint(other.transform.position);

        Vector3 normal = point - myCollider.bounds.center;
        Raise(point, normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up);
    }

    /// <summary>빔, 검 등 무기가 직접 호출한다.</summary>
    public void ReceiveHit(Vector3 point, Vector3 normal, HitSource source)
    {
        if (source == HitSource.Beam && !AcceptBeam) return;
        if (source == HitSource.Melee && !AcceptMelee) return;
        if (source == HitSource.Projectile && !AcceptProjectile) return;
        if (source == HitSource.Area && !AcceptArea) return;

        if (Time.time < nextNotifyTime) return;
        nextNotifyTime = Time.time + NotifyInterval;

        Raise(point, normal);
    }

    private bool TagMatches(GameObject other)
    {
        if (RequiredTags == null || RequiredTags.Length == 0) return true;
        foreach (string tag in RequiredTags)
        {
            if (!string.IsNullOrEmpty(tag) && other.CompareTag(tag)) return true;
        }
        return false;
    }

    private void Raise(Vector3 point, Vector3 normal)
    {
        OnHitPosition?.Invoke(point);
        OnHitPositionAndNormal?.Invoke(point, normal);
    }

    // 충돌 법선이 표적 안쪽을 향하면 뒤집어서 항상 바깥을 향하게 함
    private Vector3 Outward(Vector3 point, Vector3 normal)
    {
        Vector3 fromCenter = point - myCollider.bounds.center;
        if (Vector3.Dot(normal, fromCenter) < 0f) normal = -normal;
        return normal;
    }
}