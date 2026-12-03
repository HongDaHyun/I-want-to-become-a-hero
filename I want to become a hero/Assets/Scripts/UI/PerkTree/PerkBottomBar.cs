using System;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;

// 퍽트리 아래쪽 막대
//   분기 탭 6개: 누르면 그 분기의 대표(가장 안쪽) 노드로 화면이 부드럽게 이동
//   가운데로: 사원증(가운데)으로 이동
//   마지막으로 누른 버튼에 빨간 테두리(Glow)가 켜진다 (처음엔 가운데로)
// 탭 몸통(Body) 색은 분기 색으로 자동 (PerkTreeView.BranchColor)
public class PerkBottomBar : MonoBehaviour
{
    [Serializable]
    public class Tab
    {
        public Button button;
        public Image body;   // 분기 색을 입힐 동그라미 몸통
        public Image glow;   // 선택됐을 때 켜지는 테두리
    }

    [Title("연결")]
    [SerializeField, Required] PerkTreeView tree;
    [SerializeField, Required] PerkPanZoom panZoom;

    [Title("버튼 (Branch Tabs는 PerkBranch 순서: 처세술, 재테크, 헬스, 자격증, 야근, 인맥)")]
    [SerializeField] Tab[] branchTabs = new Tab[6];
    [SerializeField] Tab centerTab;

    void Start()
    {
        for (int i = 0; i < branchTabs.Length; i++)
        {
            Tab tab = branchTabs[i];
            if (tab == null || tab.button == null) continue;

            PerkBranch branch = (PerkBranch)i;
            if (tab.body != null) tab.body.color = PerkTreeView.BranchLightColor(branch);   // 몸통은 분기 색의 밝은 버전 (아이콘이 잘 보이게)
            tab.button.onClick.AddListener(() => OnBranch(branch, tab));
        }

        if (centerTab != null && centerTab.button != null)
            centerTab.button.onClick.AddListener(OnCenter);

        Select(centerTab);   // 처음엔 가운데
    }

    void OnBranch(PerkBranch branch, Tab tab)
    {
        if (tree.TryGetBranchRoot(branch, out Vector2 point))
            panZoom.FocusOn(point);
        Select(tab);
    }

    void OnCenter()
    {
        panZoom.FocusOn(Vector2.zero);
        Select(centerTab);
    }

    // 고른 버튼만 테두리 켜기
    void Select(Tab selected)
    {
        foreach (Tab t in branchTabs) SetGlow(t, t == selected);
        SetGlow(centerTab, centerTab == selected);
    }

    static void SetGlow(Tab t, bool on)
    {
        if (t == null || t.glow == null) return;
        t.glow.gameObject.SetActive(on);
        t.glow.color = GameColors.I.red;   // 보유 노드 테두리, 연결선과 같은 색
    }
}
