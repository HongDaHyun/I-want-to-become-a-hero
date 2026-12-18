using DG.Tweening;
using Sirenix.OdinInspector;
using System;
using System.Collections.Generic;
using UnityEngine;

// 씬이 바뀌어도 남는 한 판의 값 (규칙은 CardManager가 처리)
public partial class GameManager : PersistentSingleton<GameManager>
{
    [SerializeField] public int coin;
    public event Action CoinChanged;

    [Title("통장 (모든 판에 걸쳐 저장)")]
    int bank;
    public int Bank => bank;
    public event Action BankChanged;

    [Title("경력 (모든 판에 걸쳐 저장)")]
    int totalDays;
    Rank bestRank;
    public int TotalDays => totalDays;
    public Rank BestRank => bestRank;

    [Title("직급 / 승진")]
    [SerializeField] public Rank rank;                                  // 지금 직급
    [SerializeField, Range(0f, 1f)] public float promotionBonus;        // 추가 승진 확률 (동기 NPC 등이 올려 줌)
    public int examFails;   // 이번 직급에서 승진 시험에 떨어진 횟수 (승진하면 0)

    [Title("이번 판 회사 (구직 신문에서 고른 공고)")]
    public bool hasOffer;     // 공고를 고르고 들어왔는지 (게임 씬을 바로 켜면 false → 기본값)
    public JobOffer offer;
    public float Salary => hasOffer ? offer.salary : 1f;   // 얻는 코인 배율

    [Title("이번 판 기록 (인사기록카드)")]
    public int turns;         // 근무 일수 (상호작용 횟수)
    public int kills;         // 처치한 몬스터
    public int coinsEarned;   // 모은 코인 (쓴 코인과 상관없이 누적)

    public event System.Action TurnChanged;   // 근무 일수가 바뀌면 (D-day 탭 갱신용)

    [Title("인트로 시청 체크")]
    bool introDone;
    public bool IntroDone => introDone;

    public void MarkIntroDone()   // 튜토리얼이 끝날 때 부름
    {
        introDone = true;
        Save();
    }

    // ───────── 저장 (ES3) — 모든 저장은 여기로 ─────────
    //   파일 하나(save.es3)에 key별로 들어간다. 다른 매니저는 GameManager.SaveValue / LoadValue만 부른다
    //   static이라 GameManager가 아직 없어도 부를 수 있다 (매니저들의 Awake 순서와 상관없음)
    //   웹(WebGL) 빌드에서는 파일 대신 브라우저 저장소(PlayerPrefs)에 들어간다
    const string SaveFileName = "save.es3";
    static ES3Settings saveSettings;

    static ES3Settings SaveSettings
    {
        get
        {
            if (saveSettings == null)
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                saveSettings = new ES3Settings(SaveFileName, ES3.Location.PlayerPrefs);
#else
                saveSettings = new ES3Settings(SaveFileName);
#endif
            }
            return saveSettings;
        }
    }

    public static void SaveValue<T>(string key, T value) => ES3.Save(key, value, SaveSettings);
    public static T LoadValue<T>(string key, T defaultValue) => ES3.Load(key, defaultValue, SaveSettings);
    public static void DeleteAllSaves() => ES3.DeleteFile(SaveSettings);

    protected override void Awake()
    {
        base.Awake();
        if (Instance != this) return;   // 중복이라 지워지는 쪽
        DOTween.SetTweensCapacity(500, 50);
        Load();
    }

    // 퇴사할 때 그 판의 코인을 통장으로
    public void Deposit(int amount)
    {
        if (amount <= 0) return;
        bank += amount;
        Save();
        BankChanged?.Invoke();
    }

    // 통장에서 꺼내 쓰기 (퍽 구매, 구직 신문 다음 호 등). 모자라면 false
    public bool TryWithdraw(int amount)
    {
        if (amount < 0 || bank < amount) return false;
        bank -= amount;
        Save();
        BankChanged?.Invoke();
        return true;
    }

    // 승진할 때: 최고 직급 갱신
    public void ReachRank(Rank r)
    {
        if (r <= bestRank) return;
        bestRank = r;
        Save();
    }

    // 판이 끝날 때 (게임 오버 / 해고): 근무 일수 누적
    public void EndRun()
    {
        totalDays += Mathf.Max(0, turns);
        if (rank > bestRank) bestRank = rank;
        Save();
    }

    void Load()
    {
        bank = LoadValue("game.bank", 0);
        totalDays = LoadValue("game.totalDays", 0);
        bestRank = (Rank)LoadValue("game.bestRank", 0);
        introDone = LoadValue("game.introDone", false);
    }

    void Save()
    {
        SaveValue("game.bank", bank);
        SaveValue("game.totalDays", totalDays);
        SaveValue("game.bestRank", (int)bestRank);
        SaveValue("game.introDone", introDone);
    }

    public void NextTurn()
    {
        turns++;
        TurnChanged?.Invoke();
    }

    // 코인 얻기/쓰기: 얻을 때만 연봉 배율 (반올림)
    public void AddCoin(int amount)
    {
        if (amount > 0) amount = Mathf.Max(1, Mathf.RoundToInt(amount * Salary));
        coin += amount;
        if (amount > 0) coinsEarned += amount;
        CoinChanged?.Invoke();
    }

    // 배율 없이 바로 주기 (입사 지원금 등)
    public void GiveCoin(int amount)
    {
        coin += amount;
        CoinChanged?.Invoke();
    }

    // 재입사: 한 판 기록을 처음 상태로 (GameManager는 씬이 바뀌어도 남아 있으므로 직접 초기화)
    public void ResetRun()
    {
        coin = 0;
        rank = Rank.인턴; promotionBonus = 0f; examFails = 0;
        turns = 0; kills = 0; coinsEarned = 0;
        hasOffer = false;
        offer = default;

        if (EndingManager.HasInstance) EndingManager.Instance.ResetRunCounts();   // 이번 판 조건 횟수 (커피 몇 번 등)
    }

    [ShowInInspector, ReadOnly, Title("통장 (플레이 중)")] int BankView => bank;
    [ShowInInspector, ReadOnly] string CareerView => $"근무 {totalDays}일 · 최고 {bestRank}";
}