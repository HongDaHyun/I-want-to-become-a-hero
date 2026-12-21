using System;
using System.Collections;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

public enum PotionEffect { Heal, Poison }

// 포션 카드 (아이템): 생성될 때 포션 종류와 수치가 무작위로 정해지고, 그에 맞춰 카드 모습이 바뀐다
// - 수치(총량) = 플레이어 최대 체력 × (ratio 범위 안에서 무작위), 최소 1
// - 최대 체력의 절반 이상이면 '큰' 포션, 미만이면 '작은' 포션
// - 서서히 효과는 총량을 횟수로 나눠 상호작용할 때마다 적용
// 먹으면 효과를 적용하고 플레이어가 그 자리로 이동한다
public class Card_Potion : Card
{
    public override CardType Type => CardType.Item;

    [Title("수치 표시")]
    [SerializeField, Required] Sprite healIcon;
    [SerializeField, Required] Sprite poisonIcon;

    public int Total { get; private set; }              // 총 회복량 / 피해량
    public int Turns { get; private set; }              // 서서히 효과 횟수 (즉시 효과는 0)
    public int PerTurn { get; private set; }            // 서서히 효과의 한 번 적용량

    public PotionData Current { get; private set; }
    public override string InfoKey => string.IsNullOrEmpty(Current.name) ? base.InfoKey : Current.name;   // "작은 회복 포션" 대신 "회복 포션"으로 찾음

    bool IsHeal => Current.effect == PotionEffect.Heal;
    bool IsOverTime => Current.maxTurns > 0;   // 횟수가 있으면 서서히 효과

    public void Setup(int index, int playerMaxHp, PotionData data)
    {
        Current = data;

        // 총량
        int total = Mathf.Max(1, Mathf.RoundToInt(playerMaxHp * UnityEngine.Random.Range(data.minRatio, data.maxRatio)));

        // 횟수
        Turns = IsOverTime ? UnityEngine.Random.Range(data.minTurns, data.maxTurns + 1) : 0;
        if (Turns > 0)
        {
            PerTurn = Mathf.Max(1, Mathf.RoundToInt((float)total / Turns));
            total = PerTurn * Turns;
        }
        else PerTurn = total;
        Total = total;

        // 최대 체력의 절반 이상이면 큰 포션
        bool large = Total >= playerMaxHp / 2f;
        string title = (large ? "큰 " : "작은 ") + Current.name;
        Sprite sprite = large && Current.largeSprite != null ? Current.largeSprite : Current.sprite;

        Init(index, title, sprite, hp: PerTurn, dmg: Turns);   // main: 수치, sub: 횟수

        mainValueImg.sprite = IsHeal ? healIcon : poisonIcon;
        subValueIcon.gameObject.SetActive(IsOverTime);   // 서서히 포션만 횟수 아이콘 표시
    }

    // 피격으로 숫자가 깎이면 실제 효과량도 맞춘다 (main = 1회 수치, sub = 횟수)
    protected override void OnHitValueChanged(int value)
    {
        PerTurn = Hp;
        if (IsOverTime) Turns = Dmg;
        Total = Turns > 0 ? PerTurn * Turns : PerTurn;   // 즉시 효과는 Total = PerTurn
    }

    public override IEnumerator OnInteract(Card_Player player, CardManager board)
    {
        AudioManager.Play(Sfx.Potion);

        if (PerkManager.PotionImmune(Current.name))   // 퍽: 이 포션 무시
        {
            board.PlayImmuneFx(player);
            yield return player.PlayStatusGain().WaitForCompletion();   // 살짝 통통 (막아냈다는 느낌)
            yield break;
        }
        if (IsOverTime)   // 서서히: 상태만 걸어 두고, 다음 상호작용부터 적용
        {
            if (IsHeal) player.SetRegen(PerTurn, Turns);
            else player.SetPoison(PerTurn, Turns);
            yield return player.PlayStatusGain().WaitForCompletion();
        }
        else if (IsHeal)  // 즉시 회복
        {
            int healed = player.Heal(Total);
            board.PlayHealFx(player, healed);
            if (healed > 0) yield return player.PlayHeal().WaitForCompletion();   // 하트 통통
        }
        else              // 즉시 피해 (방패로 막을 수 없다)
        {
            player.SetLastHit(DeathCause.Poison, this);
            player.TakeDmg(Total);
            board.PlayPoisonFx(player, Total);
            yield return player.PlayHit().WaitForCompletion();
        }
    }
}
