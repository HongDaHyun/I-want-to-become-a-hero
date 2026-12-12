using System.Collections;

// 선택지형 NPC: 인사 대사 → 플레이어 머리 위 O / X → O면 Act, X면 거절 대사 → 사라짐
//   대사는 Npcs.csv (greetLines, noLines)
public abstract class Card_Npc_Choice : Card_Npc
{
    public override IEnumerator OnInteract(Card_Player player, CardManager board)
    {
        yield return board.Say(this, data.GreetLines);
        yield return board.AskPlayer();

        if (board.Choice)
        {
            board.PlayYesBonus(player);         // 퍽(예스맨): 수락하면 승진 확률 +
            yield return Act(player, board);
        }
        else yield return board.Say(this, data.NoLines);

        if (player.IsDead) yield break;
        yield return board.ReplaceCard(this);
    }
}