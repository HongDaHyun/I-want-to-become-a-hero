using System.Collections;
using Sirenix.OdinInspector;
using UnityEngine;

// 인사 담당(시험 감독관) NPC: 플레이어 레벨이 일정 이상이 되면 다음 빈 칸에 반드시 등장 (CardManager가 판단)
// Intro  : 말을 걸면 정규직 전환 시험 안내 → 그 자리에 보스(면접관 골렘) 등장 → 보스 등장 패턴
// Result : 보스를 쓰러뜨리면 다시 나타남 → 말을 걸면 시험 결과 (지금은 무작위 성공/실패를 Debug.Log로) → 사라짐
public class Card_Examiner : Card_Npc
{
    public enum Phase { Intro, Result }

    [Title("대사")]
    [SerializeField, TextArea] string[] introLines = { "정규직 전환 시험을 진행하겠습니다.", "면접관님을 모셔 오겠습니다." };
    [SerializeField, TextArea] string[] passLines = { "축하합니다. 합격입니다!" };
    [SerializeField, TextArea] string[] failLines = { "아쉽지만... 이번엔 불합격입니다." };

    public Phase CurrentPhase { get; private set; }

    public void Setup(int index, Phase phase)
    {
        CurrentPhase = phase;
        Setup(index);
    }

    public override IEnumerator OnInteract(Card_Player player, CardManager board)
    {
        int idx = Index;

        if (CurrentPhase == Phase.Intro)
        {
            yield return board.Say(this, introLines);
            yield return board.ReplaceCard(this, board.SpawnBoss);   // 그 자리에 보스

            if (board.Cards[idx] is Card_Boss boss)
                yield return boss.OnAppear(board);                   // 보스 등장 패턴
        }
        else
        {
            // TODO: 시험 결과 판정 (지금은 무작위)
            bool pass = Random.value < 0.5f;
            Debug.Log(pass ? "[정규직 전환 시험] 성공" : "[정규직 전환 시험] 실패");

            yield return board.Say(this, pass ? passLines : failLines);
            yield return board.ReplaceCard(this);                    // 그 자리에 무작위 카드
        }
    }
}
