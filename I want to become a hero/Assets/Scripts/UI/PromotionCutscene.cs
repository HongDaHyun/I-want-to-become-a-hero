using DG.Tweening;
using Redcode.Pools;
using Sirenix.OdinInspector;
using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static UnityEditor.ShaderData;

// 시험 결과 연출 (합격 / 불합격 공통)
//   화면 어둡게 + 플레이어 카드 줌인
//   → 도장(나무 도장)이 위에서 내려와 쾅! + 화면 흔들림 → 도장을 들어 올리면 자국(합격 / 불합격)이 남음
//   자국 = 흰색 틀 그림 + 글자(TMP). 합격이면 빨강, 불합격이면 남색으로 색을 입힌다 (GameColors)
//   → 합격: 연기 펑 + 새 직급으로 변경 / 불합격: 카드가 시무룩하게 흔들림
//   → 원래 자리로, 화면 밝게
// 그리는 순서 (Canvas Sort Order): 보드 카드 0 < 어두운 판 50 < 플레이어 카드 60 < 도장·자국·연기 70 < 팝업 100 < 말풍선 110
// 사용: yield return cutscene.Play(플레이어 카드, 합격 여부, () => 직급 변경);
public class PromotionCutscene : MonoBehaviour
{
    [Title("구성")]
    [SerializeField, Required] Image dim;              // 화면 전체 검은 판 (이 오브젝트의 Canvas: Sort 50)
    [SerializeField, Required] RectTransform front;    // 도장·자국·연기 층 (자체 Canvas: Sort 70, 화면 전체 stretch)
    [SerializeField, Required] Image mark;             // 도장 자국 틀 (front의 자식, 흰색 그림 Stamp_White)
    [SerializeField, Required] TMP_Text markText;      // 도장 글자 (mark의 자식)
    [SerializeField, Required] CanvasGroup markGroup;  // mark의 Canvas Group (틀 + 글자를 함께 페이드)
    [SerializeField, Required] Image stampTool;        // 나무 도장 (front의 자식, mark보다 아래 = 위에 그려짐)
    [SerializeField, Required] RectTransform focus;    // 카드가 확대되어 놓일 위치
    [SerializeField] Camera shakeCamera;               // 흔들 카메라 (Canvas가 Screen Space - Camera)

    [Title("도장 글자")]
    [SerializeField] string passText = "합격";
    [SerializeField] string failText = "불합격";

    [Title("어둡게 / 줌인")]
    [SerializeField, Range(0f, 1f)] float dimAlpha = 0.65f;
    [SerializeField] float zoomScale = 1.6f;
    [SerializeField] float zoomDuration = 0.35f;
    [SerializeField] int cardSortOrder = 60;

    [Title("도장")]
    [SerializeField] Vector2 markOffset = new Vector2(0f, -40f);   // 카드 중심 기준 자국 위치
    [SerializeField] float markAngle = -12f;                       // 찍힌 자국의 기울기
    [SerializeField] float dropHeight = 350f;                      // 도장이 내려오기 시작하는 높이
    [SerializeField] float dropDuration = 0.15f;
    [SerializeField] float liftDuration = 0.25f;
    [SerializeField] float markHold = 0.6f;                        // 자국을 보여 주는 시간

    [Title("화면 흔들림")]
    [SerializeField] float shakeDuration = 0.3f;
    [SerializeField] float shakeStrength = 0.25f;                  // 카메라 이동 거리 (월드 단위)

    [Title("카드 흔들림 (도장 찍힐 때)")]
    [SerializeField] Vector2 cardSquash = new Vector2(0.18f, -0.22f);   // 눌릴 때 가로로 넓어지고(+) 세로로 납작해짐(-)
    [SerializeField] float cardShakeMove = 25f;                         // 좌우·위아래 흔들림 거리
    [SerializeField] float cardShakeAngle = 8f;                         // 비틀림 각도
    [SerializeField] float cardShakeDuration = 0.4f;

    [Title("연기 (합격)")]
    [SerializeField] string smokePool = "Effect_Pop1";
    [SerializeField] float smokeWidth = 1.4f;                      // 확대된 카드 폭 대비 연기 크기

    void Awake()
    {
        gameObject.SetActive(false);
    }

    public IEnumerator Play(Card card, bool pass, Action onChange)
    {
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        mark.gameObject.SetActive(false);
        markGroup.alpha = 1f;
        stampTool.gameObject.SetActive(false);
        SetAlpha(dim, 0f);

        RectTransform cardRt = (RectTransform)card.transform;
        Vector3 homePos = cardRt.position;
        Vector3 homeScale = cardRt.localScale;

        // 플레이어 카드만 어두운 판 위로 (임시 Canvas)
        Canvas cardCanvas = card.gameObject.AddComponent<Canvas>();
        cardCanvas.overrideSorting = true;
        cardCanvas.sortingOrder = cardSortOrder;

        // ── 화면 어둡게 + 카드 줌인 ──
        AudioManager.Play(Sfx.UiPanel);
        cardRt.DOKill();
        Sequence zoomIn = DOTween.Sequence().SetLink(gameObject);
        zoomIn.Join(dim.DOFade(dimAlpha, zoomDuration));
        zoomIn.Join(cardRt.DOMove(focus.position, zoomDuration).SetEase(Ease.OutCubic));
        zoomIn.Join(cardRt.DOScale(zoomScale, zoomDuration).SetEase(Ease.OutBack));
        yield return zoomIn.WaitForCompletion();
        yield return new WaitForSeconds(0.25f);

        yield return Stamp(cardRt, pass ? passText : failText, pass ? GameColors.I.red : GameColors.I.navy);

        if (pass && onChange != null)
        {
            // ── 연기 펑 + 새 직급으로 변경 ──
            Effect smoke = PoolManager.Instance.GetFromPool<Effect>(smokePool);
            smoke.transform.SetParent(front, false);
            Vector2 local = (Vector2)front.InverseTransformPoint(cardRt.position) - front.rect.center;
            smoke.Play(local, cardRt.rect.width * zoomScale * smokeWidth);

            yield return new WaitForSeconds(0.08f);   // 연기가 카드를 덮은 순간 바꿔치기
            DetachMark();
            cardRt.localScale = Vector3.one * zoomScale;
            onChange.Invoke();
            cardRt.DOPunchScale(Vector3.one * 0.15f, 0.35f, 6, 0.5f).SetLink(gameObject);
            yield return new WaitForSeconds(0.8f);   // 새 모습을 보여 주기
        }
        else
        {
            // 불합격: 시무룩하게 흔들림 / 합격(엘리베이터): 흔들림 없이 자국만 사라짐 → 엘리베이터에서 직급 변경
            if (!pass) cardRt.DOShakeRotation(0.4f, new Vector3(0f, 0f, 6f), 12, 90f, true).SetLink(gameObject);
            yield return markGroup.DOFade(0f, 0.4f).SetLink(gameObject).WaitForCompletion();   // 틀과 글자 함께
            DetachMark();
        }

        // ── 원래 자리로 + 화면 밝게 ──
        AudioManager.Play(Sfx.UiFade);
        Sequence zoomOut = DOTween.Sequence().SetLink(gameObject);
        zoomOut.Join(dim.DOFade(0f, zoomDuration));
        zoomOut.Join(cardRt.DOMove(homePos, zoomDuration).SetEase(Ease.InOutCubic));
        zoomOut.Join(cardRt.DOScale(homeScale, zoomDuration).SetEase(Ease.InOutCubic));
        yield return zoomOut.WaitForCompletion();

        cardRt.localRotation = Quaternion.identity;
        Destroy(cardCanvas);
        gameObject.SetActive(false);
    }

    public IEnumerator Stamp(RectTransform cardRt, string word, Color ink)
    {
        float cardScale = cardRt.localScale.x;
        markGroup.alpha = 1f;

        // ── 도장 쾅! ──
        RectTransform markRt = mark.rectTransform;
        RectTransform toolRt = stampTool.rectTransform;

        markRt.position = cardRt.position;
        markRt.anchoredPosition += markOffset;
        markRt.localRotation = Quaternion.Euler(0f, 0f, markAngle);
        mark.color = ink;
        markText.color = ink;
        markText.text = word;

        Vector2 hit = markRt.anchoredPosition;
        toolRt.localRotation = markRt.localRotation;
        toolRt.anchoredPosition = hit + new Vector2(0f, dropHeight);
        toolRt.localScale = Vector3.one * 1.3f;        // 위에 있을 땐 크게 (가까이 있는 느낌)
        SetAlpha(stampTool, 0f);
        stampTool.gameObject.SetActive(true);

        Sequence drop = DOTween.Sequence().SetLink(gameObject);
        drop.Join(toolRt.DOAnchorPos(hit, dropDuration).SetEase(Ease.InQuad));
        drop.Join(toolRt.DOScale(1f, dropDuration).SetEase(Ease.InQuad));
        drop.Join(stampTool.DOFade(1f, dropDuration * 0.5f));
        yield return drop.WaitForCompletion();

        // 찍히는 순간: 자국 + 화면 흔들림 + 도장 눌림
        mark.gameObject.SetActive(true);
        markGroup.alpha = 1f;
        markRt.SetParent(cardRt, true);   // 자국을 카드의 자식으로 → 카드와 같이 눌리고 흔들림 (보이는 위치·크기는 그대로)
        markRt.SetAsLastSibling();        // 카드 그림과 숫자보다 위에
        AudioManager.Play(Sfx.StampHit);   // 도장이 찍히는 순간
        markRt.localScale = Vector3.one * (front.lossyScale.x / cardRt.lossyScale.x);   // 카드 확대 배율을 상쇄해서 원래 크기 유지
        if (shakeCamera != null)
            shakeCamera.transform.DOShakePosition(shakeDuration, shakeStrength, 25, 90f, false, true).SetLink(gameObject);
        toolRt.DOPunchScale(new Vector3(0.08f, -0.12f, 0f), 0.15f, 6, 0.5f).SetLink(gameObject);
        // 카드: 납작하게 눌렸다가 튕김 + 덜덜 흔들림 + 비틀림
        cardRt.DOKill(true);
        cardRt.localScale = Vector3.one * cardScale;
        cardRt.DOPunchScale(new Vector3(cardSquash.x, cardSquash.y, 0f) * cardScale, cardShakeDuration, 10, 0.6f).SetLink(gameObject);
        cardRt.DOShakeAnchorPos(cardShakeDuration, cardShakeMove, 30, 90f, false, true).SetLink(gameObject);
        cardRt.DOShakeRotation(cardShakeDuration, new Vector3(0f, 0f, cardShakeAngle), 20, 90f, true).SetLink(gameObject);
        yield return new WaitForSeconds(0.2f);   // 도장이 눌린 채 잠깐 버팀 (흔들림은 계속 진행)

        // 도장을 들어 올리면 자국이 남음
        Sequence lift = DOTween.Sequence().SetLink(gameObject);
        lift.Join(toolRt.DOAnchorPos(hit + new Vector2(0f, dropHeight * 0.6f), liftDuration).SetEase(Ease.OutQuad));
        lift.Join(toolRt.DOScale(1.2f, liftDuration).SetEase(Ease.OutQuad));
        lift.Join(stampTool.DOFade(0f, liftDuration));
        yield return lift.WaitForCompletion();
        stampTool.gameObject.SetActive(false);
        yield return new WaitForSeconds(markHold);
    }

    // 찍힌 도장을 흑백으로 (게임 오버: 카드와 함께 색이 빠짐)
    // 바깥 Sequence에 Join해서 쓰므로 여기서는 SetLink를 붙이지 않음
    public Sequence GrayMark(float duration)
    {
        Color markGray = ToGray(mark.color);
        Color textGray = ToGray(markText.color);

        return DOTween.Sequence()
            .Join(mark.DOColor(markGray, duration))
            .Join(DOTween.To(() => markText.color, c => markText.color = c, textGray, duration));
    }

    // 같은 밝기의 회색 (알파는 그대로)
    static Color ToGray(Color c)
    {
        float g = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
        return new Color(g, g, g, c.a);
    }

    // 자국을 다시 Front 층으로 돌려놓고 숨긴다 (다음 연출 때 처음 상태로)
    void DetachMark()
    {
        RectTransform m = mark.rectTransform;
        m.SetParent(front, false);
        m.localScale = Vector3.one;
        mark.gameObject.SetActive(false);
    }

    static void SetAlpha(Graphic g, float a)
    {
        Color c = g.color;
        c.a = a;
        g.color = c;
    }
}