using System.Collections;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;

// 체력 칸 대신 내구도를 표시한다: 프리팹의 hpTxt를 내구도 아이콘(쇠 주괴)의 텍스트에 연결하면 된다
public class Card_Weapon : Card
{
    public override CardType Type => CardType.Equipment;

    [Title("내구도 아이콘")]
    [SerializeField, Required] Sprite durabilityNormal;    // 기본 쇠 주괴
    [SerializeField, Required] Sprite durabilityCracked;   // 내구도 1일 때 금 간 쇠 주괴

    public EquipmentData Data { get; private set; }
    public int Durability => Hp;   // 내구도는 Card의 Hp 칸을 그대로 사용

    public void Setup(int index, EquipmentData data)
    {
        Data = data;
        Init(index, data.name, data.sprite, hp: data.Durability, dmg: data.Dmg);   // 체력 칸 = 내구도
        RefreshDurabilityIcon();
    }

    protected override void OnHitValueChanged(int value) => RefreshDurabilityIcon();

    void RefreshDurabilityIcon()
    {
        mainValueImg.sprite = Durability <= 1 ? durabilityCracked : durabilityNormal;
    }

    // 플레이어가 이 장비 카드와 부딪히면 바로 착용한다 (이미 무기가 있으면 교체)
    public override IEnumerator OnInteract(Card_Player player, CardManager board)
    {
        player.EquipWeapon(Data, Durability, Dmg);   // 카드에 남은 내구도와 공격력으로 장착
        yield return player.PlayEquip().WaitForCompletion();
    }
}
