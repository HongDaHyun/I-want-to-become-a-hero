using System.Collections.Generic;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 퍽트리 화면: Perks.csv를 읽어 노드와 연결선을 자동으로 배치한다
//   배치: 분기마다 방향(각도)을 정하고, 단계(depth)가 깊을수록 가운데에서 멀리
//         같은 분기·같은 단계에 노드가 여럿이면 옆으로 벌린다
//   단계: 선행 노드가 없으면 1, 있으면 (선행 노드 중 가장 깊은 단계 + 1)
//   선: 양쪽 다 보유 → 빨간 실선 / 그 외 → 회색 점선 (둘 다 그림을 옆으로 반복)
// 노드를 누르면 지금은 바로 구매 (3단계에서 설명 팝업으로 바꿀 예정)
public class PerkTreeView : MonoBehaviour
{
    [Title("구성")]
    [SerializeField, Required] RectTransform lineLayer;   // 선을 놓을 층 (노드보다 아래)
    [SerializeField, Required] RectTransform nodeLayer;   // 노드를 놓을 층
    [SerializeField, Required] PerkNodeUI bigNodePrefab;    // CSV size = Big (분기 대표)
    [SerializeField, Required] PerkNodeUI midNodePrefab;    // CSV size = Mid (특별한 노드)
    [SerializeField, Required] PerkNodeUI smallNodePrefab;  // CSV size = Small
    [SerializeField, Required] Image linePrefab;          // 선 한 줄 (Image만 있는 프리팹)
    [SerializeField] TMP_Text bankTxt;                    // 통장 코인
    [SerializeField] PerkPopup popup;                     // 노드 설명 팝업 (비우면 누르자마자 구매)

    [Title("분기 (PerkBranch 순서: 처세술, 재테크, 헬스, 자격증, 야근, 인맥)")]
    [SerializeField] float[] branchAngles = { 90f, 30f, -30f, -90f, -150f, 150f };   // 0도 = 오른쪽, 90도 = 위
    [SerializeField] Sprite[] branchIcons = new Sprite[6];                             // CSV에 아이콘이 없을 때 쓸 분기 기본 아이콘

    [Title("배치")]
    [SerializeField] float firstRadius = 340f;   // 가운데 → 1단계 노드
    [SerializeField] float stepRadius = 240f;    // 단계마다 늘어나는 거리
    [SerializeField] float siblingGap = 200f;    // 같은 단계에 여러 개일 때 옆 간격
    [SerializeField] float[] nodeSizes = { 150f, 230f, 280f };   // 노드 화면 크기 (PerkSize 순서: Small, Mid, Big). 테두리 포함
    [SerializeField] float nodePadding = 30f;                     // 같은 단계 노드 사이에 최소로 띄울 여백

    [Title("선")]
    [SerializeField] float lineWidth = 16f;          // 화면에서의 선 두께 (Perk_Line 높이 32의 절반)
    [SerializeField] Sprite solidLine;               // 보유끼리 잇는 실선 (Perk_Line, 반복). 비우면 흰 사각형
    [SerializeField, Required] Sprite dashLine;      // 아직 안 산 연결 (UI_Dotted_Line, 반복)

    readonly Dictionary<string, PerkNodeUI> nodes = new Dictionary<string, PerkNodeUI>();
    readonly Dictionary<string, Vector2> positions = new Dictionary<string, Vector2>();
    readonly Dictionary<string, int> depths = new Dictionary<string, int>();
    readonly HashSet<string> visiting = new HashSet<string>();

    struct Edge
    {
        public Image line;
        public string from;   // null = 가운데 (플레이어)
        public string to;
    }
    readonly List<Edge> edges = new List<Edge>();
    bool refreshedOnce;   // 처음 화면을 그릴 때는 튀어나오는 연출 없이

    // 드래그 범위: 지금 보이는 노드들 + 가운데 배지
    public Rect Bounds { get; private set; }

    void UpdateBounds()
    {
        Vector2 min = Vector2.zero, max = Vector2.zero;   // 가운데(0,0)는 항상 포함
        foreach (var kv in nodes)
        {
            if (!kv.Value.gameObject.activeSelf) continue;
            Vector2 p = positions[kv.Key];
            min = Vector2.Min(min, p);
            max = Vector2.Max(max, p);
        }
        Bounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    PerkManager pm;

    public System.Func<string, bool> ClickFilter { get; set; }   // 도움말 중에 누를 수 있는 노드만 허용 (null이면 전부)

    public bool TryGetNode(string id, out RectTransform rect, out Vector2 position)
    {
        rect = null;
        position = default;
        if (!nodes.TryGetValue(id, out PerkNodeUI n) || !positions.TryGetValue(id, out position)) return false;
        rect = (RectTransform)n.transform;
        return true;
    }

    void Start()
    {
        pm = PerkManager.Instance;
        Build();
        if (popup != null)
            popup.Bought += id => { if (nodes.TryGetValue(id, out PerkNodeUI n)) n.PlayBuy(); };   // 산 노드 톡
        pm.Changed += Refresh;
        Refresh();
    }

    void OnDestroy()
    {
        if (pm != null) pm.Changed -= Refresh;
    }

    // ───────── 만들기 ─────────

    void Build()
    {
        Layout();

        // 선 (노드보다 먼저 → 아래에 그려짐)
        foreach (PerkData p in pm.All)
        {
            string[] parents = p.Parents;
            if (parents.Length == 0) AddEdge(null, p.id);
            foreach (string parent in parents)
                if (positions.ContainsKey(parent)) AddEdge(parent, p.id);
        }

        // 노드
        foreach (PerkData p in pm.All)
        {
            PerkNodeUI node = Instantiate(PrefabFor(p.size), nodeLayer);
            node.name = p.id;
            ((RectTransform)node.transform).anchoredPosition = positions[p.id];

            Sprite icon = IconFor(p);
            node.Setup(p, BranchColor(p.branch), icon);
            node.Clicked += OnNodeClicked;
            nodes.Add(p.id, node);
        }
    }

    // 분기에서 가장 안쪽(단계가 가장 낮은) 노드의 위치 (바텀바 탭에서 사용)
    public bool TryGetBranchRoot(PerkBranch branch, out Vector2 position)
    {
        position = default;
        int best = int.MaxValue;
        bool found = false;

        foreach (PerkData p in pm.All)
        {
            if (p.branch != branch || !positions.TryGetValue(p.id, out Vector2 pos)) continue;
            int d = depths[p.id];
            if (d < best) { best = d; position = pos; found = true; }
        }
        return found;
    }

    Sprite IconFor(PerkData p) => p.sprite != null ? p.sprite : branchIcons[(int)p.branch];

    PerkNodeUI PrefabFor(PerkSize size)
    {
        switch (size)
        {
            case PerkSize.Big: return bigNodePrefab;
            case PerkSize.Mid: return midNodePrefab;
            default: return smallNodePrefab;
        }
    }

    void Layout()
    {
        depths.Clear();
        positions.Clear();
        foreach (PerkData p in pm.All) Depth(p.id);

        // 같은 분기·같은 단계끼리 묶기 (CSV 순서 유지)
        var groups = new Dictionary<(PerkBranch, int), List<string>>();
        foreach (PerkData p in pm.All)
        {
            var key = (p.branch, depths[p.id]);
            if (!groups.TryGetValue(key, out List<string> list)) groups[key] = list = new List<string>();
            list.Add(p.id);
        }

        foreach (var g in groups)
        {
            (PerkBranch branch, int depth) = g.Key;
            float rad = branchAngles[(int)branch] * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            Vector2 side = new Vector2(dir.y, -dir.x);   // 분기 방향의 옆 (시계 방향)
            float r = firstRadius + (depth - 1) * stepRadius;

            List<string> ids = g.Value;
            float gap = SiblingGap(ids, side);
            for (int k = 0; k < ids.Count; k++)
                positions[ids[k]] = dir * r + side * gap * (k - (ids.Count - 1) * 0.5f);
        }

        // 노드가 퍼진 범위 (가운데 사원증 포함)
        Vector2 min = Vector2.zero, max = Vector2.zero;
        foreach (Vector2 p in positions.Values)
        {
            min = Vector2.Min(min, p);
            max = Vector2.Max(max, p);
        }
        Bounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    // 같은 단계 노드 사이 간격: 그 단계에서 가장 큰 노드가 겹치지 않을 만큼
    //   노드는 화면에서 네모라서, 비스듬히 벌릴 때는 가로·세로 중 더 많이 벌어지는 쪽 기준으로 늘린다
    float SiblingGap(List<string> ids, Vector2 side)
    {
        if (ids.Count < 2) return siblingGap;

        float size = 0f;
        foreach (string id in ids)
            if (pm.TryGetPerk(id, out PerkData p)) size = Mathf.Max(size, NodeSize(p.size));

        float axis = Mathf.Max(Mathf.Abs(side.x), Mathf.Abs(side.y));   // 0.71(대각선) ~ 1(가로·세로)
        return Mathf.Max(siblingGap, (size + nodePadding) / axis);
    }

    float NodeSize(PerkSize size)
    {
        int i = (int)size;
        return i < nodeSizes.Length ? nodeSizes[i] : siblingGap;
    }

    // 단계: 선행 노드가 없으면 1, 있으면 가장 깊은 선행 노드 + 1 (한 번 계산하면 기억)
    int Depth(string id)
    {
        if (depths.TryGetValue(id, out int d)) return d;
        if (!pm.TryGetPerk(id, out PerkData p)) return 0;
        if (!visiting.Add(id))
        {
            Debug.LogError($"[PerkTreeView] 선행 노드가 빙글빙글 돌아요(순환): {id}");
            return 1;
        }

        d = 1;
        foreach (string parent in p.Parents)
            d = Mathf.Max(d, Depth(parent) + 1);

        visiting.Remove(id);
        depths[id] = d;
        return d;
    }

    void AddEdge(string from, string to)
    {
        Image line = Instantiate(linePrefab, lineLayer);
        Vector2 a = from == null ? Vector2.zero : positions[from];
        Vector2 b = positions[to];

        // a에서 b까지 늘이고 돌린 막대
        RectTransform rt = line.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = a;
        rt.sizeDelta = new Vector2(Vector2.Distance(a, b), lineWidth);
        rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
        line.raycastTarget = false;

        edges.Add(new Edge { line = line, from = from, to = to });
    }

    // ───────── 상태 갱신 ─────────

    void Refresh()
    {
        if (bankTxt != null) bankTxt.text = pm.Bank.ToString();

        foreach (var kv in nodes)
        {
            kv.Value.SetVisible(pm.GetState(kv.Key) != PerkState.Locked, refreshedOnce);
            kv.Value.SetState(pm.GetState(kv.Key), pm.CanBuy(kv.Key));
        }

        foreach (Edge e in edges)
        {
            // 출발 노드를 샀을 때만 선을 보인다 (안 산 선행 노드에서 오는 선은 숨김: 합쳐지는 노드에서 반쯤 열린 길이 안 보이게)
            bool fromOwned = e.from == null || pm.GetState(e.from) == PerkState.Owned;
            e.line.gameObject.SetActive(fromOwned && pm.GetState(e.to) != PerkState.Locked);
            bool owned = fromOwned && pm.GetState(e.to) == PerkState.Owned;
            SetLineStyle(e.line, owned);
        }

        UpdateBounds();
        refreshedOnce = true;
    }

    void SetLineStyle(Image line, bool owned)
    {
        if (owned)
        {
            line.sprite = solidLine;
            line.type = solidLine != null ? Image.Type.Tiled : Image.Type.Simple;   // 그림이 있으면 옆으로 반복
            if (solidLine != null) line.pixelsPerUnitMultiplier = solidLine.rect.height / lineWidth;   // 한 줄이 선 두께에 딱 맞게
            line.color = GameColors.I.red;
        }
        else
        {
            line.sprite = dashLine;
            line.type = Image.Type.Tiled;
            line.pixelsPerUnitMultiplier = dashLine.rect.height / lineWidth;   // 점선 한 줄이 선 두께에 딱 맞게
            line.color = GameColors.I.gray;
        }
    }

    public static Color BranchColor(PerkBranch b)
    {
        GameColors c = GameColors.I;
        switch (b)
        {
            case PerkBranch.Charm: return c.green;
            case PerkBranch.Finance: return c.gold;
            case PerkBranch.Health: return c.red;
            case PerkBranch.License: return c.blue;
            case PerkBranch.Overtime: return c.orange;
            default: return c.purple;   // Network
        }
    }

    // 분기 색의 밝은 버전 (바텀바 탭 몸통처럼 아이콘이 위에 올라가는 곳)
    public static Color BranchLightColor(PerkBranch b)
    {
        GameColors c = GameColors.I;
        switch (b)
        {
            case PerkBranch.Charm: return c.lime;
            case PerkBranch.Finance: return c.paleYellow;
            case PerkBranch.Health: return c.pink;
            case PerkBranch.License: return c.skyBlue;
            case PerkBranch.Overtime: return c.apricot;
            default: return c.lavender;   // Network
        }
    }

    // ───────── 입력 ─────────

    // 노드를 누르면 설명 팝업 (팝업이 없으면 예전처럼 바로 구매)
    void OnNodeClicked(PerkNodeUI node)
    {
        if (ClickFilter != null && !ClickFilter(node.Id)) { node.PlayDeny(); return; }   // 도움말 중 다른 노드는 도리도리
        if (popup != null && pm.TryGetPerk(node.Id, out PerkData data))
        {
            popup.Show(data, IconFor(data));
            return;
        }

        if (pm.GetState(node.Id) == PerkState.Owned) return;
        if (!pm.TryBuy(node.Id)) node.PlayDeny();
    }
}
