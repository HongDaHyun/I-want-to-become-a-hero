using DG.Tweening;
using Redcode.Pools;
using Sirenix.OdinInspector;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class CardManager : Singleton<CardManager>
{
    [Title("UI")]
    [SerializeField] HandUI weaponHandUI;   // 왼손 (무기)
    [SerializeField] HandUI shieldHandUI;   // 오른손 (방패)
    [SerializeField] XPBar xpBar;
    [SerializeField] BuffUI buffUI;
    [SerializeField] CoinBagUI coinBag;
    [SerializeField] int interestInterval = 30;   // 재테크 퍽: 근무 이자를 며칠마다 받는지

    [Title("레이아웃")]
    [SerializeField, Required] RectTransform boardArea;
    [SerializeField] int width = 3;
    [SerializeField] int height = 3;
    [SerializeField] Vector2 cardRefSize = new Vector2(768f, 1024f);
    [SerializeField] Vector2 space = new Vector2(20f, 20f);
    float cardAspect => cardRefSize.x / cardRefSize.y;

    [Title("카드 연출")]
    [SerializeField] float moveDuration = 0.2f;
    [SerializeField] float vanishDuration = 0.18f;
    [SerializeField] float spawnDelay = 0.3f;

    [Title("화살")]
    [SerializeField] float arrowDuration = 0.15f;   // 화살이 옆 칸까지 날아가는 시간
    [SerializeField] float arrowSize = 0.45f;       // 화살 크기 (카드 폭 대비)
    [SerializeField] float muzzleRatio = 0.25f;     // 카드 중심에서 발사구까지 거리 (카드 크기 대비)

    [Title("시간 제한")]
    [SerializeField, Min(5f)] float idleLimit = 20f;   // 이 시간(초) 동안 아무것도 안 하면 '멍 때리다 해고' 엔딩
    float idleTimer;
    bool idleEnded;
    public bool IdleHold { get; set; }   // true인 동안은 방치 시간을 세지 않음 (퇴직증명서를 보는 중 등)

    [Title("NPC / 보스")]
    [SerializeField] SpeechBubble speechBubble;
    [SerializeField] TensionAudio tension;   // 인사담당 시험 결과 대화의 긴장감 소리 (비워 두면 소리 없이 진행)
    public TensionAudio Tension => tension;
    [SerializeField] ChoiceBubble choiceBubble;
    [SerializeField] PromotionCutscene promotionCutscene;
    [SerializeField] GameOverCutscene gameOverCutscene;
    [SerializeField] DemoEndPanel demoEndPanel;   // 데모 종료 패널 (파쇄기 처치 시)
    [SerializeField, ReadOnly] int exp;   // 지금 경험치 (Inspector에서 확인용)
    public int Exp => exp;                // 밖에서는 읽기만 (XPBar 표시용)
    bool examRunning;   // 진급 시험 진행 중 (인사 담당이 또 나오지 않게)
    int examCount, examPassCount;   // 이번 판 시험 본 횟수 / 합격 횟수 (판 기록용)

    [Title("진급 시험 숨은 보정 (화면에는 PromotionChance만 보임)")]
    [SerializeField] float prdSpread = 0.25f;   // 처음 가는 직급: 첫 시도 ~ 마지막 시도 확률 차이 = 기본 확률(b) × 이 값 (평균은 보이는 확률)
    [SerializeField] float pityRatio = 0.5f;    // 가 본 적 있는 직급: 마지막 기회에 보이는 확률(p) × 이 값만큼 더 오름 (기회 수로 나눠 오름)
    [SerializeField] float chanceCap = 0.9f;    // 실제 확률 상한선

    // 승진 확률 = 기본 + 추가(NPC 등) + 엔딩 수집 + 퍽
    public float PromotionChance =>
        Mathf.Clamp01(cardDB.PlayerOf(GameManager.Instance.rank).PromoteChance   // 직급별 기본 (Player.txt)
                      + GameManager.Instance.promotionBonus + EndingManager.Bonus + PerkManager.Branch(PerkBranch.Charm));

    // 다음 직급에 처음 도전하는지 (최고 직급이 지금 직급보다 높지 않음)
    bool FirstTimeExam => GameManager.Instance.BestRank <= GameManager.Instance.rank;

    // 실제 판정에 쓰는 확률 (화면에는 보이지 않음). k = 이번이 몇 번째 시도인지 (0부터), n = 시험 기회 수
    //   처음 가는 직급: 앞은 조금 낮고 뒤는 조금 높게, 기회 전체의 평균 = 보이는 확률 (PRD)
    //   가 본 적 있는 직급: 보이는 확률에서 시작해 마지막 기회에 p × (1 + pityRatio)까지 오름 (실패 보정)
    float HiddenExamChance
    {
        get
        {
            float p = PromotionChance;                                     // 화면에 보이는 확률
            PlayerData data = cardDB.PlayerOf(GameManager.Instance.rank);
            float b = data.PromoteChance;                                  // Player.csv 기본 확률
            int n = Mathf.Max(1, data.examTries);                          // 시험 기회 수
            int k = Mathf.Clamp(GameManager.Instance.examFails, 0, n - 1); // 이번 시도 순서 (0 = 첫 시도)
            float t = n > 1 ? (float)k / (n - 1) : 0f;                     // 첫 시도 0 → 마지막 시도 1

            float chance = FirstTimeExam
                ? p + b * prdSpread * (t - 0.5f)   // 평균이 p가 되도록 가운데를 p로
                : p + p * pityRatio * t;           // p에서 시작해 마지막 기회에 p × 1.5 (오르는 양은 기회 수로 나눔)

            return Mathf.Clamp(chance, 0f, Mathf.Max(chanceCap, p));   // 보정은 90%까지만, 원래 보이는 확률은 깎지 않음
        }
    }
    public float ExamChanceDebug => HiddenExamChance;   // 디버그 로그 전용
    // 엔딩 수집 보너스: 모은 즉시 반영 (사원증 뱃지에 표시)
    public float EndingBonus => EndingManager.Bonus;

    [Title("엘리베이터 (진급)")]
    [SerializeField] bool useElevator = true;                      // 끄면 예전처럼 연기 펑
    [SerializeField] ElevatorShaft shaft;                          // 지나가는 빈 층
    [SerializeField] RectMask2D boardMask;                         // boardArea의 RectMask2D (평소엔 꺼 둠)
    [SerializeField, Min(0)] int fadeEdge = 90;                    // 엘리베이터 중 판 위·아래 가장자리가 흐려지는 폭(px)
    [SerializeField, Range(0.3f, 1f)] float floorMoveRatio = 0.8f; // 층 간격 중 판이 움직이는 비율 (나머지는 멈춤)
    [SerializeField] Camera bgCamera;                              // 바탕색을 정하는 카메라 (Main Camera)
    [SerializeField] FogOfWar fog;                                 // 보스가 뿌리는 안개 (Canvas의 Fog)
    public FogOfWar Fog => fog;
    Color bgFrom;                                                  // 내려가기 시작할 때의 바탕색
    Color bgTo;                                                    // 도착할 던전의 바탕색 (Dungeons.csv)
    readonly List<Card> leaving = new List<Card>();                // 떠나는 지금 층 카드
    float floorH;                                                  // 한 층 높이 (판 높이 + 간격)
    ElevatorRide ride;                                             // 플레이어 카드의 엘리베이터
    // 합격 후 "엘리베이터 탈 차례" (감독관이 축하 대사를 마친 뒤 RidePendingElevator로 출발)
    bool ridePending;
    [SerializeField] float revealDuration = 0.35f;                 // 문이 열릴 때 새 층 카드가 실루엣 → 원래 색으로 돌아오는 시간
    readonly List<Graphic> silGraphics = new List<Graphic>();      // 실루엣으로 칠한 그림들
    readonly List<Color> silColors = new List<Color>();            // 그 그림들의 원래 색
    PlayerData pendingNext;
    int pendingFrom, pendingTo;
    Color pendingBg;
    public bool RidePending => ridePending;

    // 재시험: 직급별 기회(Player.txt의 examTries)를 다 쓰면 인사담당 대사 뒤 해고(PlayFired)
    bool firedPending;
    public bool FiredPending => firedPending;
    public int ExamTriesLeft => Mathf.Max(0, cardDB.PlayerOf(GameManager.Instance.rank).examTries - GameManager.Instance.examFails);

    [Title("코인")]
    [SerializeField] int monsterCoinMul = 5;                               // 몬스터 코인 = 최대 체력 × 이 값
    [SerializeField, Range(0f, 1f)] float chestCoinChance = 0.5f;          // 상자에서 코인이 나올 확률
    [SerializeField] Vector2Int chestCoinRange = new Vector2Int(20, 60);   // 상자 코인 양 (둘 다 포함)
    readonly HashSet<Card_Coin> upgradeSet = new HashSet<Card_Coin>();

    [Title("카드 생성")]
    [SerializeField] CardSpawnTable spawnTable;

    [Title("트랩 종류 비율")]
    [SerializeField, Min(0)] int countTrapWeight = 1;
    [SerializeField, Min(0)] int rotateTrapWeight = 1;
    [SerializeField, Min(0)] int timerTrapWeight = 1;

    [Title("아이템 종류 비율")]
    [SerializeField, Min(0)] int potionWeight = 1;
    [SerializeField, Min(0)] int repairWeight = 1;
    [SerializeField, Min(0)] int enhanceWeight = 1;

    [Title("카드 DB")]
    [SerializeField, Required] CardDatabase cardDB;
    // 처음 만났을 때 설명한 카드 목록 (ES3에 저장 → 게임을 껐다 켜도 한 번만 설명)
    const string SeenInfoKey = "cardinfo.seen";
    static HashSet<string> seenInfo;
    static HashSet<string> SeenInfo => seenInfo ??= new HashSet<string>(GameManager.LoadValue(SeenInfoKey, new List<string>()));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearSeenInfoCache() => seenInfo = null;   // 에디터에서 Play를 다시 눌렀을 때 저장된 값을 새로 읽음

    // 테스트용: 카드 설명을 처음부터 다시 보기
    public static void ResetSeenInfo()
    {
        seenInfo = new HashSet<string>();
        GameManager.SaveValue(SeenInfoKey, new List<string>());
    }

    [Title("튜토리얼")]
    [SerializeField] TutorialManager tutorial;   // 첫 판 튜토리얼 (없으면 튜토리얼 없음)
    System.Func<int, Card> spawnOverride;   // 튜토리얼: 새 카드를 정해진 것으로
    readonly Dictionary<Graphic, Color> darkened = new Dictionary<Graphic, Color>();   // 진급 엘리베이터 출발 때 어둡게 한 그림의 원래 색 (풀에 돌아가기 전 복구)
    System.Func<Card, bool> clickFilter;          // 튜토리얼: 이 조건을 통과한 카드만 누를 수 있음
    System.Func<Card, bool> infoFilter;           // 튜토리얼: 이 조건을 통과한 카드만 길게 눌러 설명을 볼 수 있음 (null이면 평소 규칙)
    public event System.Action<Card> InfoShown;   // 설명 말풍선이 열릴 때
    public event System.Action<Card> InfoClosed;  // 설명 말풍선이 닫힐 때

    public event System.Action<Card> InteractStarted;   // 카드를 눌러 상호작용이 시작될 때
    public event System.Action InteractEnded;           // 그 한 턴이 다 끝났을 때

    [Title("카드 위치 확인용 변수")]
    // 필드 카드 덱
    [SerializeField] Card[] cards;
    Vector2[] slotPos;
    Vector2 cardSize;
    // 플레이어 카드
    Card_Player player;
    int playerIdx;
    // 해상도 및 입력 제한 관련 작업용 버퍼
    BoardAreaNotifier areaNotifier;
    bool inputLocked;
    bool pendingLayout;
    // 카드 판이 실제로 차지하는 영역 (boardArea 기준 좌표). 경험치 바 등 판을 따라가는 UI가 사용
    public RectTransform BoardArea => boardArea;
    public Rect BoardRect { get; private set; }
    public bool HasLayout { get; private set; }
    public Vector2 CellPitch => cardSize + space;          // 한 칸 간격 (카드 + 사이 간격). 안개 크기 맞추기용
    public Vector2 PlayerSlot => slotPos[playerIdx];       // 플레이어 칸 위치 (Board 기준). 안개 구멍 위치용
    public DungeonData Dungeon => cardDB.DungeonOf(GameManager.Instance.rank);   // 지금 던전 (안개 색 등)
    // 안개 속에서도 보이는 칸인지 (플레이어 칸 + 상하좌우)
    public bool InSight(int idx)
    {
        int px = playerIdx % width, py = playerIdx / width;
        int x = idx % width, y = idx / width;
        return Mathf.Abs(x - px) + Mathf.Abs(y - py) <= 1;
    }
    // 두 칸 사이 거리 (가로 칸 수 + 세로 칸 수). 1이면 상하좌우로 붙어 있음
    public int Distance(int a, int b) => Mathf.Abs(a % width - b % width) + Mathf.Abs(a / width - b / width);
    public event System.Action<Rect> BoardLaidOut;

    bool built;
    readonly List<int> line = new List<int>();
    readonly int[] typeCounts = new int[System.Enum.GetValues(typeof(CardType)).Length];   // 종류별 장수 계산용 (재사용)

    private void Start()
    {
        if (EndingManager.HasInstance) EndingManager.Instance.Changed += OnEndingsChanged;   // 새 엔딩 → 탭·뱃지 바로 갱신

        bool runTutorial = tutorial != null && tutorial.ShouldRun;
        BuildBoard(runTutorial);
        if (runTutorial) inputLocked = true;   // 엘리베이터가 출발하기 전에 눌리지 않게

        if (!runTutorial)
        {
            ApplyJobOffer();      // 구직 신문에서 고른 공고의 복지 (장비, 포션, 지원금)
            ApplyPerkPotions();   // 퍽: 시작 포션
        }
        if (bgCamera != null) bgCamera.backgroundColor = cardDB.DungeonOf(GameManager.Instance.rank).BgColor;   // 지금 직급의 던전 색
        if (!runTutorial) LayoutManager.Instance.ShowBackground(Dungeon, 0f);   // 튜토리얼은 엘리베이터 도착 후에 나타남

        PlayDungeonBgm();   // 판이 열리면 던전 곡
        if (runTutorial) StartCoroutine(tutorial.Run(this));
    }

    void OnEndingsChanged() => PromotionChanged?.Invoke();


    // ─────────── BGM ───────────

    // 지금 던전의 곡 (Dungeons.csv의 bgm). 비어 있으면 곡을 바꾸지 않는다 (앞에 나오던 곡이 이어짐)
    void PlayDungeonBgm()
    {
        AudioClip clip = Dungeon.bgm;
        if (clip != null) AudioManager.Ensure().PlayBgm(clip);
    }

    void PlayBossBgm(BossData boss)
    {
        // Bosses.csv에 bgm을 적으면 그 곡이 우선, 비어 있으면 던전 곡 이름 + "-Boss"
        AudioClip clip = boss.bgm != null ? boss.bgm : Dungeon.bossBgm;
        if (clip != null) AudioManager.Ensure().PlayBgm(clip);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();   // 싱글톤의 Instance 정리

        if (EndingManager.HasInstance) EndingManager.Instance.Changed -= OnEndingsChanged;

        if (areaNotifier != null) areaNotifier.SizeChanged -= OnBoardAreaChanged;

        if (cards == null) return;
        foreach (Card card in cards)
            if (card != null) card.Clicked -= OnCardClicked;
    }

    void BuildBoard(bool lobby = false)
    {
        int count = width * height;
        slotPos = new Vector2[count];
        cards = new Card[count];

        if (!boardArea.TryGetComponent(out areaNotifier))
            areaNotifier = boardArea.gameObject.AddComponent<BoardAreaNotifier>();
        areaNotifier.SizeChanged += OnBoardAreaChanged;

        // 플레이어는 가운데 칸에서 시작
        playerIdx = (height / 2) * width + width / 2;

        // 플레이어를 먼저 만든다 (다른 카드가 플레이어 정보를 쓸 수 있게: 예) 포션 수치)
        cards[playerIdx] = SpawnPlayer(playerIdx);
        player = (Card_Player)cards[playerIdx];

        for (int i = 0; i < count; i++)
            if (i != playerIdx) cards[i] = lobby ? null : SpawnRandom(i);   // 로비: 빈 칸 (실루엣은 ElevatorShaft가)

        player = (Card_Player)cards[playerIdx];
        if (weaponHandUI != null) weaponHandUI.Bind(player);
        if (shieldHandUI != null) shieldHandUI.Bind(player);
        if (buffUI != null) buffUI.Bind(player);

        built = true;
        Layout();
    }

    // ───────── 카드 생성 ─────────

    // 필드 구성 비율을 보정해서 다음 카드 종류를 정하고 idx번 칸에 생성한다
    // exclude: 이번엔 뽑지 않을 종류 (상자 자리에 상자가 또 나오지 않게)
    Card SpawnRandom(int idx, CardType? exclude = null)
    {
        if (spawnOverride != null) return spawnOverride(idx);   // 튜토리얼

        // 경험치 바가 가득 차면 다음 빈 칸은 무조건 인사 담당 (진급 시험)
        if (built && !examRunning && ExamReady)
        {
            examRunning = true;
            return SpawnExaminer(idx, Card_Examiner.Phase.Intro);
        }

        CardType type = spawnTable != null ? PickType(idx) : CardType.Monster;
        for (int i = 0; i < 10 && !CanSpawn(type, exclude); i++)   // 제외 종류이거나 해금된 NPC가 없으면 다시 뽑기
            type = PickType(idx);
        if (!CanSpawn(type, exclude)) type = CardType.Monster;

        switch (type)
        {
            case CardType.Monster:
                return SpawnMonster(idx);

            case CardType.Equipment:
                return SpawnEquipment(idx) ?? SpawnMonster(idx);

            case CardType.Chest:
                return SpawnChest(idx);

            case CardType.Item:
                return SpawnItem(idx);

            case CardType.Trap: 
                return SpawnTrap(idx);

            case CardType.Npc:
                return SpawnNpc(idx);

            default:
                Debug.LogError($"{type} 카드는 아직 생성 방법이 없습니다. 스폰 테이블에서 목표 장수를 0으로 두세요.");
                return SpawnMonster(idx);
        }
    }

    // 현재 필드의 종류별 장수를 세어 스폰 테이블에서 종류를 뽑는다
    CardType PickType(int emptyIdx)
    {
        System.Array.Clear(typeCounts, 0, typeCounts.Length);
        for (int i = 0; i < cards.Length; i++)
        {
            // 새 카드가 들어갈 칸은 제외 (아직 비어 있거나, 이동한 카드의 참조가 남아 있어 중복으로 세어질 수 있음)
            if (i == emptyIdx || cards[i] == null) continue;
            typeCounts[(int)cards[i].Type]++;
        }
        return spawnTable.Pick(typeCounts);
    }

    // 구직 공고 복지: 장비는 바로 장착, 포션은 플레이어 주변 칸에, 지원금은 시작 코인
    //   (직급은 구직 신문이 GameManager.rank에 넣어 두어 SpawnPlayer가 그대로 씀, 연봉은 GameManager.AddCoin이 곱함)
    void ApplyJobOffer()
    {
        GameManager gm = GameManager.Instance;
        if (!gm.hasOffer) return;
        JobOffer o = gm.offer;

        switch (o.welfare)
        {
            case WelfareType.장비:
                if (!cardDB.equipments.TryPickRandom(e => e.name == o.welfareItem, out EquipmentData eq)) break;
                if (eq.type == EquipmentType.Weapon) player.EquipWeapon(eq, eq.Durability, eq.Dmg);
                else player.EquipShield(eq, eq.Def);
                break;

            case WelfareType.포션:
                if (cardDB.potions.TryPickRandom(p => p.name == o.welfareItem, out PotionData pd))
                    PlacePotions(pd, o.welfareCount);
                break;

            case WelfareType.지원금:
                gm.GiveCoin(o.welfareCount);
                break;
        }
    }

    // 퍽: 시작 포션 (key = 포션 이름, value = 개수)
    void ApplyPerkPotions()
    {
        if (!PerkManager.HasInstance) return;
        foreach (PerkData perk in PerkManager.Instance.OwnedWith(PerkStat.StartPotion))
        {
            if (!cardDB.potions.TryPickRandom(p => p.name == perk.key, out PotionData pd))
            {
                Debug.LogWarning($"[CardManager] 시작 포션 '{perk.key}'이(가) Potions.csv에 없습니다. ({perk.id})");
                continue;
            }
            PlacePotions(pd, Mathf.RoundToInt(perk.value));
        }
    }

    // 플레이어와 가까운 칸부터 count개를 포션 카드로 바꾼다 (이미 포션인 칸은 건너뜀)
    void PlacePotions(PotionData pd, int count)
    {
        int placed = 0;
        for (int dist = 1; dist <= width + height && placed < count; dist++)
            for (int i = 0; i < cards.Length && placed < count; i++)
            {
                if (i == playerIdx || Distance(i, playerIdx) != dist || cards[i] is Card_Potion) continue;
                Card old = cards[i];
                old.Clicked -= OnCardClicked;
                PoolManager.Instance.TakeToPool<Card>(old.name, old);

                Card_Potion potion = Spawn<Card_Potion>("Potion", i);
                potion.Setup(i, player.MaxHp, pd);
                cards[i] = potion;
                placed++;
            }
    }

    // 플레이어: 지금 직급(GameManager.rank)에 해당하는 Player.txt 줄로 생성
    Card_Player SpawnPlayer(int idx)
    {
        PlayerData data;
        if (cardDB.players.Count > 0)
        {
            data = cardDB.PlayerOf(GameManager.Instance.rank);
        }
        else
        {
            Debug.LogError("[CardManager] 플레이어 데이터가 비어 있습니다.");
            data = new PlayerData { job = Rank.인턴, hp = 10 };
        }

        Card_Player card = Spawn<Card_Player>("Player", idx);
        card.Setup(idx, data);
        if (xpBar != null) xpBar.SetRank(data, false);   // 사원증 (연출 없이)
        return card;
    }

    Card_Monster SpawnMonster(int idx, bool noTrait = false)
    {
        Rank rank = GameManager.Instance.rank;

        // 지금 직급이 minRank ~ maxRank 사이인 몬스터만 후보
        if (!cardDB.monsters.TryPickRandom(m => rank >= m.minRank && rank <= m.maxRank && m.trait != MonsterTrait.Mini, out MonsterData data))
        {
            Debug.LogWarning($"[CardManager] 직급 {rank}에 맞는 몬스터가 없습니다. 제한 없이 뽑습니다.");

            if (!cardDB.monsters.TryPickRandom(out data))
            {
                Debug.LogError("[CardManager] 몬스터 데이터가 비어 있습니다.");
                data = new MonsterData { name = "???", hp = 1 };
            }
        }

        Card_Monster card = Spawn<Card_Monster>("Monster", idx);
        card.Setup(idx, data, 0, noTrait);
        return card;
    }

    readonly List<EquipmentData> equipPool = new List<EquipmentData>();

    // 퍽: 확률에 걸리면 같은 종류의 상위 장비(나올 수 있는 것 중 뒤쪽 절반)로 바꿈
    //   Equipments.csv는 약한 것 → 강한 것 순서
    EquipmentData TryUpgradeEquipment(EquipmentData data)
    {
        PerkStat stat = data.type == EquipmentType.Weapon ? PerkStat.RareWeapon : PerkStat.RareShield;
        if (Random.value >= PerkManager.Stat(stat)) return data;

        equipPool.Clear();
        foreach (EquipmentData e in cardDB.equipments.rows)
            if (e.type == data.type && PerkManager.EquipmentAvailable(e.ID)) equipPool.Add(e);

        if (equipPool.Count == 0) return data;
        return equipPool[Random.Range(equipPool.Count / 2, equipPool.Count)];
    }

    Card SpawnEquipment(int idx)
    {
        if (!cardDB.equipments.TryPickRandom(e => PerkManager.EquipmentAvailable(e.ID), out EquipmentData data))
        {
            Debug.LogWarning("[CardManager] 해금된 장비가 없어서 몬스터를 생성합니다.");
            return null;
        }

        data = TryUpgradeEquipment(data);
        switch (data.type)
        {
            case EquipmentType.Weapon:
                Card_Weapon weapon = Spawn<Card_Weapon>("Weapon", idx);
                weapon.Setup(idx, data);
                return weapon;

            case EquipmentType.Shield:
                Card_Shield shield = Spawn<Card_Shield>("Shield", idx);
                shield.Setup(idx, data);
                return shield;

            default:
                Debug.LogError($"[CardManager] {data.type} 장비 카드는 아직 생성 방법이 없습니다.");
                return null;
        }
    }

    Card_Chest SpawnChest(int idx)
    {
        Card_Chest card = Spawn<Card_Chest>("Chest", idx);
        card.Setup(idx);
        return card;
    }

    // a : b : c 비율로 0, 1, 2 중 하나 (모두 0이면 0)
    static int PickWeighted(int a, int b, int c)
    {
        int total = a + b + c;
        if (total <= 0) return 0;
        int r = Random.Range(0, total);
        return r < a ? 0 : r < a + b ? 1 : 2;
    }

    // 아이템: 종류별 카드 중 하나를 생성 (지금은 포션만)
    // 모루, 고철, 폭탄을 만들면 여기서 무작위로 고르게 늘리면 된다
    // 아이템: 종류는 인스펙터 비율로, 그 종류 안에서는 CSV의 줄 중 무작위
    Card SpawnItem(int idx)
    {
        switch (PickWeighted(potionWeight, repairWeight, enhanceWeight))
        {
            case 0:
                if (!cardDB.potions.TryPickRandom(out PotionData potionData)) break;
                Card_Potion potion = Spawn<Card_Potion>("Potion", idx);
                potion.Setup(idx, player.MaxHp, potionData);   // 수치는 최대 체력 기준
                return potion;

            case 1:
                if (!cardDB.repairs.TryPickRandom(out RepairData repairData)) break;
                Card_Repair repair = Spawn<Card_Repair>("Repair", idx);
                repair.Setup(idx, repairData);
                return repair;

            default:
                if (!cardDB.enhances.TryPickRandom(out EnhanceData enhanceData)) break;
                Card_Enhance enhance = Spawn<Card_Enhance>("Enhance", idx);
                enhance.Setup(idx, enhanceData);
                return enhance;
        }

        Debug.LogWarning("[CardManager] 아이템 CSV가 비어 있어 몬스터를 생성합니다.");
        return SpawnMonster(idx);
    }

    // 트랩: 종류는 인스펙터 비율로, 그 종류 안에서는 CSV의 줄 중 무작위 (질문 카드 제외)
    // built = false(보드를 처음 깔 때)면 첫 카운트를 건너뛰지 않음
    Card SpawnTrap(int idx)
    {
        switch (PickWeighted(countTrapWeight, rotateTrapWeight, timerTrapWeight))
        {
            case 0:
                if (!cardDB.countTraps.TryPickRandom(out CountTrapData countData)) break;
                Card_Trap_Count count = Spawn<Card_Trap_Count>("TrapCount", idx);
                count.Setup(idx, built, countData);
                return count;

            case 1:
                if (!cardDB.rotateTraps.TryPickRandom(out RotateTrapData rotateData)) break;
                Card_Trap_Rotate rotate = Spawn<Card_Trap_Rotate>("TrapRotate", idx);
                rotate.Setup(idx, built, rotateData);
                return rotate;

            default:
                if (!cardDB.timerTraps.TryPickRandom(t => !t.playerOnly, out TimerTrapData timerData)) break;
                Card_Trap_Timer timer = Spawn<Card_Trap_Timer>("TrapTimer", idx);
                timer.Setup(idx, built, timerData);
                return timer;
        }

        Debug.LogWarning("[CardManager] 트랩 CSV가 비어 있어 몬스터를 생성합니다.");
        return SpawnMonster(idx);
    }

    Card_Coin SpawnCoin(int idx, int amount)
    {
        amount = Mathf.RoundToInt(amount * (1f + PerkManager.Branch(PerkBranch.Finance)));   // 재테크

        Card_Coin coin = Spawn<Card_Coin>("Coin", idx);
        coin.Setup(idx, amount);
        return coin;
    }

    // 인맥 퍽으로 해금된 NPC 중 하나 (Npcs.csv, spawn = TRUE)
    Card SpawnNpc(int idx)
    {
        if (!cardDB.npcs.TryPickRandom(CanAppear, out NpcData data))
            return SpawnMonster(idx);

        Card_Npc npc = Spawn<Card_Npc>(data.id, idx);
        npc.Setup(idx, data);
        return npc;
    }

    static bool CanAppear(NpcData n) => n.spawn && PerkManager.NpcAvailable(n.id);

    bool CanSpawn(CardType type, CardType? exclude)
    {
        if (type == exclude) return false;
        if (type == CardType.Npc) return cardDB.npcs.rows.Exists(CanAppear);
        return true;
    }

    Card_Examiner SpawnExaminer(int idx, Card_Examiner.Phase phase)
    {
        if (!cardDB.npcs.TryPickRandom(n => n.id == "Examiner", out NpcData data))
            Debug.LogError("[CardManager] Npcs.csv에 Examiner 줄이 없습니다.");

        Card_Examiner npc = Spawn<Card_Examiner>("Examiner", idx);
        npc.Setup(idx, data, phase);
        return npc;
    }

    // 지금 던전의 보스 데이터 (Dungeons.txt의 boss → Bosses.csv의 id). 못 찾으면 골렘
    public BossData DungeonBoss
    {
        get
        {
            if (cardDB.TryGetBoss(Dungeon.boss, out BossData data) || cardDB.TryGetBoss("Boss_Golem", out data))
                return data;
            Debug.LogError($"[CardManager] Bosses.csv에 '{Dungeon.boss}'도 Boss_Golem도 없습니다.");
            return default;
        }
    }

    // 지금 던전의 보스 소환 (풀 이름 = 보스 id)
    public Card SpawnBoss(int idx)
    {
        BossData data = DungeonBoss;
        PlayBossBgm(data);   // 보스가 나오면 보스 곡
        Card_Boss boss = Spawn<Card_Boss>(data.id, idx);
        boss.Setup(idx, data);
        return boss;
    }

    public Card SpawnStew(int idx)
    {
        if (!cardDB.potions.TryPickRandom(p => p.maxTurns == 0, out PotionData data))
            Debug.LogError("[CardManager] Potions.csv에 즉시 효과 포션이 없습니다.");

        Card_Stew stew = Spawn<Card_Stew>("Stew", idx);
        stew.Setup(idx, player.MaxHp, data);
        return stew;
    }

    public Card SpawnQuestion(int idx)
    {
        if (!cardDB.timerTraps.TryPickRandom(t => t.playerOnly, out TimerTrapData data))
            Debug.LogError("[CardManager] TimerTraps.csv에 playerOnly가 true인 줄(질문)이 없습니다.");

        Card_Trap_Timer q = Spawn<Card_Trap_Timer>("Question", idx);
        q.Setup(idx, true, data);   // 생긴 턴에는 카운트가 줄지 않음
        return q;
    }

    // 카드가 사라진 자리에 무엇을 놓을지: 몬스터 → 코인 / 상자 → 확률로 코인 / 그 외 → 무작위 (같은 종류 제외)
    Card SpawnAfter(Card old, int idx)
    {
        switch (old)
        {
            case Card_Boss _:
                PlayDungeonBgm();   // 보스를 쓰러뜨리면 던전 곡으로 복귀
                return SpawnExaminer(idx, Card_Examiner.Phase.Result);   // 보스를 쓰러뜨리면 인사 담당이 결과를 알려 줌
            case Card_Monster m:
                Card_Coin loot = SpawnCoin(idx, m.MaxHp * monsterCoinMul);
                if (m.Stolen > 0) loot.AddAmount(m.Stolen);   // 고블린이 훔친 코인을 도로 뱉음
                return loot;
            case Card_Chest _ when Random.value < chestCoinChance:
                return SpawnCoin(idx, Random.Range(chestCoinRange.x, chestCoinRange.y + 1));
            default:
                return SpawnRandom(idx, old.Type);
        }
    }

    // 풀에서 카드를 꺼내 idx번 칸에 놓는다
    T Spawn<T>(string poolName, int idx) where T : Card
    {
        T card = PoolManager.Instance.GetFromPool<T>(poolName);

        RectTransform rt = (RectTransform)card.transform;
        rt.SetParent(boardArea, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = cardSize;

        card.SnapTo(slotPos[idx]);

        // 캐릭터 카드(몬스터·보스·NPC·상자 등): 처음 나올 때 플레이어 쪽을 바라봄 (그림은 기본 오른쪽 → 플레이어가 왼쪽 열이면 뒤집기)
        if (card.IsCharacter)
            card.SetFacing(!(playerIdx % width < idx % width));

        card.Clicked += OnCardClicked;
        return card;
    }

    void PlayPop(int popID, int idx, float widthRatio = 1f, Vector2 offset = default)
    {
        Effect fx = PoolManager.Instance.GetFromPool<Effect>($"Effect_Pop{popID}");
        fx.transform.SetParent(boardArea, false);
        fx.Play(slotPos[idx] + offset, cardSize.x * widthRatio);
    }

    // 글자 팝업을 idx번 카드의 머리 오른쪽 위에 띄운다
    void ShowPopup(string text, Color color, int idx)
    {
        PopUp_Text p = PoolManager.Instance.GetFromPool<PopUp_Text>("PopUp_Text");
        p.transform.SetParent(boardArea, false);
        Vector2 pos = slotPos[idx] + new Vector2(cardSize.x * 0.22f, cardSize.y * 0.18f);
        p.Play(text, color, pos, cardSize.y);
    }

    // 피격 이펙트 + 데미지 숫자 (카드 쪽에서 호출)
    public void PlayHitFx(Card target, int dmg)
    {
        PlayPop(2, target.Index, 0.7f, new Vector2(0f, cardSize.y * 0.08f));   // 얼굴 쪽
        ShowPopup($"-{dmg}", GameColors.I.red, target.Index);
    }

    // 효과를 무시했을 때 (포션 면역 퍽)
    public void PlayImmuneFx(Card target)
    {
        ShowPopup("면역", GameColors.I.blue, target.Index);
    }

    public void PlayHealFx(Card target, int amount)
    {
        if (amount > 0) ShowPopup($"+{amount}", GameColors.I.green, target.Index);   // 체력이 가득이면 안 띄움
    }

    public void PlayPoisonFx(Card target, int amount)
    {
        ShowPopup($"-{amount}", GameColors.I.purple, target.Index);
    }

    public void PlayRepairFx(Card target, int amount)
    {
        if (amount > 0)
        {
            ShowPopup($"+{amount}", GameColors.I.skyBlue, target.Index);
            AudioManager.Play(Sfx.Tukttak);   // 수리 (무기·방패 공통)
        }
    }

    // 강화 결과: 강화 카드 위치에 성공! / 실패! 팝업
    public void PlayEnhanceFx(Card target, bool success)
    {
        ShowPopup(success ? "강화!" : "파괴!", success ? GameColors.I.gold : GameColors.I.red, target.Index);
        if (success) AudioManager.Play(Sfx.EnhanceSuccess);   // 강화 실패는 장비가 파괴되며 equip-break가 따로 남 (HandUI)
    }

    public void PlayCoinFx(Card target, int amount)
    {
        ShowPopup($"+{amount}", GameColors.I.gold, target.Index);
    }

    // 재테크 퍽: 근무 이자 (interestInterval일마다 코인 가방 코인 × 이율)
    void PayInterest()
    {
        float rate = PerkManager.Stat(PerkStat.CoinInterest);
        GameManager gm = GameManager.Instance;
        if (rate <= 0f || gm.coin <= 0 || gm.turns % Mathf.Max(1, interestInterval) != 0) return;

        GiveBonusCoin(Mathf.Max(1, Mathf.RoundToInt(gm.coin * rate)), "이자");
    }

    // 재테크 퍽: 승진 성과급 = 새 직급 퇴직금 × 비율 (통장과 무관 → 퍽트리에서 돈을 아낄 필요 없음)
    void PayBonus()
    {
        float rate = PerkManager.Stat(PerkStat.BonusPay);
        if (rate <= 0f) return;

        int amount = Mathf.RoundToInt(cardDB.PlayerOf(GameManager.Instance.rank).severance * rate);   // rank는 이미 승진 후
        if (amount > 0) GiveBonusCoin(amount, "성과급");
    }

    public void PlayBonusCoin(Card from, int amount)
    {
        if (coinBag == null) { GameManager.Instance.GiveCoin(amount); return; }
        coinBag.PlayBonusCoin(from.transform.position, amount, cardSize.x * 0.45f);
    }

    // 코인 가방에 바로 넣고 가방 위에 팝업 (연봉 배율 없음)
    public void GiveBonusCoin(int amount, string label)
    {
        GameManager.Instance.GiveCoin(amount);
        if (coinBag != null) coinBag.ShowPopup($"{label} +{amount}", GameColors.I.gold);
    }

    // 코인 조각이 카드 자리에서 흩어져 나와 가방으로 들어간다 (가방이 없으면 바로 획득)
    public void PlayCoinPieces(Card from, int amount)
    {
        if (coinBag == null) { GameManager.Instance.AddCoin(amount); return; }

        bool red = from is Card_Coin coin && coin.IsRed;   // 빨간 코인이면 빨간 조각
        coinBag.PlayCoins(from.transform.position, amount, cardSize.x * 0.45f, red);
    }

    // 고블린이 훔침: 코인 카드에서 코인 조각 하나가 튀어나와 고블린에게 날아간다 (도착할 때까지 대기)
    public IEnumerator FlyStolenCoin(Card_Coin from, Card to)
    {
        if (coinBag == null) yield break;

        bool done = false;
        coinBag.FlyPiece(from.transform.position, (RectTransform)to.transform, cardSize.x * 0.3f, () => done = true);
        yield return new WaitUntil(() => done);
    }

    // 플레이어 코인을 card 쪽으로 가져간다 (가방 → 카드로 조각이 날아감, 다 도착할 때까지 대기)
    public IEnumerator TakeCoins(Card to, int amount)
    {
        if (amount <= 0) yield break;
        if (coinBag == null) { GameManager.Instance.AddCoin(-amount); yield break; }

        bool done = false;
        coinBag.TakeCoins((RectTransform)to.transform, amount, cardSize.x * 0.3f, () => done = true);
        yield return new WaitUntil(() => done);
    }

    // 카드 위 말풍선으로 대사 (말풍선이 없으면 건너뜀)
    public IEnumerator Say(Card speaker, IList<string> lines, bool keepOpen = false, ISayEvents events = null)
    {
        if (speechBubble == null || lines == null || lines.Count == 0) yield break;
        yield return speechBubble.Say((RectTransform)speaker.transform, lines, keepOpen, events);
    }

    // 플레이어 상하좌우에 처음 보는 카드가 있으면 그 카드가 hint를 한 번 말한다 (한 턴에 하나)
    IEnumerator ExplainNewCards()
    {
        if (clickFilter != null || cardDB == null) yield break;   // 튜토리얼 중에는 설명하지 않음

        int px = playerIdx % width, py = playerIdx / width;
        for (int n = 0; n < 4; n++)
        {
            int x = px + (n == 2 ? -1 : n == 3 ? 1 : 0);   // 위, 아래, 왼쪽, 오른쪽 순서
            int y = py + (n == 0 ? -1 : n == 1 ? 1 : 0);
            if (x < 0 || x >= width || y < 0 || y >= height) continue;

            Card c = cards[y * width + x];
            if (c == null || c is Card_Boss) continue;                       // 보스는 등장 연출이 따로 있음
            if (!cardDB.TryGetInfo(c, out CardInfoData info)) continue;     // 설명이 없는 카드
            if (info.Hints.Length == 0) continue;
            if (!SeenInfo.Add(info.key)) continue;                           // 이미 본 설명
            GameManager.SaveValue(SeenInfoKey, new List<string>(SeenInfo));  // 바로 저장

            string[] lines = info.Hints;
            for (int i = 0; i < lines.Length; i++) lines[i] = c.FillInfo(lines[i]);   // {main} {sub} 채움
            yield return Say(c, lines);
            yield break;   // 한 턴에 하나만
        }
    }

    // 카드를 길게 눌렀을 때: 그 카드가 이름과 설명을 말풍선으로 보여 준다 (설명이 없거나 입력이 잠겨 있으면 false)
    public bool ShowInfo(Card c)
    {
        if (cardDB == null || inputLocked) return false;
        if (infoFilter != null ? !infoFilter(c) : clickFilter != null) return false;   // 튜토리얼 중에는 정해진 카드만
        if (!cardDB.TryGetInfo(c, out CardInfoData info) || string.IsNullOrEmpty(info.desc)) return false;

        StartCoroutine(InfoRoutine(c, $"<b>{c.CardName}</b>\n{c.FillInfo(info.Desc)}"));   // {main} {sub}를 카드 숫자로 채움
        return true;
    }

    IEnumerator InfoRoutine(Card c, string text)
    {
        inputLocked = true;   // 설명을 보는 동안 다른 입력 막기 (말풍선이 닫히면 풀림)
        InfoShown?.Invoke(c);
        yield return Say(c, new[] { text });
        inputLocked = false;
        InfoClosed?.Invoke(c);
    }

    public IEnumerator CloseSay()
    {
        if (speechBubble != null) yield return speechBubble.Close();
    }

    // 플레이어 머리 위에 O / X → 고른 결과는 Choice (O면 true)
    public bool Choice => choiceBubble != null && choiceBubble.Result;

    public IEnumerator AskPlayer()
    {
        if (choiceBubble == null) yield break;
        yield return choiceBubble.Ask((RectTransform)player.transform);
    }

    // ───────── 경험치 / 진급 (경험치는 여기, 직급·추가 확률은 GameManager) ─────────

    public event System.Action ExpChanged;          // 경험치가 바뀔 때 (XPBar가 구독)
    public event System.Action PromotionChanged;    // 승진 확률이 바뀔 때 (PromotionChanceUI가 구독)

    // 지금 직급의 진급 필요 경험치 (Player.txt promoteExp)
    public int ExpToPromote
    {
        get
        {
            int baseExp = cardDB.PlayerOf(GameManager.Instance.rank).promoteExp;
            float cut = Mathf.Min(0.9f, PerkManager.Stat(PerkStat.PromoteExpCut));   // 야근 퍽, 최대 90%
            return baseExp <= 0 ? baseExp : Mathf.Max(1, Mathf.RoundToInt(baseExp * (1f - cut)));
        }
    }

    // 바가 가득 참 → 진급 시험 (끝날 때까지 경험치 고정)
    public bool ExamReady => ExpToPromote > 0 && exp >= ExpToPromote;

    public void AddExp(int amount)
    {
        if (ExamReady) return;   // 시험이 끝날 때까지 바는 1.0에 고정
        exp = Mathf.Min(exp + amount, ExpToPromote);   // 넘친 경험치는 버림
        ExpChanged?.Invoke();
    }

    // 진급 시험이 끝나면 (합격·불합격 모두) 0부터 다시
    public void ResetExp()
    {
        exp = 0;
        ExpChanged?.Invoke();
    }

    // 진급 시험 판정: 다음 직급이 있고, 확률에 당첨되면 합격 (마지막 직급이면 항상 불합격)
    public bool RollPromotion()
    {
        if (!cardDB.HasNextRank(GameManager.Instance.rank)) return false;   // 마지막 직급이면 항상 불합격
        float chance = HiddenExamChance;
        bool pass = chance >= 1f || Random.value < chance;                  // 100%면 무조건 합격

        examCount++;
        if (pass) examPassCount++;
        RunLog.Exam(GameManager.Instance.rank.ToString(), FirstTimeExam, GameManager.Instance.examFails + 1,
                    PromotionChance, chance, pass);   // 판 기록 (exams.csv)
        return pass;
    }

    public void AddPromotionBonus(float amount)
    {
        GameManager gm = GameManager.Instance;
        gm.promotionBonus = Mathf.Clamp01(gm.promotionBonus + amount);
        PromotionChanged?.Invoke();
    }

    // 퍽(예스맨): 선택지 NPC에서 O를 고르면 승진 확률 +
    public void PlayYesBonus(Card target)
    {
        float bonus = PerkManager.Stat(PerkStat.YesBonus);
        if (bonus <= 0f) return;

        AddPromotionBonus(bonus);
    }

    // 시험 결과 연출: 도장(합격/불합격). 합격이면 엘리베이터를 타고 새 층으로 (직급은 문이 닫힌 동안 바뀜)
    public IEnumerator PlayExamResult(bool pass)
    {
        PlayerData next = default;
        DungeonData fromDungeon = cardDB.DungeonOf(GameManager.Instance.rank);   // 진급 전 던전
        if (pass)
        {
            GameManager.Instance.rank++;
            next = cardDB.PlayerOf(GameManager.Instance.rank);
            GameManager.Instance.promotionBonus = 0f;   // NPC로 쌓은 보너스는 직급마다 새로
            GameManager.Instance.examFails = 0;         // 재시험 횟수도 직급마다 새로
            GameManager.Instance.ReachRank(GameManager.Instance.rank);   // 최고 직급 갱신
            PayBonus();                                 // 재테크 퍽: 승진 성과급
            PromotionChanged?.Invoke();                 // 승진 확률 표시 갱신 (새 직급 기본 확률)
        }
        else
        {
            GameManager.Instance.examFails++;
            if (ExamTriesLeft <= 0) firedPending = true;   // 기회 소진 → 인사담당 대사 뒤 해고
        }
        DungeonData toDungeon = cardDB.DungeonOf(GameManager.Instance.rank);     // 진급 후 던전

        bool ride = pass && useElevator;

        if (promotionCutscene != null)
        {
            yield return promotionCutscene.Play(player, pass, ride ? null : () => player.Promote(next));
        }
        else if (pass && !ride)   // 연출이 없으면 바로 변경
        {
            PlayPop(1, playerIdx, 1.3f);
            player.Promote(next);
            yield return new WaitForSeconds(0.4f);
        }

        // 시험 끝: 합격·불합격 모두 바를 0으로 (합격이면 rank가 이미 올라 있어 새 직급의 필요 경험치로 표시됨)
        ResetExp();

        // 엘리베이터는 바로 타지 않고 기억만 (감독관이 축하 대사를 한 뒤 RidePendingElevator로 출발)
        if (ride)
        {
            ridePending = true;
            pendingNext = next;
            pendingFrom = fromDungeon.floor;
            pendingTo = toDungeon.floor;
            pendingBg = toDungeon.BgColor;
            yield break;   // 이름표·examRunning 정리는 엘리베이터가 끝난 뒤에
        }

        if (!pass && !firedPending) PlayDungeonBgm();   // 불합격이지만 재시험이 남았으면 던전 곡으로 복귀
        if (pass && xpBar != null) xpBar.SetRank(next, true);   // 이름표 팝 + 변경
        examRunning = false;
    }

    // 기억해 둔 엘리베이터 출발 (감독관이 부름). 탈 차례가 아니면 아무것도 안 함
    public IEnumerator RidePendingElevator()
    {
        if (!ridePending) yield break;
        ridePending = false;

        // 새 판은 ResetExp 뒤 + examRunning이 켜진 동안 뽑혀서 시험관이 다시 안 나옴
        yield return ElevatorRoutine(pendingNext, pendingFrom, pendingTo, pendingBg);

        if (xpBar != null) xpBar.SetRank(pendingNext, true);   // 문이 열린 뒤 이름표 팝 + 변경
        examRunning = false;
    }

    // ─────────── 엘리베이터 ───────────

    // fromFloor층 → toFloor층으로 엘리베이터 이동하며 판 교체 + 바탕색을 bg로 (내려가기 / 올라가기 둘 다)
    IEnumerator ElevatorRoutine(PlayerData next, int fromFloor, int toFloor, Color bg, bool darkenOnClose = true)
    {
        floorH = BoardRect.height + space.y;

        // 지금 층 카드들을 판에서 떼어 둔다 (올라가며 사라진 뒤 풀로)
        leaving.Clear();
        silGraphics.Clear();   // 혹시 지난번에 드러나지 못한 게 남아 있으면 비움
        silColors.Clear();
        for (int i = 0; i < cards.Length; i++)
        {
            if (i == playerIdx || cards[i] == null) continue;
            leaving.Add(cards[i]);
            cards[i] = null;
        }

        // 진급 엘리베이터: 문이 닫히는 동안 남은 카드들이 실루엣 색으로 어두워짐
        ride = player.GetComponent<ElevatorRide>();
        if (darkenOnClose)
        {
            float closeDur = ride != null ? ride.DoorDuration : 0.35f;
            foreach (Card c in leaving) FadeToSilhouette(c, closeDur);
        }

        // 지나갈 빈 층 준비 (반드시 Ride보다 먼저: 여기서 실루엣 층이 만들어짐)
        if (shaft != null) shaft.Prepare(slotPos, playerIdx, cardSize, floorH);
        if (boardMask != null)
        {
            boardMask.enabled = true;
            SetEdgeFade(0f);
            DOVirtual.Float(0f, fadeEdge, 0.3f, SetEdgeFade).SetLink(gameObject);   // 가장자리가 서서히 흐려짐
        }
        if (bgCamera != null) bgFrom = bgCamera.backgroundColor;   // 지금 바탕색에서 출발
        bgTo = bg;
        LayoutManager.Instance.HideBackground(0.3f);
        player.transform.SetAsLastSibling();

        // 엘리베이터 타기 (층마다 MoveFloor가 불림, 도착하면 직급 변경)
        if (ride != null) yield return ride.Ride(fromFloor, toFloor, () => { player.Promote(next); RevealNewFloor(); PlayDungeonBgm(); }, MoveFloor);
        else { player.Promote(next); PlayDungeonBgm(); }

        // 층 수가 0이라 새 판이 안 뽑혔으면 채운다 (같은 층으로 이동 등)
        for (int i = 0; i < cards.Length; i++)
            if (i != playerIdx && cards[i] == null) cards[i] = SpawnRandom(i);

        if (bgCamera != null) { bgCamera.DOKill(); bgCamera.backgroundColor = bgTo; }   // 마지막 색 확정
        if (shaft != null) shaft.Hide();
        LayoutManager.Instance.ShowBackground(Dungeon, 0.4f);   // 도착한 층의 배경
        if (boardMask != null)
        {
            yield return DOVirtual.Float(fadeEdge, 0f, 0.25f, SetEdgeFade).SetLink(gameObject).WaitForCompletion();   // 흐림이 풀린 뒤에 마스크를 끔
            boardMask.enabled = false;
        }
    }

    void SetEdgeFade(float v)
    {
        if (boardMask != null) boardMask.softness = new Vector2Int(0, Mathf.RoundToInt(v));   // 위·아래만 부드럽게
    }

    // ElevatorRide가 층마다 부름: 지금 보이는 층은 지나가고, 다음 층이 들어옴
    //   내려갈 때: 판이 위로 흘러감 (다음 층은 아래에서) / 올라갈 때: 판이 아래로 흘러감 (다음 층은 위에서)
    void MoveFloor(int step)
    {
        bool last = step == ride.FloorCount - 1;
        bool goingUp = ride.GoingUp;
        float dur = ride.FloorInterval * floorMoveRatio;
        Ease ease = last ? Ease.OutQuad : Ease.InOutQuad;   // 마지막(도착)은 부드럽게 감속하며 멈춤
        Vector2 shift = new Vector2(0f, goingUp ? -floorH : floorH);   // 지금 층이 지나가는 방향

        // 1) 나가는 층
        if (step == 0)
        {
            if (shaft != null) shaft.LeaveLobby(dur, ease, goingUp);   // 로비 실루엣도 지나감
            foreach (Card c in leaving)
            {
                Card leave = c;
                leave.MoveTo(slotPos[leave.Index] + shift, dur).SetEase(ease)
                     .OnComplete(() =>
                     {
                         RestoreColors(leave);   // 어둡게 했던 색을 원래대로 (다음에 다시 나올 때 정상 색)
                         leave.Clicked -= OnCardClicked;
                         PoolManager.Instance.TakeToPool<Card>(leave.name, leave);
                     });
            }
        }
        else if (shaft != null) shaft.Leave(step - 1, dur, ease, goingUp);

        // 2) 들어오는 층
        if (last) SpawnNewFloor(shift, dur, ease);
        else if (shaft != null) shaft.Enter(step, dur, ease, goingUp);

        // 3) 바탕색: 층마다 도착 던전 색에 한 단계씩 가까워짐 (마지막 층에서 딱 그 색)
        if (bgCamera != null)
        {
            float t = (step + 1f) / ride.FloorCount;
            bgCamera.DOKill();
            bgCamera.DOColor(Color.Lerp(bgFrom, bgTo, t), dur)
                    .SetEase(Ease.InOutQuad)
                    .SetLink(gameObject);
        }
    }

    // 새 층: 판을 전부 새로 뽑아 아래에서 올라오게
    void SpawnNewFloor(Vector2 up, float dur, Ease ease)
    {
        for (int i = 0; i < cards.Length; i++)
        {
            if (i == playerIdx) continue;

            Card c = SpawnRandom(i);
            cards[i] = c;
            ((RectTransform)c.transform).anchoredPosition = slotPos[i] - up;
            c.MoveTo(slotPos[i], dur).SetEase(ease);
            Silhouette(c);   // 문이 열릴 때까지 실루엣
        }
        player.transform.SetAsLastSibling();
    }

    // 진급 엘리베이터 출발: 카드가 실루엣 색으로 서서히 어두워짐 (원래 색은 기억)
    void FadeToSilhouette(Card c, float duration)
    {
        Color dark = GameColors.I.outline;
        foreach (Graphic g in c.GetComponentsInChildren<Graphic>())
        {
            darkened[g] = g.color;
            g.DOKill();
            g.DOColor(new Color(dark.r, dark.g, dark.b, g.color.a), duration).SetEase(Ease.OutQuad).SetLink(g.gameObject);
        }
    }

    // 풀에 돌아가기 전 원래 색으로 (어둡게 한 적 없는 카드는 아무 일도 안 함)
    void RestoreColors(Card c)
    {
        foreach (Graphic g in c.GetComponentsInChildren<Graphic>(true))
        {
            if (!darkened.TryGetValue(g, out Color col)) continue;
            g.DOKill();
            g.color = col;
            darkened.Remove(g);
        }
    }

    // 카드 전체를 어두운 색으로 칠함 (모양만 보이는 실루엣). 원래 색은 기억해 둠
    void Silhouette(Card c)
    {
        Color dark = GameColors.I.outline;
        foreach (Graphic g in c.GetComponentsInChildren<Graphic>())   // 켜져 있는 그림·글자만
        {
            silGraphics.Add(g);
            silColors.Add(g.color);
            g.color = new Color(dark.r, dark.g, dark.b, g.color.a);   // 투명도는 그대로 (숨겨 둔 그림이 보이지 않게)
        }
    }

    // 문이 열릴 때: 실루엣 카드들을 원래 색으로
    void RevealNewFloor()
    {
        for (int i = 0; i < silGraphics.Count; i++)
        {
            Graphic g = silGraphics[i];
            if (g == null) continue;
            g.DOKill();
            g.DOColor(silColors[i], revealDuration).SetEase(Ease.OutQuad).SetLink(g.gameObject);
        }
        silGraphics.Clear();
        silColors.Clear();
    }

    float expFrac;   // 장비 경험치 보너스의 모아 둔 소수
    float bonusFrac;   // 보너스 경험치의 모아 둔 소수
    public void PlayExpGems(Card from, float amount)
    {
        if (from is Card_Boss) return;   // 보스는 경험치 없음

        float bonus = PerkManager.Branch(PerkBranch.Overtime) + (player != null ? player.EquipExpBonus : 0f);

        expFrac += amount;
        int count = Mathf.FloorToInt(expFrac + 0.0001f);
        expFrac -= count;

        bonusFrac += amount * bonus;
        int extra = Mathf.FloorToInt(bonusFrac + 0.0001f);
        bonusFrac -= extra;

        if (xpBar == null || count + extra <= 0) return;
        xpBar.PlayGems(from.transform.position, count, cardSize.x * 0.45f, extra);
    }

    // ───────── 레이아웃 ─────────

    // 시작할 때 LayoutManager가 판 영역을 확정한 직후, 입력 잠금(튜토리얼)과 상관없이 바로 다시 배치
    public void ForceLayout()
    {
        if (!built) return;
        pendingLayout = false;
        Layout();
    }

    // 보드 영역의 크기가 바뀌면(해상도, 화면 회전) BoardAreaNotifier가 알려 준다
    void OnBoardAreaChanged()
    {
        if (!built) return;

        if (inputLocked)
        {
            pendingLayout = true;   // 연출이 끝난 뒤 적용
            return;
        }
        Layout();
    }

    void Layout()
    {
        Rect area = boardArea.rect;

        if (area.width <= 0f || area.height <= 0f) return;

        float maxW = (area.width - space.x * (width - 1)) / width;
        float maxH = (area.height - space.y * (height - 1)) / height;

        // 카드 비율을 고정한 채 영역에 들어가는 최대 크기로 맞춘다
        float cardW = Mathf.Min(maxW, maxH * cardAspect);
        float cardH = cardW / cardAspect;
        cardSize = new Vector2(cardW, cardH);

        float totalW = width * cardW + (width - 1) * space.x;
        float totalH = height * cardH + (height - 1) * space.y;

        for (int i = 0; i < cards.Length; i++)
        {
            int x = i % width;
            int y = i / width;   // 0이 맨 윗줄

            float px = -totalW / 2f + cardW / 2f + x * (cardW + space.x);
            float py = totalH / 2f - cardH / 2f - y * (cardH + space.y);
            slotPos[i] = new Vector2(px, py);
            if (cards[i] == null) continue;   // 빈 칸 (튜토리얼 시작 전 등)

            ((RectTransform)cards[i].transform).sizeDelta = cardSize;
            cards[i].SnapTo(slotPos[i]);
        }

        BoardRect = new Rect(-totalW / 2f, -totalH / 2f, totalW, totalH);
        HasLayout = true;
        BoardLaidOut?.Invoke(BoardRect);
    }

    // ───────── 입력 / 이동 ─────────

    bool IsAdjacent(int a, int b)
    {
        int ax = a % width, ay = a / width;
        int bx = b % width, by = b / width;
        return Mathf.Abs(ax - bx) + Mathf.Abs(ay - by) == 1;
    }

    void OnCardClicked(Card clicked)
    {
        if (inputLocked) return;
        if (clicked.Type == CardType.Player) return;   // 플레이어 자신은 터치해도 반응 없음

        int target = clicked.Index;
        if (!IsAdjacent(playerIdx, target)) return;
        if (clickFilter != null && !clickFilter(clicked)) return;   // 튜토리얼: 정해진 카드만

        StartCoroutine(InteractRoutine(clicked));
    }

    // 터치한 카드와의 상호작용을 처리한 뒤, 이동이 필요하면 AdvanceRoutine으로 넘어간다
    IEnumerator InteractRoutine(Card target)
    {
        inputLocked = true;
        InteractStarted?.Invoke(target);
        if (countDays)
        {
            GameManager.Instance.NextTurn();   // 근무 일수 (D-day 탭이 따라 바뀜)
            PayInterest();                     // 재테크 퍽: N일마다 이자
        }

        /// 플레이어는 항상 가려는 방향을 보고, 대상은 FacesPlayer가 true값이면 플레이어를 마주본다 (좌우에 있을 때만)
        int dx = target.Index % width - playerIdx % width;   // 플레이어 → 대상
        if (dx != 0)   // 좌우에 있는 카드면 어떤 카드든 플레이어가 그쪽을 본다
        {
            bool playerRight = dx > 0;

            Sequence face = DOTween.Sequence().SetLink(gameObject);
            if (playerRight != player.FaceRight)
                face.Join(player.Face(playerRight));
            if (target.FacesPlayer && !playerRight != target.FaceRight)
                face.Join(target.Face(!playerRight));

            if (face.Duration() > 0f)
                yield return face.WaitForCompletion();
            else
                face.Kill();
        }

        // 서서히 효과 (재생, 독): 상호작용할 때마다 먼저 적용
        yield return player.TickStatus(this);
        if (player.IsDead) { OnPlayerDead(); yield break; }

        // 카드 종류별 상호작용은 각 카드가 처리한다
        yield return target.OnInteract(player, this);
        if (player.IsDead) { OnPlayerDead(); yield break; }

        // 퍽: 덫을 밟아 제거하면 경험치 = 덫 공격력 × value (버림, 최소 1). 보스의 질문 카드는 제외
        float trapExpRatio = PerkManager.Stat(PerkStat.TrapExp);
        if (trapExpRatio > 0f && target is Card_Trap trap && !(trap is Card_Trap_Timer timer && timer.PlayerOnly))
            PlayExpGems(trap, trap.Power * trapExpRatio);

        // 이동하는 카드면 이동 (몬스터 처치, 아이템, 트랩 등)
        if (target.AdvanceAfterInteract)
            yield return AdvanceRoutine(target.Index);

        // 턴 끝: 이동했든 안 했든 상호작용 한 번 = 한 턴
        inputLocked = true;   // AdvanceRoutine이 풀어 둔 잠금을 다시 건다
        yield return EndTurn();
        if (player.IsDead) { OnPlayerDead(); yield break; }

        yield return ExplainNewCards();   // 처음 보는 카드 설명 (말하는 동안은 입력이 잠겨 있음)

        inputLocked = false;
        InteractEnded?.Invoke();
    }

    // ----------------- 턴 / 카드 피해 -----------------

    public IReadOnlyList<Card> Cards => cards;
    readonly List<Card> turnCards = new List<Card>();

    // 턴이 끝날 때 보드의 카드들에게 동시에 알린다 (카운트 감소, 회전, 폭발이 한꺼번에)
    IEnumerator EndTurn()
    {
        turnCards.Clear();
        foreach (Card c in cards) if (c != null) turnCards.Add(c);   // 도중에 배열이 바뀌어도 안전하게 복사

        // TurnOrder가 작은 카드부터. 같은 값끼리는 동시에 실행
        turnCards.Sort((a, b) => a.TurnOrder.CompareTo(b.TurnOrder));
        int i = 0;
        while (i < turnCards.Count)
        {
            int order = turnCards[i].TurnOrder;
            int running = 0;
            for (; i < turnCards.Count && turnCards[i].TurnOrder == order; i++)
            {
                Card c = turnCards[i];
                if (order > 0 && cards[c.Index] != c) continue;   // 앞 순서에서 사라진 카드는 건너뜀
                running++;
                StartCoroutine(RunThen(c.OnTurnEnd(this), () => running--));
            }
            yield return new WaitUntil(() => running == 0);
        }

        yield return CheckCoinLines();   // 가로·세로 한 줄이 모두 노란 코인이면 빨간 코인으로

        if (EndingManager.HasInstance)   // 퇴사 엔딩: 누적 근무 일수 / 이번 판에 번 코인
        {
            GameManager gm = GameManager.Instance;
            EndingManager.Instance.CheckReach("longterm", gm.TotalDays + gm.turns);
            EndingManager.Instance.CheckReach("money", gm.coinsEarned);
            if (System.DateTime.Now.Hour >= 18) EndingManager.Instance.Unlock("overwork");   // 야근 중 과로: 오후 6시 이후에 플레이하면
        }
    }

    bool IsYellowCoin(int i) => cards[i] is Card_Coin c && !c.IsRed;

    // 가로 한 줄 또는 세로 한 줄이 모두 노란 코인이면 그 줄의 코인을 빨간 코인으로 (양 두 배)
    IEnumerator CheckCoinLines()
    {
        upgradeSet.Clear();

        for (int y = 0; y < height; y++)   // 가로 줄
        {
            bool all = true;
            for (int x = 0; x < width && all; x++) all = IsYellowCoin(y * width + x);
            if (all) for (int x = 0; x < width; x++) upgradeSet.Add((Card_Coin)cards[y * width + x]);
        }

        for (int x = 0; x < width; x++)    // 세로 줄
        {
            bool all = true;
            for (int y = 0; y < height && all; y++) all = IsYellowCoin(y * width + x);
            if (all) for (int y = 0; y < height; y++) upgradeSet.Add((Card_Coin)cards[y * width + x]);
        }

        if (upgradeSet.Count == 0) yield break;

        foreach (Card_Coin c in upgradeSet)
        {
            PlayPop(1, c.Index, 1.1f);   // 팝 이펙트와 함께
            AudioManager.Play(Sfx.Transform);
            c.UpgradeToRed();
        }
        yield return new WaitForSeconds(0.35f);
    }

    // idx 칸에서 (dx, dy)만큼 떨어진 칸의 카드 (보드 밖이면 null). dy는 +1이 아래쪽
    public Card GetNeighbor(int idx, int dx, int dy)
    {
        int x = idx % width + dx, y = idx / width + dy;
        if (x < 0 || x >= width || y < 0 || y >= height) return null;
        return cards[y * width + x];
    }

    // 카드에 피해를 준다. 카드가 부서지면 true (호출한 쪽이 RemoveCards로 정리)
    // 플레이어: 방패가 먼저 막음 / 그 외: hpIcon 숫자가 깎임 (hpIcon이 없으면 무시)
    public bool HitCard(Card target, int dmg, DeathCause cause = DeathCause.Trap, Card source = null)
    {
        if (target is Card_Player p)
        {
            p.SetLastHit(cause, source);   // source: 피해를 준 카드 (트랩 등)
            p.TakeHit(dmg, out _, out int hpLoss);
            if (hpLoss > 0) PlayHitFx(p, hpLoss);   // 피해 숫자는 체력이 깎였을 때만
            p.PlayHit(hpLoss == 0);                  // 다 막았으면 하늘색으로 흔들림
            return false;
        }

        // 무적 NPC: 피격 연출만 나오고 체력은 그대로
        if (target is Card_Npc npc && npc.Invincible)
        {
            PlayPop(2, npc.Index, 0.7f, new Vector2(0f, cardSize.y * 0.08f));
            ShowPopup("무적", GameColors.I.gray, npc.Index);
            npc.PlayHit();
            return false;
        }

        // 비활성 턴제 트랩(카운트 0): 화면 숫자가 0이므로 1이라도 피해를 받으면 부서진다
        if (target is Card_Trap_Count idleTrap && !idleTrap.Active && idleTrap.CanBeHit && dmg > 0)
        {
            target.PlayHit();   // 피격 연출만 (숫자 팝업은 없음)
            return true;        // 호출한 쪽이 RemoveCards로 정리
        }
        if (!target.CanBeHit || target.HitValue <= 0) return false;   // 피격 불가 / 이미 부서지는 중

        int before = target.HitValue;                // 맞기 전 숫자
        bool destroyed = target.ReceiveHit(dmg);
        PlayHitFx(target, before - target.HitValue); // 실제로 깎인 만큼만 표시
        target.PlayHit();

        if (destroyed && target is Card_Monster m) PlayExpGems(m, m.Exp);
        return destroyed;
    }

    // 지진: 판을 흔들고 except를 뺀 일반 몬스터에게 피해
    public IEnumerator Quake(int dmg, Card except)
    {
        AudioManager.Play(Sfx.Explosion);
        Vector2 home = boardArea.anchoredPosition;
        boardArea.DOShakeAnchorPos(0.4f, 30f, 25).SetLink(gameObject)
                 .OnComplete(() => boardArea.anchoredPosition = home);

        List<Card> dead = new List<Card>();
        foreach (Card c in cards)
            if (c != except && c is Card_Monster && !(c is Card_Boss) && HitCard(c, dmg)) dead.Add(c);

        yield return new WaitForSeconds(0.4f);
        yield return RemoveCards(dead);
    }

    // 여러 카드를 동시에 다른 카드로 바꾼다 (죽은 몬스터, 터진 트랩 등)
    public IEnumerator RemoveCards(List<Card> list, System.Func<int, Card> spawn = null)
    {
        int running = list.Count;
        foreach (Card c in list) StartCoroutine(RunThen(ReplaceCard(c, spawn), () => running--));
        yield return new WaitUntil(() => running == 0);
    }

    // 카드를 그냥 새 카드로 바꾼다 (처치가 아니라서 코인·경험치·처치 수 없음)
    // origin 칸에서 가까운 카드부터 stagger 간격으로 차례로
    public IEnumerator SwapCards(List<Card> list, int origin, float stagger = 0f)
    {
        int ox = origin % width, oy = origin / width;
        list.Sort((a, b) => Dist(a).CompareTo(Dist(b)));
        int Dist(Card c) => Mathf.Abs(c.Index % width - ox) + Mathf.Abs(c.Index / width - oy);

        int running = list.Count;
        for (int i = 0; i < list.Count; i++)
            StartCoroutine(RunThen(SwapAfter(list[i], i * stagger), () => running--));
        yield return new WaitUntil(() => running == 0);
    }

    IEnumerator SwapAfter(Card c, float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        yield return ReplaceCard(c, SpawnFresh);
    }

    public Card SpawnFresh(int idx) => SpawnRandom(idx);


    // ───────── 몬스터 특성 도우미 ─────────

    public static readonly Vector2Int[] AdjDirs =
        { new Vector2Int(0, -1), new Vector2Int(0, 1), new Vector2Int(-1, 0), new Vector2Int(1, 0) };

    public void PlayTextFx(Card target, string text, Color color) => ShowPopup(text, color, target.Index);

    readonly List<Card> swapPool = new List<Card>();

    // 쥐: 상하좌우 칸 중 플레이어와 가장 먼 칸의 카드와 자리를 바꾼다 (플레이어와는 바꾸지 않음)
    //   지금 자리보다 플레이어에게서 멀어지는 칸이 없으면 제자리에 머문다
    public IEnumerator SwapWithRandom(Card a)
    {
        Vector2Int pp = new Vector2Int(player.Index % width, player.Index / width);
        int ax = a.Index % width, ay = a.Index / width;
        int bestDist = (ax - pp.x) * (ax - pp.x) + (ay - pp.y) * (ay - pp.y);   // 현재 거리 (제곱)

        swapPool.Clear();
        foreach (Vector2Int d in AdjDirs)
        {
            Card c = GetNeighbor(a.Index, d.x, d.y);
            if (c == null || c.Type == CardType.Player || c.Type == CardType.Boss
                || c is Card_Examiner || replacing.Contains(c)) continue;

            int cx = c.Index % width, cy = c.Index / width;
            int dist = (cx - pp.x) * (cx - pp.x) + (cy - pp.y) * (cy - pp.y);
            if (dist > bestDist) { bestDist = dist; swapPool.Clear(); swapPool.Add(c); }
            else if (dist == bestDist && swapPool.Count > 0) swapPool.Add(c);   // 가장 먼 칸이 여러 개면 그중 무작위
        }
        if (swapPool.Count == 0) yield break;

        Card b = swapPool[Random.Range(0, swapPool.Count)];
        int ia = a.Index, ib = b.Index;
        cards[ia] = b; cards[ib] = a;
        a.SetIndex(ib); b.SetIndex(ia);

        a.transform.SetAsLastSibling();
        AudioManager.Play(Sfx.CardMove);
        Sequence seq = DOTween.Sequence().SetLink(gameObject);
        seq.Join(a.MoveTo(slotPos[ib], moveDuration));
        seq.Join(b.MoveTo(slotPos[ia], moveDuration));
        yield return seq.WaitForCompletion();
    }

    // 풀슬라임: 분신이 들어설 옆 카드 (플레이어·보스·NPC·몬스터·인사담당은 제외)
    public Card PickSplitTarget(Card from)
    {
        Card pick = null;
        int seen = 0;
        foreach (Vector2Int d in AdjDirs)
        {
            Card c = GetNeighbor(from.Index, d.x, d.y);
            if (c == null || replacing.Contains(c) || c is Card_Examiner) continue;
            if (c.Type == CardType.Player || c.Type == CardType.Boss || c.Type == CardType.Npc || c.Type == CardType.Monster) continue;
            if (Random.Range(0, ++seen) == 0) pick = c;
        }
        return pick;
    }

    // 체력을 정해서 몬스터 카드를 만든다
    Card SpawnMonsterOf(MonsterData data, int idx, int hp)
    {
        Card_Monster card = Spawn<Card_Monster>("Monster", idx);
        card.Setup(idx, data, hp);
        return card;
    }

    // 풀슬라임 분열: slime(맞은 카드)과 victim(옆 카드)을 동시에 분열 슬라임(trait = Mini)으로 바꾼다
    public IEnumerator SplitSlime(Card_Monster slime, Card victim, int hpSelf, int hpOther)
    {
        if (!cardDB.monsters.TryPickRandom(m => m.trait == MonsterTrait.Mini && m.minRank == slime.Data.minRank, out MonsterData child)) yield break;

        int running = 2;
        StartCoroutine(RunThen(ReplaceCard(slime, idx => SpawnMonsterOf(child, idx, hpSelf)), () => running--));
        StartCoroutine(RunThen(ReplaceCard(victim, idx => SpawnMonsterOf(child, idx, hpOther)), () => running--));
        yield return new WaitUntil(() => running == 0);
    }

    // ───────── 튜토리얼 ─────────

    public void SetSpawnOverride(System.Func<int, Card> spawn) => spawnOverride = spawn;
    public void SetClickFilter(System.Func<Card, bool> filter) => clickFilter = filter;
    public void SetInfoFilter(System.Func<Card, bool> filter) => infoFilter = filter;
    bool countDays = true;   // 튜토리얼 동안은 근무 일수(D-day)를 세지 않음
    public void SetCountDays(bool on) => countDays = on;

    // 튜토리얼 1층: 빈 칸을 엘리베이터 사이 층과 같은 실루엣으로 채움
    public void ShowLobby()
    {
        if (shaft != null) shaft.ShowLobby(slotPos, playerIdx, cardSize, BoardRect.height + space.y);
    }

    // 튜토리얼 채움 카드: 턴마다 움직이지 않는 얌전한 카드 (몬스터)
    public Card SpawnFiller(int idx) => SpawnMonster(idx, noTrait: true);

    // 엘리베이터로 fromFloor층 → 지금 직급 던전 층에 도착 (도착 층 카드는 SpawnRandom → spawnOverride)
    public IEnumerator ArriveByElevator(int fromFloor)
    {
        inputLocked = true;
        Rank rank = GameManager.Instance.rank;
        DungeonData dungeon = cardDB.DungeonOf(rank);
        yield return ElevatorRoutine(cardDB.PlayerOf(rank), fromFloor, dungeon.floor, dungeon.BgColor, false);   // 튜토리얼: 어둡게 하지 않음
        inputLocked = false;
    }

    // 튜토리얼 배치의 한 칸 (CSV에서 이름으로 찾음)
    public Card SpawnTutorialCard(int idx, TutorialSlot slot)
    {
        switch (slot.kind)
        {
            case TutorialCard.Guide:
                return SpawnExaminer(idx, Card_Examiner.Phase.Intro);

            case TutorialCard.Equipment:
                if (!cardDB.equipments.TryPickRandom(e => e.name == slot.name, out EquipmentData eq)) break;
                if (eq.type == EquipmentType.Weapon)
                {
                    Card_Weapon weapon = Spawn<Card_Weapon>("Weapon", idx);
                    weapon.Setup(idx, eq);
                    return weapon;
                }
                Card_Shield shield = Spawn<Card_Shield>("Shield", idx);
                shield.Setup(idx, eq);
                return shield;

            case TutorialCard.Monster:
                if (!cardDB.monsters.TryPickRandom(m => m.name == slot.name, out MonsterData md)) break;
                Card_Monster monster = Spawn<Card_Monster>("Monster", idx);
                monster.Setup(idx, md, slot.count, noTrait: true);
                return monster;

            case TutorialCard.Potion:
                if (!cardDB.potions.TryPickRandom(p => p.name == slot.name, out PotionData pd)) break;
                Card_Potion potion = Spawn<Card_Potion>("Potion", idx);
                potion.Setup(idx, player.MaxHp, pd);
                return potion;

            case TutorialCard.CountTrap:
                if (!cardDB.countTraps.TryPickRandom(t => t.name == slot.name, out CountTrapData td)) break;
                Card_Trap_Count trap = Spawn<Card_Trap_Count>("TrapCount", idx);
                trap.Setup(idx, true, td, Mathf.Max(1, slot.count));   // 튜토리얼 동안 꺼지지 않게
                return trap;
        }

        Debug.LogWarning($"[CardManager] 튜토리얼 카드 '{slot.name}' ({slot.kind})를 CSV에서 찾지 못해 채움 카드로 대신합니다.");
        return SpawnFiller(idx);
    }

    // fromIdx 카드에서 dir 방향(보드 기준, y는 아래가 +)으로 화살 발사. 옆 칸에 도착하면 onHit
    public Tween ShootArrow(int fromIdx, Vector2Int dir, System.Action onHit)
    {
        AudioManager.Play(Sfx.Arrow);
        Vector2 d = new Vector2(dir.x, -dir.y);                        // 보드 y(아래 +) → UI y(위 +)
        Vector2 muzzle = Vector2.Scale(d, cardSize) * muzzleRatio;     // 발사구 위치 (카드 중심 기준)
        PlayPop(1, fromIdx, 0.3f, cards[fromIdx].PortraitOffset + muzzle);

        int x = fromIdx % width + dir.x, y = fromIdx / width + dir.y;
        bool inside = x >= 0 && x < width && y >= 0 && y < height;

        Vector2 center = cards[fromIdx].PortraitOffset;                    // 카드 중심 → 그림(발사기) 중심

        Vector2 from = slotPos[fromIdx] + center + muzzle;
        Vector2 to = inside
            ? slotPos[y * width + x] + center - Vector2.Scale(d, cardSize) * 0.1f   // 옆 카드의 같은 높이에 꽂힘
            : from + Vector2.Scale(d, cardSize) * 0.8f;                             // 보드 밖: 날아가다 사라짐

        Arrow arrow = PoolManager.Instance.GetFromPool<Arrow>("Arrow");
        arrow.transform.SetParent(boardArea, false);
        return arrow.Fly(from, to, cardSize.x * arrowSize, arrowDuration, inside ? onHit : null, !inside);
    }

    IEnumerator RunThen(IEnumerator routine, System.Action done)
    {
        yield return routine;
        done();
    }

    // 판 기록 (runs.csv): 끝난 직급, 근무 일수, 끝난 이유, 코인 등
    void LogRun(int severance, string reason)
    {
        GameManager gm = GameManager.Instance;
        RunLog.Run(gm.rank.ToString(), gm.BestRank.ToString(), gm.turns, reason, player.LastHitBy,
                   gm.coin, severance, gm.kills, exp, ExpToPromote,
                   examCount, examPassCount,
                   PerkManager.HasInstance ? PerkManager.Instance.OwnedCount : 0,
                   EndingManager.HasInstance ? EndingManager.Instance.OwnedCount : 0);
    }

    // 판 정산: 이번 판 코인 + 퇴직금을 바로 통장에 (게임 오버 연출 도중 게임을 꺼도 남게). 퇴직금은 연출에 보여 주려고 돌려줌
    int SettleRun()
    {
        PlayerData data = cardDB.PlayerOf(GameManager.Instance.rank);
        int severance = Mathf.RoundToInt(data.severance * (1f + PerkManager.Stat(PerkStat.SeveranceBonus)));   // 직급 퇴직금 × 재테크 퍽
        GameManager.Instance.Deposit(GameManager.Instance.coin + severance);
        return severance;
    }

    // 데모 종료: 판 정산(통장 입금 + 기록)을 하고 종료 패널을 띄운 뒤, 버튼으로 씬을 나갈 때까지 멈춰 둔다
    IEnumerator DemoEndRoutine()
    {
        inputLocked = true;
        PlayDungeonBgm();   // 보스 곡 끄고 던전 곡으로

        if (EndingManager.HasInstance) GameManager.Instance.EndRun();   // 근무 일수 기록 (게임 오버와 같은 순서)
        int severance = SettleRun();
        LogRun(severance, "DemoClear");

        yield return demoEndPanel.Play();
        yield return new WaitUntil(() => false);   // 이 뒤로 턴이 이어지지 않게 멈춤 (씬을 떠나면 같이 사라짐)
    }

    public void TestDemoEnd() => StartCoroutine(DemoEndRoutine());   // 테스트 버튼용

    // 방치 엔딩: 입력할 수 있는 상태에서 화면을 한 번도 안 만지고 idleLimit초가 지나면 해고
    void Update()
    {
        if (idleEnded || player == null || player.IsDead) return;
        if (EndingManager.HasInstance && EndingManager.Instance.IsOwned("idle")) return;   // 이미 모은 엔딩이면 방치해도 해고되지 않음

        // 연출·튜토리얼·말풍선·패널을 보는 중이면 세지 않고 처음부터
        if (inputLocked || clickFilter != null || IdleHold || !HasLayout) { idleTimer = 0f; return; }

        var pointer = UnityEngine.InputSystem.Pointer.current;   // 마우스·터치
        if (pointer != null && pointer.press.isPressed) { idleTimer = 0f; return; }   // 만지면 방치가 아님

        idleTimer += Time.unscaledDeltaTime;
        if (idleTimer < idleLimit) return;

        idleEnded = true;
        StartCoroutine(PlayIdleEnd());
    }

    // 방치로 해고: 죽지 않고 끝나는 게임 오버 (도장 = 퇴사)
    IEnumerator PlayIdleEnd()
    {
        inputLocked = true;
        PlayDungeonBgm();

        var newEndings = new List<EndingData>();
        if (EndingManager.HasInstance)
        {
            EndingManager.Instance.Unlock("idle");   // Endings.csv의 idle
            GameManager.Instance.EndRun();           // 경력 기록 (근무 일수, 최고 직급)
            newEndings.AddRange(EndingManager.Instance.RunUnlocked);
        }

        player.SetLastHit(DeathCause.None, null);   // 패널의 유형 칸 = 기타

        int severance = SettleRun();
        LogRun(severance, "Idle");   // 판 기록 (방치)

        if (gameOverCutscene == null) { Debug.Log("Idle"); yield break; }
        PlayerData data = cardDB.PlayerOf(GameManager.Instance.rank);
        StartCoroutine(gameOverCutscene.Play(player, data, severance, newEndings, EndingTab.퇴사));
    }

    public void TestIdleEnd()   // 테스트 버튼용
    {
        if (idleEnded || player == null) return;
        idleEnded = true;
        StartCoroutine(PlayIdleEnd());
    }

    void OnPlayerDead()
    {
        inputLocked = true;
        PlayDungeonBgm();   // 보스에게 졌어도 게임 오버부터는 던전 곡 (JobBoard로 가도 보스 곡이 안 이어짐)

        // 순직 엔딩 판정 → 이번 판에 모은 엔딩 전부(판 도중 + 방금)를 영수증으로
        var newEndings = new List<EndingData>();
        if (EndingManager.HasInstance)
        {
            EndingManager.Instance.ReportDeath(player.LastHit, player.LastHitBy);
            if (player.LastHit == DeathCause.Question)   // 골렘의 질문 카드에 죽어도 '면접 골렘 탈락' 엔딩
                EndingManager.Instance.ReportDeath(DeathCause.Boss, "Boss_Golem");
            GameManager.Instance.EndRun();   // 경력 기록 (근무 일수, 최고 직급)
            newEndings.AddRange(EndingManager.Instance.RunUnlocked);
        }

        int severance = SettleRun();   // 코인 + 퇴직금 바로 입금
        LogRun(severance, player.LastHit.ToString());   // 판 기록 (끝난 이유 = 마지막 피해 원인: Monster, Trap, Poison …)

        if (gameOverCutscene == null) { Debug.Log("Player Dead"); return; }

        PlayerData data = cardDB.PlayerOf(GameManager.Instance.rank);
        StartCoroutine(gameOverCutscene.Play(player, data, severance, newEndings));
    }


    // 승진 시험 기회를 다 써서 해고: 죽지 않고 끝나는 게임 오버 (도장 = 퇴사)
    public IEnumerator PlayFired()
    {
        firedPending = false;
        inputLocked = true;

        var newEndings = new List<EndingData>();
        if (EndingManager.HasInstance)
        {
            EndingManager.Instance.Report(EndingTab.퇴사, DeathCause.Exam);   // Endings.csv에서 퇴사 탭 + cause Exam인 엔딩 (지금은 dismissal)
            GameManager.Instance.EndRun();   // 경력 기록 (근무 일수, 최고 직급)
            newEndings.AddRange(EndingManager.Instance.RunUnlocked);
        }

        player.SetLastHit(DeathCause.Exam, null);   // 패널의 유형 칸 = 시험 탈락

        int severance = SettleRun();   // 코인 + 퇴직금 바로 입금
        LogRun(severance, "Fired");   // 판 기록 (해고)

        if (gameOverCutscene == null) { Debug.Log("Fired"); yield break; }
        PlayerData data = cardDB.PlayerOf(GameManager.Instance.rank);
        StartCoroutine(gameOverCutscene.Play(player, data, severance, newEndings, EndingTab.퇴사));
    }

    readonly HashSet<Card> replacing = new HashSet<Card>();   // 지금 사라지는 중인 카드 (두 번 처리 방지)

    // 카드를 그 자리에서 다른 카드로 바꾼다 (상자 열기 등). 플레이어는 이동하지 않음
    // spawn: 그 자리에 놓을 카드를 직접 정할 때 (비우면 SpawnAfter 규칙)
    public IEnumerator ReplaceCard(Card old, System.Func<int, Card> spawn = null)
    {
        int idx = old.Index;
        // 이미 보드에서 빠졌거나(다른 카드로 바뀜), 지금 사라지는 중이면 무시
        if (cards[idx] != old || !replacing.Add(old)) yield break;
        if (old is Card_Monster dead && dead.IsDead) GameManager.Instance.kills++;   // 보스 포함, 트랩으로 죽어도 집계
        bool bossAppear = spawn != null && spawn.Equals((System.Func<int, Card>)SpawnBoss);   // 보스로 바뀌는 중인가

        Sequence seq = DOTween.Sequence().SetLink(gameObject);
        old.transform.SetAsLastSibling();
        seq.Append(old.transform.DOScale(1.15f, 0.06f).SetEase(Ease.OutQuad));   // 순간 부풀었다가
        seq.Append(old.Vanish(vanishDuration));                                   // 펑 하고 사라지고
        seq.InsertCallback(0.06f, () =>
        {
            PlayPop(1, idx, 1.3f);          // 동시에 더 큰 팝 이펙트
            AudioManager.Play(bossAppear ? Sfx.PopBoss : Sfx.Pop);   // 보스가 나올 때는 다른 팝 소리
        });
        seq.InsertCallback(spawnDelay, () =>
        {
            cards[idx] = spawn != null ? spawn(idx) : SpawnAfter(old, idx);                    // 몬스터 → 코인, 상자 → 확률로 코인, 그 외 → 무작위
        });
        yield return seq.WaitForCompletion();

        // 사라진 카드는 풀에 반납
        old.Clicked -= OnCardClicked;
        PoolManager.Instance.TakeToPool<Card>(old.name, old);
        replacing.Remove(old);   // 풀에 돌아갔으니 다음에 다시 나와도 처리되게
        // 보스가 쓰러지면 남은 질문 카드도 모두 다른 카드로
        if (old is Card_Boss) yield return ClearQuestions();
        if (old is Card_Boss_Crusher && demoEndPanel != null) yield return DemoEndRoutine();   // 데모는 파쇄기까지
    }

    readonly List<Card> questions = new List<Card>();

    // 필드에 남은 질문 카드(플레이어만 공격하는 시한폭탄)를 모두 무작위 카드로 바꾼다
    IEnumerator ClearQuestions()
    {
        questions.Clear();
        foreach (Card c in cards)
            if (c is Card_Trap_Timer t && t.PlayerOnly) questions.Add(c);

        if (questions.Count == 0) yield break;
        yield return RemoveCards(questions);   // 동시에 펑 → 그 자리에 무작위 카드
    }

    // 터치한 카드를 제거하고, 플레이어와 그 뒤의 카드들이 한 칸씩 밀려 내려오고, 빈 끝 칸에 새 카드를 생성한다
    IEnumerator AdvanceRoutine(int target)
    {
        inputLocked = true;

        // 이동 방향
        int dx = target % width - playerIdx % width;
        int dy = target / width - playerIdx / width;

        // target에서 시작해 이동 방향의 반대쪽으로 보드 끝까지의 칸들
        // 예) 플레이어 5, 대상 8 (아래로): line = [8, 5, 2]
        line.Clear();
        int x = target % width, y = target / width;
        while (x >= 0 && x < width && y >= 0 && y < height)
        {
            line.Add(y * width + x);
            x -= dx;
            y -= dy;
        }

        // 1. 데이터를 먼저 갱신
        Card removed = cards[line[0]];

        Sequence seq = DOTween.Sequence().SetLink(gameObject);

        // 1) 대상 카드가 먼저 사라진다 (맨 위에 보이게)
        removed.transform.SetAsLastSibling();
        seq.Append(removed.Vanish(vanishDuration));

        // 2) 거의 다 사라질 즈음부터 플레이어와 뒤 카드들이 밀려온다
        float moveStart = vanishDuration * 0.7f;
        seq.InsertCallback(moveStart, () =>
        {
            player.transform.SetAsLastSibling();   // 이동 중엔 플레이어가 위에
            AudioManager.Play(Sfx.CardMove);
        });

        for (int k = 0; k < line.Count - 1; k++)
        {
            Card c = cards[line[k + 1]];   // 한 칸 뒤의 카드가
            cards[line[k]] = c;            // 앞 칸으로 이동
            c.SetIndex(line[k]);
            seq.Insert(moveStart, c.MoveTo(slotPos[line[k]], moveDuration));
        }

        int emptyIdx = line[line.Count - 1];   // 마지막으로 비게 된 칸
        cards[emptyIdx] = null;

        float popTime = moveStart + moveDuration * 0.5f;
        seq.InsertCallback(popTime, () =>
        {
            PlayPop(1, emptyIdx);            // 팝 이펙트 먼저 재생
            AudioManager.Play(Sfx.Pop);
        });
        seq.InsertCallback(popTime + spawnDelay, () =>
        {
            cards[emptyIdx] = SpawnRandom(emptyIdx);   // 딜레이 후 카드 생성 + 배열 등록
        });

        playerIdx = target;

        // 2. 연출이 끝나길 기다린다
        yield return seq.WaitForCompletion();

        // 3. 제거된 카드를 풀에 반납
        removed.Clicked -= OnCardClicked;
        PoolManager.Instance.TakeToPool<Card>(removed.name, removed); // TODO: 카드 종류 많아지면 고치기

        inputLocked = false;

        if (pendingLayout)
        {
            pendingLayout = false;
            Layout();
        }
    }

    // ----------------- 테스트 -----------------

    // 테스트: 스프라이트 이름(rustySword)이나 장비 이름(녹슨 검)으로 바로 장착
    public void TestEquip(string key)
    {
        if (inputLocked || player == null) return;
        if (!cardDB.equipments.TryPickRandom(e => e.ID == key || e.name == key, out EquipmentData eq))
        {
            Debug.LogWarning($"[CardManager 테스트] 장비를 찾을 수 없습니다: {key}");
            return;
        }

        if (eq.type == EquipmentType.Weapon) player.EquipWeapon(eq, eq.Durability, eq.Dmg);
        else player.EquipShield(eq, eq.Def);
        player.TickEquipment();   // 장착한 턴이 끝난 것처럼 처리 (실제 게임과 같게)
    }

    public void TestHitAllMonsters(int dmg = 99)
    {
        if (inputLocked) return;   // 연출 중에는 무시
        StartCoroutine(TestHitAllMonstersRoutine(dmg));
    }

    // 버튼 옆 ▶를 펼쳐 층을 입력하고 누르면 판과 함께 from층 → to층 (직급은 그대로, 바탕색은 다음 직급 던전 색)
    public void TestDescend(int from = 3, int to = -3)
    {
        if (inputLocked) return;
        StartCoroutine(TestElevatorRoutine(from, to));
    }

    IEnumerator TestElevatorRoutine(int from, int to)
    {
        inputLocked = true;
        Rank r = GameManager.Instance.rank;
        Color bg = cardDB.DungeonOf((Rank)((int)r + 1)).BgColor;   // 다음 직급 던전 색 (없으면 지금 던전 색)
        yield return ElevatorRoutine(cardDB.PlayerOf(r), from, to, bg);
        inputLocked = false;
    }

    IEnumerator TestHitAllMonstersRoutine(int dmg)
    {
        inputLocked = true;

        List<Card> dead = new List<Card>();
        foreach (Card c in cards)
            if (c is Card_Monster && HitCard(c, dmg)) dead.Add(c);   // 플레이어와 다른 카드는 건드리지 않음

        yield return new WaitForSeconds(0.35f);   // 피격 연출
        yield return RemoveCards(dead);           // 죽은 몬스터 → 코인 카드
        yield return CheckCoinLines();            // 줄이 모두 노란 코인이면 파란 코인으로

        inputLocked = false;
    }
}
