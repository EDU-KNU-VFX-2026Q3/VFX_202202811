using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Shares the course grabber's state so X, releasing the mouse and grabbing again work normally.
public partial class Player_GrabBehavior
{
    private bool FinalBeamPullPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (playerConfig.CurrentPlatform == PlatformType.Desktop
            && Mouse.current != null && Keyboard.current != null)
            return Mouse.current.leftButton.isPressed && Keyboard.current.uKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (playerConfig.CurrentPlatform == PlatformType.Desktop)
            return Input.GetMouseButton(0) && Input.GetKeyDown(KeyCode.U);
#endif
        return input != null && pointInput != null && pointInput.IsPressing && input.DistancePullPressed;
    }

    internal bool TryTakeBeamFromStand(Transform beam)
    {
        if (!isActiveAndEnabled || playerState == null || playerConfig == null
            || playerConfig.PointingHand == null || playerConfig.GrabHolder == null
            || playerConfig.PlatformConfigData == null || !FinalBeamPullPressed())
            return false;

        bool pullingBeam = isFlyingToHand && heldTransform == beam;
        if (isFlyingToHand && !pullingBeam)
            return false;

        if (!pullingBeam && !AimingAtFinalBeam(beam))
            return false;

        if (!beam.TryGetComponent<Grabbable_Handheld>(out var handheld))
        {
            Debug.LogWarning("[Final 1.9.18] 전기 빔에 장착 컴포넌트가 없습니다.", beam);
            return false;
        }

        if (!pullingBeam)
        {
            if (currentSource == GrabSource.Telekinesis)
                EndTelekinesis();
            else if (playerState.HandlingObject != null)
                UnequipCurrent();

            BeginFlight(beam, handheld, beam.position, Vector3.up);
        }

        HideGrabVisuals();
        FinalizeGrab(beam, handheld, GrabSource.Pull);
        handheld.Arm();
        Debug.Log("[Final 1.9.18] 전기 빔 장착 완료", beam);
        return true;
    }

    private bool AimingAtFinalBeam(Transform beam)
    {
        Transform hand = playerConfig.PointingHand;
        Ray pointer = new Ray(hand.position, hand.forward);
        var bounds = beam.GetComponent<BoxCollider>().bounds;
        // Allow the pointer to brush the outline of the model.
        bounds.Expand(0.24f);
        if (!bounds.IntersectRay(pointer, out float distance)
            || distance > playerConfig.PlatformConfigData.GrabMaxDistance)
            return false;

        foreach (RaycastHit hit in Physics.RaycastAll(pointer, distance, Physics.DefaultRaycastLayers,
                     QueryTriggerInteraction.Ignore))
        {
            Transform other = hit.transform;
            if (other == beam || other.IsChildOf(playerConfig.transform))
                continue;
            return false;
        }
        return true;
    }
}
