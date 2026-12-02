using System.Collections;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;

// 선택지 말풍선: 플레이어 머리 위 양옆에 말풍선 두 개 (X는 왼쪽 위, O는 오른쪽 위)
// 화면 밖으로 넘어가면 안쪽으로 밀어 넣는다. 말풍선 자체가 버튼
// 사용: yield return choiceBubble.Ask(플레이어 카드);  →  choiceBubble.Result (O면 true)
public class ChoiceBubble : MonoBehaviour
{
    [Title("구성")]
    [SerializeField, Required] RectTransform area;     // 벗어나면 안 되는 영역 (최상위 Canvas)
    [SerializeField, Required] Button yesButton;       // O 말풍선 (Pivot 왼쪽 아래, 꼬리 왼쪽 아래)
    [SerializeField, Required] Button noButton;        // X 말풍선 (Pivot 오른쪽 아래, 꼬리 오른쪽 아래)

    [Title("배치")]
    [SerializeField] Vector2 offset = new Vector2(40f, 10f);   // 머리 위 가운데에서 떨어진 거리 (O는 오른쪽, X는 왼쪽으로)
    [SerializeField] float margin = 20f;                       // 화면 가장자리와의 최소 간격

    [Title("연출")]
    [SerializeField] float popDelay = 0.06f;           // X 다음에 O가 살짝 늦게 톡
    [SerializeField] float pickPunch = 0.2f;           // 누른 말풍선이 톡 튀는 크기

    public bool Result { get; private set; }

    int answer = -1;   // -1: 아직, 0: X, 1: O
    readonly Vector3[] corners = new Vector3[4];

    void Awake()
    {
        yesButton.onClick.AddListener(() => { if (answer < 0) answer = 1; });   // 처음 누른 것만
        noButton.onClick.AddListener(() => { if (answer < 0) answer = 0; });
        gameObject.SetActive(false);
    }

    public IEnumerator Ask(RectTransform target)
    {
        gameObject.SetActive(true);
        transform.SetAsLastSibling();

        RectTransform yes = (RectTransform)yesButton.transform;
        RectTransform no = (RectTransform)noButton.transform;

        // 대상 카드의 윗변 가운데 기준으로 양옆에 배치
        Rect r = target.rect;
        Vector3 head = target.TransformPoint(new Vector3(r.center.x, r.yMax, 0f));
        Place(yes, head, new Vector2(offset.x, offset.y));
        Place(no, head, new Vector2(-offset.x, offset.y));

        answer = -1;
        SetButtons(true);

        // 톡, 톡 나타남
        yes.DOKill();
        no.DOKill();
        yes.localScale = no.localScale = Vector3.zero;
        Sequence pop = DOTween.Sequence().SetLink(gameObject);
        pop.Insert(0f, no.DOScale(1f, 0.15f).SetEase(Ease.OutBack));
        pop.Insert(popDelay, yes.DOScale(1f, 0.15f).SetEase(Ease.OutBack));
        yield return pop.WaitForCompletion();

        // 누를 때까지 대기
        yield return new WaitUntil(() => answer >= 0);
        Result = answer == 1;
        SetButtons(false);   // 두 번 눌리지 않게

        // 안 고른 쪽은 바로 사라지고, 고른 쪽은 톡 튄 뒤 사라짐
        RectTransform picked = Result ? yes : no;
        RectTransform other = Result ? no : yes;
        other.DOScale(0f, 0.1f).SetEase(Ease.InBack).SetLink(gameObject);
        yield return picked.DOPunchScale(Vector3.one * pickPunch, 0.2f, 6, 0.5f).SetLink(gameObject).WaitForCompletion();
        yield return picked.DOScale(0f, 0.1f).SetEase(Ease.InBack).SetLink(gameObject).WaitForCompletion();

        gameObject.SetActive(false);
    }

    // 말풍선 Pivot(꼬리 쪽 아래 모서리)을 머리 위 + offset에 놓고, 화면 밖이면 밀어 넣는다
    void Place(RectTransform b, Vector3 head, Vector2 off)
    {
        b.localScale = Vector3.one;   // 크기 1에서 넘침 계산
        b.position = head;
        b.anchoredPosition += off;
        b.position += area.TransformVector(Overflow(b));
    }

    // area 밖으로 벗어난 만큼 되돌릴 거리 (가장자리에서 margin만큼 띄움)
    Vector2 Overflow(RectTransform b)
    {
        b.GetWorldCorners(corners);
        Vector3 min = area.InverseTransformPoint(corners[0]);
        Vector3 max = area.InverseTransformPoint(corners[2]);
        Rect a = area.rect;

        Vector2 push = Vector2.zero;
        if (min.x < a.xMin + margin) push.x = a.xMin + margin - min.x;
        if (max.x > a.xMax - margin) push.x = a.xMax - margin - max.x;
        if (max.y > a.yMax - margin) push.y = a.yMax - margin - max.y;
        return push;
    }

    void SetButtons(bool on)
    {
        yesButton.interactable = on;
        noButton.interactable = on;
    }
}
