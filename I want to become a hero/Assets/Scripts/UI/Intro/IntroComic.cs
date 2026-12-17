using System;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;

// 인트로 만화: 세로로 긴 종이 위에 컷이 저절로 하나씩 나타나고, 새 컷이 화면 아래에 걸리면 그만큼 스크롤한다
//   컷 → 말풍선 차례로 → 잠시 기다림 → 다음 컷 … 마지막 컷 뒤 게임으로
//   건너뛰기 버튼으로만 중간에 끝낼 수 있다
//   이 스크립트는 Paper의 부모(Scroll, 화면 전체 크기)에 붙인다
public class IntroComic : MonoBehaviour
{
    [Serializable]
    public class Cut
    {
        public RectTransform root;        // 컷 전체 (Cut1 ...)
        public CanvasGroup group;         // 컷이 나타날 때 투명도
        public RectTransform[] bubbles;   // 컷이 나온 뒤 차례로 튀어나올 말풍선 (없으면 비움)
    }

    [Title("연결")]
    [SerializeField, Required] RectTransform paper;     // 세로로 긴 종이 (이 오브젝트의 자식)
    [SerializeField] Cut[] cuts;
    [SerializeField] Button skipButton;

    [Title("다음 씬")]
    [SerializeField] string nextScene = "InGame";
    [SerializeField] bool alwaysPlay;                    // 테스트: 이미 봤어도 인트로를 보여줌

    [Title("연출")]
    [SerializeField] float cutDuration = 0.35f;          // 컷이 나타나는 시간
    [SerializeField] float cutStartScale = 0.92f;
    [SerializeField] float bubbleDelay = 0.25f;          // 말풍선 사이 간격
    [SerializeField] float scrollDuration = 0.5f;
    [SerializeField] float bottomPadding = 60f;          // 새 컷 아래에 남길 여백

    [Title("자동 진행")]
    [SerializeField] float autoDelay = 1.2f;             // 컷이 다 나온 뒤 다음 컷까지 기다리는 시간
    [SerializeField] float perBubbleDelay = 0.8f;        // 말풍선 하나마다 더 기다리는 시간 (읽을 시간)
    [SerializeField] float endDelay = 1.5f;              // 마지막 컷 뒤 게임으로 넘어가기 전 추가 시간

    int shown;            // 지금까지 나타난 컷 수
    bool leaving;
    Sequence playing;

    void Start()
    {
        if (!alwaysPlay && GameManager.HasInstance && GameManager.Instance.IntroDone)
        {
            SceneFader.Load(nextScene);   // 두 번째 실행부터는 바로 게임으로 (화면은 덮인 채)
            return;
        }

        foreach (Cut c in cuts)
        {
            c.group.alpha = 0f;
            foreach (RectTransform b in c.bubbles) b.localScale = Vector3.zero;
        }

        paper.anchoredPosition = new Vector2(paper.anchoredPosition.x, 0f);
        if (skipButton != null) skipButton.onClick.AddListener(Finish);

        ShowNext();
    }

    void ShowNext()
    {
        Cut c = cuts[shown++];

        // 새 컷의 아래쪽이 화면에 들어오도록 스크롤 (위로 올라가지는 않음)
        float viewH = ((RectTransform)transform).rect.height;
        float cutBottom = -c.root.anchoredPosition.y + c.root.rect.height;   // 종이 위쪽에서부터의 거리
        float maxY = Mathf.Max(0f, paper.rect.height - viewH);
        float target = Mathf.Clamp(cutBottom + bottomPadding - viewH, 0f, maxY);

        playing = DOTween.Sequence().SetLink(gameObject);

        if (target > paper.anchoredPosition.y)
            playing.Append(paper.DOAnchorPosY(target, scrollDuration).SetEase(Ease.InOutSine));

        c.root.localScale = Vector3.one * cutStartScale;
        playing.AppendCallback(() => AudioManager.Play(Sfx.PencilDrawing));
        playing.Append(c.group.DOFade(1f, cutDuration));
        playing.Join(c.root.DOScale(1f, cutDuration).SetEase(Ease.OutBack));

        foreach (RectTransform b in c.bubbles)
        {
            playing.AppendInterval(bubbleDelay);
            playing.AppendCallback(() => AudioManager.Play(Sfx.Pop));
            playing.Append(b.DOScale(1f, 0.25f).SetEase(Ease.OutBack));
        }

        // 다 나오면 잠시 뒤 다음 컷 (마지막이면 게임으로)
        bool last = shown >= cuts.Length;
        playing.AppendInterval(autoDelay + perBubbleDelay * c.bubbles.Length + (last ? endDelay : 0f));
        playing.OnComplete(() =>
        {
            if (last) Finish();
            else ShowNext();
        });
    }

    void Finish()
    {
        if (leaving) return;
        leaving = true;

        playing?.Kill();
        if (GameManager.HasInstance)
        {
            GameManager.Instance.ResetRun();   // 인턴 첫 출근 (구직 공고 없이)
        }
        SceneFader.Load(nextScene);
    }
}