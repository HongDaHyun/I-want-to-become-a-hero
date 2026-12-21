using DG.Tweening;
using Sirenix.OdinInspector;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 튜토리얼 (인트로 다음 첫 판)
//   1. 1층 로비(실루엣)에서 엘리베이터로 지금 직급 던전 층(인턴: 3F)에 도착하며, 정해진 배치로 판을 깐다
//   2. 인사 담당이 단계마다 안내 → 눌러야 할 카드만 밝고(화살표), 나머지는 흐리게 + 못 누름
//   3. (다음 단계) 경험치 바 등장 → 인사 담당 퇴장 → 일반 판
// CardManager가 Start에서 ShouldRun을 보고 Run을 부른다
public class TutorialManager : MonoBehaviour
{
    [Title("시작")]
    [SerializeField] int fromFloor = 1;          // 엘리베이터 출발 층 (인트로 컷 5의 1F)
    [SerializeField] float lobbyDelay = 0.8f;    // 로비를 보여 준 뒤 출발까지
    [SerializeField] bool alwaysRun;             // 테스트: 이미 했어도 튜토리얼

    [Title("처음 배치 (칸 번호: 0 1 2 / 3 4 5 / 6 7 8 / 9 10 11, 플레이어는 7)")]
    [SerializeField]
    TutorialSlot[] layout =
    {
        new TutorialSlot { index = 6, kind = TutorialCard.Guide },
        new TutorialSlot { index = 8, kind = TutorialCard.Equipment, name = "녹슨 검" },
        new TutorialSlot { index = 5, kind = TutorialCard.Monster,   name = "고블린", count = 1 },
        new TutorialSlot { index = 4, kind = TutorialCard.CountTrap, name = "곰 덫", count = 9 },
        new TutorialSlot { index = 3, kind = TutorialCard.Potion,    name = "회복 포션" },
    };

    [Title("단계 (target = 그때 눌러야 할 칸, -1 = 설명만)")]
    [SerializeField]
    TutorialStep[] steps =
    {
        new TutorialStep { target = -1, lines = "인턴님, 3층 사무실에/도착했어요!|지금부터 일하는 법을/알려드릴게요." },
        new TutorialStep { target = 8,  lines = "옆 칸을 누르면/그쪽으로 이동해요.|오른쪽의 녹슨 검을/주워 보세요." },
        new TutorialStep { target = 5,  lines = "무기를 들었으면/위쪽 고블린을 눌러/공격해 보세요!" },
        new TutorialStep { target = 5,  lines = "몬스터를 잡으면/코인이 나와요.|코인을 눌러/주워 보세요." },
        new TutorialStep { target = 4,  lines = "왼쪽은 곰 덫이에요./밟으면 다쳐요.|…일단 한번/밟아 볼까요?" },
        new TutorialStep { target = 3,  lines = "다쳤을 땐 포션으로/회복해요.|왼쪽 포션을/마셔 보세요." },
    };

    [Title("길게 누르기 안내 (steps의 이 번호 단계 앞에 끼워 넣음)")]
    [SerializeField] int infoStepAt = 4;   // 0부터 센 번호. 4 = 곰 덫 단계 바로 앞
    [SerializeField]
    TutorialStep infoStep = new TutorialStep
    {
        target = 4,   // 길게 눌러 볼 칸 (곰 덫)
        lines = "카드를 꾹 누르면/자세한 정보가 나와요.|곰 덫을/꾹 눌러 보세요!"
    };

    [Title("경험치 바 (튜토리얼 끝에 등장)")]
    [SerializeField, Required] CanvasGroup xpGroup;       // 경험치 바 묶음 (사원증·승진 확률·D-day 포함)
    [SerializeField] float xpShowTime = 0.4f;
    [SerializeField] float swapStagger = 0.06f;           // 마무리: 판이 무작위 카드로 바뀌는 간격 (인사 담당 자리부터)
    [SerializeField]
    TutorialStep xpStep = new TutorialStep
    {
        lines = "이건 경험치 바예요.|몬스터를 잡으면/경험치가 쌓이고,/가득 차면 진급 시험!|그럼 첫 출근,/화이팅이에요!"
    };

    [Title("화살표")]
    [SerializeField, Required] RectTransform arrow;       // 따라다니는 부모 (Pivot 아래 가운데)
    [SerializeField, Required] RectTransform arrowIcon;   // 위아래로 통통 (arrow의 자식)
    [SerializeField] float arrowBob = 16f;
    [SerializeField] float arrowBobTime = 0.4f;
    [SerializeField] float arrowGap = 8f;                 // 카드 윗변과 화살표 사이

    RectTransform arrowTarget;
    bool arrowBelow;      // true: 대상 아래에서 위를 가리킴 (화면 맨 위에 있는 경험치 바용)
    float arrowBelowY;    // 대상의 보이는 영역 아랫변 (대상 기준 좌표)
    bool started, ended;
    bool infoClosed;

    public bool ShouldRun => alwaysRun || (GameManager.HasInstance && !GameManager.Instance.IntroDone);

    void Awake()
    {
        arrow.gameObject.SetActive(false);
        arrowIcon.DOAnchorPosY(arrowBob, arrowBobTime).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(gameObject);
    }

    // 화살표: 가리키는 대상의 윗변 가운데를 따라감 (카드가 밀려 움직여도)
    void LateUpdate()
    {
        if (arrowTarget == null) return;
        Rect r = arrowTarget.rect;
        Vector3 local = arrowBelow ? new Vector3(r.center.x, arrowBelowY - arrowGap, 0f)   // 아랫변 아래
                                   : new Vector3(r.center.x, r.yMax + arrowGap, 0f);       // 윗변 위
        arrow.position = arrowTarget.TransformPoint(local);
    }

    void ShowArrow(RectTransform target, bool below = false)
    {
        arrowTarget = target;
        arrowBelow = below;
        if (below)   // 이름표·탭까지 포함한 보이는 영역의 아랫변
            arrowBelowY = RectTransformUtility.CalculateRelativeRectTransformBounds(target).min.y;
        arrow.localScale = new Vector3(1f, below ? -1f : 1f, 1f);   // 아래에서 가리킬 때는 위아래 뒤집기
        arrow.gameObject.SetActive(true);
        LateUpdate();
    }

    void HideArrow()
    {
        arrowTarget = null;
        arrow.gameObject.SetActive(false);
    }

    public IEnumerator Run(CardManager board)
    {
        xpGroup.alpha = 0f;   // 경험치 바는 마지막에 등장 (첫 yield 전이라 화면에 한 번도 안 보임)
        board.SetCountDays(false);   // 튜토리얼 동안은 D-day가 늘지 않음
        yield return new WaitUntil(() => board.HasLayout);   // 판 크기가 정해진 뒤 (엘리베이터가 칸 위치를 씀)

        // 1. 로비 → 엘리베이터 도착: 도착 층은 정해진 배치, 그 뒤로 새로 생기는 카드는 얌전한 채움 카드
        board.ShowLobby();
        yield return new WaitForSeconds(lobbyDelay);

        board.SetSpawnOverride(i => SpawnSlot(board, i));
        board.SetClickFilter(c => false);                     // 안내 전에는 아무것도 못 누름
        yield return board.ArriveByElevator(fromFloor);
        board.SetSpawnOverride(board.SpawnFiller);

        // 2. 단계별 안내
        Card guide = null;
        foreach (Card c in board.Cards)
            if (c is Card_Examiner) guide = c;

        board.InteractStarted += OnStarted;
        board.InteractEnded += OnEnded;

        for (int si = 0; si < steps.Length; si++)
        {
            if (si == infoStepAt) yield return InfoStep(board, guide);   // 길게 누르기 안내
            TutorialStep step = steps[si];

            Card target = step.target >= 0 ? board.Cards[step.target] : null;
            Dim(board, guide, target);

            if (target == null)   // 설명만: 탭해서 넘김
            {
                yield return board.Say(guide, step.Lines);
                continue;
            }

            // 안내 대사 (마지막 줄은 띄워 둔 채) → 화살표 → 그 카드만 누를 수 있음
            yield return board.Say(guide, step.Lines, true);
            board.SetClickFilter(c => c == target);
            ShowArrow((RectTransform)target.transform);

            started = ended = false;
            yield return new WaitUntil(() => started);        // 눌렀다
            board.SetClickFilter(c => false);
            HideArrow();
            StartCoroutine(board.CloseSay());
            yield return new WaitUntil(() => ended);          // 한 턴이 다 끝났다
        }

        board.InteractStarted -= OnStarted;
        board.InteractEnded -= OnEnded;

        // 3. 경험치 바 등장 → 화살표로 가리키며 설명
        Dim(board, guide, null);                               // 마지막 단계에서 새로 생긴 카드도 흐리게
        RectTransform xpRect = (RectTransform)xpGroup.transform;
        Vector3 xpScale = xpRect.localScale;                   // 원래 크기 (1이 아닐 수 있음)
        xpRect.localScale = xpScale * 0.8f;
        DOTween.Sequence().SetLink(gameObject)
               .Join(xpGroup.DOFade(1f, xpShowTime))
               .Join(xpRect.DOScale(xpScale, xpShowTime).SetEase(Ease.OutBack));
        yield return new WaitForSeconds(xpShowTime);

        ShowArrow(xpRect, true);
        yield return board.Say(guide, xpStep.Lines);
        HideArrow();

        // 4. 마무리: 카드 원래대로 → 인사 담당 퇴장 → 일반 판
        board.SetSpawnOverride(null);                          // 이제부터 새 카드는 무작위
        foreach (Card c in board.Cards)
            if (c != null) c.SetDim(false);

        // 인사 담당 자리부터 물결처럼: 인사 담당 퇴장 + 튜토리얼 채움 카드들 → 무작위 카드
        List<Card> swap = new List<Card>();
        foreach (Card c in board.Cards)
            if (c != null && c.Type != CardType.Player) swap.Add(c);
        int origin = guide != null ? guide.Index : 0;
        yield return board.SwapCards(swap, origin, swapStagger);

        board.SetClickFilter(null);                            // 모든 카드 누르기 가능
        board.SetCountDays(true);    // 이제부터 근무 일수 셈 (D-0부터)
        if (GameManager.HasInstance) GameManager.Instance.MarkIntroDone();
    }

    // 길게 누르면 자세한 정보가 나온다고 알려 주는 단계: 정해진 카드를 길게 눌러 설명을 보고 닫을 때까지 기다림
    IEnumerator InfoStep(CardManager board, Card guide)
    {
        Card target = board.Cards[infoStep.target];
        if (target == null) yield break;

        Dim(board, guide, target);
        yield return board.Say(guide, infoStep.Lines, true);   // 안내 후 말풍선을 열어 둠
        board.SetInfoFilter(c => c == target);                 // 이 카드만 길게 눌러 볼 수 있음
        ShowArrow((RectTransform)target.transform);

        infoClosed = false;
        board.InfoShown += OnInfoShown;
        board.InfoClosed += OnInfoClosed;
        yield return new WaitUntil(() => infoClosed);          // 길게 눌러 설명을 보고 닫을 때까지

        board.InfoShown -= OnInfoShown;
        board.InfoClosed -= OnInfoClosed;
        board.SetInfoFilter(null);
        HideArrow();
    }

    void OnInfoShown(Card c) => HideArrow();   // 설명이 열리면 화살표는 숨김
    void OnInfoClosed(Card c) => infoClosed = true;

    void OnStarted(Card c) => started = true;
    void OnEnded() => ended = true;

    // 눌러야 할 카드, 인사 담당, 플레이어만 밝게
    static void Dim(CardManager board, Card guide, Card target)
    {
        foreach (Card c in board.Cards)
            if (c != null) c.SetDim(!(c == target || c == guide || c.Type == CardType.Player));
    }

    Card SpawnSlot(CardManager board, int idx)
    {
        foreach (TutorialSlot s in layout)
            if (s.index == idx) return board.SpawnTutorialCard(idx, s);
        return board.SpawnFiller(idx);
    }
}