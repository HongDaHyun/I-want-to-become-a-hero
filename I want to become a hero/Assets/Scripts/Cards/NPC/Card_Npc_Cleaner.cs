using System.Collections;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

// 청소부 슬라임 (즉시형): 말을 걸면 묻지 않고 바로 청소
// → 필드의 카드를 모두 새 카드로 바꾼다 (청소부 자신에게서 가까운 칸부터 차례로)
//     처치가 아니라 그냥 바뀌는 것이라 코인·경험치·처치 수 없음
//     제외: 플레이어, 보스, 질문 카드, 인사 담당(시험 진행 중), 청소부 자신 (청소부는 끝나고 사라짐)
public class Card_Npc_Cleaner : Card_Npc
{
    [Title("청소")]
    [SerializeField] float sweepStagger = 0.06f;   // 한 칸씩 바뀌는 간격 (0이면 한꺼번에)
    [SerializeField, TextArea] string[] cleanLines = { "반짝반짝! 깨끗해졌다!" };

    readonly List<Card> targets = new List<Card>();

    protected override IEnumerator Act(Card_Player player, CardManager board)
    {
        targets.Clear();
        foreach (Card c in board.Cards)
            if (CanSwap(c)) targets.Add(c);

        if (targets.Count > 0)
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
