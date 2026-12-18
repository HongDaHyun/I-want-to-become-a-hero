using System;
using System.Collections;
using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 신문 아래 도장 칸 (StampSlot에 붙인다)
//   공고를 고르기 전: 흐리고 누를 수 없음 (SetReady(false))
//   공고를 고른 뒤: 진해지고 누를 수 있음 → 누르면 Pressed
//   Play(지원 가능?): 도장 몸체가 크게 나타나 쿵 → 자국이 찍히고 화면이 흔들림 → 몸체는 위로 사라짐
//     지원 가능: 빨간 "지원" 자국이 남음
//     자격 미달: 회색 "자격 미달" 자국이 잠깐 남았다 사라지고 다시 고를 수 있음
[RequireComponent(typeof(CanvasGroup))]
public class JobStamp : MonoBehaviour
{
    [Title("구성")]
    [SerializeField, Required] Button button;         // 도장 칸 자체 (누르면 도장)
    [SerializeField] GameObject hint;                 // "여기에 도장" 글자
    [SerializeField, Required] RectTransform body;    // 도장 몸체 (UI/Stamp)
    [SerializeField, Required] RectTransform mark;    // 찍힌 자국 묶음 (UI/Stamp_Mark + 글자)
    [SerializeField, Required] Image markImg;
    [SerializeField, Required] TMP_Text markTxt;
    [SerializeField] RectTransform shakeTarget;       // 쿵 할 때 흔들 것 (신문)

    [Title("글자")]
    [SerializeField] string acceptText = "지원";
    [SerializeField] string rejectText = "자격 미달";

    [Title("연출")]
    [SerializeField, Range(0f, 1f)] float idleAlpha = 0.4f;   // 고르기 전 흐림
    [SerializeField] float dropScale = 1.5f;                   // 내려오기 시작할 때 크기
    [SerializeField] float dropTime = 0.18f;
    [SerializeField] float markAngle = -8f;
    [SerializeField] float dropTilt = -6f;                     // 내려오기 시작할 때 자국보다 더 기운 각도 (내려오며 자국 각도로 맞춰짐)
    [SerializeField] float shakeStrength = 14f;
    [SerializeField] float liftHeight = 140f;
    [SerializeField] float rejectHold = 0.5f;                  // 자격 미달 자국이 남아 있는 시간

    public event Action Pressed;

    CanvasGroup group;
    Image bodyImg;
    Vector2 bodyPos;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        bodyImg = body.GetComponent<Image>();
        bodyPos = body.anchoredPosition;
        button.onClick.AddListener(() => Pressed?.Invoke());

        body.gameObject.SetActive(false);
        mark.gameObject.SetActive(false);
        SetReady(false, true);
    }

    // 누를 수 있는지 (고른 공고가 있으면 true)
    public void SetReady(bool ready, bool instant = false)
    {
        group.DOKill();
        float a = ready ? 1f : idleAlpha;
        if (instant) group.alpha = a;
        else group.DOFade(a, 0.2f).SetLink(gameObject);
        group.interactable = ready;
        group.blocksRaycasts = ready;
    }

    // 찍힌 자국 지우기 (새 호를 찍을 때)
    public void Clear()
    {
        mark.DOKill();
        markImg.DOKill();
        markTxt.DOKill();
        mark.gameObject.SetActive(false);
        if (hint != null) hint.SetActive(true);
        SetReady(false, true);
    }

    public IEnumerator Play(bool accepted)
    {
        group.interactable = false;
        group.blocksRaycasts = false;
        Color ink = accepted ? GameColors.I.red : GameColors.I.gray;

        // 1) 도장 몸체가 크게 나타나 쿵 내려옴
        body.DOKill();
        bodyImg.DOKill();
        body.anchoredPosition = bodyPos;
        body.localScale = Vector3.one * dropScale;
        body.localEulerAngles = new Vector3(0f, 0f, markAngle + dropTilt);   // 더 기운 채로 시작
        bodyImg.color = new Color(1f, 1f, 1f, 0f);
        body.gameObject.SetActive(true);
        body.SetAsLastSibling();

        yield return DOTween.Sequence().SetLink(gameObject)
            .Join(body.DOScale(1f, dropTime).SetEase(Ease.InQuad))
                        .Join(body.DOLocalRotate(new Vector3(0f, 0f, markAngle), dropTime).SetEase(Ease.OutQuad))   // 내려오며 자국 각도로
            .Join(bodyImg.DOFade(1f, dropTime * 0.5f))
            .WaitForCompletion();

        // 2) 쿵! 자국이 찍히고 흔들림
        AudioManager.Play(Sfx.StampHit);   // 도장이 찍히는 순간
        if (hint != null) hint.SetActive(false);
        markImg.color = ink;
        markTxt.color = ink;
        markTxt.text = accepted ? acceptText : rejectText;
        mark.localEulerAngles = new Vector3(0f, 0f, markAngle);
        mark.localScale = Vector3.one * 1.1f;
        mark.gameObject.SetActive(true);
        mark.SetSiblingIndex(body.GetSiblingIndex());   // 자국은 몸체 바로 아래
        mark.DOScale(1f, 0.12f).SetEase(Ease.OutQuad).SetLink(gameObject);

        if (shakeTarget != null)
            shakeTarget.DOShakeAnchorPos(0.25f, shakeStrength, 24, 90f, false, true).SetLink(gameObject);

        yield return new WaitForSeconds(0.12f);

        // 3) 몸체가 위로 올라가며 사라짐
        yield return DOTween.Sequence().SetLink(gameObject)
            .Join(body.DOAnchorPos(bodyPos + Vector2.up * liftHeight, 0.25f).SetEase(Ease.OutQuad))
            .Join(bodyImg.DOFade(0f, 0.25f))
            .WaitForCompletion();
        body.gameObject.SetActive(false);
        body.anchoredPosition = bodyPos;

        if (accepted) yield break;   // 지원: 빨간 자국이 남은 채로 (다음은 씬 이동)

        // 자격 미달: 잠깐 보여 주고 사라짐 → 다시 고를 수 있게
        yield return new WaitForSeconds(rejectHold);
        yield return DOTween.Sequence().SetLink(gameObject)
            .Join(markImg.DOFade(0f, 0.3f))
            .Join(markTxt.DOFade(0f, 0.3f))
            .WaitForCompletion();
        mark.gameObject.SetActive(false);
        if (hint != null) hint.SetActive(true);
        SetReady(true);
    }
}
