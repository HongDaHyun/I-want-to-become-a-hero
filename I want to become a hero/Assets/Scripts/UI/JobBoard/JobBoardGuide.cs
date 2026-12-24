using System;
using System.Collections;
using Sirenix.OdinInspector;
using UnityEngine;
using TMPro;

// 구직 신문 첫 방문 도움말 (퍽트리 도움말을 본 뒤, 그다음 구직 씬에서만 나옴)
//   호수 = 경력 → 공고 3개 → 지원 자격 → 다음 호 보기와 비용 → 공고 고르기 → 도장 누르기
public class JobBoardGuide : SceneGuide
{
    protected override string Key => "guide.jobboard";

    [Title("연결")]
    [SerializeField, Required] JobBoard board;

    // 첫 입사 직후(첫 게임 오버 전)에는 경력이 0일이라 어색하니, 퍽트리 도움말을 본 뒤에만
    protected override bool CanRun => GameManager.LoadValue(PerkTreeGuide.SeenKey, false);

    protected override IEnumerator Run()
    {
        NewsPage page = board.TopPage;
        int days = GameManager.HasInstance ? GameManager.Instance.TotalDays : 0;
        RectTransform issue = page.issueTxt.rectTransform;
        RectTransform bigPost = page.postings[0].Rect;

        // 다음 호 보기 글자 (비용 숫자가 아닌 글자 쪽. 못 찾으면 버튼 전체)
        RectTransform nextRt = (RectTransform)page.nextIssueButton.transform;
        foreach (TMP_Text t in page.nextIssueButton.GetComponentsInChildren<TMP_Text>())
            if (t != page.nextCostTxt) { nextRt = t.rectTransform; break; }

        page.nextIssueButton.interactable = false;   // 안내 중에는 다음 호 보기(코인이 나감)를 막음

        // 1~2) 호수 = 경력
        yield return Say(issue, true, false, "신문의 '호'를 볼까요?\n호수로 내 경력을 알 수 있어요.");
        yield return Say(issue, true, false,
            $"지금 {days + 1}호니까\n지금까지 {days}일을 일했다는 뜻이에요.",
            "이 일수가 지원 자격의\n'경력'이 돼요. 꼭 기억해 두세요!");

        // 3~4) 공고와 지원 자격
        yield return Say(bigPost, false, false, "일자리는 한 호에 3개씩 나와요.\n가장 대우가 좋은 곳에\n지원하는 게 좋겠죠?");
        yield return Say(bigPost, false, false, "물론 지원 자격은\n꼭 맞아야 해요.");

        // 5~6) 다음 호 보기 (두 말풍선 모두 같은 자리)
        yield return Say(nextRt, false, false,
            "마음에 드는 곳이 없으면\n'다음 호 보기'로\n새 일자리를 찾을 수 있어요.");
        yield return Say(nextRt, false, false,
            "대신 코인이 들어요.\n누를 때마다 2배로 비싸지니\n조심하세요!");

        // 7) 공고 고르기 (고를 때까지)
        yield return Say(bigPost, false, true, "일자리를 골라\n동그라미를 쳐 보세요!");
        yield return new WaitUntil(() => board.HasSelection);
        yield return Close();

        // 8) 도장 누르기
        bool pressed = false;
        Action onPressed = () => pressed = true;
        page.stamp.Pressed += onPressed;
        yield return Say((RectTransform)page.stamp.transform, false, true, "그다음 도장 칸을\n눌러 지원하세요!");
        yield return new WaitUntil(() => pressed);
        page.stamp.Pressed -= onPressed;
        yield return Close();

        page.nextIssueButton.interactable = true;
        MarkSeen();
    }
}
