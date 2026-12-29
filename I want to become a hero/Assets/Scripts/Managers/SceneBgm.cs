using UnityEngine;

// 이 씬에서 틀 배경음악: 씬에 하나 넣고 Clip만 지정한다
//   같은 곡이 이미 나오는 중이면 끊기지 않고 이어짐 (판을 다시 시작해도 처음부터 안 틀어짐)
//   Clip을 비워 두면 BGM이 페이드 아웃
//   이 컴포넌트가 없는 씬에서는 앞 씬의 BGM이 그대로 이어짐
public class SceneBgm : MonoBehaviour
{
    [SerializeField] AudioClip clip;

    void Start()
    {
        AudioManager.Ensure().PlayBgm(clip);
    }
}