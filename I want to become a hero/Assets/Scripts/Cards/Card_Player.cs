using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;

// 무기 상태가 바뀐 이유 (UI 연출 구분용)
public enum EquipmentEvent { Equip, Swap, Use, Break, Repair, Enhance, Destroy, Dull }
// 마지막으로 피해를 준 원인 (게임 오버 사유)
public enum DeathCause { Monster, Boss, Trap, Poison, Question, Npc, None, Exam }

public class Card_Player : Card
{
    public override CardType Type => CardType.Player;
    public override int TurnOrder => 3;   // 일반 카드, 보스, 인사담당 다음

    public DeathCause LastHit { get; private set; }   // 마지막으로 피해를 준 원인
    public string LastHitBy { get; private set; }     // 마지막으로 피해를 준 카드 이름 (없으면 빈칸)

    // 피해 직전에 호출: 원인 + 누가 (엔딩 판정에 사용)
    public void SetLastHit(DeathCause cause, Card by = null)
    {
        LastHit = cause;
        LastHitBy = by != null ? by.CardId : "";
    }

    // 착용 중인 무기
    public bool HasWeapon { get; private set; }
    public EquipmentData Weapon { get; private set; }
    public int WeaponDurability { get; private set; }
    public int WeaponBaseDmg { get; private set; }   // 장착할 때의 무기 공격력 (카드에서 깎였을 수 있음)
    public int WeaponBonus { get; private set; }   // 강화로 오른 양 (공격력, 최대 내구도 공통)
    public int WeaponDmg => HasWeapon ? WeaponBaseDmg + WeaponBonus : 0;  // 장착 당시 공격력 + 강화
    public int WeaponMaxDurability => HasWeapon ? Weapon.Durability + WeaponBonus : 0;   // 강화 포함 최대 내구도
    public int ShieldBonus { get; private set; }                       // 강화로 오른 최대 방어도
    public int ShieldMax => HasShield ? Shield.Def + ShieldBonus : 0;  // 강화 포함 최대 방어도
    public EquipEffect WeaponFx => HasWeapon ? EquipEffects.Of(Weapon.skill) : EquipEffects.None;
    public EquipEffect ShieldFx => HasShield ? EquipEffects.Of(Shield.skill) : EquipEffects.None;
    public float EquipExpBonus => WeaponFx.ExpBonus + ShieldFx.ExpBonus;   // 장착 중 경험치 보너스 합
    public bool WeaponUsed { get; private set; }   // 이번 턴에 무기를 썼는지 (장착한 턴 포함)

    // 무기 상태가 바뀔 때마다 알림 (HandUI가 구독)
    public event Action<EquipmentEvent> WeaponChanged;

    // 서서히 효과 (상호작용할 때마다 적용)
    public int RegenAmount { get; private set; }    // 재생: 한 번에 회복하는 양
    public int RegenTurns { get; private set; }     // 재생: 남은 횟수
    public int PoisonAmount { get; private set; }   // 독: 한 번에 받는 피해
    public int PoisonTurns { get; private set; }    // 독: 남은 횟수

    // 착용 중인 방패
    public bool HasShield { get; private set; }
    public EquipmentData Shield { get; private set; }
    public int ShieldDef { get; private set; }        // 남은 방어도

    // UI 연계
    public event Action<EquipmentEvent> ShieldChanged;          // 방패 상태가 바뀔 때마다 알림 (방패 UI가 구독)
    public event Action StatusChanged;          // 재생/독 상태가 바뀔 때마다 알림 (BuffUI가 구독)

    public void Setup(int index, PlayerData data)
    {
        Init(index, data.JobName, data.sprite, data.hurtSprite, hp: data.hp + PerkManager.MaxHpBonus);
        AddOverHp(PerkManager.OverHpBonus);   // 헬스 퍽: 초과 체력을 가지고 시작
    }

    // 승진: 직급 이름, 그림, 최대 체력을 새 직급으로 + 체력 최대 회복 (장비, 버프는 유지)
    public void Promote(PlayerData data)
    {
        int over = Mathf.Max(0, Hp - MaxHp);   // 남아 있던 초과 체력
        Init(Index, data.JobName, data.sprite, data.hurtSprite, hp: data.hp + PerkManager.MaxHpBonus);   // Init은 체력을 최대치로 채움
        AddOverHp(over);
        RecalcDmg();             // Init이 공격력을 0으로 바꾸니 무기 공격력을 다시 반영
    }

    protected override void OnReset()
    {
        // 무기 장착 상태 초기화
        HasWeapon = false;
        Weapon = default;
        WeaponDurability = 0;
        WeaponBonus = 0;
        WeaponBaseDmg = 0;
        WeaponChanged = null;

        // 실드 장착 상태 초기화
        HasShield = false;
        Shield = default;
        ShieldDef = 0;
        ShieldBonus = 0;
        ShieldChanged = null;

        // 상태 효과 초기화
        RegenAmount = RegenTurns = PoisonAmount = PoisonTurns = 0;
        RefreshStatus();
    }

    protected override void SetName(string job)
    {
        nameTxt.text = $"{job} 용사";
    }

    // ----------------- 장비 -----------------

    // dmg: 카드에 남은 공격력 (피격으로 깎였을 수 있음)
    public void EquipWeapon(EquipmentData weapon, int durability, int dmg)
    {
        bool swap = HasWeapon;

        Weapon = weapon;
        WeaponDurability = durability;
        WeaponBaseDmg = dmg;
        WeaponBonus = 0;
        HasWeapon = true;
        WeaponUsed = true;
        RecalcDmg();

        WeaponChanged?.Invoke(swap ? EquipmentEvent.Swap : EquipmentEvent.Equip);
    }

    // 무기 사용: 내구도 -1, 0이 되면 무기가 부서진다
    public void UseWeapon()
    {
        if (!HasWeapon) return;
        WeaponUsed = true;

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

    // 카타나: 처치할 때마다 공격력 +amount
    public void GrowWeapon(int amount)
    {
        if (!HasWeapon) return;
        WeaponBaseDmg += amount;
        RecalcDmg();
        WeaponChanged?.Invoke(EquipmentEvent.Enhance);
    }

    // 커터칼: 공격할 때마다 공격력 -amount (최소 1)
    public void DullWeapon(int amount)
    {
        if (!HasWeapon) return;
        int before = WeaponBaseDmg;
        WeaponBaseDmg = Mathf.Max(1, WeaponBaseDmg - amount);
        RecalcDmg();
        if (WeaponBaseDmg < before) WeaponChanged?.Invoke(EquipmentEvent.Dull);
    }

    void ClearWeapon()
    {
        Weapon = default;
        WeaponDurability = 0;
        WeaponBonus = 0;
        WeaponBaseDmg = 0;
        HasWeapon = false;
        RecalcDmg();
    }

    // 공격력 = 기본 공격력 + 무기 공격력 (버프 등이 생기면 여기에 더한다)
    void RecalcDmg()
    {
        SetDmg(HasWeapon ? WeaponDmg : 0);
    }

    // ----------------- 방패 -----------------
    // 방패 착용: 없으면 착용, 있으면 교체 (방어도는 카드에 남은 값으로, 피격으로 깎였을 수 있음)
    public void EquipShield(EquipmentData shield, int def)
    {
        bool swap = HasShield;

        Shield = shield;
        ShieldDef = def;
        ShieldBonus = 0;
        HasShield = ShieldDef > 0;

        ShieldChanged?.Invoke(swap ? EquipmentEvent.Swap : EquipmentEvent.Equip);
    }

    // 무기 수리: amount만큼, 최대치까지. 실제로 회복된 양을 돌려준다
    public int RepairWeapon(int amount)
    {
        if (!HasWeapon) return 0;

        int max = WeaponMaxDurability;
        int before = WeaponDurability;
        WeaponDurability = Mathf.Min(max, WeaponDurability + Mathf.Max(0, amount));

        int gained = WeaponDurability - before;
        if (gained > 0) WeaponChanged?.Invoke(EquipmentEvent.Repair);
        return gained;
    }

    // 방패 수리: amount만큼, 최대치까지. 실제로 회복된 양을 돌려준다
    public int RepairShield(int amount)
    {
        if (!HasShield) return 0;

        int max = ShieldMax;
        int before = ShieldDef;
        ShieldDef = Mathf.Min(max, ShieldDef + Mathf.Max(0, amount));

        int gained = ShieldDef - before;
        if (gained > 0) ShieldChanged?.Invoke(EquipmentEvent.Repair);
        return gained;
    }

    // 무기 강화 성공: 공격력 + amount
    public void EnhanceWeapon(int amount)
    {
        if (!HasWeapon) return;
        WeaponBonus += amount;
        WeaponDurability += amount;   // 현재 내구도도 같은 양만큼
        RecalcDmg();
        WeaponChanged?.Invoke(EquipmentEvent.Enhance);
    }

    // 무기 강화 실패: 무기 파괴
    public void DestroyWeapon()
    {
        if (!HasWeapon) return;
        ClearWeapon();
        WeaponChanged?.Invoke(EquipmentEvent.Destroy);
    }

    // 방패 강화 성공: 최대 방어도와 현재 방어도 + amount
    public void EnhanceShield(int amount)
    {
        if (!HasShield) return;
        ShieldBonus += amount;
        ShieldDef += amount;
        ShieldChanged?.Invoke(EquipmentEvent.Enhance);
    }

    // 방패 강화 실패: 방패 파괴
    public void DestroyShield()
    {
        if (!HasShield) return;
        HasShield = false;
        Shield = default;
        ShieldDef = 0;
        ShieldBonus = 0;
        ShieldChanged?.Invoke(EquipmentEvent.Destroy);
    }

    public override IEnumerator OnTurnEnd(CardManager board)
    {
        TickEquipment();
        yield break;
    }

    // 턴이 끝날 때마다 CardManager가 호출: 장착한 장비의 턴 종료 효과
    public void TickEquipment()
    {
        WeaponFx.OnTurnEnd(this);
        ShieldFx.OnTurnEnd(this);
        WeaponUsed = false;   // 다음 턴 판정용으로 초기화
    }

    // 공격을 받는다: 방패가 먼저 막고, 남은 피해만 체력이 깎인다
    // 막은 만큼 방어도가 줄고, 0이 되면 방패가 부서진다
    public void TakeHit(int amount, out int blocked, out int hpLoss)
    {
        int absorb = HasShield ? Mathf.Min(ShieldDef, amount) : 0;   // 방패 수치가 실제로 깎이는 양
        EquipEffect fx = ShieldFx;   // 방패가 부서지기 전에 미리 가져옴
        bool perfect = fx.BlocksAll;
        blocked = perfect ? amount : absorb;   // 완벽 방어: 수치보다 큰 피해도 전부 막음
        hpLoss = amount - blocked;

        if (absorb > 0)
        {
            fx.OnBlock(this, absorb);
            ShieldDef -= absorb;
            if (ShieldDef <= 0)
            {
                HasShield = false;
                Shield = default;
                ShieldDef = 0;
                ShieldBonus = 0;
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
        RectTransform icon = mainValueTxt != null ? (RectTransform)mainValueTxt.transform.parent : null;
        if (icon == null) return DOTween.Sequence();
        icon.localScale = Vector3.one;
        return icon.DOPunchScale(Vector3.one * 0.35f, 0.3f, 6, 0.5f).SetLink(gameObject);
    }

    // 장착 연출: 카드의 공격력 아이콘이 펄떡인다
    public Tween PlayEquip()
    {
        RectTransform icon = subValueTxt != null ? (RectTransform)subValueTxt.transform.parent : null;
        if (icon == null) return DOTween.Sequence();
        icon.localScale = Vector3.one;
        return icon.DOPunchScale(Vector3.one * 0.35f, 0.3f, 6, 0.5f).SetLink(gameObject);
    }

    // ----------------- 회복 / 상태 효과 -----------------

    // 오버 체력: 최대 체력은 그대로 두고 현재 체력만 넘치게
    public void AddOverHp(int amount)
    {
        Hp += amount;
        RefreshStatsUI();
    }

    // 회복 (최대 체력까지). 실제로 회복된 양을 돌려준다 (팝업 숫자용)
    public int Heal(int amount)
    {
        int before = Hp;
        SetHp(Hp + amount);
        return Hp - before;
    }

    // 재생 시작. 이미 재생 중이면 남은 횟수만 새로 갱신
    public void SetRegen(int amount, int turns)
    {
        RegenAmount = amount;
        RegenTurns = turns;
        RefreshStatus();
    }

    // 독 시작. 이미 독 중이면 남은 횟수만 새로 갱신
    public void SetPoison(int amount, int turns)
    {
        PoisonAmount = amount;
        PoisonTurns = turns;
        RefreshStatus();
    }

    // 상호작용할 때마다 CardManager가 호출: 재생 → 독 순서로 한 번씩 적용
    public IEnumerator TickStatus(CardManager board)
    {
        if (RegenTurns > 0)
        {
            int healed = Heal(RegenAmount);
            board.PlayHealFx(this, healed);
            if (healed > 0) AudioManager.Play(Sfx.Heal);   // 재생 효과 틱
            RegenTurns--;
            RefreshStatus();
            if (healed > 0) yield return PlayHeal().WaitForCompletion();   // 하트 통통
        }

        if (PoisonTurns > 0)
        {
            SetLastHit(DeathCause.Poison);   // 서서히 퍼진 독: 누구인지는 비움
            TakeDmg(PoisonAmount);                 // 독은 방패로 막을 수 없다
            board.PlayPoisonFx(this, PoisonAmount);
            AudioManager.Play(Sfx.Corruption);   // 디버프 중 피해를 받을 때마다
            PoisonTurns--;
            RefreshStatus();
            yield return PlayHit(false, true).WaitForCompletion();
        }
    }

    // 플레이어 상태 갱신
    void RefreshStatus() => StatusChanged?.Invoke();

    // 서서히 효과를 얻었을 때: 플레이어가 통 튄다
    public Tween PlayStatusGain()
    {
        return portraitRect.DOPunchScale(Vector3.one * 0.12f, 0.3f, 6, 0.5f).SetLink(gameObject);
    }
}