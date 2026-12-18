using Sirenix.OdinInspector;
using UnityEngine;

// 화면 크기·비율에 맞춘 배치를 한곳에서 관리한다
// - 손 UI 크기 (화면 폭 + 화면 비율)
// - 판 영역(Board) 위아래 여백
// - 경험치 바 (판 아래에 붙고 판 폭에 맞춰 크기 조절)
// 카드 한 장 한 장의 배치는 CardManager가 판 영역 크기에 맞춰 한다
// 사용: 최상위 Canvas에 붙인다
public class LayoutManager : MonoBehaviour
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
    [SerializeField] float xpDesignWidth = 860f;         // 배치한 XPBar의 Width (이 폭일 때 크기 1배)
    [SerializeField] float xpWidthRatio = 1f;            // 판 폭 대비 바 폭
    [SerializeField] float xpGap = 40f;                  // 판과 바 사이 간격 (바 크기와 함께 비례)
    [SerializeField] float xpOffsetX = 50f;              // 이름표가 왼쪽으로 튀어나온 만큼 바를 오른쪽으로 보정 (바 크기와 함께 비례)

    [Title("상태 UI")]
    [SerializeField] RectTransform buffBar;              // Pivot (0.5, 1)
    [SerializeField] float buffGap = 16f;                // 경험치 바와 상태 UI 사이 간격 (바 크기와 함께 비례)

    RectTransform canvasRect;
    Vector2 lastSize;

    void Awake()
    {
        canvasRect = (RectTransform)transform;
    }

    void OnEnable()
    {
        cardManager.BoardLaidOut += PlaceXPBar;
    }

    void OnDisable()
    {
        cardManager.BoardLaidOut -= PlaceXPBar;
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
        board.offsetMax = new Vector2(board.offsetMax.x, -boardTop);
        board.offsetMin = new Vector2(board.offsetMin.x, handH + barSpace);

        if (cardManager.HasLayout) PlaceXPBar(cardManager.BoardRect);
    }

    // 경험치 바: 실제 카드 판 아래에 붙고, 판 폭에 맞춰 바 전체 크기를 비례 조정
    void PlaceXPBar(Rect r)
    {
        float s = r.width * xpWidthRatio / xpDesignWidth;
        xpBar.localScale = new Vector3(s, s, 1f);

        // 판 아래쪽 가운데에서 간격만큼 내려간 지점 (board 좌표 → 월드 좌표)
        Vector2 local = board.rect.center + new Vector2(r.center.x, r.yMin - xpGap * s);
        xpBar.position = board.TransformPoint(local + new Vector2(xpOffsetX * s, 0f));

        // 상태 UI: 경험치 바 바로 아래 가운데, 바와 같은 비율로 크기 조절
        if (buffBar != null)
        {
            buffBar.localScale = new Vector3(s, s, 1f);
            Vector2 under = local + new Vector2(0f, -(xpBar.rect.height + buffGap) * s);
            buffBar.position = board.TransformPoint(under);
        }
    }
}