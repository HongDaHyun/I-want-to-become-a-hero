using System.Collections;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;

// 씬 첫 방문 도움말의 공통 틀 (퍽트리 / 구직 신문 등에 각각 하나씩)
//   - 저장 키로 한 번만 보여 준다 (GameManager.DeleteAllSaves 하면 다시 보임)
//   - 말풍선은 SpeechBubble을 그대로 쓴다 (씬마다 하나씩 필요)
//   - 자식 클래스는 Key / (선택) CanRun / Run()만 정하면 된다
// 사용: 자식 클래스(PerkTreeGuide, JobBoardGuide)를 씬의 빈 오브젝트에 붙인다
public abstract class SceneGuide : MonoBehaviour
{
    [Title("공통")]
    [SerializeField, Required] protected SpeechBubble bubble;
    [SerializeField] float startDelay = 0.8f;                 // 씬이 밝아진 뒤 안내를 시작할 때까지
    [SerializeField] Selectable[] lockWhileGuide;             // 안내 중에 못 누르게 막을 버튼들

    protected abstract string Key { get; }                    // 저장 키 ("guide.xxx")
    protected virtual bool CanRun => true;                    // false면 이번에는 건너뜀 (저장 안 함)
    protected abstract IEnumerator Run();

    IEnumerator Start()
    {
        yield return new WaitForSeconds(startDelay);
        if (GameManager.LoadValue(Key, false) || !CanRun) yield break;
        yield return Run();
    }

    protected void MarkSeen() => GameManager.SaveValue(Key, true);

    // lockWhileGuide 버튼들을 막거나 풀기
    protected void SetLocked(bool locked)
    {
        foreach (Selectable s in lockWhileGuide)
            if (s != null) s.interactable = !locked;
    }

    // 말풍선 띄우기. keepOpen이면 닫지 않고 남겨 둠 (남아 있는 동안 화면을 누를 수 있음 → 나중에 Close)
    protected IEnumerator Say(RectTransform target, bool below, bool keepOpen, params string[] lines)
    {
        bubble.PlaceBelow = below;   // below: 대상 아래에 뜸 (꼬리는 위를 가리킴)
        yield return bubble.Say(target, lines, keepOpen);
    }

    protected IEnumerator Close() => bubble.Close();
}
