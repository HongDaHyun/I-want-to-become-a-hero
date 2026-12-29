using System.Collections.Generic;
using UnityEngine;
using System.Collections;

// 장비 특수 효과. 아무것도 안 하는 기본 동작 = 효과 없음(None). 필요한 시점만 override 한다.
public class EquipEffect
{
    public virtual void OnAttack(Card_Player p, CardManager board, int overkill) { }   // 무기: 공격이 닿는 순간 (무기가 닳기 전)
    public virtual IEnumerator OnKill(Card_Player p, CardManager board, Card killed) { yield break; }   // 처치했을 때 (무기로 = 무기 효과, 맨손 = 방패 효과)
    public virtual void OnBlock(Card_Player p, int absorbed) { }                        // 방패: 피해를 막았을 때
    public virtual void OnTurnEnd(Card_Player p) { }                                    // 턴이 끝날 때
    public virtual bool BlocksAll => false;                                             // 방패: 수치보다 큰 피해도 전부 막음
    public virtual float ExpBonus => 0f;                                                // 장착 중 경험치 보너스 (0.1 = +10%)
}

public static class EquipEffects
{
    public static readonly EquipEffect None = new EquipEffect();

    // CSV의 skill 열(EquipmentSkill) → 효과. 새 효과는 여기에 한 줄 추가
    static readonly Dictionary<EquipmentSkill, EquipEffect> map = new Dictionary<EquipmentSkill, EquipEffect>
    {
        { EquipmentSkill.Lifesteal,    new LifestealEffect() },
        { EquipmentSkill.PerfectBlock, new PerfectBlockEffect() },
        { EquipmentSkill.Grow,         new GrowEffect() },
        { EquipmentSkill.Pickpocket,   new PickpocketEffect() },
        { EquipmentSkill.Dull,         new DullEffect() },
        { EquipmentSkill.Absorb,       new AbsorbEffect() },
        { EquipmentSkill.Scholar,      new ScholarEffect() },
        { EquipmentSkill.Quake,        new QuakeEffect() },
        { EquipmentSkill.Rust,         new RustEffect() },
    };

    public static EquipEffect Of(EquipmentSkill skill) => map.TryGetValue(skill, out EquipEffect fx) ? fx : None;
}

// 이글이글 양날도끼: 몬스터 남은 체력보다 넘친 피해만큼 체력 회복
public class LifestealEffect : EquipEffect
{
    public override void OnAttack(Card_Player p, CardManager board, int overkill)
    {
        if (overkill <= 0) return;
        int healed = p.Heal(overkill);
        board.PlayHealFx(p, healed);
    }
}

// 성기사의 방패: 남은 수치보다 큰 피해도 전부 막음
public class PerfectBlockEffect : EquipEffect
{
    public override bool BlocksAll => true;
}

// 카타나: 처치할 때마다 공격력 +1
public class GrowEffect : EquipEffect
{
    public override IEnumerator OnKill(Card_Player p, CardManager board, Card killed)
    {
        p.GrowWeapon(1);
        yield break;
    }
}

// 훈련용 단검: 처치하면 코인 +1
public class PickpocketEffect : EquipEffect
{
    public override IEnumerator OnKill(Card_Player p, CardManager board, Card killed)
    {
        board.PlayBonusCoin(killed, 1);
        yield break;
    }
}

// 커터칼: 공격할 때마다 공격력 -1
public class DullEffect : EquipEffect
{
    public override void OnAttack(Card_Player p, CardManager board, int overkill) => p.DullWeapon(1);
}

// 슬라임 방패: 피해를 막을 때마다 체력 +1
public class AbsorbEffect : EquipEffect
{
    public override void OnBlock(Card_Player p, int absorbed)
    {
        if (p.Heal(1) > 0) AudioManager.Play(Sfx.Heal);
    }
}

// 두꺼운 책: 장착 중 경험치 +10%
public class ScholarEffect : EquipEffect
{
    public override float ExpBonus => 0.1f;
}

// 대문짝 방패: 처치하면 지진
public class QuakeEffect : EquipEffect
{
    public override IEnumerator OnKill(Card_Player p, CardManager board, Card killed) => board.Quake(1, killed);
}

// 녹슨 검: 쓰지 않으면 녹이 슨다
public class RustEffect : EquipEffect
{
    public override void OnTurnEnd(Card_Player p)
    {
        if (!p.WeaponUsed) p.UseWeapon();
    }
}