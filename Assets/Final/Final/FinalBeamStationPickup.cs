using UnityEngine;

[DisallowMultipleComponent]
public sealed class FinalBeamStationPickup : MonoBehaviour
{
    private Transform beam;
    private Player_GrabBehavior grabber;

    internal void Bind(Transform equipment)
    {
        beam = equipment;
    }

    private void OnEnable()
    {
        // The stand is also enabled during construction, before Bind.
        if (beam == null)
            return;

        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            grabber = root.GetComponentInChildren<Player_GrabBehavior>();
            if (grabber != null && grabber.isActiveAndEnabled)
                return;
        }

        Debug.LogWarning("[Final 1.9.18] 플레이어 잡기 컴포넌트를 찾을 수 없습니다.", this);
    }

    private void LateUpdate()
    {
        if (beam == null || beam.parent != transform)
        {
            enabled = false;
            return;
        }

        if (grabber != null && grabber.TryTakeBeamFromStand(beam))
            enabled = false;
    }
}
