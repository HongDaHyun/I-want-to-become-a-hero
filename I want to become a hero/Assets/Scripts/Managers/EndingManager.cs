using System;
using System.Collections.Generic;
using System.IO;
using Sirenix.OdinInspector;
using UnityEngine;

// 엔딩 수집(퇴사 기록부) 관리: 모은 엔딩, 승진 확률 보너스 합계, 조건 횟수, 저장
//   순직: ReportDeath(원인, 대상) → cause가 같고 target이 맞는(비어 있으면 아무나) 엔딩을 모두 수집
//   퇴사·특수: AddCount(id) → 이번 판 횟수가 count 이상이면 수집 / 조건 없이 바로 주려면 Unlock(id)
//   보너스: 모은 엔딩의 bonus 합 → CardManager.PromotionChance가 읽음
//   저장: persistentDataPath/endings.json (모은 엔딩 id). 나중에 ES3로 교체
// 씬이 바뀌어도 유지된다
public class EndingManager : PersistentSingleton<EndingManager>
{
    [Title("데이터")]
    [SerializeField, Required] CardDatabase db;
    [SerializeField] string saveFile = "endings.json";

    [Title("유형 (사망 원인별 글. 인사기록카드와 엔딩 상세 패널에 표시)")]
    [SerializeField] string typeMonster = "업무상 재해";
    [SerializeField] string typeBoss = "상사와의 갈등";
    [SerializeField] string typeTrap = "안전사고";
    [SerializeField] string typePoison = "과로";
    [SerializeField] string typeQuestion = "면접 탈락";
    [SerializeField] string typeNpc = "카페인 과다";
    [SerializeField] string typeExam = "시험 탈락";
    [SerializeField] string typeNone = "기타";   // 죽지 않은 엔딩 (퇴사, 특수)

    // 엔딩을 처음 모았을 때의 기록 (상세 패널의 성명: "인턴 용사")
    [Serializable]
    public class Record
    {
        public string id;
        public Rank rank;      // 그때 직급
        public string hero;    // 그때 플레이어 이름
    }

    [Serializable]
    class SaveData
    {
        public List<string> owned = new List<string>();
        public List<Record> records = new List<Record>();
    }

    readonly Dictionary<string, EndingData> byId = new Dictionary<string, EndingData>();
    readonly HashSet<string> owned = new HashSet<string>();
    readonly Dictionary<string, Record> records = new Dictionary<string, Record>();
    readonly Dictionary<string, int> runCounts = new Dictionary<string, int>();   // 이번 판 조건 횟수 (저장 안 함)
    readonly List<EndingData> justUnlocked = new List<EndingData>();             // 방금 모은 엔딩 (호출할 때마다 새로)
    readonly List<EndingData> runUnlocked = new List<EndingData>();   // 이번 판에 새로 모은 엔딩 (게임 오버 영수증용)

    public event Action Changed;   // 새 엔딩을 모으면 (승진 확률, 뱃지, 패널 갱신용)

    public IReadOnlyList<EndingData> All => db.endings.rows;   // CSV 순서 그대로 (패널 표시 순서)
    public int OwnedCount => owned.Count;
    public bool TryGetRecord(string id, out Record record) => records.TryGetValue(id, out record);
    public int TotalCount => byId.Count;
    public float TotalBonus { get; private set; }
    public bool IsOwned(string id) => owned.Contains(id);
    public IReadOnlyList<EndingData> RunUnlocked => runUnlocked;   // 이번 판에 모은 순서대로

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

    string SavePath => Path.Combine(Application.persistentDataPath, saveFile);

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

        GameManager gm = GameManager.HasInstance ? GameManager.Instance : null;
        records[e.id] = new Record
        {
            id = e.id,
            rank = gm != null ? gm.rank : Rank.인턴,
            hero = gm != null ? gm.heroName : "용사",
        };

        justUnlocked.Add(e);
        runUnlocked.Add(e);
    }

    void Commit()
    {
        if (justUnlocked.Count == 0) return;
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
        SaveData save = new SaveData();
        if (File.Exists(SavePath))
        {
            try { save = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath)) ?? new SaveData(); }
            catch (Exception e) { Debug.LogError($"[EndingManager] 저장 파일을 읽지 못했습니다: {e.Message}"); }
        }

        owned.Clear();
        foreach (string id in save.owned)
            if (byId.ContainsKey(id)) owned.Add(id);   // CSV에서 지워진 엔딩은 무시


        records.Clear();
        foreach (Record r in save.records)
            if (r != null && owned.Contains(r.id)) records[r.id] = r;   // 모은 엔딩의 기록만

        Recalc();
    }

    void Save()
    {
        SaveData save = new SaveData
        {
            owned = new List<string>(owned),
            records = new List<Record>(records.Values),
        };
        File.WriteAllText(SavePath, JsonUtility.ToJson(save, true));
    }

    // ───────── 테스트 (인스펙터) ─────────

    [ShowInInspector, ReadOnly, Title("현재 상태 (플레이 중)")] string CountView => $"{OwnedCount} / {TotalCount}";
    [ShowInInspector, ReadOnly] string BonusView => $"+{TotalBonus * 100f:0}%";
    [ShowInInspector, ReadOnly] List<string> OwnedView => new List<string>(owned);
    [ShowInInspector, ReadOnly] Dictionary<string, int> RunCountView => new Dictionary<string, int>(runCounts);

    [Button("테스트: 엔딩 수집"), EnableIf("@UnityEngine.Application.isPlaying")]
    void TestUnlock(string id)
    {
        Debug.Log(Unlock(id) ? $"[EndingManager] {id} 수집 (보너스 +{TotalBonus * 100f:0}%)" : $"[EndingManager] {id}: 이미 모았거나 없음");
    }

    [Button("테스트: 저장 초기화"), EnableIf("@UnityEngine.Application.isPlaying")]
    void TestResetSave()
    {
        owned.Clear();
        records.Clear();
        runCounts.Clear();
        runUnlocked.Clear();
        Recalc();
        Save();
        Changed?.Invoke();
        Debug.Log("[EndingManager] 모은 엔딩을 초기화했습니다.");
    }
}