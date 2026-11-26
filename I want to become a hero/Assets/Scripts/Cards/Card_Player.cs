using System;
using DG.Tweening;
using UnityEngine;

// 무기 상태가 바뀐 이유 (UI 연출 구분용)
public enum WeaponEvent { Equip, Swap, Use, Break }

public class Card_Player : Card
{
    public override CardType Type => CardType.Player;

    // 무기 없이의 기본 공격력 (CSV의 dmg)
    public int BaseDmg { get; private set; }

    // 착용 중인 무기
    public bool HasWeapon { get; private set; }
    public EquipmentData Weapon { get; private set; }
    public int WeaponDurability { get; private set; }

    // 무기 상태가 바뀔 때마다 알림 (HandUI가 구독)
    public event Action<WeaponEvent> WeaponChanged;

    public void Setup(int index, PlayerData data)
    {
        Init(index, data.job, data.sprite, data.hurtSprite, hp: data.hp, dmg: data.dmg);
        BaseDmg = data.dmg;
    }

    protected override void OnReset()
    {
        HasWeapon = false;
        Weapon = default;
        WeaponDurability = 0;
        WeaponChanged = null;   // 풀에서 다시 꺼낼 때 이전 구독 정리
    }

    protected override void SetName(string job)
    {
        nameTxt.text = $"{job} 용사";
    }

    // ----------------- 장비 -----------------

    // 무기 착용: 무기가 없으면 착용, 있으면 교체
    public void EquipWeapon(EquipmentData weapon, int durability)
    {
        bool swap = HasWeapon;

        Weapon = weapon;
        WeaponDurability = durability;
        HasWeapon = true;
        RecalcDmg();

        WeaponChanged?.Invoke(swap ? WeaponEvent.Swap : WeaponEvent.Equip);
    }

    // 무기 사용: 내구도 -1, 0이 되면 무기가 부서진다
    public void UseWeapon()
    {
        if (!HasWeapon) return;

        WeaponDurability--;
        if (WeaponDurability <= 0)
        {
            ClearWeapon();
            WeaponChanged?.Invoke(WeaponEvent.Break);
        }
        else
        {
            WeaponChanged?.Invoke(WeaponEvent.Use);
        }
    }

    void ClearWeapon()
    {
        Weapon = default;
        WeaponDurability = 0;
        HasWeapon = false;
        RecalcDmg();
    }

    // 공격력 = 기본 공격력 + 무기 공격력 (버프 등이 생기면 여기에 더한다)
    void RecalcDmg()
    {
        int dmg = BaseDmg;
        if (HasWeapon) dmg += Weapon.dmg;
        SetDmg(dmg);
    }

    // 장착 연출: 카드의 공격력 아이콘이 펄떡인다
    public Tween PlayEquip()
    {
        RectTransform icon = dmgTxt != null ? (RectTransform)dmgTxt.transform.parent : null;
        if (icon == null) return DOTween.Sequence();
        icon.localScale = Vector3.one;
        return icon.DOPunchScale(Vector3.one * 0.35f, 0.3f, 6, 0.5f).SetLink(gameObject);
    }
}