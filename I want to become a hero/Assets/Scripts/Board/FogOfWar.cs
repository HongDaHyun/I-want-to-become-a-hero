using DG.Tweening;
using Sirenix.OdinInspector;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 던전 안개: 플레이어 칸 + 상하좌우만 맑고, 멀어질수록 어두워짐 (마지막 레이어 바깥은 완전히 가림)
//   레이어 5장 (Fog_0 작은 구멍 → Fog_4 큰 구멍)을 겹쳐 깔고, 레이어마다 투명도를 다르게 → 계단식으로 번지는 가장자리
//   레이어마다 크기가 조금씩 다른 박자로 커졌다 작아짐 → 일렁임
//   레이어 그림 바깥은 같은 색 사각형 4장으로 이어서 판 전체를 덮음
// 사용: Canvas 안, Board 바로 아래(형제)에 둔 빈 오브젝트에 붙인다 (RectMask2D + CanvasGroup도 함께)
//   크기·위치는 Board를 매 프레임 따라 맞추고, 구멍은 플레이어 칸을 부드럽게 따라감
public class FogOfWar : MonoBehaviour
{
    [Title("구성")]
    [SerializeField, Required] RectTransform board;          // 따라 맞출 Board (같은 부모여야 함)
    [SerializeField, Required] Sprite[] layers;              // Fog_0 ~ Fog_4 (작은 구멍 → 큰 구멍)
    [SerializeField] float[] alphas = { 0.25f, 0.35f, 0.45f, 0.6f, 1f };   // 레이어별 투명도 (마지막 1 = 바깥 완전히 가림)
    [SerializeField, Range(0f, 3f)] float sight = 1f;                     // 시야 배율 (1 = 작은 십자가 플레이어 칸 + 상하좌우에 딱 맞음)
    static readonly Vector2 SpriteCell = new Vector2(258f, 336f);         // 그림 속 한 칸 간격(px). 안개 그림을 새로 그릴 때만 수정
    [SerializeField] float outer = 5000f;                    // 그림 바깥을 덮는 사각형 길이

    [Title("따라가기")]
    [SerializeField] float followSpeed = 12f;                // 클수록 플레이어 칸으로 빨리 붙음

    [Title("일렁임")]
    [SerializeField] float wobble = 0.02f;                   // 가장 작은 레이어가 커지는 비율
    [SerializeField] float wobbleStep = 0.01f;               // 바깥 레이어일수록 더 크게 일렁임
    [SerializeField] Vector2 wobbleTime = new Vector2(1.2f, 2f);   // 한 번 커지는 시간 (레이어마다 이 사이에서 무작위)

    [Title("켜고 끄기")]
    [SerializeField] float fadeDuration = 0.6f;

    RectTransform rt;
    RectTransform center;                                    // 구멍 중심 (플레이어 칸으로 이동)
    CanvasGroup group;
    readonly List<RectTransform> layerRects = new List<RectTransform>();
    readonly List<List<Image>> layerImages = new List<List<Image>>();   // 레이어마다 그림 1 + 바깥 4
    Color fogColor;
    Vector2 lastPitch;
    bool snapNext = true;

    public bool IsOn { get; private set; }

    void Awake()
    {
        rt = (RectTransform)transform;
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;   // 안개가 카드 클릭을 막지 않게
        group.interactable = false;
        group.alpha = 0f;

        fogColor = GameColors.I.outline;   // 던전 색을 받기 전 기본
        Build();
        gameObject.SetActive(false);
    }

    void LateUpdate()
    {
        SyncToBoard();

        CardManager cm = CardManager.Instance;
        if (cm == null || !cm.HasLayout) return;

        // 칸 크기가 바뀌면(화면 크기 변경 등) 그림 크기 다시 맞추기
        Vector2 pitch = cm.CellPitch;
        if (pitch != lastPitch) Resize(pitch);

        // 구멍을 플레이어 칸으로 (처음엔 바로, 이후엔 부드럽게)
        Vector2 target = cm.PlayerSlot;
        if (snapNext)
        {
            center.anchoredPosition = target;
            snapNext = false;
        }
        else
        {
            float k = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
            center.anchoredPosition = Vector2.Lerp(center.anchoredPosition, target, k);
        }
    }

    // ───────── 외부에서 쓰는 것 ─────────

    // 안개 색 (던전 바탕색과 같게 하면 먼 카드가 바탕에 녹아듦). 투명도는 레이어별 값 유지
    public void SetColor(Color c)
    {
        fogColor = c;
        for (int i = 0; i < layerImages.Count; i++)
        {
            Color lc = new Color(c.r, c.g, c.b, i < alphas.Length ? alphas[i] : 1f);
            foreach (Image img in layerImages[i]) img.color = lc;
        }
    }

    // 켜기 / 끄기 (instant면 연출 없이 바로)
    public Tween SetOn(bool on, bool instant = false)
    {
        IsOn = on;
        group.DOKill();

        if (on)
        {
            gameObject.SetActive(true);
            snapNext = true;
            SetColor(CardManager.Instance.Dungeon.BgColor);   // 안개 색 = 지금 던전 바탕색
            if (instant) { group.alpha = 1f; return null; }
            return group.DOFade(1f, fadeDuration).SetEase(Ease.OutQuad).SetLink(gameObject);
        }

        if (instant || !gameObject.activeSelf)
        {
            group.alpha = 0f;
            gameObject.SetActive(false);
            return null;
        }
        return group.DOFade(0f, fadeDuration).SetEase(Ease.InQuad).SetLink(gameObject)
                    .OnComplete(() => gameObject.SetActive(false));
    }

    // ───────── 내부 ─────────

    void SyncToBoard()
    {
        if (board == null) return;
        rt.anchorMin = board.anchorMin;
        rt.anchorMax = board.anchorMax;
        rt.pivot = board.pivot;
        rt.anchoredPosition = board.anchoredPosition;
        rt.sizeDelta = board.sizeDelta;
    }

    // 그림 속 한 칸(spriteCell)이 실제 한 칸(카드 + 간격)과 같아지도록 레이어 크기 맞추기
    void Resize(Vector2 pitch)
    {
        lastPitch = pitch;
        Vector2 scale = new Vector2(pitch.x / SpriteCell.x, pitch.y / SpriteCell.y) * sight;   // 칸 크기에 맞춘 뒤 시야 배율
        for (int i = 0; i < layerRects.Count; i++)
        {
            Vector2 size = layers[i].rect.size;
            layerRects[i].sizeDelta = new Vector2(size.x * scale.x, size.y * scale.y);
        }
    }

    void Build()
    {
        center = NewRect("Center", transform);

        for (int i = 0; i < layers.Length; i++)
        {
            RectTransform layer = NewRect($"Layer{i}", center);
            List<Image> images = new List<Image>();

            Image img = layer.gameObject.AddComponent<Image>();
            img.sprite = layers[i];
            img.raycastTarget = false;
            images.Add(img);

            // 그림 바깥 4방향을 같은 색 사각형으로 이어 붙임 (겹치지 않게: 위·아래는 그림 폭만, 좌·우는 위아래 끝까지)
            images.Add(Outer(layer, "Top",    new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0),            new Vector2(0, outer)));
            images.Add(Outer(layer, "Bottom", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, -outer),       new Vector2(0, 0)));
            images.Add(Outer(layer, "Left",   new Vector2(0, 0), new Vector2(0, 1), new Vector2(-outer, -outer),  new Vector2(0, outer)));
            images.Add(Outer(layer, "Right",  new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, -outer),       new Vector2(outer, outer)));

            layerRects.Add(layer);
            layerImages.Add(images);

            // 일렁임: 레이어마다 다른 크기·박자로 커졌다 작아짐
            float amount = wobble + wobbleStep * i;
            float time = Random.Range(wobbleTime.x, wobbleTime.y);
            layer.DOScale(1f + amount, time)
                 .SetEase(Ease.InOutSine)
                 .SetLoops(-1, LoopType.Yoyo)
                 .SetLink(gameObject, LinkBehaviour.PauseOnDisablePlayOnEnable)
                 .Goto(Random.Range(0f, time), true);   // 시작 박자도 레이어마다 다르게
        }
        SetColor(fogColor);
    }

    static Image Outer(RectTransform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
    {
        RectTransform r = NewRect(name, parent);
        r.anchorMin = aMin;
        r.anchorMax = aMax;
        r.offsetMin = offMin;
        r.offsetMax = offMax;
        Image img = r.gameObject.AddComponent<Image>();
        img.raycastTarget = false;
        return img;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        RectTransform r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = Vector2.zero;
        return r;
    }

    // ───────── 테스트 ─────────

    [Button("안개 켜기"), EnableIf("@UnityEngine.Application.isPlaying")]
    void TestOn() => SetOn(true);

    [Button("안개 끄기"), EnableIf("@UnityEngine.Application.isPlaying")]
    void TestOff() => SetOn(false);
}
