#if UNITY_EDITOR
using Sirenix.OdinInspector;
using UnityEngine;

// 모든 테스트 버튼 모음 (GameManager 인스펙터에서 한꺼번에 누른다)
//   실제 동작은 각 클래스의 public Test... 메서드가 하고, 여기는 버튼과 대상 찾기만 한다
//   GameManager는 모든 씬에 있으므로, 대상이 없는 씬에서 누르면 경고만 띄운다
//   에디터 전용이라 빌드에는 포함되지 않는다
public partial class GameManager
{
    const string GSave = "테스트 · 저장·통장";
    const string GGame = "테스트 · 인게임";
    const string GUi = "테스트 · UI 연출";
    const string Playing = "@UnityEngine.Application.isPlaying";

    static T Find<T>() where T : UnityEngine.Object
    {
        T found = UnityEngine.Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);   // 꺼져 있는 오브젝트(안개 등)도 찾음
        if (found == null) Debug.LogWarning($"[GameManager 테스트] 이 씬에 {typeof(T).Name}이(가) 없습니다.");
        return found;
    }

    // ───────── 저장 / 통장 ─────────

    [Button("경력 초기화"), FoldoutGroup(GSave), EnableIf(Playing)]
    void TestResetCareer()
    {
        totalDays = 0;
        bestRank = Rank.인턴;
        Save();
    }

    [Button("돈 초기화"), FoldoutGroup(GSave), EnableIf(Playing)]
    void TestResetBank()
    {
        bank = 0;
        Save();
        BankChanged?.Invoke();
    }

    [Button("입금 100"), FoldoutGroup(GSave), EnableIf(Playing)]
    void TestDeposit() => Deposit(100);

    [Button("인트로 다시 보기"), FoldoutGroup(GSave), EnableIf(Playing)]
    void TestResetIntro()
    {
        introDone = false;
        Save();
    }

    [Button("카드 설명 다시 보기"), FoldoutGroup(GSave), EnableIf(Playing)]
    void TestResetCardInfo() => CardManager.ResetSeenInfo();

    [Button("데모 종료 보기")]
    void TestDemoEnd()
    {
        CardManager cm = Find<CardManager>();
        if (cm != null) cm.TestDemoEnd();
    }

    [Button("퍽 노드 구매"), FoldoutGroup(GSave), EnableIf(Playing)]
    void TestBuyPerk(string id)
    {
        if (PerkManager.HasInstance) PerkManager.Instance.TestBuy(id);
        else Debug.LogWarning("[GameManager 테스트] 이 씬에 PerkManager가 없습니다.");
    }

    [Button("엔딩 수집"), FoldoutGroup(GSave), EnableIf(Playing)]
    void TestUnlockEnding(string id)
    {
        if (EndingManager.HasInstance) EndingManager.Instance.TestUnlock(id);
        else Debug.LogWarning("[GameManager 테스트] 이 씬에 EndingManager가 없습니다.");
    }

    [Button("모든 저장 초기화 (통장·경력·인트로·퍽·엔딩)"), FoldoutGroup(GSave), EnableIf(Playing)]
    void TestResetAllSaves()
    {
        DeleteAllSaves();
        bank = 0;
        totalDays = 0;
        bestRank = Rank.인턴;
        introDone = false;
        BankChanged?.Invoke();
        if (PerkManager.HasInstance) PerkManager.Instance.ResetSave();
        if (EndingManager.HasInstance) EndingManager.Instance.ResetSave();
        Debug.Log("[GameManager 테스트] 모든 저장을 초기화했습니다.");
    }

    [Button("저장 폴더 열기"), FoldoutGroup(GSave)]
    void OpenSaveFolder()
    {
        Debug.Log($"[저장] {Application.persistentDataPath}");
        UnityEditor.EditorUtility.RevealInFinder(Application.persistentDataPath + "/");
    }

    // ───────── 인게임 ─────────

    [Button("장비 바로 장착"), FoldoutGroup(GGame), EnableIf(Playing)]
    void TestEquip(string id = "rustySword")
    {
        if (CardManager.HasInstance) CardManager.Instance.TestEquip(id);
        else Debug.LogWarning("[GameManager 테스트] 이 씬에 CardManager가 없습니다.");
    }

    [Button("모든 몬스터에게 피해"), FoldoutGroup(GGame), EnableIf(Playing)]
    void TestHitAllMonsters(int dmg = 99)
    {
        if (CardManager.HasInstance) CardManager.Instance.TestHitAllMonsters(dmg);
        else Debug.LogWarning("[GameManager 테스트] 이 씬에 CardManager가 없습니다.");
    }

    // 버튼 옆 ▶를 펼쳐 층을 입력하고 누르면 판과 함께 from층 → to층 (직급은 그대로)
    [Button("엘리베이터 테스트 (같은 직급)"), FoldoutGroup(GGame), EnableIf(Playing)]
    void TestDescend(int from = 3, int to = -3)
    {
        if (CardManager.HasInstance) CardManager.Instance.TestDescend(from, to);
        else Debug.LogWarning("[GameManager 테스트] 이 씬에 CardManager가 없습니다.");
    }

    // 판은 안 움직이고 엘리베이터 연출만
    [Button("엘리베이터 테스트 (판 없이)"), FoldoutGroup(GGame), EnableIf(Playing)]
    void TestRide(int from = 3, int to = -3)
    {
        ElevatorRide ride = Find<ElevatorRide>();
        if (ride != null) ride.TestRide(from, to);
    }

    // 경험치 바를 가득 채움 → 다음에 새 카드가 생길 때 인사담당 등장
    [Button("경험치 가득 채우기"), FoldoutGroup(GGame), EnableIf(Playing)]
    void TestFillExp()
    {
        if (!CardManager.HasInstance) { Debug.LogWarning("[GameManager 테스트] 이 씬에 CardManager가 없습니다."); return; }
        CardManager cm = CardManager.Instance;
        cm.AddExp(cm.ExpToPromote);
    }

    [Button("안개 켜기"), FoldoutGroup(GGame), EnableIf(Playing)]
    void TestFogOn()
    {
        FogOfWar fog = Find<FogOfWar>();
        if (fog != null) fog.SetOn(true);
    }

    [Button("안개 끄기"), FoldoutGroup(GGame), EnableIf(Playing)]
    void TestFogOff()
    {
        FogOfWar fog = Find<FogOfWar>();
        if (fog != null) fog.SetOn(false);
    }

    // ───────── UI 연출 ─────────

    [Button("코인 30 날리기"), FoldoutGroup(GUi), EnableIf(Playing)]
    void TestCoins()
    {
        CoinBagUI ui = Find<CoinBagUI>();
        if (ui != null) ui.TestCoins();
    }

    [Button("경험치 젬 5개"), FoldoutGroup(GUi), EnableIf(Playing)]
    void TestGems()
    {
        XPBar bar = Find<XPBar>();
        if (bar != null) bar.TestGems();
    }

    [Button("통장 5코인 쓰기 연출"), FoldoutGroup(GUi), EnableIf(Playing)]
    void TestSpend()
    {
        BankWalletUI ui = Find<BankWalletUI>();
        if (ui != null) ui.TestSpend();
    }

    [Button("구직 신문 다시 찍기"), FoldoutGroup(GUi), EnableIf(Playing)]
    void TestPublishNews()
    {
        JobBoard board = Find<JobBoard>();
        if (board != null) board.TestPublish();
    }
}
#endif