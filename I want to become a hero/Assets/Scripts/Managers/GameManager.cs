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

    [Title("직급 / 승진")]
    [SerializeField] public int rank;                                   // 지금 직급 = Player.txt의 줄 번호 (0: 인턴, 1: 사원 ...)
    [SerializeField, Range(0f, 1f)] float promotionChance = 0.5f;       // 기본 승진 확률
    [SerializeField, Range(0f, 1f)] public float promotionBonus;        // 추가 승진 확률 (동기 NPC 등이 올려 줌)
    public event Action PromotionChanged;   // 승진 확률이 바뀔 때마다 알림 (PromotionChanceUI가 구독)

    public int ExpToNext => baseExp + (lv - 1) * expGrowth;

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
        CoinChanged?.Invoke();
    }

    public float PromotionChance => Mathf.Clamp01(promotionChance + promotionBonus);

    // 승진 판정: 확률로 성공 여부만 정한다 (실제 직급 변경은 CardManager.PromotePlayer)
    public bool RollPromotion() => UnityEngine.Random.value < PromotionChance;

    public void AddPromotionBonus(float amount)
    {
        promotionBonus = Mathf.Clamp01(promotionBonus + amount);
        PromotionChanged?.Invoke();   // 추가
    }

}
