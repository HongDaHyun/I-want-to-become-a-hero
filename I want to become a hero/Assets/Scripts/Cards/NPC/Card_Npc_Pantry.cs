using System.Collections;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;

// 탕비실 요정: "수제 커피 마셔 볼래?"
// O → 무작위로  성공: 체력 최대 회복 / 실패: 체력 감소 (방패로 못 막음) / 이상 없음: 아무 일 없음
// X → 아무 일 없음
public class Card_Npc_Pantry : Card_Npc_Choice
{
    enum Outcome { Success, Fail, Nothing }

    [Title("커피 결과 비율 (합이 100이 아니어도 됨)")]
    [SerializeField, Min(0)] int successWeight = 40;
    [SerializeField, Min(0)] int failWeight = 30;
    [SerializeField, Min(0)] int nothingWeight = 30;
    [SerializeField] Vector2Int failDamage = new Vector2Int(2, 4);   // 실패 피해 (둘 다 포함)
    [SerializeField] int overHp = 1;   // 성공했는데 체력이 이미 가득이면 넘치게 해 주는 양

    [Title("결과 대사")]
    [SerializeField, TextArea] string[] successLines = { "어때? 기운이 펄펄 나지?" };
    [SerializeField, TextArea] string[] overLines = { "이미 쌩쌩하네? 그럼 기운을 더 넣어 줄게!" };
    [SerializeField, TextArea] string[] failLines = { "앗... 원두 대신 뭘 넣은 거지?" };
    [SerializeField, TextArea] string[] nothingLines = { "음... 그냥 평범한 커피네." };

    void Reset()
    {
        npcName = "탕비실 요정";
        askLines = new[] { "내가 손수 만든 수제 커피 마셔 볼래?" };
        noLines = new[] { "치... 다음엔 꼭 마셔 줘!" };
    }

    protected override IEnumerator OnYes(Card_Player player, CardManager board)
    {
        if (EndingManager.HasInstance) EndingManager.Instance.AddCount("coffee");   // 결과와 상관없이 마신 횟수

        switch (Roll())
        {
            case Outcome.Success:
                if (player.Hp >= player.MaxHp)   // 이미 가득 → 오버 체력
                {
                    player.AddOverHp(overHp);
                    board.PlayHealFx(player, overHp);
                    yield return player.PlayHeal().WaitForCompletion();
                    yield return board.Say(this, overLines);
                }
                else                             // 최대 체력까지 회복
                {
                    int healed = player.Heal(player.MaxHp);
                    board.PlayHealFx(player, healed);
                    yield return player.PlayHeal().WaitForCompletion();
                    yield return board.Say(this, successLines);
                }
                break;

            case Outcome.Fail:
                int dmg = Random.Range(failDamage.x, failDamage.y + 1);
                int before = player.Hp;
                player.SetLastHit(DeathCause.Npc, this);
                player.TakeDmg(dmg);
                board.PlayHitFx(player, before - player.Hp);
                yield return player.PlayHit().WaitForCompletion();
                if (player.IsDead) yield break;
                yield return board.Say(this, failLines);
                break;

            default:
                yield return board.Say(this, nothingLines);
                break;
        }
    }

    Outcome Roll()
    {
        float luck = Mathf.Clamp01(PerkManager.Stat(PerkStat.CoffeeLuck));   // 인맥: 실패 일부를 성공으로
        int fail = Mathf.RoundToInt(failWeight * (1f - luck));
        int success = successWeight + (failWeight - fail);

        int total = success + fail + nothingWeight;
        if (total <= 0) return Outcome.Nothing;

        int r = Random.Range(0, total);
        if (r < success) return Outcome.Success;
        if (r < success + fail) return Outcome.Fail;
        return Outcome.Nothing;
    }
}
