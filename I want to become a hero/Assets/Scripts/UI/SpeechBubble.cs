using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 말풍선: 말하는 카드 위에 떠서 대사를 한 글자씩 보여 준다
// 화면 아무 곳이나 탭하면: 글자가 나오는 중이면 한 번에 다 보여 주고, 다 나왔으면 다음 대사로
// 사용: yield return speechBubble.Say(카드, 대사들)
public class SpeechBubble : MonoBehaviour
{
    [Title("구성")]
    [SerializeField, Required] RectTransform bubble;    // 말풍선 본체 (Pivot 아래 가운데 = 꼬리 끝)
    [SerializeField, Required] TMP_Text text;
    [SerializeField, Required] Button blocker;          // 화면 전체를 덮는 투명 버튼 (탭 받기 + 뒤 카드 클릭 막기)
    [SerializeField, Required] RectTransform area;      // 말풍선이 벗어나면 안 되는 영역 (최상위 Canvas)
    [SerializeField, Required] RectTransform tail;      // 꼬리 (오른쪽으로 넘어갈 때 좌우 반전)

    [Title("연출")]
    [SerializeField] float charsPerSecond = 30f;
    [SerializeField] float gap = 10f;                   // 카드 윗변과 꼬리 끝 사이 간격

    [Title("크기")]
    [SerializeField] float minWidth = 240f;   // 말풍선 최소 폭 (짧은 대사)
    [SerializeField] float maxWidth = 640f;   // 말풍선 최대 폭 (이보다 길면 줄 바꿈)

    bool tapped;
    float basePivotX;      // 평소 Pivot X (꼬리 끝 위치)
    float basePivotY;      // 평소 Pivot Y
    bool below;            // true면 대상 아래에 뜸 (꼬리는 위를 가리킴). 말풍선을 닫으면 자동으로 꺼짐
    public bool PlaceBelow { get => below; set => below = value; }
    Vector2 tailBasePos;   // 평소 꼬리 위치

    void Awake()
    {
        blocker.onClick.AddListener(() => tapped = true);
        AudioManager.SetButtonSfx(blocker, Sfx.BubbleClick);   // 말풍선 탭은 click 대신 이 소리
        basePivotX = bubble.pivot.x;
        basePivotY = bubble.pivot.y;
        tailBasePos = tail.anchoredPosition;

        gameObject.SetActive(false);
    }

    public IEnumerator Say(RectTransform speaker, IList<string> lines, bool keepOpen = false, ISayEvents events = null)
    {
        if (lines == null || lines.Count == 0) yield break;

        gameObject.SetActive(true);
        blocker.gameObject.SetActive(true);   // 열어 둔 채 끝났던 경우를 대비해 되돌림
        transform.SetAsLastSibling();
        AudioManager.SetBgmMuffled(true);   // 대사 동안 BGM 먹먹하게

        bubble.DOKill();
        events?.OnSayStart(lines.Count);
        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i];
            if (i > 0) events?.OnAdvance(i + 1, lines.Count);   // 탭해서 다음 대사로 넘어온 순간
            text.text = line;
            text.maxVisibleCharacters = 0;

            // 대사 길이에 맞춰 크기가 바뀌니 대사마다 위치를 다시 잡는다
            bubble.localScale = Vector3.one;
            FitWidth();   // 대사 길이에 맞춰 폭 정하기
            PlaceAbove(speaker);
            if (i == 0)   // 첫 대사: 톡 하고 나타남
            {
                bubble.localScale = Vector3.zero;
                yield return bubble.DOScale(1f, 0.15f).SetEase(Ease.OutBack).SetLink(gameObject).WaitForCompletion();
            }

            text.ForceMeshUpdate();
            int total = text.textInfo.characterCount;
            text.maxVisibleCharacters = 0;

            // 한 글자씩
            tapped = false;
            float shown = 0f;
            int prevShown = 0;
            while (text.maxVisibleCharacters < total)
            {
                if (tapped) break;   // 탭하면 바로 전부 보여 줌
                shown += Time.deltaTime * charsPerSecond;
                int now = Mathf.Min(total, (int)shown);
                text.maxVisibleCharacters = now;
                if (HasNewVisibleChar(prevShown, now)) AudioManager.Play(Sfx.Typing);   // 글자가 나올 때마다
                prevShown = now;
                yield return null;
            }
            text.maxVisibleCharacters = total;
            if (!tapped) AudioManager.Play(Sfx.TypingEnd);   // 끝까지 글자로 나왔을 때 (탭으로 넘긴 경우는 제외)

            // 마지막 대사를 띄워 둔 채로 끝냄 (선택지 등). 닫을 때는 Close()
            if (keepOpen && i == lines.Count - 1)
            {
                blocker.gameObject.SetActive(false);   // 화면 전체 탭을 막지 않게 (O / X를 눌러야 하니까)
                yield break;
            }

            // 다음 대사로 넘어가려면 탭
            tapped = false;
            yield return new WaitUntil(() => tapped);
            if (i == lines.Count - 1 && events != null)
                yield return events.OnSayEnd();   // 말풍선과 탭 막이는 그대로 둔 채 실행 (그동안 클릭 무시)
        }

        yield return Close();
    }

    // from ~ to 사이에 새로 보이는 글자가 있는지 (공백·줄바꿈은 소리 내지 않음)
    bool HasNewVisibleChar(int from, int to)
    {
        TMP_TextInfo info = text.textInfo;
        for (int i = from; i < to && i < info.characterCount; i++)
            if (!char.IsWhiteSpace(info.characterInfo[i].character)) return true;
        return false;
    }

    // 말풍선 닫기 (열어 둔 채 끝낸 말풍선도 이걸로 닫는다)
    public IEnumerator Close()
    {
        if (!gameObject.activeSelf) yield break;
        AudioManager.SetBgmMuffled(false);

        bubble.DOKill();
        yield return bubble.DOScale(0f, 0.1f).SetEase(Ease.InBack).SetLink(gameObject).WaitForCompletion();
        gameObject.SetActive(false);
        blocker.gameObject.SetActive(true);
        below = false;   // 다음 말풍선은 다시 위쪽이 기본
    }

    // 대사 길이에 맞춰 말풍선 폭을 정한다: 한 줄에 다 들어가면 그 길이만큼, 아니면 최대 폭에서 줄 바꿈
    void FitWidth()
    {
        VerticalLayoutGroup group = bubble.GetComponent<VerticalLayoutGroup>();
        float pad = group.padding.left + group.padding.right;
        float oneLine = text.GetPreferredValues(text.text).x;   // 줄 바꿈 없이 펼쳤을 때의 폭 (직접 넣은 줄 바꿈은 반영됨)
        float w = Mathf.Clamp(oneLine + pad + 4f, minWidth, maxWidth);
        bubble.sizeDelta = new Vector2(w, bubble.sizeDelta.y);
    }

    // 말하는 카드의 윗변 가운데에 꼬리 끝을 맞춘다
    // 오른쪽으로 넘어가면 좌우를 뒤집어 왼쪽으로 펼치고, 그래도 넘어가면 안쪽으로 밀어 넣는다
    void PlaceAbove(RectTransform speaker)
    {
        Rect r = speaker.rect;
        Vector3 top = speaker.TransformPoint(new Vector3(r.center.x, below ? r.yMin : r.yMax, 0f));   // 아래에 뜰 땐 대상의 아랫변

        SetFlip(false);
        MoveTo(top);
        if (Overflow().x < 0f)   // 오른쪽으로 넘어감 → 뒤집어서 다시
        {
            SetFlip(true);
            MoveTo(top);
        }

        bubble.position += area.TransformVector(Overflow());   // 그래도 넘어가면 밀어 넣기 (위, 왼쪽 등)
    }

    void MoveTo(Vector3 top)
    {
        bubble.position = top;
        bubble.anchoredPosition += new Vector2(0f, below ? -gap : gap);
        LayoutRebuilder.ForceRebuildLayoutImmediate(bubble);   // 대사 길이에 맞춰 크기가 정해진 뒤 계산
    }

    // 말풍선이 area 밖으로 벗어난 만큼 되돌릴 거리 (안 벗어나면 0)
    Vector2 Overflow()
    {
        Vector3[] c = new Vector3[4];
        bubble.GetWorldCorners(c);
        Vector3 min = area.InverseTransformPoint(c[0]), max = area.InverseTransformPoint(c[2]);
        Rect a = area.rect;

        Vector2 push = Vector2.zero;
        if (min.x < a.xMin) push.x = a.xMin - min.x;
        if (max.x > a.xMax) push.x = a.xMax - max.x;   // 오른쪽으로 넘어가면 음수
        if (max.y > a.yMax) push.y = a.yMax - max.y;
        if (min.y < a.yMin) push.y = a.yMin - min.y;
        return push;
    }

    // 좌우 반전: Pivot(꼬리 끝)과 꼬리 위치·방향을 거울처럼 뒤집는다
    void SetFlip(bool flip)
    {
        float py = below ? 1f - basePivotY : basePivotY;
        bubble.pivot = new Vector2(flip ? 1f - basePivotX : basePivotX, py);

        tail.anchorMin = tail.anchorMax = new Vector2(flip ? 1f : 0f, below ? 1f : 0f);   // 왼쪽·오른쪽 × 아래·위
        tail.anchoredPosition = new Vector2(flip ? -tailBasePos.x : tailBasePos.x, below ? -tailBasePos.y : tailBasePos.y);
        tail.localScale = new Vector3(flip ? -1f : 1f, below ? -1f : 1f, 1f);               // 그림 반전 (좌우, 위아래)
    }
}
