using System.Collections.Generic;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 퍽트리 둘러보기
//   한 손가락 드래그: 이동 (놓으면 미끄러지다 멈춤)
//   두 손가락: 벌리면 확대, 오므리면 축소 (손가락 사이 지점을 기준으로)
//   마우스 휠: 확대·축소 (에디터 테스트용)
//   바닥 무늬(RawImage)도 같이 움직이고 커진다
//   노드가 퍼진 범위 밖으로는 못 나간다
// Viewport에 붙인다. Viewport에 투명 Image(Raycast 켬)가 있어야 빈 곳 드래그를 받는다
// 노드 위에서 시작한 드래그도 여기로 온다 (노드 버튼은 드래그를 안 받아서 부모로 넘어옴)
public class PerkPanZoom : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
{
    [Title("구성")]
    [SerializeField, Required] RectTransform viewport;
    [SerializeField, Required] RectTransform content;
    [SerializeField, Required] PerkTreeView tree;        // 노드가 퍼진 범위 (이동 한계)
    [SerializeField] RawImage background;                // 바닥 무늬 (텍스처 Wrap Mode = Repeat)
    [SerializeField] float tileSize = 256f;              // 확대 1일 때 무늬 한 장의 화면 크기

    [Title("확대")]
    [SerializeField] float minZoom = 0.5f;
    [SerializeField] float maxZoom = 1.5f;
    [SerializeField] float wheelSpeed = 0.1f;

    [Title("이동")]
    [SerializeField] float padding = 150f;               // 가장 바깥 노드 너머로 더 갈 수 있는 여유
    [SerializeField, Range(0f, 1f)] float deceleration = 0.135f;   // 놓은 뒤 미끄러짐 (작을수록 빨리 멈춤, ScrollRect와 같은 방식)

    readonly Dictionary<int, Vector2> pointers = new Dictionary<int, Vector2>();   // 지금 누르고 있는 손가락 (화면 좌표)
    Camera cam;
    Vector2 pos;          // Content 위치 (Viewport 가운데 기준)
    float zoom = 1f;
    Vector2 velocity;
    float pinchDist;      // 직전 두 손가락 사이 거리 (0이면 새로 시작)
    Vector2 pinchCenter;  // 직전 두 손가락 가운데
    Tween focusTween;

    public float Zoom => zoom;
    public bool Locked { get; set; }   // true면 드래그·확대·축소를 막음 (도움말 중)

    void Start()
    {
        Canvas canvas = viewport.GetComponentInParent<Canvas>();
        cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Apply();
    }

    void Update()
    {
        // 놓은 뒤 미끄러짐
        if (pointers.Count == 0 && velocity.sqrMagnitude > 1f)
        {
            pos += velocity * Time.unscaledDeltaTime;
            velocity *= Mathf.Pow(deceleration, Time.unscaledDeltaTime);
            Apply();
        }
    }

    // ───────── 입력 ─────────

    public void OnBeginDrag(PointerEventData e)
    {
        if (Locked) return;   // 드래그를 시작하지 않으면 OnDrag도 무시됨 (두 손가락 확대·축소도 같이 막힘)

        focusTween?.Kill();
        velocity = Vector2.zero;
        pointers[e.pointerId] = e.position;
        pinchDist = 0f;   // 손가락 수가 바뀌면 두 손가락 기준을 새로 잡음
    }

    public void OnDrag(PointerEventData e)
    {
        if (!pointers.ContainsKey(e.pointerId)) return;
        Vector2 prev = pointers[e.pointerId];
        pointers[e.pointerId] = e.position;

        if (pointers.Count >= 2) Pinch();
        else
        {
            Vector2 delta = ToLocal(e.position) - ToLocal(prev);
            pos += delta;
            if (Time.unscaledDeltaTime > 0f)
                velocity = Vector2.Lerp(velocity, delta / Time.unscaledDeltaTime, 0.5f);
            Apply();
        }
    }

    public void OnEndDrag(PointerEventData e)
    {
        pointers.Remove(e.pointerId);
        pinchDist = 0f;
        if (pointers.Count > 0) velocity = Vector2.zero;   // 두 손가락 중 하나만 뗐으면 미끄러지지 않음
    }

    public void OnScroll(PointerEventData e)
    {
        if (Locked) return;
        focusTween?.Kill();
        ZoomAt(ToLocal(e.position), zoom * (1f + e.scrollDelta.y * wheelSpeed));
    }

    void Pinch()
    {
        // 앞의 두 손가락만 사용
        Vector2 a = default, b = default;
        int i = 0;
        foreach (Vector2 p in pointers.Values)
        {
            if (i == 0) a = p; else if (i == 1) b = p;
            if (++i >= 2) break;
        }

        Vector2 la = ToLocal(a), lb = ToLocal(b);
        float dist = Vector2.Distance(la, lb);
        Vector2 center = (la + lb) * 0.5f;

        if (pinchDist > 0f)
        {
            pos += center - pinchCenter;                                   // 두 손가락이 같이 움직이면 이동
            if (dist > 1f) ZoomAt(center, zoom * dist / pinchDist);        // 벌리거나 오므리면 확대·축소
            else Apply();
        }
        pinchDist = dist;
        pinchCenter = center;
        velocity = Vector2.zero;
    }

    // ───────── 위치·확대 ─────────

    // pivot(Viewport 가운데 기준 좌표)이 화면에서 제자리에 있도록 확대·축소
    void ZoomAt(Vector2 pivot, float newZoom)
    {
        newZoom = Mathf.Clamp(newZoom, minZoom, maxZoom);
        pos = pivot + (pos - pivot) * (newZoom / zoom);
        zoom = newZoom;
        Apply();
    }

    // Content의 한 지점(노드 좌표)을 화면 가운데로 부드럽게 이동 (분기 탭, 가운데로 버튼용)
    public void FocusOn(Vector2 contentPoint, float duration = 0.4f)
    {
        focusTween?.Kill();
        velocity = Vector2.zero;
        Vector2 target = -contentPoint * zoom;
        focusTween = DOTween.To(() => pos, v => { pos = v; Apply(); }, target, duration)
                            .SetEase(Ease.OutCubic).SetLink(gameObject);
    }

    void Apply()
    {
        // 화면 가운데가 노드 범위(+여유) 안에 있도록 제한
        Rect b = tree.Bounds;
        pos.x = Mathf.Clamp(pos.x, -(b.xMax + padding) * zoom, -(b.xMin - padding) * zoom);
        pos.y = Mathf.Clamp(pos.y, -(b.yMax + padding) * zoom, -(b.yMin - padding) * zoom);

        content.anchoredPosition = pos;
        content.localScale = Vector3.one * zoom;

        // 바닥 무늬: Content와 같이 움직이고 커짐
        if (background != null)
        {
            Vector2 size = background.rectTransform.rect.size;
            float tile = tileSize * zoom;
            background.uvRect = new Rect((-size.x * 0.5f - pos.x) / tile, (-size.y * 0.5f - pos.y) / tile,
                                         size.x / tile, size.y / tile);
        }
    }

    // 화면 좌표 → Viewport 가운데 기준 좌표
    Vector2 ToLocal(Vector2 screen)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, screen, cam, out Vector2 local);
        return local - viewport.rect.center;
    }
}
