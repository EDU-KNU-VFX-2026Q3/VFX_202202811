using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class Usable_Beam : MonoBehaviour, IUsable
{
    [Header("빔 설정")]
    public float MaxDistance = 30f;
    public LayerMask HitMask = ~0;
    public float BeamWidth = 0.03f;

    [Header("끝점 이펙트")]
    [Tooltip("빔이 닿은 자리에 놓을 이펙트 (Looping 파티클 등). 이 오브젝트의 자식으로 두고 지정한다. 비워 두면 사용하지 않는다.")]
    public Transform EndEffect;
    [Tooltip("켜면 아무것도 맞지 않았을 때(허공 끝) 끝점 이펙트를 끈다.")]
    public bool EndEffectOnlyWhenHit = true;

    [Header("이펙트 연결")]
    public GameObjectEvent OnBeamStarted;
    public GameObjectEvent OnBeamEnded;
    public GameObjectEvent OnBeamHit; // 빔이 매 프레임 무언가에 맞을 때마다 발동

    private Grabbable_Handheld handheld;
    private LineRenderer beamRenderer;
    private bool isBeaming;

    private void Awake()
    {
        handheld = GetComponent<Grabbable_Handheld>();
        beamRenderer = GetComponent<LineRenderer>();

        beamRenderer.useWorldSpace = false;  // 로컬 좌표: 선이 총과 한 몸으로 움직임
        beamRenderer.positionCount = 2;      // 점 두 개(시작점, 끝점)
        beamRenderer.startWidth = BeamWidth;
        beamRenderer.endWidth = BeamWidth;
        beamRenderer.enabled = false;        // 시작 시 항상 꺼진 상태 보장

        SetEndEffect(false);
    }

    public void OnUsePressed(GameObject user)
    {
        isBeaming = true;
        UpdateBeam();                        // 켜기 전에 현재 총구 위치로 먼저 갱신
        beamRenderer.enabled = true;
        OnBeamStarted?.Invoke(user);
    }

    public void OnUseReleased(GameObject user)
    {
        isBeaming = false;
        beamRenderer.enabled = false;
        SetEndEffect(false);
        OnBeamEnded?.Invoke(user);
    }

    private void LateUpdate()
    {
        if (!isBeaming) return;
        UpdateBeam();
    }

    private void UpdateBeam()
    {
        Vector3 origin = handheld.MuzzlePoint.position;
        Vector3 direction = handheld.MuzzlePoint.forward;
        Vector3 endPoint = origin + direction * MaxDistance;

        bool hasHit = Physics.Raycast(origin, direction, out RaycastHit hit, MaxDistance, HitMask);

        if (hasHit)
        {
            endPoint = hit.point;

            Debug.Log($"[{name}] 빔 명중: {hit.collider.gameObject.name}");

            // 맞은 물체의 Trigger_OnHitPoint에 위치, 표면 방향, 공격 종류(빔)를 알려 줌
            // 무기별 반응을 위해 한 물체에 Trigger_OnHitPoint가 여러 개일 수 있으므로 모두에게 알림
            foreach (Trigger_OnHitPoint receiver in hit.collider.GetComponentsInParent<Trigger_OnHitPoint>())
                receiver.ReceiveHit(hit.point, hit.normal, HitSource.Beam);

            // TODO: hit.collider에서 IDamageable 찾아 초당 데미지(DPS) 적용
            OnBeamHit?.Invoke(hit.collider.gameObject);
        }

        // 월드 위치를 Line Renderer 기준의 로컬 위치로 바꿔서 넣음
        Transform t = beamRenderer.transform;
        beamRenderer.SetPosition(0, t.InverseTransformPoint(origin));
        beamRenderer.SetPosition(1, t.InverseTransformPoint(endPoint));

        // 끝점 이펙트
        if (EndEffect != null)
        {
            bool show = hasHit || !EndEffectOnlyWhenHit;
            SetEndEffect(show);

            if (show)
            {
                EndEffect.position = endPoint;
                EndEffect.rotation = hasHit
                    ? Quaternion.LookRotation(hit.normal)   // 표면 바깥을 향함
                    : Quaternion.LookRotation(-direction);  // 허공이면 총구 쪽을 향함
            }
        }
    }

    private void SetEndEffect(bool on)
    {
        if (EndEffect != null && EndEffect.gameObject.activeSelf != on)
            EndEffect.gameObject.SetActive(on);
    }
}