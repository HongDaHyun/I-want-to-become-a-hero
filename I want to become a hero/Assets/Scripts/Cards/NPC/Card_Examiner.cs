using System.Collections;
using Sirenix.OdinInspector;
using UnityEngine;

// 인사 담당(시험 감독관) NPC: 플레이어 레벨이 일정 이상이 되면 다음 빈 칸에 반드시 등장 (CardManager가 판단)
// Intro  : 말을 걸면 정규직 전환 시험 안내 → 그 자리에 보스(면접관 골렘) 등장 → 보스 등장 패턴
// Result : 보스를 쓰러뜨리면 다시 나타남 → 말을 걸면 시험 결과 → 도장 → 축하/불합격 대사 → (합격) 엘리베이터로 새 층 / (불합격) 사라짐
public class Card_Examiner : Card_Npc
{
    public override int TurnOrder => 2;   // Card_Examiner

    public enum Phase { Intro, Result }

    [Title("대사")]
    [SerializeField, TextArea] string[] introLines = { "정규직 전환 시험을 진행하겠습니다.", "면접관님을 모셔 오겠습니다." };   // 기본 안내 (Bosses.csv의 examinerLines가 비었을 때만)
    [SerializeField, TextArea] string[] resultLines = { "수고하셨습니다.", "이제 시험 결과를 알려드리겠습니다." };   // 결과 발표 전 (합격/불합격 공통)
    [SerializeField, TextArea] string[] passLines = { "승진 축하드립니다." };                                         // 도장 연출 뒤 (합격)
    [SerializeField, TextArea] string[] failLines = { "아쉽지만... 이번엔 불합격입니다." };                           // 도장 연출 뒤 (불합격)
    [SerializeField, TextArea] string[] firedLines = { "더 이상 기회는 없습니다.", "그동안 수고 많으셨습니다." };   // 마지막 기회까지 불합격 (해고)
    [SerializeField, TextArea] string retryFormat = "재시험 기회는\n{0}번 남았습니다.";                          // 불합격 (기회 남음). {0} = 남은 횟수
    readonly string[] oneLine = new string[1];

    [System.Serializable]
    public struct IdleLine
    {
        public int turn;                  // 방치한 턴 수 (인사담당이 나온 뒤, 누르지 않고 지나간 턴)
        [TextArea] public string line;
    }

    [Title("방치 대사 (누르지 않고 턴만 보내면. 마지막 항목의 턴이 되면 대사 뒤 바로 보스를 부름)")]
    [SerializeField]
    IdleLine[] idleLines =
    {
        new IdleLine { turn = 5,  line = "저기요...?" },
        new IdleLine { turn = 8,  line = "똑똑.." },
        new IdleLine { turn = 12, line = "흠.. 그냥 시작하겠습니다" },
    };

    int idleTurns;       // 방치한 턴 수
    int nextIdle;        // 다음에 할 방치 대사 번호
    bool skipTick;       // 나온 턴은 세지 않음

    public Phase CurrentPhase { get; private set; }

    public void Setup(int index, NpcData npc, Phase phase)
    {
        CurrentPhase = phase;
        idleTurns = 0;
        nextIdle = 0;
        skipTick = phase == Phase.Intro;   // 나온 그 턴의 끝은 세지 않음
        Setup(index, npc);
    }

    public override IEnumerator OnInteract(Card_Player player, CardManager board)
    {
        if (CurrentPhase == Phase.Intro)
        {
            yield return StartExam(board);
        }
        else
        {
            // 승진 판정 (확률은 GameManager). 마지막 직급이면 불합격 처리
            bool pass = board.RollPromotion();
            Debug.Log($"[정규직 전환 시험] {(pass ? "성공" : "실패")} (보이는 확률 {board.PromotionChance:P0}, 실제 {board.ExamChanceDebug:P0})");

            yield return board.Say(this, resultLines, false, board.Tension);   // 1. 긴장감 소리와 함께: 수고하셨습니다 → 결과 알려드리겠습니다
            yield return board.PlayExamResult(pass);                  // 2~6. 줌인 → 도장 쾅 → (합격) 연기 펑 + 승진
            if (pass) AudioManager.Play(Sfx.PromotionSound);   // 축하 대사와 함께
            yield return board.Say(this, pass ? passLines : failLines);   // 7. 축하 / 불합격 대사

            // 7-1. 불합격: 기회를 다 썼으면 해고(게임 오버), 남았으면 남은 횟수 안내
            if (board.FiredPending)
            {
                yield return board.Say(this, firedLines);
                yield return board.PlayFired();
                yield break;
            }
            if (!pass)
            {
                oneLine[0] = string.Format(retryFormat, board.ExamTriesLeft);
                yield return board.Say(this, oneLine);
            }

            // 8. 합격(엘리베이터): 감독관은 지금 층에 남고 판째로 떠나감 → 새 층
            if (board.RidePending)
            {
                yield return board.RidePendingElevator();
                yield break;
            }
            yield return board.ReplaceCard(this);                     // 8. 인사 담당 사라짐 (불합격 / 엘리베이터 끔)
        }
    }

    // 턴이 끝날 때: 방치 대사 (인사담당은 일반 카드가 다 끝난 뒤에 불림)
    public override IEnumerator OnTurnEnd(CardManager board)
    {
        if (CurrentPhase != Phase.Intro || idleLines == null || idleLines.Length == 0) yield break;
        if (skipTick) { skipTick = false; yield break; }

        idleTurns++;
        if (nextIdle >= idleLines.Length || idleTurns < idleLines[nextIdle].turn) yield break;

        bool last = nextIdle == idleLines.Length - 1;
        oneLine[0] = idleLines[nextIdle].line;
        nextIdle++;
        yield return board.Say(this, oneLine);

        if (last) yield return StartExam(board);   // 마지막 대사 뒤 바로 보스를 부름
    }

    // 시험 안내 → 그 자리에 보스 → 보스 등장 패턴 (누르거나, 방치하다 마지막 대사가 끝나면)
    IEnumerator StartExam(CardManager board)
    {
        int idx = Index;
        string[] guide = board.DungeonBoss.ExaminerLines;                  // 보스마다 다른 안내 (Bosses.csv)
        yield return board.Say(this, guide.Length > 0 ? guide : introLines);   // 비어 있으면 프리팹 기본 안내
        yield return board.ReplaceCard(this, board.SpawnBoss);   // 그 자리에 보스

        if (board.Cards[idx] is Card_Boss boss)
            yield return boss.OnAppear(board);                   // 보스 등장 패턴
    }
}
