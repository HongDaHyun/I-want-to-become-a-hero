using UnityEngine;
using Sirenix.OdinInspector;
using System;

public class GameManager : PersistentSingleton<GameManager>
{
    [Title("플레이어 관련 변수")]
    [SerializeField] public int lv = 1;
    [SerializeField] public int exp;

    [Title("레벨업 필요 경험치 = 기본 + (레벨 - 1) × 증가량")]
    [SerializeField] int baseExp = 10;
    [SerializeField] int expGrowth = 2;

    public int ExpToNext => baseExp + (lv - 1) * expGrowth;

    // 경험치나 레벨이 바뀔 때마다 알림 (XPBar가 구독)
    public event Action ExpChanged;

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
}
