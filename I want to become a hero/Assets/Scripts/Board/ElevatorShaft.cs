using DG.Tweening;
using Sirenix.OdinInspector;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 엘리베이터로 내려갈 때 지나가는 빈 층 (어두운 카드 실루엣)
//   층 묶음 2개를 번갈아 쓴다: 아래에서 올라와 → 위로 지나감
//   실제 카드(지금 층 / 새 층)는 CardManager가 직접 움직이고, 여기는 "사이 층"만 담당
//   실루엣·바닥판은 처음 탈 때 한 번만 만들고 (2층 × 9칸 = 18장) 이후엔 위치·모양만 바꿔 재사용
// 사용: boardArea의 자식 빈 오브젝트 (Anchor·Pivot 가운데, Pos 0, 크기 0)에 붙인다
public class ElevatorShaft : MonoBehaviour
{
    [Title("모양")]
    [SerializeField, Required] Sprite[] silhouettes;        // 흰색 카드 실루엣들 (칸마다 무작위, 색은 GameColors.outline으로 칠함)

    readonly RectTransform[] sets = new RectTransform[2];
    readonly List<RectTransform>[] slots = { new List<RectTransform>(), new List<RectTransform>() };
    float floorH;
    bool lobby;   // 로비 층(출발 층의 실루엣)이 떠 있음 → 첫 이동 때 지나감

    void Awake()
    {
        gameObject.SetActive(false);
    }

    // 층 묶음 만들기 + 지금 판 배치에 맞춰 위치·크기 맞추기 (탈 때마다 호출)
    public void Prepare(Vector2[] slotPos, int skipIdx, Vector2 cardSize, float floorHeight)
    {
        floorH = floorHeight;
        if (sets[0] == null) Build(slotPos.Length);

        gameObject.SetActive(true);
        transform.SetAsFirstSibling();   // 보드 카드들보다 뒤에

        for (int s = 0; s < 2; s++)
        {
            if (lobby && s == 1) continue;   // 로비로 떠 있는 묶음은 그대로 둠

            for (int i = 0; i < slotPos.Length; i++)
            {
                RectTransform c = slots[s][i];
                c.gameObject.SetActive(i != skipIdx);   // 플레이어 자리는 비움
                c.anchoredPosition = slotPos[i];
                c.GetComponent<Image>().sprite = silhouettes[Random.Range(0, silhouettes.Length)];   // 층마다 모양 섞기
                c.sizeDelta = cardSize;
            }

            sets[s].DOKill();
            sets[s].anchoredPosition = new Vector2(0f, -floorH);   // 아래 화면 밖에서 대기
            sets[s].gameObject.SetActive(false);                    // 들어올 차례가 될 때까지 숨김
        }
    }

    // k번째 사이 층: 들어와서 가운데에 멈춤 (내려갈 땐 아래에서, 올라갈 땐 위에서)
    public Tween Enter(int k, float duration, Ease ease, bool goingUp)
    {
        RectTransform set = sets[k % 2];
        set.DOKill();
        set.anchoredPosition = new Vector2(0f, goingUp ? floorH : -floorH);
        set.gameObject.SetActive(true);   // 올라오기 시작할 때 켬
        return set.DOAnchorPos(Vector2.zero, duration).SetEase(ease).SetLink(gameObject);
    }

    // k번째 사이 층: 가운데에서 지나감 (내려갈 땐 위로, 올라갈 땐 아래로)
    public Tween Leave(int k, float duration, Ease ease, bool goingUp)
    {
        RectTransform set = sets[k % 2];
        set.DOKill();
        return set.DOAnchorPos(new Vector2(0f, goingUp ? -floorH : floorH), duration).SetEase(ease).SetLink(gameObject)
                  .OnComplete(() => set.gameObject.SetActive(false));   // 다 지나가면 숨김
    }

    // 출발 층(로비)을 실루엣으로 채워 보여 줌 (튜토리얼 1층). 묶음 1번을 쓴다 (첫 사이 층은 0번)
    public void ShowLobby(Vector2[] slotPos, int skipIdx, Vector2 cardSize, float floorHeight)
    {
        lobby = false;
        Prepare(slotPos, skipIdx, cardSize, floorHeight);

        RectTransform set = sets[1];
        set.DOKill();
        set.anchoredPosition = Vector2.zero;
        set.gameObject.SetActive(true);
        lobby = true;
    }

    // 엘리베이터 첫 이동: 로비 층이 지나감 (로비가 없으면 아무것도 안 함)
    public void LeaveLobby(float duration, Ease ease, bool goingUp)
    {
        if (!lobby) return;
        lobby = false;
        Leave(1, duration, ease, goingUp);
    }

    public void Hide()
    {
        for (int s = 0; s < 2; s++) if (sets[s] != null) sets[s].DOKill();
        gameObject.SetActive(false);
    }

    void Build(int count)
    {
        for (int s = 0; s < 2; s++)
        {
            RectTransform set = NewRect($"Floor{s}", transform);
            sets[s] = set;

            for (int i = 0; i < count; i++)
            {
                Image img = NewRect($"Silhouette{i}", set).gameObject.AddComponent<Image>();
                img.color = GameColors.I.outline;
                img.raycastTarget = false;
                slots[s].Add(img.rectTransform);
            }
        }
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        RectTransform rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = Vector2.zero;
        return rt;
    }
}
