using UnityEngine;
using Sirenix.OdinInspector;
using System;

// 씬이 바뀌어도 남는 한 판의 값 (규칙은 CardManager가 처리)
public class GameManager : PersistentSingleton<GameManager>
{
    [SerializeField] public int coin;
    public event Action CoinChanged;

    [SerializeField] public string heroName = "용사";   // 플레이어 이름 (나중에 시작할 때 입력. 재입사해도 유지)

    [Title("직급 / 승진")]
    [SerializeField] public Rank rank;                                  // 지금 직급
    [SerializeField, Range(0f, 1f)] public float promotionBonus;        // 추가 승진 확률 (동기 NPC 등이 올려 줌)
    public int examFails;   // 이번 직급에서 승진 시험에 떨어진 횟수 (승진하면 0)

    [Title("이번 판 기록 (인사기록카드)")]
    public int turns;         // 근무 일수 (상호작용 횟수)
    public int kills;         // 처치한 몬스터
    public int coinsEarned;   // 모은 코인 (쓴 코인과 상관없이 누적)

    public void AddCoin(int amount)
    {
        coin += amount;
        if (amount > 0) coinsEarned += amount;
        CoinChanged?.Invoke();
    }

    // 재입사: 한 판 기록을 처음 상태로 (GameManager는 씬이 바뀌어도 남아 있으므로 직접 초기화)
    public void ResetRun()
    {
        coin = 0;
        rank = Rank.인턴; promotionBonus = 0f; examFails = 0;
        turns = 0; kills = 0; coinsEarned = 0;

        if (EndingManager.HasInstance) EndingManager.Instance.ResetRunCounts();   // 이번 판 조건 횟수 (커피 몇 번 등)
    }
}