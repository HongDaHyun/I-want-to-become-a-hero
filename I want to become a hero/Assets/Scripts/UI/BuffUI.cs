using System;
using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 플레이어 상태(버프/디버프) 표시: 아이콘 안에 남은 횟수
// - 효과가 생기면 톡 튀어나오고, 횟수가 줄면 통 튀고, 끝나면 쏙 사라진다
// - 위치와 크기는 LayoutManager가 경험치 바 아래에 맞춘다
// 사용: CardManager에서 플레이어를 만든 뒤 buffUI.Bind(player)
public class BuffUI : MonoBehaviour
{
    [Serializable]
    public class Slot
    {
        public RectTransform root;     // 아이콘 + 점 묶음 (켜고 끄는 단위)
        public RectTransform icon;     // 아이콘 (통통 튀는 부분)
        public TMP_Text amountTxt;     // 아이콘 안 수치
        public Image[] dots;           // 아래 점들 (왼쪽부터 순서대로, 최대 횟수만큼)
        [System.NonSerialized] public Color onColor;   // 남은 횟수 점 색 (Awake에서 GameColors로 정함)

        [NonSerialized] public int shown;     // 지금 표시 중인 남은 횟수 (0 = 숨김)
        [NonSerialized] public int total;     // 처음 얻었을 때 횟수 (점 개수)
    }

    [Title("상태")]
    [SerializeField] Slot regen = new Slot();    // 재생 (초록)
    [SerializeField] Slot poison = new Slot();   // 독 (보라)

    [Title("점")]
    [SerializeField] Color offColor = new Color(0.608f, 0.671f, 0.698f);   // 지난 횟수, Res64 #9BABB2

    Card_Player player;

    void Awake()
    {
        regen.onColor = GameColors.I.green;
        poison.onColor = GameColors.I.purple;

        // 판 위 카드 클릭을 막지 않게
        foreach (Graphic g in GetComponentsInChildren<Graphic>(true))
            g.raycastTarget = false;

        Hide(regen);
        Hide(poison);
    }

    void OnDestroy()
    {
        if (player != null) player.StatusChanged -= Refresh;
    }

    // 플레이어 카드와 연결 (플레이어가 새로 만들어질 때마다 호출)
    public void Bind(Card_Player p)
    {
        if (player != null) player.StatusChanged -= Refresh;
        player = p;
        player.StatusChanged += Refresh;

        Hide(regen);
        Hide(poison);
        Refresh();
    }

    void Refresh()
    {
        Apply(regen, player.RegenTurns, $"+{player.RegenAmount}");
        Apply(poison, player.PoisonTurns, $"-{player.PoisonAmount}");
    }

    void Apply(Slot s, int turns, string amountText)
    {
        int prev = s.shown;
        if (turns == prev && amountText == s.amountTxt.text) return;

        // 새로 생겼거나 같은 포션을 또 먹어서 횟수가 늘었으면, 점 개수를 새 횟수로
        if (turns > prev) s.total = turns;

        RectTransform root = s.root;
        root.DOKill(true);
        s.icon.DOKill(true);

        if (turns > 0 && prev == 0)              // 새로 생김: 묶음째 톡 튀어나옴
        {
            root.gameObject.SetActive(true);
            root.localScale = Vector3.zero;
            root.DOScale(1f, 0.25f).SetEase(Ease.OutBack).SetLink(root.gameObject);
        }
        else if (turns > 0)                      // 횟수 변화: 아이콘 통, 방금 꺼진 점도 통
        {
            s.icon.localScale = Vector3.one;
            s.icon.DOPunchScale(Vector3.one * 0.3f, 0.3f, 6, 0.5f).SetLink(s.icon.gameObject);

            if (turns < prev && turns < s.dots.Length)
            {
                RectTransform dot = s.dots[turns].rectTransform;
                dot.DOKill(true);
                dot.localScale = Vector3.one;
                dot.DOPunchScale(Vector3.one * 0.5f, 0.3f, 6, 0.5f).SetLink(dot.gameObject);
            }
        }
        else                                     // 끝남: 묶음째 쏙 사라짐
        {
            root.DOScale(0f, 0.2f).SetEase(Ease.InBack).SetLink(root.gameObject)
                .OnComplete(() => root.gameObject.SetActive(false));
        }

        if (turns > 0)
        {
            s.amountTxt.text = amountText;
            RefreshDots(s, turns);
        }
        s.shown = turns;
    }

    // 점: 처음 횟수만큼 보이고, 남은 횟수는 버프 색, 지난 횟수는 회색
    void RefreshDots(Slot s, int turns)
    {
        for (int i = 0; i < s.dots.Length; i++)
        {
            bool exists = i < s.total;
            s.dots[i].gameObject.SetActive(exists);
            if (exists) s.dots[i].color = i < turns ? s.onColor : offColor;
        }
    }

    void Hide(Slot s)
    {
        if (s.root == null) return;
        s.root.DOKill();
        s.root.localScale = Vector3.one;
        s.root.gameObject.SetActive(false);
        s.shown = s.total = 0;
        if (s.amountTxt != null) s.amountTxt.text = "";
    }
}