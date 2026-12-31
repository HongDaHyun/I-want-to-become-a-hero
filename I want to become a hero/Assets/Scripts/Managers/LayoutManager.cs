using Sirenix.OdinInspector;
using UnityEngine;
using DG.Tweening;
using UnityEngine.UI;

// 화면 크기·비율에 맞춘 배치를 한곳에서 관리한다
// - 손 UI 크기 (화면 폭 + 화면 비율)
// - 판 영역(Board) 위아래 여백
// - 경험치 바 (판 아래에 붙고 판 폭에 맞춰 크기 조절)
// 카드 한 장 한 장의 배치는 CardManager가 판 영역 크기에 맞춰 한다
// 사용: 최상위 Canvas에 붙인다
public class LayoutManager : Singleton<LayoutManager>
{
    [Title("대상")]
    [SerializeField, Required] CardManager cardManager;
    [SerializeField, Required] RectTransform board;      // 판 영역 (Anchor 전체 stretch)
    [SerializeField, Required] HandUI[] hands;           // 왼손, 오른손
    [SerializeField, Required] RectTransform xpBar;      // Pivot (0.5, 1)
    [SerializeField, Required] RectTransform coinBag;              // 코인 가방 (손과 같은 배율로 크기 조절)

    [Title("화면 비율 (세로 ÷ 가로)")]
    [SerializeField] float shortAspect = 16f / 9f;       // 1080x1920 같은 짧은 화면
    [SerializeField] float tallAspect = 19.5f / 9f;      // 1440x3120 같은 긴 화면

    [Title("손 UI")]
    [SerializeField] float handReferenceWidth = 1080f;   // 이 화면 폭일 때 배치한 크기 그대로
    [SerializeField, MinMaxSlider(0.3f, 2f, true)]
    Vector2 handScaleClamp = new Vector2(0.75f, 1.4f);   // 너무 작아지거나 커지지 않게
    [SerializeField, MinMaxSlider(0.5f, 1.2f, true)]
    Vector2 handAspectMul = new Vector2(0.8f, 1f);       // 짧은 화면 ~ 긴 화면 추가 배율

    [Title("판 영역")]
    [SerializeField] float boardTop = 40f;               // 판 위 여백
    [SerializeField] float barSpace = 120f;              // 손 UI 위에 경험치 바가 들어갈 공간

    [Title("경험치 바")]
    [SerializeField] float xpWidthRatio = 1f;            // 판 폭 대비 경험치 바 폭 (1 = 카드 열 양 끝에 맞춤)
    [SerializeField] float xpGap = 40f;                  // 판과 바 사이 간격 (바 크기와 함께 비례)
    [SerializeField] float xpTopMargin = 20f;            // 화면 맨 위(안전 영역 아래)와 경험치 바 사이 최소 여백 (바 크기와 함께 비례)

    [Title("퇴직증명서함")]
    [SerializeField] GridLayoutGroup endingGrid;         // Content (Grid Layout Group)
    [SerializeField] RectTransform endingViewport;       // Viewport (이 폭에 맞춰 칸 크기를 정함)
    [SerializeField] float endingSidePad = 22f;          // 줄 양옆 여유 (카드 옆으로 튀어나온 태그 자리)
    [SerializeField] float endingCardRatio = 314f / 256f;   // 카드 세로 ÷ 가로

    [Title("상태 UI")]
    [SerializeField] RectTransform buffBar;              // Pivot (0.5, 1)
    [SerializeField] float buffGap = 16f;                // 경험치 바와 상태 UI 사이 간격 (바 크기와 함께 비례)

    [Title("층 배경")]
    [SerializeField] CanvasGroup bgGroup;
    [SerializeField] Image bgTop, bgMidL, bgMidR, bgBottom;
    [SerializeField] Vector2 bgTopLift = new Vector2(80f, 0f);    // 벽을 올리는 높이 (x = 짧은 화면, y = 긴 화면)

    RectTransform canvasRect;
    Vector2 lastSize;
    float topInset;   // 판 위쪽에 비워 둘 높이 (바 크기에 맞춰 자동 계산)
    float bottomInset;        // 판 아래쪽 여백 (ApplyScreen에서 확정)
    float cardK = 0.568f;     // 카드 블록 가로/세로 비율 (첫 배치 후 실제 값으로 갱신)
    bool startupLayout = true;   // 시작 때 한 번만 즉시 재배치
    Bounds xpBounds;          // 경험치 바가 눈에 보이는 전체 영역 (바 기준 좌표, 처음 한 번만 잼)
    bool xpBoundsReady;

    protected override void Awake()
    {
        base.Awake();
        canvasRect = (RectTransform)transform;
        bgGroup.alpha = 0f;
    }

    void OnEnable()
    {
        cardManager.BoardLaidOut += PlaceXPBar;
        EndingPanel.Shown += FitEndingGrid;
    }

    void OnDisable()
    {
        cardManager.BoardLaidOut -= PlaceXPBar;
        EndingPanel.Shown -= FitEndingGrid;
    }

    void LateUpdate()
    {
        // 화면 크기가 바뀌었을 때만 다시 계산
        Vector2 size = canvasRect.rect.size;
        if (size == lastSize || size.x <= 0f) return;
        lastSize = size;
        ApplyScreen(size);
    }

    void ApplyScreen(Vector2 size)
    {
        // 0 = 짧은 화면, 1 = 긴 화면
        float t = Mathf.InverseLerp(shortAspect, tallAspect, size.y / size.x);

        // 손 UI: 화면 폭에 비례 + 짧은 화면일수록 조금 작게
        float handScale = Mathf.Clamp(size.x / handReferenceWidth, handScaleClamp.x, handScaleClamp.y)
                        * Mathf.Lerp(handAspectMul.x, handAspectMul.y, t);

        float handH = 0f;
        foreach (HandUI h in hands)
        {
            h.SetScale(handScale);
            handH = Mathf.Max(handH, h.Height);
        }
        if (coinBag != null) coinBag.localScale = new Vector3(handScale, handScale, 1f);

        // 판 영역: 위 여백 + 아래는 손 높이와 경험치 바 공간만큼 비운다
        // (판 영역이 바뀌면 CardManager가 카드를 다시 배치하고 BoardLaidOut으로 알려 준다)
        // 상태 UI: 코인 가방 바로 위 가운데 (가방·손과 같은 배율). 판은 상태 UI 윗변까지 아래로 늘어난다
        float buffTop = 0f;   // 캔버스 아래에서부터 상태 UI 윗변까지의 높이
        if (coinBag != null && buffBar != null)
        {
            buffBar.localScale = new Vector3(handScale, handScale, 1f);
            float bagTop = coinBag.anchoredPosition.y + coinBag.rect.height * handScale;   // 가방 윗변
            buffTop = bagTop + (buffGap + buffBar.rect.height) * handScale;
            buffBar.anchoredPosition = new Vector2(coinBag.anchoredPosition.x, -size.y * 0.5f + buffTop);
        }
        bottomInset = Mathf.Max(handH, buffTop) + barSpace;
        board.offsetMin = new Vector2(board.offsetMin.x, bottomInset);
        topInset = CalcInset(size);
        board.offsetMax = new Vector2(board.offsetMax.x, -topInset);

        if (startupLayout && cardManager.HasLayout)
        {
            startupLayout = false;
            cardManager.ForceLayout();   // 튜토리얼처럼 입력이 잠겨 있어도 처음 크기를 바로 맞춤 (BoardLaidOut으로 바도 같이 배치됨)
        }
        else if (cardManager.HasLayout) PlaceXPBar(cardManager.BoardRect);
        FitEndingGrid();
        FitBackground();
    }

    public void ShowBackground(DungeonData d, float fade)
    {
        bgTop.sprite = d.bgTop;
        bgMidL.sprite = d.bgMidL;
        bgMidR.sprite = d.bgMidR;
        bgBottom.sprite = d.bgBottom;
        FitBackground();

        bgGroup.DOKill();
        if (fade > 0f) bgGroup.DOFade(1f, fade).SetLink(gameObject);
        else bgGroup.alpha = 1f;
    }

    public void HideBackground(float fade)
    {
        bgGroup.DOKill();
        bgGroup.DOFade(0f, fade).SetLink(gameObject);
    }

    void FitBackground()
    {
        Vector2 size = canvasRect.rect.size;
        float wide = size.x / 1080f;
        float prop = Mathf.Min(wide, size.y / 2400f);   // 1920 화면이면 0.8배
        Fit(bgTop, wide);
        Fit(bgMidL, prop);
        Fit(bgMidR, prop);
        Fit(bgBottom, prop);

        // 짧은 화면일수록 벽을 위로 올림
        float t = Mathf.InverseLerp(shortAspect, tallAspect, size.y / size.x);
        bgTop.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Lerp(bgTopLift.x, bgTopLift.y, t) * wide);
    }

    static void Fit(Image img, float scale)
    {
        img.enabled = img.sprite != null;
        if (img.sprite != null) img.rectTransform.sizeDelta = img.sprite.rect.size * scale;
    }

    // 플레이 중 인스펙터에서 배율을 바꾸면 바로 반영
    void OnValidate()
    {
        if (Application.isPlaying && canvasRect != null) FitBackground();
    }

    // 퇴직증명서함: Viewport 폭에 맞춰 칸 크기를 정한다 (열 수와 간격은 Grid Layout Group 값을 그대로 씀)
    // 칸 폭 = (Viewport 폭 - 양옆 여유 × 2 - 간격 × (열 수 - 1)) ÷ 열 수
    void FitEndingGrid()
    {
        if (endingGrid == null || endingViewport == null || !endingViewport.gameObject.activeInHierarchy) return;

        Canvas.ForceUpdateCanvases();   // 방금 켜졌어도 폭이 맞게 나오도록
        float w = endingViewport.rect.width;
        if (w <= 0f) return;

        int cols = Mathf.Max(1, endingGrid.constraintCount);
        float cell = Mathf.Floor((w - endingSidePad * 2f - endingGrid.spacing.x * (cols - 1)) / cols);
        if (cell <= 0f) return;

        endingGrid.cellSize = new Vector2(cell, Mathf.Round(cell * endingCardRatio));
    }

    // 경험치 바: 카드 블록 윗변 위에 붙는다 (이름표·탭·D-day 글자까지 포함한 '보이는 영역' 기준)
    // 상태 UI: 카드 블록 아랫변 아래 가운데에 붙는다. 둘 다 판 폭에 맞춰 크기 조절
    void PlaceXPBar(Rect r)
    {
        // 바의 보이는 전체 영역을 처음 한 번만 잰다 (바 기준 좌표)
        EnsureXpBounds();

        float s = r.width * xpWidthRatio / xpBounds.size.x;
        xpBar.localScale = new Vector3(s, s, 1f);

        // 카드 블록 윗변에서 xpGap 위에 보이는 영역의 아랫변이 오도록 (판 좌표)
        Vector2 center = board.rect.center;
        float visBottom = r.yMax + xpGap * s;
        Vector2 barLocal = center + new Vector2(r.center.x - xpBounds.center.x * s, visBottom - xpBounds.min.y * s);
        Vector3 pos = board.TransformPoint(barLocal);
        pos.z = xpBar.position.z;
        xpBar.position = pos;

        // 카드 블록 비율이 처음 확정될 때만 위쪽 여백을 다시 계산 (이후엔 값이 변하지 않아 반복되지 않음)
        float k = r.height > 0f ? r.width / r.height : cardK;
        if (Mathf.Abs(k - cardK) > 0.0005f)
        {
            cardK = k;
            float inset = CalcInset(canvasRect.rect.size);
            if (Mathf.Abs(inset - topInset) > 0.5f)
            {
                topInset = inset;
                board.offsetMax = new Vector2(board.offsetMax.x, -topInset);
            }
        }
    }

    void EnsureXpBounds()
    {
        if (xpBoundsReady) return;

        // 숨겨진 뱃지까지 포함해서 재야, 나중에 뱃지가 켜져도 위쪽 여백이 줄지 않는다
        Transform badge = xpBar.Find("NameTag/Badge");
        bool wasOn = badge != null && badge.gameObject.activeSelf;
        if (badge != null) badge.gameObject.SetActive(true);

        xpBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(xpBar);   // 바 자기 좌표 기준이라 크기와 무관

        if (badge != null) badge.gameObject.SetActive(wasOn);
        xpBoundsReady = true;
    }

    // 판 위쪽 여백 = 화면 맨 위 여백 + 바 전체 높이 + 간격 (바 크기는 카드 블록 폭에 비례)
    // 서로 맞물린 관계라서 반복하지 않고 식으로 한 번에 푼다
    float CalcInset(Vector2 size)
    {
        EnsureXpBounds();
        float safeTop = Mathf.Max(0f, (Screen.height - Screen.safeArea.yMax) * size.y / Screen.height);   // 노치 (픽셀 → 캔버스 단위)
        float c = (xpTopMargin + xpBounds.size.y + xpGap) * xpWidthRatio / xpBounds.size.x;
        float avail = size.y - bottomInset;
        float boardW = size.x + board.offsetMax.x - board.offsetMin.x;

        float inset = (safeTop + c * cardK * avail) / (1f + c * cardK);   // 세로가 먼저 한계일 때
        if (cardK * (avail - inset) >= boardW)                             // 가로가 먼저 한계일 때
            inset = safeTop + c * boardW;
        return Mathf.Max(boardTop, inset);
    }
}