using System.Collections;
using Sirenix.OdinInspector;
using UnityEngine;

// 선택지형 NPC 공통
//   1. 준비된 대사를 한다
//   2. 플레이어 머리 위에 O / X 말풍선
//   3. O → OnYes (NPC마다 다른 이벤트)   X → 거절 대사
//   4. 설정에 따라 NPC가 사라진다
// 새 선택지 NPC는 이 클래스를 상속해서 OnYes만 만들면 된다
public abstract class Card_Npc_Choice : Card_Npc
{
    [Title("선택지 대사")]
    [SerializeField, TextArea] protected string[] askLines = { "해 볼래?" };
    [SerializeField, TextArea] protected string[] noLines = { "그래, 다음에 또 봐." };

    [Title("선택 후")]
    [SerializeField] bool leaveAfterYes = true;   // O를 고르면 사라짐
    [SerializeField] bool leaveAfterNo = true;    // X를 고르면 사라짐 (끄면 다시 말을 걸 수 있음)

    public override IEnumerator OnInteract(Card_Player player, CardManager board)
    {
        yield return board.Say(this, askLines);   // 1. 질문 (탭하면 닫힘)
        yield return board.AskPlayer();           // 2. O / X
        bool yes = board.Choice;
        if (yes) board.PlayYesBonus(player);   // 퍽(예스맨): 수락하면 승진 확률 +

        if (yes) yield return OnYes(player, board);   // 3
        else yield return board.Say(this, noLines);

        if (player.IsDead) yield break;   // 이벤트로 쓰러지면 게임 오버로 바로

        if (yes ? leaveAfterYes : leaveAfterNo)   // 4
            yield return board.ReplaceCard(this);
    }

    // O를 골랐을 때의 이벤트
    protected abstract IEnumerator OnYes(Card_Player player, CardManager board);
}
