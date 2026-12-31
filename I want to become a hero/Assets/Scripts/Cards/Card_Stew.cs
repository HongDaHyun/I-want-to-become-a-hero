using DG.Tweening;
using System.Collections;
using UnityEngine;

// ¼ö»óÇÑ ½ºÆ©: È¸º¹ÀÎÁö µ¶ÀÎÁö ¸Ô¾î ºÁ¾ß ¾È´Ù (¸¶³à º¸½º Àü¿ë)
public class Card_Stew : Card
{
    [SerializeField] Sprite stewSprite;

    public override CardType Type => CardType.Item;

    PotionData data;

    public void Setup(int index, int playerMaxHp, PotionData potion)
    {
        data = potion;
        int total = Mathf.Max(1, Mathf.RoundToInt(playerMaxHp * Random.Range(data.minRatio, data.maxRatio)));

        Init(index, "¼ö»óÇÑ ½ºÆ©", stewSprite, hp: total);

        mainValueIcon.gameObject.SetActive(false);   // ¼öÄ¡¸¦ ¼û±è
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
            int dmg = Mathf.Min(Hp, Mathf.Max(0, player.Hp - 1));   // Ã¼·Â 1Àº ³²±è
            player.SetLastHit(DeathCause.Poison, this);
            player.TakeDmg(dmg);
            board.PlayPoisonFx(player, dmg);
            yield return player.PlayHit().WaitForCompletion();
        }
    }
}