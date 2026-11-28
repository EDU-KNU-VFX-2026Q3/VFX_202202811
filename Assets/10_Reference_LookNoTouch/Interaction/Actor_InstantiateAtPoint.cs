using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 이 오브젝트(생성 기준점)의 위치와 방향 그대로 프리팹을 생성하는 액터.
/// 트리거의 이벤트에 연결해서 쓴다. 목록에 넣은 프리팹은 한 번에 모두 생성된다.
/// - Spawn(): 이 오브젝트의 위치와 회전으로 생성
///   (예: Usable_MeleeSwing.OnSwingStarted에 연결하면, 휘두르는 순간 시선 앞에 참격이 생성됨)
/// 맞은 자리에 생성하는 피탄·탄흔은 Actor_Instantiate를 쓴다.
/// </summary>
public class Actor_InstantiateAtPoint : MonoBehaviour
{
    [System.Serializable]
    public class Entry
    {
        [Tooltip("생성할 프리팹")]
        public GameObject prefab;

        [Tooltip("생성 후 이 시간(초)이 지나면 삭제한다. 0이면 삭제하지 않는다.")]
        [Min(0f)] public float lifetime = 1f;
    }

    [Tooltip("한 번에 함께 생성할 프리팹 목록")]
    public List<Entry> prefabs = new List<Entry>();

    [Tooltip("켜면 생성된 인스턴스를 이 오브젝트의 자식으로 붙여, 기준점이 움직이면 함께 움직인다. " +
             "끄면 생성된 자리에 남는다.")]
    public bool attachToThis = false;

    /// <summary>이 오브젝트의 위치와 회전으로 생성</summary>
    public void Spawn()
    {
        Transform parent = attachToThis ? transform : null;

        foreach (Entry e in prefabs)
        {
            if (e == null || e.prefab == null) continue;

            GameObject instance = Instantiate(e.prefab, transform.position, transform.rotation, parent);
            if (e.lifetime > 0f) Destroy(instance, e.lifetime);
        }
    }
}