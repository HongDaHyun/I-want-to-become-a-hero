using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;

// 인게임 D-day 탭: 입사한 날 D-0, 턴(근무 일수)이 지날 때마다 새 숫자가 아래에서 올라오며 바뀐다
public class DayTabUI : MonoBehaviour
{
    [Title("연결")]
    [SerializeField, Required] TMP_Text dayTxt;

    [Title("표시")]
    [SerializeField] string format = "D-{0}";       // {0} = 근무 일수

    [Title("연출")]
    [SerializeField] float slide = 24f;             // 새 숫자가 올라오는 거리
    [SerializeField] float duration = 0.25f;

    Vector2 txtBase;
    int shown = -1;
    Sequence seq;

    void Awake() => txtBase = dayTxt.rectTransform.anchoredPosition;

    void Start()
    {
        if (!GameManager.HasInstance) return;
        GameManager.Instance.TurnChanged += Refresh;
        Refresh();   // 처음엔 연출 없이 D-0
    }

    void OnDestroy()
    {
        if (GameManager.HasInstance) GameManager.Instance.TurnChanged -= Refresh;
    }

    void Refresh()
    {
        int day = GameManager.Instance.turns;
        if (day == shown) return;

        bool animate = shown >= 0;
        shown = day;
        dayTxt.text = string.Format(format, day);
        if (!animate) return;

        seq?.Kill(true);
        RectTransform rt = dayTxt.rectTransform;
        rt.anchoredPosition = txtBase + Vector2.down * slide;
        dayTxt.alpha = 0f;
        rt.localScale = Vector3.one;

        seq = DOTween.Sequence().SetLink(gameObject)
            .Append(rt.DOAnchorPos(txtBase, duration).SetEase(Ease.OutBack))     // 아래에서 톡
            .Join(dayTxt.DOFade(1f, duration * 0.6f))
            .Join(rt.DOPunchScale(Vector3.one * 0.15f, duration + 0.1f, 6, 0.5f)); // 글자 통통
    }
}