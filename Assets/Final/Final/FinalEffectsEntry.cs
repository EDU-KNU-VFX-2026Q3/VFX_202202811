using UnityEngine;

// The placed pistol starts before player input and carries explicit prefab references.
[DisallowMultipleComponent]
public sealed class FinalEffectsEntry : MonoBehaviour
{
    [SerializeField] private Mid2WaterRoomLights roomLights;
    [SerializeField] private Mid2TargetHitSetup projectileEffects;

    private void Start()
    {
        var scene = gameObject.scene;
        if (!Mid2TargetHit.IsActivityScene(scene.name))
            return;
        FinalWaterRoomRecordingLabels.Install(scene);
        Mid2WaterRoomLights.BindPlacedPistol(scene, roomLights, projectileEffects, this);
        FinalEntranceDoor.Install(scene);
    }
}
