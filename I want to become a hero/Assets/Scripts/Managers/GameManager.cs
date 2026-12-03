using UnityEngine;
using Sirenix.OdinInspector;
using System;

public class GameManager : PersistentSingleton<GameManager>
{
    [Title("플레이어 관련 변수")]
    [SerializeField] public int lv = 1;
    [SerializeField] public int exp;
    public event Action ExpChanged;    // 경험치나 레벨이 바뀔 때마다 알림 (XPBar가 구독)

    [SerializeField] public int coin;
    public event Action CoinChanged;

    [Title("레벨업 필요 경험치 = 기본 + (레벨 - 1) × 증가량")]
    [SerializeField] int baseExp = 10;
    [SerializeField] int expGrowth = 2;
    public int ExpToNext => baseExp + (lv - 1) * expGrowth;

    [Title("직급 / 승진")]
    [SerializeField] public int rank;                                   // 지금 직급 = Player.txt의 줄 번호 (0: 인턴, 1: 사원 ...)
    [SerializeField, Range(0f, 1f)] float promotionChance = 0.5f;       // 기본 승진 확률
    [SerializeField, Range(0f, 1f)] public float promotionBonus;        // 추가 승진 확률 (동기 NPC 등이 올려 줌)
    public event Action PromotionChanged;   // 승진 확률이 바뀔 때마다 알림 (PromotionChanceUI가 구독)

    [Title("이번 판 기록 (인사기록카드)")]
    public int turns;         // 근무 일수 (상호작용 횟수)
    public int kills;         // 처치한 몬스터
    public int coinsEarned;   // 모은 코인 (쓴 코인과 상관없이 누적)

    public void AddExp(int amount)
    {
        exp += amount;
        while (exp >= ExpToNext)   // 한 번에 여러 레벨이 올라도 처리
        {
            exp -= ExpToNext;
            lv++;
        }
        ExpChanged?.Invoke();
    }

    public void AddCoin(int amount)
    {
        coin += amount;
        if (amount > 0) coinsEarned += amount;
        CoinChanged?.Invoke();
    }

    public float PromotionChance => Mathf.Clamp01(promotionChance + promotionBonus + PerkManager.Stat(PerkStat.PromotionChance));

    // 승진 판정: 확률로 성공 여부만 정한다 (실제 직급 변경은 CardManager.PromotePlayer)
    public bool RollPromotion() => UnityEngine.Random.value < PromotionChance;

    public void AddPromotionBonus(float amount)
    {
        promotionBonus = Mathf.Clamp01(promotionBonus + amount);
        PromotionChanged?.Invoke();   // 추가
    }

    // 재입사: 한 판 기록을 처음 상태로 (GameManager는 씬이 바뀌어도 남아 있으므로 직접 초기화)
    public void ResetRun()
    {
        lv = 1; exp = 0; coin = 0;
        rank = 0; promotionBonus = 0f;
        turns = 0; kills = 0; coinsEarned = 0;
    }
}
