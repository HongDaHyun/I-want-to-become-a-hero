using System;
using System.Collections.Generic;
using UnityEngine;
using Sirenix.OdinInspector;

[CreateAssetMenu(menuName = "Cards/Spawn Table", fileName = "SpawnTable")]
public class CardSpawnTable : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public CardType type;

        [Min(0)]
        [Tooltip("필드에 이 정도 있는 것이 이상적인 장수 (플레이어 제외). 0이면 절대 생성하지 않는다.")]
        public int targetCount;
    }

    [Title("필드 구성 목표 (플레이어 카드 제외, 종류당 한 줄)")]
    [SerializeField] List<Entry> entries = new List<Entry>();

    [Title("보정 강도")]
    [Tooltip("목표보다 1장 부족할 때마다 확률이 e^강도 배로 늘고, 1장 넘칠 때마다 같은 비율로 줄어든다.\n" +
             "0이면 보정 없이 목표 비율대로만 뽑고, 클수록 목표 장수에 강하게 붙는다. 0.8이면 부족 +1장당 약 2.2배, 초과 +1장당 약 0.45배.")]
    [SerializeField, Min(0f)] float strength = 0.8f;

    // 현재 필드의 종류별 장수(counts[(int)type])를 받아 다음에 생성할 카드 종류를 정한다.
    public CardType Pick(int[] counts)
    {
        float total = 0f;
        for (int i = 0; i < entries.Count; i++)
            total += Weight(entries[i], counts);

        if (total <= 0f)
        {
            Debug.LogWarning("스폰 테이블에 생성 가능한 카드가 없어서 몬스터로 대체합니다.");
            return CardType.Monster;
        }

        float roll = UnityEngine.Random.value * total;
        CardType last = CardType.Monster;
        for (int i = 0; i < entries.Count; i++)
        {
            float w = Weight(entries[i], counts);
            if (w <= 0f) continue;

            last = entries[i].type;
            roll -= w;
            if (roll <= 0f) return last;
        }
        return last;   // 부동소수점 오차로 위에서 못 골랐을 때
    }

    // 기본 가중치는 목표 장수에 비례하고, 목표와의 차이에 따라 지수로 보정한다.
    // 0장 아래로 떨어지지 않으므로 목표를 넘겨도 확률이 0이 되지는 않는다.
    float Weight(Entry e, int[] counts)
    {
        if (e.targetCount <= 0) return 0f;

        int diff = e.targetCount - counts[(int)e.type];   // +: 부족, -: 초과
        return e.targetCount * Mathf.Exp(strength * diff);
    }
}
