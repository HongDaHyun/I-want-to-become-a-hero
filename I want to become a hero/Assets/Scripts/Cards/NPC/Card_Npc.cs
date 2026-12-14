using System.Collections;
using UnityEngine;

// NPC 기본형: 말을 걸면 인사 대사 → 행동(Act) → 사라짐. 플레이어는 이동하지 않는다
//   이름·체력·스프라이트·대사는 Npcs.csv (CardManager가 생성할 때 Setup으로 넣어 줌)
//   invincible이면 맞아도 체력이 줄지 않는다 ('무적' 팝업) → CardManager.HitCard에서 처리
//   새 NPC는 이 클래스(또는 선택지형 Card_Npc_Choice)를 상속해서 Act만 만들면 된다
public class Card_Npc : Card
{
    public override CardType Type => CardType.Npc;
    public override bool FacesPlayer => true;              // 말을 걸면 플레이어 쪽을 돌아본다
    public override bool AdvanceAfterInteract => false;

    protected NpcData data;
    public bool Invincible => data.invincible;

    public void Setup(int index, NpcData npc)
    {
        data = npc;
        Init(index, npc.name, npc.sprite, npc.hurtSprite, hp: npc.hp, id: npc.id);
    }

    public override IEnumerator OnInteract(Card_Player player, CardManager board)
    {
        yield return board.Say(this, data.GreetLines);
        yield return Act(player, board);

        if (player.IsDead) yield break;   // 행동으로 쓰러지면 게임 오버로 바로
        yield return board.ReplaceCard(this);
    }

    // NPC마다 다른 행동 (기본: 대사만 하고 끝)
    protected virtual IEnumerator Act(Card_Player player, CardManager board) { yield break; }
}