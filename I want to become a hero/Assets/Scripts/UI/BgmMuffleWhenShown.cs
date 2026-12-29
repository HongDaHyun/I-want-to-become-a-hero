using UnityEngine;

// 이 오브젝트가 켜져 있는 동안 BGM에 로우패스필터를 건다 (화면을 가리는 UI 패널용)
// 켜지면(SetActive true) 먹먹해지고, 꺼지면 풀린다. 다른 UI나 말풍선이 아직 떠 있으면 풀리지 않는다
public class BgmMuffleWhenShown : MonoBehaviour
{
    void OnEnable() => AudioManager.SetBgmMuffled(true, this);
    void OnDisable() => AudioManager.SetBgmMuffled(false, this);
}