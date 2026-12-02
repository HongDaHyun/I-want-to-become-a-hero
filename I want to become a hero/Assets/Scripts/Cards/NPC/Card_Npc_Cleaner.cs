using System.Collections;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

// 청소부 슬라임: "싹 치워 줄까?"
// O → 필드의 카드를 모두 새 카드로 바꾼다 (청소부 자신에게서 가까운 칸부터 차례로)
//     처치가 아니라 그냥 바뀌는 것이라 코인·경험치·처치 수 없음
//     제외: 플레이어, 보스, 질문 카드, 인사 담당(시험 진행 중), 청소부 자신 (청소부는 끝나고 사라짐)
// X → 아무 일 없음
public class Card_Npc_Cleaner : Card_Npc_Choice
{
    [Title("청소")]
    [SerializeField] float sweepStagger = 0.06f;   // 한 칸씩 바뀌는 간격 (0이면 한꺼번에)
    [SerializeField, TextArea] string[] cleanLines = { "반짝반짝! 깨끗해졌다!" };
    [SerializeField, TextArea] string[] nothingLines = { "어라? 치울 게 없네." };

    readonly List<Card> targets = new List<Card>();

    void Reset()
    {
        npcName = "청소부 슬라임";
        askLines = new[] { "여기 좀 지저분한데... 싹 치워 줄까?" };
        noLines = new[] { "흥, 나중에 후회하지 마!" };
    }

    protected override IEnumerator OnYes(Card_Player player, CardManager board)
    {
        targets.Clear();
        foreach (Card c in board.Cards)
            if (CanSwap(c)) targets.Add(c);

        if (targets.Count == 0)
        {
            yield return board.Say(this, nothingLines);
            yield break;
        }

        yield return board.SwapCards(targets, Index, sweepStagger);
        yield return board.Say(this, cleanLines);
    }

    bool CanSwap(Card c)
    {
        if (c == null || c == this) return false;

        switch (c)
        {
            case Card_Player _:
            case Card_Boss _:
            case Card_Examiner _:
                return false;
            case Card_Trap_Timer t when t.PlayerOnly:   // 질문 카드
                return false;
            default:
                return true;
        }
    }
}
