using System;
using System.Collections.Generic;
using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 퇴직증명서: 모은 엔딩을 탭별로 보여 주는 패널 (사원증을 누르면 열림)
//   탭: 전체 / 순직 / 퇴사 / 특수 (고른 탭은 위로 올라옴)
//   요약: 고른 탭의 모은 수 / 전체 수, 진행 막대, 모은 엔딩의 보너스 합
//   카드: Endings.csv 순서대로 격자에 (처음 열 때 한 번 만들고, 탭을 바꾸면 보이기만 바꿈)
// 이 스크립트는 항상 켜져 있는 오브젝트에 붙이고, 실제 패널(root)만 켜고 끈다
public class EndingPanel : MonoBehaviour
{
    public const string SeenKey = "ending.panelSeen";   // 퇴직증명서를 한 번이라도 열어 봤는지 (ES3)
    public static event Action Opened;                  // 열릴 때 (사원증 알림 끄기용)
    public static event Action Shown;                   // 패널이 켜진 직후 (카드 칸 크기 계산용)

    [Serializable]
    public class Tab
    {
        public Button button;       // 탭 자리 (Horizontal Layout Group이 배치)
        public RectTransform visual;   // 보이는 부분 (고르면 이것만 위로 올라감)
        public Image fill;          // 탭 바탕 (UI_Folder_Tab_Fill, 탭 색)
        public bool all;            // 전체 탭이면 체크
        public EndingTab tab;       // 전체가 아니면 어느 탭인지
    }

    [Title("구성")]
    [SerializeField, Required] Button openButton;    // 사원증
    [SerializeField, Required] GameObject root;      // 어두운 판 + 패널 (처음엔 꺼 둠)
    [SerializeField, Required] Image dim;            // 바깥 어두운 판 (뒤의 게임 판 터치를 막음)
    [SerializeField, Required] RectTransform panel;  // 올라오는 폴더
    [SerializeField, Required] Button closeButton;

    [Title("탭 (0번 = 전체)")]
    [SerializeField] Tab[] tabs = new Tab[4];
    [SerializeField] Vector2 tabScale = new Vector2(1.05f, 1.2f);   // 고른 탭 크기 (가로, 세로). 아래 가운데 기준

    [Title("요약")]
    [SerializeField, Required] TMP_Text countTxt;    // 7 / 24
    [SerializeField, Required] TMP_Text bonusTxt;    // +9%
    [SerializeField, Required] RectTransform barFill;   // 진행 막대 채움 (앵커로 길이 조절)

    [Title("카드")]
    [SerializeField, Required] EndingCardUI cardPrefab;
    [SerializeField, Required] RectTransform cardParent;   // Grid Layout Group이 있는 Content
    [SerializeField, Required] ScrollRect scroll;

    [Title("상세")]
    [SerializeField, Required] EndingDetailPanel detail;

    [Title("연출")]
    [SerializeField, Range(0f, 1f)] float dimAlpha = 0.6f;
    [SerializeField] float slideDuration = 0.3f;

    readonly List<EndingCardUI> cards = new List<EndingCardUI>();
    readonly List<EndingData> datas = new List<EndingData>();
    int current;          // 고른 탭 번호
    float shownY, hiddenY;
    bool built;
    Sequence anim;

    void Awake()
    {
        openButton.onClick.AddListener(Open);
        closeButton.onClick.AddListener(Close);

        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i;   // 람다가 같은 i를 붙잡지 않게 복사
            tabs[i].button.onClick.AddListener(() => Select(index));
            tabs[i].visual.pivot = new Vector2(0.5f, 0f);   // 아래 가운데 기준으로 커지게
            tabs[i].fill.color = TabColor(tabs[i]);
        }

        shownY = panel.anchoredPosition.y;                    // 씬에 놓아 둔 위치 = 올라온 위치
        hiddenY = shownY - panel.rect.height - 200f;          // 화면 아래 밖
        root.SetActive(false);
    }

    void Start()
    {
        if (EndingManager.HasInstance && !built) Build();   // 게임 시작할 때 미리 카드를 만들어 둠 (처음 열 때 멈칫 방지)
    }

    // ───────── 열기 / 닫기 ─────────

    public void Open()
    {
        if (!EndingManager.HasInstance) return;
        if (!built) Build();
        GameManager.SaveValue(SeenKey, true);
        if (CardManager.HasInstance) CardManager.Instance.IdleHold = true;
        Opened?.Invoke();

        root.SetActive(true);
        Shown?.Invoke();
        Select(0);   // 열 때마다 전체 탭부터
        scroll.verticalNormalizedPosition = 1f;   // 맨 위부터

        anim?.Kill();
        SetDim(0f);
        panel.anchoredPosition = new Vector2(panel.anchoredPosition.x, hiddenY);
        anim = DOTween.Sequence().SetLink(gameObject)
            .Join(dim.DOFade(dimAlpha, slideDuration))
            .Join(panel.DOAnchorPosY(shownY, slideDuration).SetEase(Ease.OutCubic));
    }

    public void Close()
    {
        detail.Close();   // 상세 패널이 열려 있으면 같이 닫기
        if (CardManager.HasInstance) CardManager.Instance.IdleHold = false;

        if (!root.activeSelf) return;
        anim?.Kill();
        anim = DOTween.Sequence().SetLink(gameObject)
            .Join(dim.DOFade(0f, slideDuration * 0.8f))
            .Join(panel.DOAnchorPosY(hiddenY, slideDuration * 0.8f).SetEase(Ease.InCubic))
            .OnComplete(() => root.SetActive(false));
    }

    // ───────── 탭 ─────────

    void Select(int index)
    {
        current = index;

        // 고른 탭만 아래 가운데를 기준으로 커짐 (몸통에 붙은 채)
        for (int i = 0; i < tabs.Length; i++)
        {
            RectTransform rt = tabs[i].visual;
            Vector3 target = i == index ? new Vector3(tabScale.x, tabScale.y, 1f) : Vector3.one;
            rt.DOKill();
            rt.DOScale(target, 0.15f).SetEase(Ease.OutBack).SetLink(gameObject);
        }

        Refresh();
        scroll.verticalNormalizedPosition = 1f;
    }

    void Refresh()
    {
        EndingManager em = EndingManager.Instance;
        Tab tab = tabs[current];

        int total = 0, owned = 0;
        float bonus = 0f;

        for (int i = 0; i < cards.Count; i++)
        {
            EndingData e = datas[i];
            bool show = tab.all || e.tab == tab.tab;
            cards[i].gameObject.SetActive(show);
            if (!show) continue;

            bool has = em.IsOwned(e.id);
            cards[i].Set(e, has, TabColor(e.tab));
            cards[i].SetNew(em.IsNew(e.id));

            total++;
            if (has) { owned++; bonus += e.Bonus; }
        }

        countTxt.text = $"{owned} / {total}";
        bonusTxt.text = $"+{Mathf.RoundToInt(bonus * 100f)}%";
        float ratio = total > 0 ? (float)owned / total : 0f;
        barFill.anchorMin = Vector2.zero;
        barFill.anchorMax = new Vector2(ratio, 1f);
        barFill.offsetMin = barFill.offsetMax = Vector2.zero;
        barFill.gameObject.SetActive(ratio > 0f);
    }

    // ───────── 내부 ─────────

    void Build()
    {
        built = true;
        foreach (EndingData e in EndingManager.Instance.All)
        {
            EndingCardUI card = Instantiate(cardPrefab, cardParent);
            card.name = e.id;
            card.Clicked += OnCardClicked;
            cards.Add(card);
            datas.Add(e);
        }
    }

    // 모은 카드 → 상세 패널 / 못 모은 카드 → 흔들림
    void OnCardClicked(EndingCardUI card)
    {
        if (card.Owned)
        {
            detail.Open(card.Data);
            EndingManager.Instance.MarkSeen(card.Data.id);
            card.SetNew(false);
        }
        else detail.Open(card.Data, true);   // 못 모은 카드: ???와 힌트
    }

    static Color TabColor(Tab t) => t.all ? GameColors.I.gold : TabColor(t.tab);

    public static Color TabColor(EndingTab t)
    {
        GameColors c = GameColors.I;
        switch (t)
        {
            case EndingTab.순직: return c.red;
            case EndingTab.퇴사: return c.navy;
            default: return c.purple;   // 특수
        }
    }

    void SetDim(float a)
    {
        Color col = dim.color;
        col.a = a;
        dim.color = col;
    }
}