using System.Collections;
using Sirenix.OdinInspector;
using UnityEngine;

// 투자 권유하는 금꺼비 과장: "딱 절반만 맡겨 보게!"
// O → 가진 코인의 절반을 가져감 (가방에서 금꺼비에게 코인이 날아감)
//     successChance 확률로 성공: 맡긴 돈의 payoutMul배를 돌려받음
//     실패: 돈은 사라지고 멋쩍은 사과
//     코인이 없으면(절반이 0) 투자 없이 끝
// X → 아무 일 없음
public class Card_Npc_Trader : Card_Npc_Choice
{
    [Title("투자")]
    [SerializeField, Range(0f, 1f)] float successChance = 0.2f;
    [SerializeField] int payoutMul = 2;           // 성공하면 맡긴 돈의 몇 배를 돌려주는지
    [SerializeField] float suspense = 0.5f;       // 돈을 가져간 뒤 결과까지 뜸 들이는 시간

    [Title("결과 대사")]
    [SerializeField, TextArea] string[] successLines = { "떡상일세! 약속대로 두 배로 돌려주지!" };
    [SerializeField, TextArea] string[] failLines = { "어... 이게 아닌데...", "허허, 미안하게 됐네." };
    [SerializeField, TextArea] string[] brokeLines = { "빈털터리한테 권할 투자는 없다네." };

    void Reset()
    {
        npcName = "금꺼비 과장";
        askLines = new[] { "자네, 내게 돈을 좀 맡겨 보지 않겠나?", "딱 절반만! 대박 나면 두 배로 돌려주지." };
        noLines = new[] { "쯧, 기회는 두 번 오지 않는다네." };
    }

    protected override IEnumerator OnYes(Card_Player player, CardManager board)
    {
        int stake = GameManager.Instance.coin / 2;   // 절반 (홀수면 내림)
        if (stake <= 0)
        {
            yield return board.Say(this, brokeLines);
            yield break;
        }

        // 가방 → 금꺼비로 코인이 날아감
        yield return board.TakeCoins(this, stake);
        yield return new WaitForSeconds(suspense);

        if (Random.value < successChance + PerkManager.Stat(PerkStat.TraderChance))
        {
            int payout = stake * payoutMul;
            board.PlayCoinFx(this, payout);      // "+N" 팝업
            board.PlayCoinPieces(this, payout);  // 금꺼비 → 가방으로 코인이 날아감
            yield return board.Say(this, successLines);
        }
        else
        {
            yield return board.Say(this, failLines);
            if (EndingManager.HasInstance) EndingManager.Instance.AddCount("toad");   // 투자 실패
        }
    }
}
