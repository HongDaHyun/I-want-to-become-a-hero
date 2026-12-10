using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 신문 한 면 (NewsContent에 붙인다). 종이 위에 찍힌 내용 전부
//   JobBoard가 2장을 번갈아 쓴다: 맨 위 종이의 면은 지금 호, 바로 밑 종이의 면은 다음 호를 미리 찍어 둠
//   → 맨 위 신문이 날아가도 밑에 이미 내용이 있어서 빈 종이가 보이지 않는다
[RequireComponent(typeof(CanvasGroup))]
public class NewsPage : MonoBehaviour
{
    [Title("공고 (0번 = 큰 공고)")]
    [Required] public JobPostingUI[] postings;

    [Title("신문 머리")]
    public TMP_Text issueTxt;
    public TMP_Text priceTxt;

    [Title("기사")]
    public TMP_Text articleHeadline;
    public TMP_Text articleCaption;
    public Image articlePhoto;
    public GameObject articlePhotoRoot;

    [Title("아래 줄")]
    [Required] public JobStamp stamp;
    [Required] public Button nextIssueButton;
    [Required] public TMP_Text nextCostTxt;

    CanvasGroup group;

    public RectTransform Rect => (RectTransform)transform;

    void Awake() => group = GetComponent<CanvasGroup>();

    // 맨 위 면만 누를 수 있게 (밑에 깔린 면은 가장자리가 보여도 눌리지 않음)
    public void SetTop(bool top)
    {
        if (group == null) group = GetComponent<CanvasGroup>();
        group.interactable = top;
        group.blocksRaycasts = top;
    }
}
