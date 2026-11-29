using System.Collections;
using Sirenix.OdinInspector;
using UnityEngine;

// 트랩 공통: 공격력 범위와 턴 끝 처리 뼈대
// 생성된 턴에는 카운트가 줄지 않는다 (나오자마자 줄어드는 것 방지)
// 표시: main = 공격력, sub = 카운트(시계 아이콘). 판정은 Power / Count를 쓰고 Hp / Dmg 칸은 표시용
public abstract class Card_Trap : Card
{
    public override CardType Type => CardType.Trap;
    public override bool TurnsPlayer => false;   // 밟을 때 플레이어가 돌아보지 않음

    public int Power { get; private set; }     // 공격력
    public int Count { get; private set; }     // 카운트 (턴제형, 타이머형)

    // 카운트를 바꾸고 sub 칸 숫자도 갱신
    protected void SetCount(int count)
    {
        Count = Mathf.Max(0, count);
        SetDmg(Count);
    }

    [Title("트랩 공통")]
    [SerializeField] protected string trapName = "함정";
    [SerializeField] protected Vector2Int dmgRange = new Vector2Int(2, 4);   // 공격력 범위 (둘 다 포함)

    bool justSpawned;

    // skipFirstTick: 턴 도중에 생긴 트랩이면 true (게임 시작 때 깔린 트랩은 false)
    public void Setup(int index, bool skipFirstTick)
    {
        justSpawned = skipFirstTick;
        Power = Random.Range(dmgRange.x, dmgRange.y + 1);
        Count = 0;
        OnSetup(index);
    }

    protected abstract void OnSetup(int index);

    // 피격으로 숫자가 깎이면 실제 값도 맞춘다 (main = 공격력, sub = 카운트)
    protected override void OnHitValueChanged(int value)
    {
        Power = Hp;
        Count = Dmg;
    }

    public override IEnumerator OnTurnEnd(CardManager board)
    {
        if (justSpawned) { justSpawned = false; yield break; }   // 생긴 턴만 건너뜀 → 다음 상호작용부터 감소
        yield return OnTick(board);
    }

    // 턴이 끝날 때마다 (트랩 종류별로 재정의)
    protected virtual IEnumerator OnTick(CardManager board) { yield break; }
}
