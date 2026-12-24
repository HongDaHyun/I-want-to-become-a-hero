using System.Collections;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;

// 퍽트리 첫 방문 도움말
//   코인 → 재테크 퍽 누르기(다른 노드는 막힘) → 효과 설명 → 취득하기 → 계속 스펙업 → 구직하기 버튼
//   첫 퍽(perkId)을 살 수 있는 코인이 있어야 시작 (첫 입사 때 기본금을 줌 → JobBoard.GrantStarterFund)
public class PerkTreeGuide : SceneGuide
{
    public const string SeenKey = "guide.perktree";   // 구직 신문 도움말이 이 키를 봄
    protected override string Key => SeenKey;

    [Title("연결")]
    [SerializeField, Required] PerkTreeView tree;
    [SerializeField, Required] PerkPanZoom panZoom;
    [SerializeField, Required] PerkPopup popup;

    [Title("가리킬 곳")]
    [SerializeField, Required] RectTransform coinTarget;    // 오른쪽 위 통장 코인
    [SerializeField, Required] RectTransform hireTarget;    // 구직하기 버튼
    [SerializeField, Required] Button hireButton;           // 구직하기 버튼 (누르면 말풍선을 닫음)

    [Title("체험할 퍽")]
    [SerializeField] string perkId = "fin_1";               // 재테크 대표 노드 (Perks_Finance.csv의 첫 줄)
    [SerializeField] float popupWait = 0.5f;                // 팝업이 올라오는 시간 (말풍선 위치를 늦게 잡으려고)
    [SerializeField] int extraCoin = 5;                     // 안내에 필요한 여분 (구직 신문 '다음 호 보기' 첫 비용. JobBoard의 Next Base Cost와 같게)

    protected override bool CanRun =>
        PerkManager.HasInstance && GameManager.HasInstance && PerkManager.Instance.GetState(perkId) == PerkState.Available;

    protected override IEnumerator Run()
    {
        PerkManager pm = PerkManager.Instance;
        SetLocked(true);          // 구직하기 / 아래 탭은 퍽을 사기 전까지 막음
        panZoom.Locked = true;    // 둘러보기(드래그·확대·축소)도 막음
        tree.ClickFilter = id => id == perkId;   // 다른 노드는 누르면 도리도리만

        // 1) 코인
        yield return Say(coinTarget, true, false, "모은 코인으로\n스펙업을 할 수 있어요.");

        // 1-2) 코인이 모자라면 첫 스펙업을 해 볼 만큼 지원금 (퍽 가격 + 구직 신문 '다음 호 보기' 한 번)
        if (pm.TryGetPerk(perkId, out PerkData perk))
        {
            int need = perk.cost + extraCoin;
            if (pm.Bank < need)
            {
                yield return Say(coinTarget, true, false, "처음이니까\n스펙업 지원금을 드릴게요!");
                GameManager.Instance.Deposit(need - pm.Bank);   // 통장 숫자가 톡 튐
                yield return new WaitForSeconds(0.6f);
            }
        }

        // 2) 재테크 노드로 이동
        if (!tree.TryGetNode(perkId, out RectTransform node, out Vector2 pos))
        {
            Debug.LogWarning($"[PerkTreeGuide] 노드 '{perkId}'를 찾지 못했어요. Perk Id 칸과 Tree 연결을 확인하세요.");
            SetLocked(false);
            panZoom.Locked = false;
            tree.ClickFilter = null;
            yield break;
        }
        panZoom.FocusOn(pos);
        yield return new WaitForSeconds(0.7f);

        bool explained = false;
        while (pm.GetState(perkId) != PerkState.Owned)
        {
            if (!popup.IsOpen)
            {
                yield return Say(node, false, true, "재테크 퍽을\n한번 눌러 보세요!");
                yield return new WaitUntil(() => popup.IsOpen || pm.GetState(perkId) == PerkState.Owned);
                yield return Close();
                if (pm.GetState(perkId) == PerkState.Owned) break;
            }
            yield return new WaitForSeconds(popupWait);   // 팝업이 다 올라온 뒤

            // 3) 효과 설명 (처음 한 번만)
            if (!explained)
            {
                explained = true;
                yield return Say(popup.EffectRect, false, false, "투자하면 더 많은 코인을\n벌 수 있어요.");
            }

            // 4) 취득하기 버튼
            yield return Say(popup.BuyRect, false, true, "한번 투자해 볼까요?");
            yield return new WaitUntil(() => pm.GetState(perkId) == PerkState.Owned || !popup.IsOpen);
            yield return Close();
        }

        yield return new WaitUntil(() => !popup.IsOpen);   // 취득 체크 후 팝업이 닫힐 때까지

        // 퍽을 샀으니 전부 풀어 줌
        tree.ClickFilter = null;
        SetLocked(false);
        panZoom.Locked = false;

        // 5) 계속 스펙업
        yield return Say(node, false, false, "이렇게 계속\n스펙업을 해 나가요.");

        // 6) 구직하기 버튼
        hireButton.onClick.AddListener(() => StartCoroutine(Close()));   // 누르면 말풍선 닫고 씬 이동
        yield return Say(hireTarget, true, true, "그럼 이제 새 일자리를\n구해볼까요?\n버튼을 눌러 보세요!");
        MarkSeen();   // 마지막 안내까지 봤을 때만 저장 (중간에 나가면 다음에 다시)
    }
}
