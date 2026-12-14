using System.Collections;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;

public enum RepairTarget { Weapon, Shield }

// 수리 아이템 카드: 생성될 때 모루(무기) / 망치(방패) 중 하나가 무작위로 정해지고, 그에 맞춰 카드 모습이 바뀐다
// 수리량은 생성될 때 1 ~ (maxAmount + 스테이지 레벨 - 1) 안에서 무작위로 정해지고 고정된다 (최대치까지만 회복)
// 장비가 없거나 이미 최대치면 아무 효과 없이 사라진다
// 먹으면 플레이어가 그 자리로 이동한다
public class Card_Repair : Card
{
    public override CardType Type => CardType.Item;

    public RepairTarget Target { get; private set; }
    public int Amount { get; private set; }   // 생성될 때 정해지는 수리량

    public void Setup(int index, RepairData data)
    {
        Target = data.target;
        int max = Mathf.Max(1, data.maxAmount + StageLevel - 1);   // 스테이지마다 최대 +1 (1스테이지 = CSV 값 그대로)
        Amount = UnityEngine.Random.Range(1, max + 1);            // 1 ~ max (정수 Random.Range는 끝값 미포함이라 +1)
        Init(index, data.name, data.sprite, hp: Amount);
    }

    // 피격으로 숫자가 깎이면 실제 수리량도 맞춘다 (main = 수리량)
    protected override void OnHitValueChanged(int value) => Amount = Hp;

    public override IEnumerator OnInteract(Card_Player p, CardManager board)
    {
        int gained = Target == RepairTarget.Weapon ? p.RepairWeapon(Amount) : p.RepairShield(Amount);
        if (gained <= 0) yield break;   // 장비가 없거나 이미 최대치 → 효과 없이 끝, 카드만 사라짐

        board.PlayRepairFx(p, gained);
        yield return new WaitForSeconds(0.25f);
    }
}