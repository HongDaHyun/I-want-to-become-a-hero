using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 퍽 노드 설명 팝업 (노트 한 장이 아래에서 올라온다)
//   왼쪽: 노드 모습 (크기별 그림 + 분기 색 + 노란 빛)
//   오른쪽: [분기 · 등급] 태그, 이름, 비용 / 보유 코인
//   효과 상자: 능력치 이름 + 수치 (CSV의 stat, value로 자동)
//   설명: CSV desc (분위기 문장)
//   선행: 선행 노드 이름 (완료 / 미완료)
//   취득하기: 체크박스 버튼. 상태에 따라 취득하기 / 취득 완료 / 코인 부족 / 선행 스펙 필요
//   닫기: X 버튼, 바깥 어두운 판
public class PerkPopup : MonoBehaviour
{
    [Serializable]
    public class NodeArt
    {
        public Sprite glow, band, baseSprite;
        public Vector2 iconMin, iconMax;   // 추가: 노드 프리팹 Icon의 Anchors Min / Max 값을 그대로
    }

    [Title("구성")]
    [SerializeField, Required] CardDatabase db;          // 해금 장비 이름 찾기
    [SerializeField, Required] Image dim;                // 바깥 어두운 판 (누르면 닫힘)
    [SerializeField, Required] RectTransform panel;      // 올라오는 노트
    [SerializeField, Required] Button closeButton;

    [Title("노드 모습 (PerkSize 순서: Small, Mid, Big)")]
    [SerializeField] NodeArt[] nodeArts = new NodeArt[3];
    [SerializeField, Required] Image nodeGlow, nodeBand, nodeBase, nodeIcon;
    [SerializeField, Required] RectTransform nodeRoot;   // 노드 그림 묶음 (NodeCell 아래의 Node)
    [SerializeField] float nodeMaxSize = 300f;            // 노드 그림의 긴 변 크기

    [Title("머리")]
    [SerializeField, Required] Image tagBody;             // 태그 바탕 (분기 색)
    [SerializeField, Required] TMP_Text tagTxt;
    [SerializeField, Required] TMP_Text nameTxt;
    [SerializeField, Required] TMP_Text costTxt;
    [SerializeField, Required] TMP_Text bankTxt;          // "/ 보유 128"

    [Title("본문")]
    [SerializeField, Required] TMP_Text effectLabelTxt;
    [SerializeField, Required] TMP_Text effectValueTxt;
    [SerializeField, Required] TMP_Text descTxt;
    [SerializeField, Required] Image effectHighlight;     // 형광펜
    [SerializeField, Range(0f, 1f)] float highlightAlpha = 0.55f;

    [Title("취득하기")]
    [SerializeField, Required] Button buyButton;
    [SerializeField, Required] Image checkBox;
    [SerializeField, Required] Image check;
    [SerializeField, Required] TMP_Text buyTxt;
    [SerializeField] string buyText = "취득하기";
    [SerializeField] string ownedText = "취득 완료";
    [SerializeField] string poorText = "코인 부족";
    [SerializeField] string lockedText = "선행 스펙 필요";

    [Title("연출")]
    [SerializeField, Range(0f, 1f)] float dimAlpha = 0.55f;
    [SerializeField] float slideDuration = 0.35f;
    [SerializeField] float closeDelay = 0.45f;            // 취득 체크 후 닫히기까지

    public event Action<string> Bought;                   // 구매 성공 (퍽 id)

    public bool IsOpen => gameObject.activeSelf;                       // 도움말이 팝업이 떴는지 확인
    public RectTransform BuyRect => (RectTransform)buyButton.transform; // 취득하기 버튼
    public RectTransform EffectRect => effectValueTxt.rectTransform;    // 효과 칸

    static readonly string[] BranchNames = { "처세술", "재테크", "헬스", "자격증", "야근", "인맥" };
    static readonly string[] SizeNames = { "일반", "특별", "대표" };

    PerkManager pm;
    PerkData current;
    float shownY, hiddenY;
    Sequence anim;
    bool busy;

    void Awake()
    {
        shownY = panel.anchoredPosition.y;                       // 씬에 놓아 둔 위치 = 올라온 위치
        hiddenY = shownY - panel.rect.height - 200f;             // 화면 아래 밖

        closeButton.onClick.AddListener(Hide);
        dim.GetComponent<Button>()?.onClick.AddListener(Hide);
        buyButton.onClick.AddListener(Buy);
        gameObject.SetActive(false);
    }

    // ───────── 열기 / 닫기 ─────────

    public void Show(PerkData data, Sprite iconSprite)
    {
        pm = PerkManager.Instance;
        current = data;
        busy = false;

        Fill(data, iconSprite);

        gameObject.SetActive(true);
        transform.SetAsLastSibling();

        anim?.Kill();
        SetDim(0f);
        panel.anchoredPosition = new Vector2(panel.anchoredPosition.x, hiddenY);
        anim = DOTween.Sequence().SetLink(gameObject)
            .Join(dim.DOFade(dimAlpha, slideDuration))
            .Join(panel.DOAnchorPosY(shownY, slideDuration).SetEase(Ease.OutCubic));
    }

    public void Hide()
    {
        if (!gameObject.activeSelf) return;
        busy = true;   // 내려가는 동안 버튼 무시

        anim?.Kill();
        anim = DOTween.Sequence().SetLink(gameObject)
            .Join(dim.DOFade(0f, slideDuration * 0.8f))
            .Join(panel.DOAnchorPosY(hiddenY, slideDuration * 0.8f).SetEase(Ease.InCubic))
            .OnComplete(() => gameObject.SetActive(false));
    }

    // ───────── 내용 채우기 ─────────

    void Fill(PerkData p, Sprite iconSprite)
    {
        // 노드 모습
        NodeArt art = nodeArts[(int)p.size];
        if (art != null)
        {
            nodeGlow.sprite = art.glow;
            nodeBand.sprite = art.band;
            nodeBase.sprite = art.baseSprite;

            // 묶음 크기를 그림 비율 그대로 → 앵커 비율이 그림과 정확히 맞음
            Vector2 size = art.baseSprite.rect.size;
            nodeRoot.sizeDelta = size * (nodeMaxSize / Mathf.Max(size.x, size.y));

            // 아이콘을 이 크기 그림의 흰 몸통 가운데로
            RectTransform iconRt = nodeIcon.rectTransform;
            iconRt.anchorMin = art.iconMin;
            iconRt.anchorMax = art.iconMax;
            iconRt.offsetMin = iconRt.offsetMax = Vector2.zero;
        }
        // 트리의 노드와 같게: 취득한 노드만 빨간 빛 (연결선과 같은 색)
        bool owned = pm.GetState(p.id) == PerkState.Owned;
        nodeGlow.gameObject.SetActive(owned);
        nodeGlow.color = GameColors.I.red;
        nodeBand.color = PerkTreeView.BranchColor(p.branch);
        nodeIcon.sprite = iconSprite;

        // 머리
        tagBody.color = PerkTreeView.BranchColor(p.branch);
        tagTxt.text = $"{BranchNames[(int)p.branch]} · {SizeNames[(int)p.size]}";
        nameTxt.text = p.name;
        costTxt.text = p.cost.ToString();
        bankTxt.text = $"/ 보유 {pm.Bank}";

        // 효과
        effectLabelTxt.text = EffectLabel(p);
        effectValueTxt.text = EffectValue(p);
        effectValueTxt.color = PerkTreeView.BranchColor(p.branch);
        // 형광펜: 분기 밝은 색을 반투명하게
        Color hl = PerkTreeView.BranchLightColor(p.branch);
        hl.a = highlightAlpha;
        effectHighlight.color = hl;
        descTxt.text = p.desc.Replace("/", "\n");   // CSV의 / = 줄바꿈

        RefreshBuy();
    }

    void RefreshBuy()
    {
        PerkState state = pm.GetState(current.id);
        bool canBuy = pm.CanBuy(current.id);
        GameColors c = GameColors.I;

        buyButton.interactable = canBuy;
        check.gameObject.SetActive(state == PerkState.Owned);
        check.transform.localScale = Vector3.one;

        if (canBuy) buyTxt.text = buyText;
        else if (state == PerkState.Owned) buyTxt.text = ownedText;
        else if (state == PerkState.Locked) buyTxt.text = lockedText;
        else buyTxt.text = poorText;

        // 지금 살 수 없으면 (돈 부족, 잠김) 회색
        bool dimmed = !canBuy && state != PerkState.Owned;
        buyTxt.color = dimmed ? c.gray : c.outline;
        checkBox.color = dimmed ? c.gray : Color.white;
        costTxt.color = state == PerkState.Available && !canBuy ? c.red : c.outline;   // 돈 부족이면 비용이 빨강
    }

    // ───────── 취득 ─────────

    void Buy()
    {
        if (busy || !pm.TryBuy(current.id)) return;
        busy = true;
        StartCoroutine(BuyRoutine());
    }

    IEnumerator BuyRoutine()
    {
        Bought?.Invoke(current.id);

        // 체크가 톡 그려지고 → 잠깐 보여 준 뒤 닫힘
        check.gameObject.SetActive(true);
        check.transform.localScale = Vector3.zero;
        check.transform.DOScale(1f, 0.2f).SetEase(Ease.OutBack).SetLink(gameObject);
        nodeGlow.gameObject.SetActive(true);
        nodeGlow.color = GameColors.I.red;
        buyTxt.text = ownedText;
        bankTxt.text = $"/ 보유 {pm.Bank}";
        buyButton.interactable = false;

        yield return new WaitForSeconds(closeDelay);
        Hide();
    }

    // ───────── 효과 글자 (CSV stat, value → 화면 문장) ─────────

    // 자격증 퍽 key의 장비 종류 → "무기 해금" / "방패 해금"
    string EquipmentUnlockLabel(string id)
    {
        foreach (EquipmentData e in db.equipments.rows)
            if (e.ID == id) return e.type == EquipmentType.Shield ? "방패 해금" : "무기 해금";
        return "장비 해금";
    }

    string EffectLabel(PerkData p)
    {
        switch (p.stat)
        {
            // 기본
            case PerkStat.Basic:
                switch (p.branch)
                {
                    case PerkBranch.Charm: return "승진 확률";
                    case PerkBranch.Finance: return "코인 획득량";
                    case PerkBranch.Health: return "최대 체력";
                    case PerkBranch.License: return EquipmentUnlockLabel(p.key);
                    case PerkBranch.Overtime: return "경험치 획득량";
                    case PerkBranch.Network: return "NPC 해금";
                    default: return "";
                }
            // 특수
            case PerkStat.OverHp: return "시작 초과 체력";
            case PerkStat.StartPotion: return "시작 포션";
            case PerkStat.PotionImmune: return "포션 면역";
            case PerkStat.TrapExp: return "덫 제거 시 경험치";
            case PerkStat.CoffeeLuck: return "탕비실 커피 실패 확률";
            case PerkStat.ToadChance: return "금꺼비 투자 성공 확률";
            case PerkStat.YesBonus: return "NPC 제안 수락 시 승진 확률";
            case PerkStat.CoinInterest: return "근무 이자";
            case PerkStat.SeveranceBonus: return "퇴직금";
            case PerkStat.BonusPay: return "승진 성과급";
            case PerkStat.PromoteExpCut: return "진급 필요 경험치";
            case PerkStat.RareWeapon: return "상위 무기 확률";
            case PerkStat.RareShield: return "상위 방패 확률";
            default: return "";
        }
    }

    string EffectValue(PerkData p)
    {
        switch (p.stat)
        {
            // 기본
            case PerkStat.Basic:
                switch (p.branch)
                {
                    case PerkBranch.Health: return $"+{p.value:0}";
                    case PerkBranch.License: return EquipmentName(p.key);
                    case PerkBranch.Network: return NpcName(p.key);
                    default: return $"+{p.value * 100f:0}%";   // 승진 확률, 코인, 경험치
                }
            // 특수
            case PerkStat.OverHp: return $"+{p.value:0}";
            case PerkStat.StartPotion: return $"{p.key} {p.value:0}개";
            case PerkStat.PotionImmune: return p.key;
            case PerkStat.TrapExp: return $"덫 공격력의 {p.value * 100f:0}%";
            case PerkStat.CoffeeLuck: return $"-{p.value * 100f:0}%";
            case PerkStat.ToadChance: return $"+{p.value * 100f:0}%";
            case PerkStat.YesBonus: return $"+{p.value * 100f:0.#}%";
            case PerkStat.CoinInterest: return $"코인의 {p.value * 100f:0.#}%";
            case PerkStat.SeveranceBonus: return $"+{p.value * 100f:0}%";
            case PerkStat.BonusPay: return $"새 직급 퇴직금의 {p.value * 100f:0}%";
            case PerkStat.PromoteExpCut: return $"-{p.value * 100f:0}%";
            case PerkStat.RareWeapon:
            case PerkStat.RareShield: return $"+{p.value * 100f:0}%";
            default: return "";
        }
    }

    string EquipmentName(string id)
    {
        foreach (EquipmentData e in db.equipments.rows)
            if (e.ID == id) return e.name;
        return id;
    }

    // 인맥 퍽 key → NPC 이름 (Npcs.csv)
    string NpcName(string id)
    {
        foreach (NpcData n in db.npcs.rows)
            if (n.id == id) return n.name;
        return id;
    }

    void SetDim(float a)
    {
        Color col = dim.color;
        col.a = a;
        dim.color = col;
    }
}
