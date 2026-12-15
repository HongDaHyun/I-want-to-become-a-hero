using System.Collections;
using DG.Tweening;
using UnityEngine;

public class Card_Monster : Card
{
    public override CardType Type => CardType.Monster;
    public override bool FacesPlayer => true;

    // 이번 상호작용으로 몬스터가 처치됐는지 → 처치됐을 때만 플레이어가 이 칸으로 이동한다
    bool defeated;
    public override bool AdvanceAfterInteract => false;   // 처치해도 플레이어는 이동하지 않음 (자리에 코인 카드가 생김)

    // 처치 시 경험치 (= 젬 개수) = 최대 체력 ÷ 2 (정수 나눗셈이라 자동 내림, 최소 1개)
    public int Exp => Mathf.Max(1, MaxHp / 2);

    // 체력 = CSV 체력 ± 스테이지 레벨 (Card.RollByStage)
    // fixedHp: 0보다 크면 무작위 대신 이 체력 (튜토리얼)
    public void Setup(int index, MonsterData data, int fixedHp = 0)
        => Init(index, data.name, data.sprite, data.hurtSprite,
                hp: fixedHp > 0 ? fixedHp : RollByStage(data.hp), id: data.id);   // 몬스터는 공격력 없음

    protected override void OnReset()
    {
        defeated = false;
    }

    // 플레이어가 이 몬스터와 부딪혔을 때
    public override IEnumerator OnInteract(Card_Player player, CardManager board)
    {
        defeated = false;

        if (player.HasWeapon)
            yield return FightWithWeapon(player, board);
        else
            yield return FightBareHanded(player, board);

        if (defeated) yield return board.ReplaceCard(this);   // 추가: 처치 → 이 자리에 코인 카드
    }

    // 무기가 있을 때: 플레이어가 공격해서 몬스터 체력을 깎고, 무기 내구도가 1 줄어든다
    //   몬스터 체력 ≤ 공격력 → 처치 (플레이어가 이 칸으로 이동)
    //   몬스터 체력 > 공격력 → 체력만 깎이고 그 자리에 남는다 (플레이어는 이동하지 않음)
    //   내구도가 0이 되면 무기가 사라진다
    IEnumerator FightWithWeapon(Card_Player player, CardManager board)
    {
        int dmg = player.Dmg;
        bool lifesteal = player.Weapon.skill == EquipmentSkill.Lifesteal;   // 무기가 부서지기 전에 미리 확인
        int healed = 0;

        Sequence atk = DOTween.Sequence().SetLink(gameObject);
        atk.Append(player.PlayAttack());
        atk.InsertCallback(0.15f, () =>   // 플레이어의 돌진이 닿는 순간
        {
            int overkill = dmg - Hp;       // 몬스터 남은 체력보다 넘친 피해
            TakeDmg(dmg);
            board.PlayHitFx(this, dmg);
            player.UseWeapon();            // 내구도 -1 (0이 되면 무기 해제)

            if (lifesteal && overkill > 0) // 흡혈: 넘친 피해만큼 회복
            {
                healed = player.Heal(overkill);
                board.PlayHealFx(player, healed);
            }
        });
        atk.Insert(0.15f, PlayHit());
        yield return atk.WaitForCompletion();

        if (healed > 0) yield return player.PlayHeal().WaitForCompletion();   // 하트 통통

        defeated = IsDead;
        if (defeated) board.PlayExpGems(this, Exp);
    }

    // 무기가 없을 때: 몬스터의 현재 체력만큼 플레이어가 피해를 입는다
    //   몬스터 체력 < 플레이어 체력 → 피해를 입고 몬스터를 잡는다
    //   몬스터 체력 ≥ 플레이어 체력 → 체력이 0이 되어 게임 오버 (판정은 CardManager가 함)
    IEnumerator FightBareHanded(Card_Player player, CardManager board)
    {
        int dmg = Hp;

        // 방패 방어도보다 센 몬스터: 방패가 막아낸 만큼 몬스터도 깎이고, 방패는 부서지고, 다음 턴으로 (완벽 방어 방패는 제외)
        if (player.HasShield && player.Shield.skill != EquipmentSkill.PerfectBlock && dmg > player.ShieldDef)
        {
            yield return BlockWithShield(player, board);
            yield break;
        }

        Sequence atk = DOTween.Sequence().SetLink(gameObject);
        atk.Append(PlayAttack());
        atk.InsertCallback(0.15f, () =>   // 몬스터의 돌진이 닿는 순간
        {
            player.SetLastHit(this is Card_Boss ? DeathCause.Boss : DeathCause.Monster, this);
            player.TakeHit(dmg, out int blocked, out int hpLoss);   // 방패가 먼저 막는다
            if (hpLoss > 0) board.PlayHitFx(player, hpLoss);
            player.PlayHit(hpLoss == 0);                             // 다 막았으면 하늘색
        });
        yield return atk.WaitForCompletion();

        defeated = !player.IsDead;
        if (defeated)
        {
            TakeDmg(Hp);                     // 맨손으로 잡아도 쓰러진 것 → 체력 0 (처치 집계, 사라지기 전 숫자도 0)
            board.PlayExpGems(this, Exp);
        }
    }

    // 방패로 나눠 막기: 몬스터가 공격 → 방패가 방어도만큼 막고 부서짐 → 막아낸 만큼 몬스터 체력 감소
    //   플레이어 체력은 그대로, 몬스터는 남고 플레이어는 이동하지 않음 (다음 턴)
    IEnumerator BlockWithShield(Card_Player player, CardManager board)
    {
        int def = player.ShieldDef;

        Sequence atk = DOTween.Sequence().SetLink(gameObject);
        atk.Append(PlayAttack());
        atk.InsertCallback(0.15f, () =>   // 몬스터의 돌진이 방패에 닿는 순간
        {
            player.TakeHit(def, out _, out _);   // 방어도만큼만 → 방패가 전부 막고 0이 되어 부서짐
            TakeDmg(def);                        // 막아낸 만큼 몬스터 체력 감소
            board.PlayHitFx(this, def);
            player.PlayHit(true);                // 플레이어는 하늘색으로 흔들림 (피해 없음)
        });
        atk.Insert(0.15f, PlayHit(false, true));   // 몬스터는 소리 없이 연출만 (방패 소리만 나도록)
        yield return atk.WaitForCompletion();

        defeated = false;   // 몬스터는 남음 → 이 칸으로 이동하지 않음
    }
}