using Sirenix.OdinInspector;
using UnityEngine;

// NPC 공통: 체력(하트)만 있다. 상호작용해도 플레이어는 이동하지 않는다
// invincible이면 맞아도 체력이 줄지 않는다 (피격 연출은 그대로, '무적' 팝업) → CardManager.HitCard에서 처리
// 종류별 대사와 동작은 상속해서 OnInteract에서 만든다 (인사 담당, 상인, 동기 등)
public class Card_Npc : Card
{
    public override CardType Type => CardType.Npc;
    public override bool FacesPlayer => true;              // 말을 걸면 플레이어 쪽을 돌아본다
    public override bool AdvanceAfterInteract => false;

    [Title("NPC")]
    [SerializeField] protected string npcName = "NPC";
    [SerializeField] protected Sprite npcSprite;
    [SerializeField] protected Sprite npcHurtSprite;
    [SerializeField] protected int hp = 5;
    [SerializeField] bool invincible;

    public bool Invincible => invincible;

    public virtual void Setup(int index) => Init(index, npcName, npcSprite, npcHurtSprite, hp: hp);
}
