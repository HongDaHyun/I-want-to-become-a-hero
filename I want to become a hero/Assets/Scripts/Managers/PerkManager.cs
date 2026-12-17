using System;
using System.Collections.Generic;
using System.IO;
using Sirenix.OdinInspector;
using UnityEngine;

// 퍽트리(스펙업) 관리: 통장 코인, 보유 노드, 효과 합산, 저장
//   상태: 노드마다 보유 / 구매 가능 / 잠김
//   효과: 보유 노드의 stat·value를 능력치별로 합산해 둔다 → 게임은 Stat(종류)만 읽는다
//   저장: persistentDataPath/perks.json (통장 + 보유 노드 id)
// 씬이 바뀌어도 유지된다. 게임 씬과 퍽트리 씬 양쪽에 두면 먼저 생긴 것만 남는다
public class PerkManager : PersistentSingleton<PerkManager>
{
    [Title("데이터")]
    [SerializeField, Required] CardDatabase db;
    [SerializeField] string saveFile = "perks.json";

    [Serializable]
    class SaveData
    {
        public List<string> owned = new List<string>();
    }

    SaveData save = new SaveData();

    readonly Dictionary<string, PerkData> byId = new Dictionary<string, PerkData>();
    readonly Dictionary<PerkBranch, float> branchTotals = new Dictionary<PerkBranch, float>();   // 분기 기본 효과 합
    readonly HashSet<string> owned = new HashSet<string>();
    readonly Dictionary<PerkStat, float> totals = new Dictionary<PerkStat, float>();
    readonly HashSet<string> unlocked = new HashSet<string>();   // 해금된 장비 ID
    readonly HashSet<string> lockable = new HashSet<string>();   // 퍽으로 해금해야 하는 장비 ID (나머지는 처음부터 사용 가능)

    public event Action Changed;   // 통장이나 보유 노드가 바뀌면 (퍽트리 UI 갱신용)

    public int Bank => GameManager.HasInstance ? GameManager.Instance.Bank : 0;   // 통장은 GameManager가 관리
    public int OwnedCount => owned.Count;   // 산 퍽 수 (구직 공고의 "자격증")
    public IReadOnlyList<PerkData> All => db.perks.rows;

    // 산 퍽 중 이 효과를 가진 것들 (key가 필요한 효과용: 시작 포션 등)
    public List<PerkData> OwnedWith(PerkStat stat)
    {
        List<PerkData> list = new List<PerkData>();
        foreach (string id in owned)
            if (byId.TryGetValue(id, out PerkData p) && p.stat == stat) list.Add(p);
        return list;
    }

    // 이 포션을 무시하는 퍽을 샀는지 (PerkManager가 없으면 false)
    public static bool PotionImmune(string potionName)
    {
        if (!HasInstance) return false;
        foreach (PerkData p in Instance.OwnedWith(PerkStat.PotionImmune))
            if (p.key == potionName) return true;
        return false;
    }
    string SavePath => Path.Combine(Application.persistentDataPath, saveFile);

    protected override void Awake()
    {
        base.Awake();
        if (Instance != this) return;   // 중복이라 지워지는 쪽

        BuildIndex();
        Load();
    }

    void Start()
    {
        if (GameManager.HasInstance) GameManager.Instance.BankChanged += OnBankChanged;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (GameManager.HasInstance) GameManager.Instance.BankChanged -= OnBankChanged;
    }

    void OnBankChanged() => Changed?.Invoke();

    // ───────── 게임에서 읽는 곳 (PerkManager가 없어도 안전하게 0 / 허용) ─────────

    public static float Stat(PerkStat stat) => HasInstance ? Instance.Get(stat) : 0f;
    public static float Branch(PerkBranch branch) => HasInstance ? Instance.GetBranch(branch) : 0f;   // 분기 기본 효과 합
    public static int MaxHpBonus => Mathf.RoundToInt(Branch(PerkBranch.Health));
    public static int OverHpBonus => Mathf.RoundToInt(Stat(PerkStat.OverHp));
    public static bool EquipmentAvailable(string id) => !HasInstance || Instance.IsAvailable(id);
    public static bool NpcAvailable(string pool) => !HasInstance || Instance.IsAvailable(pool);

    public float Get(PerkStat stat) => totals.TryGetValue(stat, out float v) ? v : 0f;
    public float GetBranch(PerkBranch branch) => branchTotals.TryGetValue(branch, out float v) ? v : 0f;

    // 해금 효과: 자격증 = 장비, 인맥 = NPC (key에 적힌 것이 퍽을 사야 등장)
    static bool IsUnlock(PerkData p) => p.stat == PerkStat.Basic
                                        && (p.branch == PerkBranch.License || p.branch == PerkBranch.Network);
    public bool IsAvailable(string key) => !lockable.Contains(key) || unlocked.Contains(key);

    // ───────── 상태 / 구매 ─────────

    public bool TryGetPerk(string id, out PerkData data) => byId.TryGetValue(id, out data);

    public PerkState GetState(string id)
    {
        if (owned.Contains(id)) return PerkState.Owned;
        if (!byId.TryGetValue(id, out PerkData data)) return PerkState.Locked;

        string[] parents = data.Parents;   // 비어 있으면 가운데에 바로 연결 (조건 없음)
        foreach (string p in parents)
            if (!owned.Contains(p)) return PerkState.Locked;   // 선행 노드를 하나라도 못 샀으면 잠김
        return PerkState.Available;   // 선행 노드를 전부 보유
    }

    public bool CanBuy(string id) =>
        GetState(id) == PerkState.Available && byId[id].cost <= Bank;

    public bool TryBuy(string id)
    {
        if (!CanBuy(id)) return false;

        if (!GameManager.HasInstance || !GameManager.Instance.TryWithdraw(byId[id].cost)) return false;
        AudioManager.Play(Sfx.Pencil);
        owned.Add(id);
        Recalc();
        Save();
        Changed?.Invoke();
        return true;
    }

    // ───────── 내부 ─────────

    void BuildIndex()
    {
        byId.Clear();
        lockable.Clear();

        foreach (PerkData p in db.perks.rows)
        {
            if (string.IsNullOrEmpty(p.id)) continue;
            if (byId.ContainsKey(p.id)) { Debug.LogError($"[PerkManager] 같은 id가 두 번 있습니다: {p.id}"); continue; }

            byId.Add(p.id, p);
            if (IsUnlock(p) && !string.IsNullOrEmpty(p.key)) lockable.Add(p.key);
        }

        // 선행 노드 이름 오타 검사
        foreach (PerkData p in byId.Values)
            foreach (string parent in p.Parents)
                if (!byId.ContainsKey(parent))
                    Debug.LogError($"[PerkManager] {p.id}의 선행 노드 '{parent}'가 없습니다.");
    }

    void Recalc()
    {
        totals.Clear();
        branchTotals.Clear();
        unlocked.Clear();

        foreach (string id in owned)
        {
            if (!byId.TryGetValue(id, out PerkData p)) continue;

            if (p.stat != PerkStat.Basic) totals[p.stat] = Get(p.stat) + p.value;                // 특수 효과
            else if (IsUnlock(p)) unlocked.Add(p.key);                                           // 자격증: 장비 해금
            else branchTotals[p.branch] = GetBranch(p.branch) + p.value;                         // 분기 기본 효과
        }
    }

    void Load()
    {
        save = new SaveData();
        if (File.Exists(SavePath))
        {
            try { save = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath)) ?? new SaveData(); }
            catch (Exception e) { Debug.LogError($"[PerkManager] 저장 파일을 읽지 못했습니다: {e.Message}"); }
        }

        owned.Clear();
        foreach (string id in save.owned)
            if (byId.ContainsKey(id)) owned.Add(id);   // CSV에서 지워진 노드는 무시

        Recalc();
    }

    void Save()
    {
        save.owned = new List<string>(owned);
        File.WriteAllText(SavePath, JsonUtility.ToJson(save, true));
    }

    // ───────── 테스트 (인스펙터) ─────────

    [ShowInInspector, ReadOnly, Title("현재 상태 (플레이 중)")] int BankView => Bank;
    [ShowInInspector, ReadOnly] List<string> OwnedView => new List<string>(owned);
    [ShowInInspector, ReadOnly] Dictionary<PerkStat, float> TotalsView => new Dictionary<PerkStat, float>(totals);
    [ShowInInspector, ReadOnly] List<string> UnlockedView => new List<string>(unlocked);

    [Button("테스트: 노드 구매"), EnableIf("@UnityEngine.Application.isPlaying")]
    void TestBuy(string id)
    {
        PerkState state = GetState(id);
        if (!TryBuy(id)) Debug.Log($"[PerkManager] {id} 구매 실패 (상태 {state}, 통장 {Bank})");
        else Debug.Log($"[PerkManager] {id} 구매 (통장 {Bank})");
    }

    [Button("테스트: 저장 초기화"), EnableIf("@UnityEngine.Application.isPlaying")]
    void TestResetSave()
    {
        save = new SaveData();
        owned.Clear();
        Recalc();
        Save();
        Changed?.Invoke();
        Debug.Log("[PerkManager] 통장과 보유 노드를 초기화했습니다.");
    }
}
