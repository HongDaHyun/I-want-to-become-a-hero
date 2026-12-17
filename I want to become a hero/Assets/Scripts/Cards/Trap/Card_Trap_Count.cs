using System.Collections;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;
using System;
using System.Collections.Generic;

// 턴제형 트랩: 카운트가 남아 있는 동안 활성 → 밟으면 피해를 입고 트랩은 사라진다
// 턴이 끝날 때마다 카운트 -1, 0이 되면 비활성 → 이때 밟으면 피해 없이 해체
// 비활성인 채로 한 턴이 지나면 다시 최대 카운트로 활성화
public class Card_Trap_Count : Card_Trap
{
    [Title("턴제형")]
    [SerializeField] Sprite atkOnIcon;    // 활성: 기본 공격력 아이콘
    [SerializeField] Sprite atkOffIcon;   // 비활성: 회색 공격력 아이콘

    const int MinCount = 2, MaxCount = 5;   // 활성 카운트 범위 (둘 다 포함)
    int fixedCount;                         // 0보다 크면 무작위 대신 이 값 (튜토리얼)
    int ranCount;
    public bool Active => Count > 0;

    CountTrapData data;

    public void Setup(int index, bool skipFirstTick, CountTrapData data, int fixedCount = 0)
    {
        this.data = data;
        this.fixedCount = fixedCount;
        SetupTrap(index, skipFirstTick, data.dmg);
    }

    protected override void OnSetup(int index)
    {
        ranCount = fixedCount > 0 ? fixedCount : UnityEngine.Random.Range(MinCount, MaxCount + 1);
        Init(index, data.name, data.sprite, hp: Power, dmg: ranCount);   // main: 공격력, sub: 카운트
        SetCount(ranCount);
    }

    // 비활성(카운트 0)일 때는 공격력을 회색 0으로 보여 준다 (실제 Power, Hp는 그대로)
    protected override void RefreshStatsUI()
    {
        base.RefreshStatsUI();
        if (mainValueTxt == null) return;

        if (!Active) mainValueTxt.text = "0";
        if (mainValueImg != null && atkOnIcon != null && atkOffIcon != null)
            mainValueImg.sprite = Active ? atkOnIcon : atkOffIcon;
    }

    protected override IEnumerator OnTick(CardManager board)
    {
        bool changed = false;   // 활성 ↔ 비활성이 바뀐 틱인지
        if (Active)
        {
            SetCount(Count - 1);
            if (!Active)   // 0 → 비활성
            {
                changed = true;
                ChangePortrait(data.offSprite);
                AudioManager.Play(Sfx.TrapInactive);
            }
        }
        else
        {
            changed = true;
            SetCount(ranCount);                            // 못 밟고 지나감 → 다시 활성
            ChangePortrait(data.sprite);
            AudioManager.Play(Sfx.TrapActive);
        }
        if (changed) ShowAboveFog(true);   // 안개에 가려도 상태가 바뀌는 건 보이게
        yield return PlayTick(changed ? 0.2f : 0.08f).WaitForCompletion();
        if (changed) ShowAboveFog(false);
    }

    public override IEnumerator OnInteract(Card_Player player, CardManager board)
    {
        if (!Active) yield break;          // 비활성: 피해 없이 해체
        board.HitCard(player, Power, DeathCause.Trap, this);      // 활성: 피해를 입고 트랩은 사라짐
        yield return new WaitForSeconds(0.35f);
    }

    Tween PlayTick(float strength)
    {
        transform.DOKill(true);
        return transform.DOPunchScale(Vector3.one * strength, 0.25f, 6, 0.5f).SetLink(gameObject);
    }
}
