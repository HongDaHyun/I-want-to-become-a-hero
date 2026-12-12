using System;
using System.Collections;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 인트로 만화: 세로로 긴 종이 위에 컷이 하나씩 나타나고, 새 컷이 화면 아래에 걸리면 그만큼 스크롤한다
//   터치 = 다음 컷 (컷이 나오는 중이면 바로 끝까지), 손가락으로 위로 끌어 이미 본 컷은 다시 볼 수 있음
//   이 스크립트는 ScrollRect가 붙은 오브젝트(Scroll)에 붙인다
public class IntroComic : MonoBehaviour, IPointerClickHandler
{
    [Serializable]
    public class Cut
    {
        public RectTransform root;        // 컷 전체 (Cut1 ...)
        public CanvasGroup group;         // 컷이 나타날 때 투명도
        public RectTransform[] bubbles;   // 컷이 나온 뒤 차례로 튀어나올 말풍선 (없으면 비움)
    }

    [Title("연결")]
    [SerializeField, Required] ScrollRect scroll;
    [SerializeField, Required] RectTransform paper;     // ScrollRect의 Content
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

    int shown;            // 지금까지 나타난 컷 수
    float maxScroll;      // 여기까지만 내려갈 수 있음 (아직 안 나온 아래쪽은 막음)
    bool leaving;
    Sequence playing;

    void Start()
    {
        if (!alwaysPlay && GameManager.HasInstance && GameManager.Instance.IntroSeen)
        {
            SceneManager.LoadScene(nextScene);   // 두 번째 실행부터는 바로 게임으로
            return;
        }

        foreach (Cut c in cuts)
        {
            c.group.alpha = 0f;
            foreach (RectTransform b in c.bubbles) b.localScale = Vector3.zero;
        }

        paper.anchoredPosition = new Vector2(paper.anchoredPosition.x, 0f);
        if (skipButton != null) skipButton.onClick.AddListener(Finish);

        ShowNext();   // 첫 컷은 바로
    }

    // 끌어서 아직 안 나온 아래쪽까지 내려가지 못하게
    void LateUpdate()
    {
        Vector2 p = paper.anchoredPosition;
        if (p.y > maxScroll)
        {
            p.y = maxScroll;
            paper.anchoredPosition = p;
            scroll.velocity = Vector2.zero;
        }
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (leaving) return;

        if (playing != null && playing.IsActive() && playing.IsPlaying())
        {
            playing.Complete();   // 나오는 중이면 한 번에 끝까지
            return;
        }

        if (shown < cuts.Length) ShowNext();
        else Finish();
    }

    void ShowNext()
    {
        Cut c = cuts[shown++];

        // 새 컷의 아래쪽이 화면에 들어오도록 스크롤 (위로 올라가지는 않음)
        float viewH = ((RectTransform)scroll.viewport.transform).rect.height;
        float cutBottom = -c.root.anchoredPosition.y + c.root.rect.height;   // 종이 위쪽에서부터의 거리
        float maxY = Mathf.Max(0f, paper.rect.height - viewH);
        float target = Mathf.Clamp(cutBottom + bottomPadding - viewH, 0f, maxY);
        maxScroll = Mathf.Max(maxScroll, target);

        scroll.velocity = Vector2.zero;
        playing = DOTween.Sequence().SetLink(gameObject);

        if (target > paper.anchoredPosition.y)
            playing.Append(paper.DOAnchorPosY(target, scrollDuration).SetEase(Ease.InOutSine));

        c.root.localScale = Vector3.one * cutStartScale;
        playing.Append(c.group.DOFade(1f, cutDuration));
        playing.Join(c.root.DOScale(1f, cutDuration).SetEase(Ease.OutBack));

        foreach (RectTransform b in c.bubbles)
        {
            playing.AppendInterval(bubbleDelay);
            playing.Append(b.DOScale(1f, 0.25f).SetEase(Ease.OutBack));
        }
    }

    void Finish()
    {
        if (leaving) return;
        leaving = true;

        playing?.Kill();
        if (GameManager.HasInstance)
        {
            GameManager.Instance.MarkIntroSeen();
            GameManager.Instance.ResetRun();   // 인턴 첫 출근 (구직 공고 없이)
        }
        DOTween.KillAll();
        SceneManager.LoadScene(nextScene);
    }
}
