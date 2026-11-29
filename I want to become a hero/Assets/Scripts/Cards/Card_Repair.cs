using System.Collections;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;

public enum RepairTarget { Weapon, Shield }

// 수리 아이템 카드: 생성될 때 모루(무기) / 망치(방패) 중 하나가 무작위로 정해지고, 그에 맞춰 카드 모습이 바뀐다
// 수리량도 생성될 때 amountRange 안에서 무작위로 정해지고 고정된다 (최대치까지만 회복)
// 장비가 없거나 이미 최대치면 아무 효과 없이 사라진다
// 먹으면 플레이어가 그 자리로 이동한다
public class Card_Repair : Card
{
    public override CardType Type => CardType.Item;

    [Title("수리량")]
    [SerializeField] Vector2Int amountRange = new Vector2Int(1, 3);   // 최소~최대 (둘 다 포함) TODO: 수리 레벨에 따른 효율 증가

    [Title("모루 (무기 수리)")]
    [SerializeField] Sprite anvilPortrait;

    [Title("망치 (방패 수리)")]
    [SerializeField] Sprite hammerPortrait;

    public RepairTarget Target { get; private set; }
    public int Amount { get; private set; }   // 생성될 때 정해지는 수리량

    public void Setup(int index)
    {
        Target = Random.Range(0, 2) == 0 ? RepairTarget.Weapon : RepairTarget.Shield;   // 모루 / 망치 무작위
        Amount = Random.Range(amountRange.x, amountRange.y + 1);

        bool weapon = Target == RepairTarget.Weapon;
        Init(index, weapon ? "모루" : "망치", weapon ? anvilPortrait : hammerPortrait, hp: Amount);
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