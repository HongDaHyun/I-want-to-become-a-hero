using System.Collections;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

// 면접관 골렘: 스킬 = 플레이어, NPC, 보스, 이미 있는 질문 카드를 제외한 카드 중 무작위 questionCount장을 질문 카드로 바꾼다
// 질문 카드 = 플레이어만 공격하는 시한폭탄 (카운트 안에 상호작용하면 피해 없음)
public class Card_Boss_Golem : Card_Boss
{
    [Title("질문 스킬")]
    [SerializeField] int questionCount = 2;

    readonly List<Card> picks = new List<Card>();

    protected override IEnumerator UseSkill(CardManager board)
    {
        picks.Clear();
        foreach (Card c in board.Cards)
        {
            if (c == null || c == this) continue;
            if (c is Card_Player || c is Card_Npc || c is Card_Boss) continue;
            if (c is Card_Trap_Timer t && t.PlayerOnly) continue;   // 이미 질문 카드
            picks.Add(c);
        }

        // 무작위로 섞어서 앞에서부터 questionCount장
        for (int i = 0; i < picks.Count; i++)
        {
            int j = Random.Range(i, picks.Count);
            (picks[i], picks[j]) = (picks[j], picks[i]);
        }
        if (picks.Count > questionCount) picks.RemoveRange(questionCount, picks.Count - questionCount);

        yield return board.RemoveCards(picks, board.SpawnQuestion);   // 그 자리를 질문 카드로
    }
}
