using System;
using DG.Tweening;
using UnityEngine;

// 무기 상태가 바뀐 이유 (UI 연출 구분용)
public enum EquipmentEvent { Equip, Swap, Use, Break }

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
    public event Action<EquipmentEvent> WeaponChanged;

    // 착용 중인 방패
    public bool HasShield { get; private set; }
    public EquipmentData Shield { get; private set; }
    public int ShieldDef { get; private set; }        // 남은 방어도

    // 방패 상태가 바뀔 때마다 알림 (방패 UI가 구독)
    public event Action<EquipmentEvent> ShieldChanged;

    public void Setup(int index, PlayerData data)
    {
        Init(index, data.job, data.sprite, data.hurtSprite, hp: data.hp, dmg: data.dmg);
        BaseDmg = data.dmg;
    }

    protected override void OnReset()
    {
        // 무기 장착 상태 초기화
        HasWeapon = false;
        Weapon = default;
        WeaponDurability = 0;
        WeaponChanged = null;
        
        // 실드 장착 상태 초기화
        HasShield = false;
        Shield = default;
        ShieldDef = 0;
        ShieldChanged = null;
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

        WeaponChanged?.Invoke(swap ? EquipmentEvent.Swap : EquipmentEvent.Equip);
    }

    // 무기 사용: 내구도 -1, 0이 되면 무기가 부서진다
    public void UseWeapon()
    {
        if (!HasWeapon) return;

        WeaponDurability--;
        if (WeaponDurability <= 0)
        {
            ClearWeapon();
            WeaponChanged?.Invoke(EquipmentEvent.Break);
        }
        else
        {
            WeaponChanged?.Invoke(EquipmentEvent.Use);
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
        if (HasWeapon) dmg += Weapon.Dmg;
        SetDmg(dmg);
    }

    // ----------------- 방패 -----------------

    // 방패 착용: 없으면 착용, 있으면 교체 (방어도는 새 방패 값으로)
    public void EquipShield(EquipmentData shield)
    {
        bool swap = HasShield;

        Shield = shield;
        ShieldDef = shield.Def;
        HasShield = ShieldDef > 0;

        ShieldChanged?.Invoke(swap ? EquipmentEvent.Swap : EquipmentEvent.Equip);
    }

    // 공격을 받는다: 방패가 먼저 막고, 남은 피해만 체력이 깎인다
    // 막은 만큼 방어도가 줄고, 0이 되면 방패가 부서진다
    public void TakeHit(int amount, out int blocked, out int hpLoss)
    {
        blocked = HasShield ? Mathf.Min(ShieldDef, amount) : 0;
        hpLoss = amount - blocked;

        if (blocked > 0)
        {
            ShieldDef -= blocked;
            if (ShieldDef <= 0)
            {
                HasShield = false;
                Shield = default;
                ShieldDef = 0;
                ShieldChanged?.Invoke(EquipmentEvent.Break);
            }
            else
            {
                ShieldChanged?.Invoke(EquipmentEvent.Use);   // 막기
            }
        }

        if (hpLoss > 0) TakeDmg(hpLoss);
    }

    // 방패 착용 연출: 체력 아이콘이 통통 튄다
    public Tween PlayShieldEquip()
    {
        RectTransform icon = hpTxt != null ? (RectTransform)hpTxt.transform.parent : null;
        if (icon == null) return DOTween.Sequence();
        icon.localScale = Vector3.one;
        return icon.DOPunchScale(Vector3.one * 0.35f, 0.3f, 6, 0.5f).SetLink(gameObject);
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