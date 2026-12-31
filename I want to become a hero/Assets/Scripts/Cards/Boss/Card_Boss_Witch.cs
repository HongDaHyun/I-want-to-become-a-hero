using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

// 마녀 영양사: 스킬 때마다 두 패턴 중 하나
//   1) 상하좌우 카드를 수상한 스튜로  2) 무작위 칸을 예고한 뒤 다음 턴에 불태움
public class Card_Boss_Witch : Card_Boss
{
    [SerializeField] Sprite warnSprite;              // 비우면 어두운 사각형
    [SerializeField] Sprite fireSprite;              // 비우면 주황 사각형
    [SerializeField, Min(1)] int fireCount = 3;
    [SerializeField, Min(1)] int fireDamage = 6;
    [SerializeField, Min(1)] int flamePerSlot = 8;   // 한 칸에 나오는 불꽃 수

    readonly List<Card> picks = new List<Card>();
    readonly List<int> fireSlots = new List<int>();
    readonly List<Image> marks = new List<Image>();
    int fireLeft;       // 불타기까지 남은 턴 끝
    bool appearing;

    public override IEnumerator OnAppear(CardManager board)
    {
        appearing = true;
        yield return base.OnAppear(board);
        appearing = false;
    }

    protected override IEnumerator UseSkill(CardManager board)
    {
        if (Random.value < 0.5f) yield return CookStew(board);
        else yield return WarnFire(board);
    }

    public override IEnumerator OnTurnEnd(CardManager board)
    {
        if (fireLeft > 0 && --fireLeft == 0) yield return Burn(board);
        yield return base.OnTurnEnd(board);
    }

    IEnumerator CookStew(CardManager board)
    {
        picks.Clear();
        foreach (Card c in board.Cards)
        {
            if (c == null || c == this) continue;
            if (c is Card_Player || c is Card_Npc || c is Card_Boss) continue;
            if (c is Card_Stew) continue;
            if (board.Distance(c.Index, Index) != 1) continue;
            picks.Add(c);
        }

        int count = SkillValue + (Hp <= MaxHp / 2 ? 1 : 0);
        while (picks.Count > count) picks.RemoveAt(Random.Range(0, picks.Count));

        if (picks.Count > 0) yield return board.RemoveCards(picks, board.SpawnStew);
    }

    IEnumerator WarnFire(CardManager board)
    {
        picks.Clear();
        Card target = null;
        foreach (Card c in board.Cards)
        {
            if (c == null || c == this) continue;
            if (c is Card_Player) target = c;
            else picks.Add(c);
        }

        while (picks.Count > fireCount - 1) picks.RemoveAt(Random.Range(0, picks.Count));
        if (target != null) picks.Add(target);   // 한 칸은 항상 플레이어 자리

        fireSlots.Clear();
        for (int i = 0; i < picks.Count; i++)
        {
            fireSlots.Add(picks[i].Index);
            ShowMark(board, i, (RectTransform)picks[i].transform);
        }

        fireLeft = appearing ? 2 : 1;   // 등장한 턴 끝에는 타지 않게
        yield return new WaitForSeconds(0.4f);
    }

    IEnumerator Burn(CardManager board)
    {
        AudioManager.Play(Sfx.Explosion);
        for (int i = 0; i < fireSlots.Count; i++)
        {
            marks[i].DOKill();
            marks[i].color = Color.clear;   // 경고 표시는 숨기고 불꽃만
            PlayFlames(marks[i].rectTransform);
        }
        yield return new WaitForSeconds(0.35f);

        List<Card> dead = new List<Card>();
        foreach (Card c in board.Cards)
            if (c != null && c != this && fireSlots.Contains(c.Index)
                && board.HitCard(c, fireDamage, DeathCause.Boss, this)) dead.Add(c);

        yield return new WaitForSeconds(0.3f);
        HideMarks();
        yield return board.RemoveCards(dead);
    }

    // 작은 불꽃 여러 개가 시차를 두고 솟았다가 위로 올라가며 사라짐
    void PlayFlames(RectTransform area)
    {
        Vector2 size = area.rect.size;

        for (int k = 0; k < flamePerSlot; k++)
        {
            Image flame = new GameObject("Flame", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            flame.sprite = fireSprite;
            flame.raycastTarget = false;
            if (fireSprite == null) flame.color = GameColors.I.orange;

            RectTransform rt = flame.rectTransform;
            rt.SetParent(area, false);
            float width = size.x * Random.Range(0.25f, 0.45f);
            rt.sizeDelta = new Vector2(width, width);
            Vector2 offset = new Vector2(Random.Range(-0.35f, 0.35f) * size.x, Random.Range(-0.35f, 0.25f) * size.y);
            rt.localPosition = area.rect.center + offset;
            rt.localScale = Vector3.zero;

            DOTween.Sequence()
                .AppendInterval(Random.Range(0f, 0.25f))
                .Append(rt.DOScale(1f, 0.15f).SetEase(Ease.OutBack))
                .Append(rt.DOAnchorPosY(size.y * 0.2f, 0.25f).SetRelative())
                .Join(flame.DOFade(0f, 0.25f))
                .SetLink(flame.gameObject)
                .OnComplete(() => Destroy(flame.gameObject));
        }
    }

    // 카드와 같은 자리·크기의 표시를 카드 위에 띄움
    void ShowMark(CardManager board, int i, RectTransform card)
    {
        while (marks.Count <= i)
        {
            GameObject go = new GameObject("FireMark", typeof(RectTransform), typeof(Canvas), typeof(Image));
            Image img = go.GetComponent<Image>();
            img.raycastTarget = false;
            marks.Add(img);
        }

        Image mark = marks[i];
        RectTransform rt = mark.rectTransform;
        rt.SetParent(board.BoardArea, false);
        rt.anchorMin = card.anchorMin;
        rt.anchorMax = card.anchorMax;
        rt.pivot = card.pivot;
        rt.anchoredPosition = card.anchoredPosition;
        rt.sizeDelta = card.sizeDelta;
        rt.localScale = card.localScale;
        mark.gameObject.SetActive(true);

        Canvas canvas = mark.GetComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = canvas.rootCanvas.sortingOrder + 1;

        Color dark = GameColors.I.outline;
        dark.a = 0.7f;
        mark.sprite = warnSprite;
        mark.color = warnSprite != null ? Color.white : dark;
        mark.DOKill();
        mark.DOFade(0.25f, 0.5f).SetLoops(-1, LoopType.Yoyo).SetLink(mark.gameObject);
    }

    void HideMarks()
    {
        foreach (Image m in marks)
        {
            m.DOKill();
            m.gameObject.SetActive(false);
        }
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        if (!gameObject.scene.isLoaded) return;
        fireLeft = 0;
        HideMarks();
    }
}