using DG.Tweening;
using Redcode.Pools;
using Sirenix.OdinInspector;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.LowLevel;

public class CardManager : Singleton<CardManager>
{
    [Title("UI")]
    [SerializeField] HandUI weaponHandUI;   // 왼손 (무기)
    [SerializeField] HandUI shieldHandUI;   // 오른손 (방패)
    [SerializeField] XPBar xpBar;
    [SerializeField] BuffUI buffUI;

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
    [SerializeField] Color damageColor = new Color(0.910f, 0.231f, 0.231f);   // Res64 #E83B3B
    [SerializeField] Color healColor = new Color(0.118f, 0.737f, 0.451f);     // Res64 #1EBC73 (회복)
    [SerializeField] Color poisonColor = new Color(0.565f, 0.369f, 0.663f);   // Res64 #905EA9 (독)
    [SerializeField] Color repairColor = new Color(0.969f, 0.588f, 0.090f);   // Res64 #F79617 (수리)

    [Title("카드 생성")]
    [SerializeField] CardSpawnTable spawnTable;

    [Title("카드 DB")]
    [SerializeField, Required] CardDatabase cardDB;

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
    public event System.Action<Rect> BoardLaidOut;

    bool built;
    readonly List<int> line = new List<int>();
    readonly int[] typeCounts = new int[System.Enum.GetValues(typeof(CardType)).Length];   // 종류별 장수 계산용 (재사용)

    private void Start()
    {
        BuildBoard();
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();   // 싱글톤의 Instance 정리

        if (areaNotifier != null) areaNotifier.SizeChanged -= OnBoardAreaChanged;

        if (cards == null) return;
        foreach (Card card in cards)
            if (card != null) card.Clicked -= OnCardClicked;
    }

    void BuildBoard()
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
            if (i != playerIdx) cards[i] = SpawnRandom(i);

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
        CardType type = spawnTable != null ? PickType(idx) : CardType.Monster;
        for (int i = 0; i < 10 && type == exclude; i++)   // 제외 종류면 다시 뽑기
            type = PickType(idx);
        if (type == exclude) type = CardType.Monster;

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

            // TODO: 새 카드 타입을 만들면 여기에 case를 추가
            //   case CardType.Trap: return SpawnTrap(idx);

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

    Card_Player SpawnPlayer(int idx)
    {
        int level = GameManager.Instance.lv;

        if (!cardDB.players.TryFindMax(p => p.minLv <= level, p => p.minLv, out PlayerData data))
        {
            Debug.LogError($"[CardManager] 레벨 {level}에 맞는 플레이어 데이터가 없습니다.");
            data = new PlayerData { job = "???", hp = 10, dmg = 2 };
        }

        Card_Player card = Spawn<Card_Player>("Player", idx);
        card.Setup(idx, data);
        return card;
    }

    Card_Monster SpawnMonster(int idx)
    {
        int level = GameManager.Instance.lv;

        // 플레이어 레벨이 minLv 이상, maxLv 이하인 몬스터만 후보
        if (!cardDB.monsters.TryPickRandom(m => level >= m.minLv && level <= m.maxLv, out MonsterData data))
        {
            Debug.LogWarning($"[CardManager] 레벨 {level}에 맞는 몬스터가 없습니다. 제한 없이 뽑습니다.");

            if (!cardDB.monsters.TryPickRandom(out data))
            {
                Debug.LogError("[CardManager] 몬스터 데이터가 비어 있습니다.");
                data = new MonsterData { name = "???", hp = 1 };
            }
        }

        Card_Monster card = Spawn<Card_Monster>("Monster", idx);
        card.Setup(idx, data);
        return card;
    }

    Card SpawnEquipment(int idx)
    {
        // TODO: 메인화면에서 해금한 장비만 후보
        if (!cardDB.equipments.TryPickRandom(out EquipmentData data))
        {
            Debug.LogWarning("[CardManager] 해금된 장비가 없어서 몬스터를 생성합니다.");
            return null;
        }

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

    // 아이템: 종류별 카드 중 하나를 생성 (지금은 포션만)
    // 모루, 고철, 폭탄을 만들면 여기서 무작위로 고르게 늘리면 된다
    Card SpawnItem(int idx)
    {
        switch (Random.Range(0, 2))   // 0: 포션, 1: 수리
        {
            case 0:
                Card_Potion potion = Spawn<Card_Potion>("Potion", idx);
                potion.Setup(idx, player.MaxHp);   // 포션 종류와 수치는 생성할 때 무작위
                return potion;

            default:
                Card_Repair repair = Spawn<Card_Repair>("Repair", idx);
                repair.Setup(idx);                 // 모루/망치와 수리량은 생성할 때 무작위
                return repair;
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
        ShowPopup($"-{dmg}", damageColor, target.Index);
    }

    public void PlayHealFx(Card target, int amount)
    {
        if (amount > 0) ShowPopup($"+{amount}", healColor, target.Index);   // 체력이 가득이면 안 띄움
    }

    public void PlayPoisonFx(Card target, int amount)
    {
        ShowPopup($"-{amount}", poisonColor, target.Index);
    }

    public void PlayRepairFx(Card target, int amount)
    {
        if (amount > 0) ShowPopup($"+{amount}", repairColor, target.Index);
    }

    // 몬스터 처치: 카드 자리에서 경험치 젬이 흩어져 나와 레벨 별로 빨려 들어간다
    public void PlayExpGems(Card from, int count)
    {
        if (xpBar == null || count <= 0) return;
        xpBar.PlayGems(from.transform.position, count, cardSize.x * 0.45f);   // 카드 크기에 맞춰 흩어지는 범위
    }

    // ───────── 레이아웃 ─────────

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

        StartCoroutine(InteractRoutine(clicked));
    }

    // 터치한 카드와의 상호작용을 처리한 뒤, 이동이 필요하면 AdvanceRoutine으로 넘어간다
    IEnumerator InteractRoutine(Card target)
    {
        inputLocked = true;

        /// 플레이어는 항상 가려는 방향을 보고, 대상은 FacesPlayer가 true값이면 플레이어를 마주본다 (좌우에 있을 때만)
        int dx = target.Index % width - playerIdx % width;   // 플레이어 → 대상
        if (dx != 0 && target.TurnsPlayer)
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
        if (player.IsDead)
        {
            OnPlayerDead();
            yield break;
        }

        // 카드 종류별 상호작용은 각 카드가 처리한다
        yield return target.OnInteract(player, this);

        if (player.IsDead)
        {
            OnPlayerDead();
            yield break;   // inputLocked 유지 (게임 오버 상태)
        }

        if (!target.AdvanceAfterInteract)
        {
            inputLocked = false;   // 이동하지 않는 카드: 바로 다음 입력을 받는다
            yield break;
        }

        yield return AdvanceRoutine(target.Index);
    }

    void OnPlayerDead()
    {
        // TODO: 게임 오버 처리 (결과 화면, 재시작 등)
        Debug.Log("Player Dead");
    }

    // 카드를 그 자리에서 다른 카드로 바꾼다 (상자 열기 등). 플레이어는 이동하지 않음
    public IEnumerator ReplaceCard(Card old)
    {
        int idx = old.Index;

        Sequence seq = DOTween.Sequence().SetLink(gameObject);
        old.transform.SetAsLastSibling();
        seq.Append(old.transform.DOScale(1.15f, 0.06f).SetEase(Ease.OutQuad));   // 순간 부풀었다가
        seq.Append(old.Vanish(vanishDuration));                                   // 펑 하고 사라지고
        seq.InsertCallback(0.06f, () => PlayPop(1, idx, 1.3f));                   // 동시에 더 큰 팝 이펙트
        seq.InsertCallback(spawnDelay, () =>
        {
            cards[idx] = SpawnRandom(idx, old.Type);              // 같은 자리에 새 카드 (같은 종류 제외)
        });
        yield return seq.WaitForCompletion();

        // 사라진 카드는 풀에 반납
        old.Clicked -= OnCardClicked;
        PoolManager.Instance.TakeToPool<Card>(old.name, old);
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
        seq.InsertCallback(moveStart, () => player.transform.SetAsLastSibling());   // 이동 중엔 플레이어가 위에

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
        seq.InsertCallback(popTime, () => PlayPop(1, emptyIdx));   // 팝 이펙트 먼저 재생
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
}
