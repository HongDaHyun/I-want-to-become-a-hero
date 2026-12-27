using System.Collections;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;

// 나무 상자 카드: 플레이어가 부딪히면 떠오르기 → 들썩이기 → 움츠리기 후,
// 그 자리에 새 카드가 펑 하고 생긴다 (플레이어는 이동하지 않음)
public class Card_Chest : Card
{
    public override CardType Type => CardType.Chest;
    public override bool AdvanceAfterInteract => false;   // 플레이어는 제자리
    public override bool TurnsPlayer => false;            // 플레이어 방향도 바꾸지 않음

    const string ChestName = "나무 상자";

    [Title("상자")]
    [SerializeField] int hp = 3;

    [Title("그림자")]
    [SerializeField, Required] Image shadow;              // 바닥 그림자 (Portrait보다 뒤)

    [Title("열림 연출")]
    [SerializeField] float liftRatio = 0.15f;             // 떠오르는 높이 (카드 높이 대비)
    [SerializeField] float liftDuration = 0.3f;
    [SerializeField] float shakeDuration = 0.5f;          // 들썩이기 전체 시간 (약하게 → 강하게)
    [SerializeField] float shakeAngle = 16f;              // 가장 강할 때 기울어지는 각도
    [SerializeField] float squashDuration = 0.08f;
    [SerializeField] float shakeSoundDelay = 0f;          // 상자 소리가 시작되는 시점 (열기 시작 후 몇 초)

    Color shadowColor;
    bool shadowReady;

    public void Setup(int index)
    {
        if (!shadowReady) { shadowColor = shadow.color; shadowReady = true; }
        Init(index, ChestName, null, hp: hp);
    }

    protected override void OnReset()
    {
        if (!shadowReady) return;
        shadow.rectTransform.localScale = Vector3.one;
        shadow.color = shadowColor;
    }

    public override IEnumerator OnInteract(Card_Player player, CardManager board)
    {
        yield return PlayOpen().WaitForCompletion();
        if (EndingManager.HasInstance) EndingManager.Instance.AddCount("chest");   // 보물 사냥꾼 (한 판에 상자 몇 번)
        yield return board.ReplaceCard(this);   // 이 자리에 새 카드 생성
    }

    // 준비 → 튀어 오르기 → 들썩이기(약 → 강) → 움츠리기
    Sequence PlayOpen()
    {
        RectTransform shadowRect = shadow.rectTransform;
        float h = ((RectTransform)transform).rect.height;
        float lift = h * liftRatio;
        float baseY = portraitPos.y;
        float f = FaceRight ? 1f : -1f;   // 뒤집힌 상자는 -1 (스케일 X에 곱해서 방향 유지)

        Sequence seq = DOTween.Sequence().SetLink(gameObject);
        seq.InsertCallback(shakeSoundDelay, () => AudioManager.Play(Sfx.ChestShake));

        // 0) 준비: 살짝 눌림
        float t = 0f;
        seq.Insert(t, portraitRect.DOScale(new Vector3(1.15f * f, 0.85f, 1f), 0.08f).SetEase(Ease.OutQuad));
        t += 0.08f;

        // 1) 튀어 오르기: 길쭉하게 늘어나며 높이 뜨고, 끝에서 살짝 넘쳤다 멈춤
        seq.Insert(t, portraitRect.DOAnchorPosY(baseY + lift, liftDuration).SetEase(Ease.OutBack));
        seq.Insert(t, portraitRect.DOScale(new Vector3(0.88f * f, 1.12f, 1f), liftDuration * 0.4f).SetEase(Ease.OutQuad));
        seq.Insert(t + liftDuration * 0.4f, portraitRect.DOScale(new Vector3(f, 1f, 1f), liftDuration * 0.6f).SetEase(Ease.OutBack));
        seq.Insert(t, shadowRect.DOScale(0.6f, liftDuration).SetEase(Ease.OutCubic));
        seq.Insert(t, shadow.DOFade(shadowColor.a * 0.5f, liftDuration));
        t += liftDuration;

        // 2) 들썩이기: 처음엔 약하게, 갈수록 강하게 + 좌우 흔들림 + 두근두근
        float half = shakeDuration * 0.5f;
        float sway = h * 0.02f;
        seq.Insert(t, portraitRect.DOShakeRotation(half, new Vector3(0f, 0f, shakeAngle * 0.4f), 12, 90f, false));
        seq.Insert(t + half, portraitRect.DOShakeRotation(half, new Vector3(0f, 0f, shakeAngle), 18, 90f, true));
        seq.Insert(t + half, portraitRect.DOShakeAnchorPos(half, new Vector2(sway, 0f), 18, 90f, false, true));
        seq.Insert(t + half * 0.5f, portraitRect.DOPunchScale(Vector3.one * 0.08f, 0.15f, 1, 0f));
        seq.Insert(t + half * 1.3f, portraitRect.DOPunchScale(Vector3.one * 0.14f, 0.15f, 1, 0f));
        t += shakeDuration;

        // 3) 움츠리기: 확 납작하게
        seq.Insert(t, portraitRect.DOScale(new Vector3(1.3f * f, 0.7f, 1f), squashDuration).SetEase(Ease.InQuad));

        return seq;
    }
}
