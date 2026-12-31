using DG.Tweening;
using System.Collections;
using UnityEngine;

// 수상한 스튜: 회복인지 독인지 먹어 봐야 안다 (마녀 보스 전용)
public class Card_Stew : Card
{
    [SerializeField] Sprite stewSprite;

    public override CardType Type => CardType.Item;

    PotionData data;

    public void Setup(int index, int playerMaxHp, PotionData potion)
    {
        data = potion;
        int total = Mathf.Max(1, Mathf.RoundToInt(playerMaxHp * Random.Range(data.minRatio, data.maxRatio)));

        Init(index, "수상한 스튜", stewSprite, hp: total);

        mainValueIcon.gameObject.SetActive(false);   // 수치를 숨김
        subValueIcon.gameObject.SetActive(false);
    }

    public override IEnumerator OnInteract(Card_Player player, CardManager board)
    {
        AudioManager.Play(Sfx.Potion);

        if (data.effect == PotionEffect.Heal)
        {
            int healed = player.Heal(Hp);
            board.PlayHealFx(player, healed);
            if (healed > 0) yield return player.PlayHeal().WaitForCompletion();
        }
        else
        {
            int dmg = Mathf.Min(Hp, Mathf.Max(0, player.Hp - 1));   // 체력 1은 남김
            player.SetLastHit(DeathCause.Poison, this);
            player.TakeDmg(dmg);
            board.PlayPoisonFx(player, dmg);
            yield return player.PlayHit().WaitForCompletion();
        }
    }
}