using DG.Tweening;
using System.Collections;
using Sirenix.OdinInspector;
using UnityEngine.UI;
using UnityEngine;

// 방패 장비 카드
// 체력·공격력 칸 없이 방패 아이콘 하나에 방어도만 표시한다
public class Card_Shield : Card
{
    public override CardType Type => CardType.Equipment;   // 스폰 테이블에서는 장비로 함께 센다

    [Title("방어도 아이콘")]
    [SerializeField, Required] Sprite defNormal;     // 기본 방패 아이콘
    [SerializeField, Required] Sprite defCracked;    // 방어도 1일 때 아이콘

    public EquipmentData Data { get; private set; }

    public void Setup(int index, EquipmentData data)
    {
        Data = data;
        Init(index, data.name, data.sprite, hp: data.Def);   // 방어도를 dmg 칸에 표시
        mainValueImg.sprite = data.Def <= 1 ? defCracked : defNormal;
    }

    // 판 위에서 함정 등에 맞아 방어도가 깎였을 때: 1 이하면 금 간 아이콘
    protected override void OnHitValueChanged(int value)
    {
        mainValueImg.sprite = value <= 1 ? defCracked : defNormal;
    }

    // 플레이어가 이 카드와 부딪히면 바로 착용한다 (이미 방패가 있으면 교체)
    public override IEnumerator OnInteract(Card_Player player, CardManager board)
    {
        player.EquipShield(Data, Hp);   // 카드에 남은 방어도로 장착
        yield return player.PlayShieldEquip().WaitForCompletion();
    }
}