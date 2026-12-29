using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

// 엔딩 수집(퇴직증명서) 관리: 모은 엔딩, 승진 확률 보너스 합계, 조건 횟수, 저장
//   순직: ReportDeath(원인, 대상) → cause가 같고 target이 맞는(비어 있으면 아무나) 엔딩을 모두 수집
//   퇴사·특수: AddCount(id) → 이번 판 횟수가 count 이상이면 수집 / 조건 없이 바로 주려면 Unlock(id)
//   보너스: 모은 엔딩의 bonus 합 → CardManager.PromotionChance가 읽음
//   저장: persistentDataPath/endings.json (모은 엔딩 id). 나중에 ES3로 교체
// 씬이 바뀌어도 유지된다
public class EndingManager : PersistentSingleton<EndingManager>
{
    [Title("데이터")]
    [SerializeField, Required] CardDatabase db;

    [Title("유형 (사망 원인별 글. 인사기록카드와 엔딩 상세 패널에 표시)")]
    [SerializeField] string typeMonster = "업무상 재해";
    [SerializeField] string typeBoss = "상사와의 갈등";
    [SerializeField] string typeTrap = "안전사고";
    [SerializeField] string typePoison = "과로";
    [SerializeField] string typeQuestion = "면접 탈락";
    [SerializeField] string typeNpc = "카페인 과다";
    [SerializeField] string typeExam = "시험 탈락";
    [SerializeField] string typeNone = "기타";   // 죽지 않은 엔딩 (퇴사, 특수)

    const string OwnedKey = "endings.owned";   // 저장 key (GameManager 저장 창구에 보관)
    const string UnseenKey = "endings.unseen"; // 모았지만 아직 안 눌러 본 엔딩
    readonly HashSet<string> unseen = new HashSet<string>();

    readonly Dictionary<string, EndingData> byId = new Dictionary<string, EndingData>();
    readonly HashSet<string> owned = new HashSet<string>();
    readonly Dictionary<string, int> runCounts = new Dictionary<string, int>();   // 이번 판 조건 횟수 (저장 안 함)
    readonly List<EndingData> justUnlocked = new List<EndingData>();             // 방금 모은 엔딩 (호출할 때마다 새로)
    readonly List<EndingData> runUnlocked = new List<EndingData>();   // 이번 판에 새로 모은 엔딩 (게임 오버 영수증용)

    public event Action Changed;   // 새 엔딩을 모으면 (승진 확률, 뱃지, 패널 갱신용)

    public IReadOnlyList<EndingData> All => db.endings.rows;   // CSV 순서 그대로 (패널 표시 순서)
    public int OwnedCount => owned.Count;
    public int TotalCount => byId.Count;
    public float TotalBonus { get; private set; }
    public bool IsOwned(string id) => owned.Contains(id);
    public IReadOnlyList<EndingData> RunUnlocked => runUnlocked;   // 이번 판에 모은 순서대로
    public bool IsNew(string id) => unseen.Contains(id);
    public bool HasNew => unseen.Count > 0;   // 안 눌러 본 카드가 있는지

    // 카드를 눌러 봤으면 NEW 해제
    public void MarkSeen(string id)
    {
        if (!unseen.Remove(id)) return;
        Save();
        Changed?.Invoke();   // 사원증 알림 다시 확인
    }

    // 게임에서 읽는 곳 (EndingManager가 없어도 안전하게 0)
    public static float Bonus => HasInstance ? Instance.TotalBonus : 0f;

    // 원인 → 유형 글 (EndingManager가 없으면 빈칸)
    public static string TypeOf(DeathCause cause) => HasInstance ? Instance.Type(cause) : "";

    public string Type(DeathCause cause)
    {
        switch (cause)
        {
            case DeathCause.Monster: return typeMonster;
            case DeathCause.Boss: return typeBoss;
            case DeathCause.Trap: return typeTrap;
            case DeathCause.Poison: return typePoison;
            case DeathCause.Question: return typeQuestion;
            case DeathCause.Npc: return typeNpc;
            case DeathCause.Exam: return typeExam;
            default: return typeNone;
        }
    }

    protected override void Awake()
    {
        base.Awake();
        if (Instance != this) return;   // 중복이라 지워지는 쪽

        BuildIndex();
        Load();
    }

    // ───────── 수집 ─────────

    public IReadOnlyList<EndingData> ReportDeath(DeathCause cause, string target) => Report(EndingTab.순직, cause, target);

    // tab + cause가 맞고 target이 맞는(비어 있으면 아무나) 엔딩 해금
    //   순직: ReportDeath / 승진 시험 기회 소진 해고: Report(EndingTab.퇴사, DeathCause.Exam)
    public IReadOnlyList<EndingData> Report(EndingTab tab, DeathCause cause, string target = null)
    {
        justUnlocked.Clear();
        foreach (EndingData e in byId.Values)
        {
            if (e.tab != tab || e.cause != cause) continue;
            if (!string.IsNullOrEmpty(e.target) && e.target != target) continue;   // target이 비어 있으면 그 원인 전체
            TryAdd(e);
        }
        Commit();
        return justUnlocked;
    }

    // 퇴사·특수: 조건이 한 번 일어날 때마다 호출 (예: AddCount("coffee")) → 이번 판 횟수가 count 이상이면 수집
    public IReadOnlyList<EndingData> AddCount(string id, int amount = 1)
    {
        justUnlocked.Clear();
        if (!byId.TryGetValue(id, out EndingData e))
        {
            Debug.LogError($"[EndingManager] '{id}' 엔딩이 Endings.csv에 없습니다.");
            return justUnlocked;
        }

        runCounts.TryGetValue(id, out int n);
        n += amount;
        runCounts[id] = n;

        if (n >= Mathf.Max(1, e.count)) TryAdd(e);
        Commit();
        return justUnlocked;
    }

    // 퇴사·특수: 값이 count 이상이면 수집 (예: 누적 근무 일수, 이번 판에 번 코인). count는 Endings.csv의 count 열
    //   이미 모았거나 아직 모자라면 아무 일도 없다 (매 턴 불러도 안전)
    public void CheckReach(string id, int value)
    {
        if (owned.Contains(id)) return;
        if (!byId.TryGetValue(id, out EndingData e))
        {
            Debug.LogError($"[EndingManager] '{id}' 엔딩이 Endings.csv에 없습니다.");
            return;
        }
        if (value < Mathf.Max(1, e.count)) return;

        justUnlocked.Clear();
        TryAdd(e);
        Commit();
    }

    // 조건 없이 바로 수집 (새로 모았으면 true)
    public bool Unlock(string id)
    {
        justUnlocked.Clear();
        if (!byId.TryGetValue(id, out EndingData e))
        {
            Debug.LogError($"[EndingManager] '{id}' 엔딩이 Endings.csv에 없습니다.");
            return false;
        }
        TryAdd(e);
        Commit();
        return justUnlocked.Count > 0;
    }

    // 재입사할 때: 이번 판 횟수와 이번 판에 모은 목록 초기화 (모은 엔딩 자체는 그대로)
    public void ResetRunCounts()
    {
        runCounts.Clear();
        runUnlocked.Clear();
    }

    // ───────── 내부 ─────────

    void TryAdd(EndingData e)
    {
        if (!owned.Add(e.id)) return;   // 이미 모은 엔딩
        justUnlocked.Add(e);
        runUnlocked.Add(e);
        unseen.Add(e.id);
    }

    void Commit()
    {
        if (justUnlocked.Count == 0) return;
        AudioManager.Play(Sfx.EndingUnlock);   // 새 엔딩을 얻는 순간
        Recalc();
        Save();
        Changed?.Invoke();
    }

    void BuildIndex()
    {
        byId.Clear();
        foreach (EndingData e in db.endings.rows)
        {
            if (string.IsNullOrEmpty(e.id)) { Debug.LogError($"[EndingManager] id가 빈 엔딩이 있습니다: {e.name}"); continue; }
            if (byId.ContainsKey(e.id)) { Debug.LogError($"[EndingManager] 같은 id가 두 번 있습니다: {e.id}"); continue; }
            byId.Add(e.id, e);
        }
    }

    void Recalc()
    {
        float sum = 0f;
        foreach (string id in owned)
            if (byId.TryGetValue(id, out EndingData e)) sum += e.Bonus;
        TotalBonus = sum;
    }

    void Load()
    {
        owned.Clear();
        foreach (string id in GameManager.LoadValue(OwnedKey, new List<string>()))
            if (byId.ContainsKey(id)) owned.Add(id);   // CSV에서 지워진 엔딩은 무시

        unseen.Clear();
        foreach (string id in GameManager.LoadValue(UnseenKey, new List<string>()))
            if (owned.Contains(id)) unseen.Add(id);
        Recalc();
    }

    void Save()
    {
        GameManager.SaveValue(OwnedKey, new List<string>(owned));
        GameManager.SaveValue(UnseenKey, new List<string>(unseen));
    }

    // ───────── 테스트 (인스펙터) ─────────

    [ShowInInspector, ReadOnly, Title("현재 상태 (플레이 중)")] string CountView => $"{OwnedCount} / {TotalCount}";
    [ShowInInspector, ReadOnly] string BonusView => $"+{TotalBonus * 100f:0}%";
    [ShowInInspector, ReadOnly] List<string> OwnedView => new List<string>(owned);
    [ShowInInspector, ReadOnly] Dictionary<string, int> RunCountView => new Dictionary<string, int>(runCounts);

    public void TestUnlock(string id)
    {
        Debug.Log(Unlock(id) ? $"[EndingManager] {id} 수집 (보너스 +{TotalBonus * 100f:0}%)" : $"[EndingManager] {id}: 이미 모았거나 없음");
    }

    public void ResetSave()
    {
        owned.Clear();
        unseen.Clear();
        runCounts.Clear();
        runUnlocked.Clear();
        Recalc();
        Save();
        Changed?.Invoke();
        Debug.Log("[EndingManager] 모은 엔딩을 초기화했습니다.");
    }
}