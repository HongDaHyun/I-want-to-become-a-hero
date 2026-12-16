using DG.Tweening;
using Sirenix.OdinInspector;
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 플레이어 카드의 엘리베이터 연출 (진급할 때 아래층으로)
//   문 닫힘 → 이름판이 층 표시로 바뀜 → 층마다 덜컹 + 깜빡 (onFloor로 판에 알림)
//   → 도착 덜컹 → 원래 색·글자로 → onArrive (문 닫힌 동안 직급 변경) → 문 열림
// 사용: Player 프리팹 루트에 Card_Player와 함께 붙인다
//   yield return ride.Ride(() => 직급 변경, 층번호 => 판 한 층 올리기);
public class ElevatorRide : MonoBehaviour
{
    [Title("구성")]
    [SerializeField, Required] RectTransform doors;     // 문 묶음 (RectMask2D, 평소 꺼 둠)
    [SerializeField, Required] RectTransform doorL;
    [SerializeField, Required] RectTransform doorR;
    [SerializeField, Required] Image plate;             // 이름판
    [SerializeField, Required] TMP_Text nameText;       // 이름 글자 (층 표시로 씀)

    [Title("층")]
    [SerializeField] string downArrow = "▼ ";
    [SerializeField] string upArrow = "▲ ";
    [SerializeField] float doorDuration = 0.35f;
    public float DoorDuration => doorDuration;   // 문이 닫히는 시간 (CardManager가 카드를 어둡게 할 때 맞춤)
    [SerializeField] float floorInterval = 0.35f;
    List<string> floors = new List<string>();   // 이번에 지나갈 층들 (Ride에서 출발·도착 층으로 만듦)

    [Title("덜컹 / 깜빡")]
    [SerializeField] float rattle = 6f;                 // 덜컹 거리
    [SerializeField] float squash = 0.03f;              // 덜컹 때 납작해지는 정도
    [SerializeField] float blinkDark = 0.06f;           // 어두워지는 시간
    [SerializeField] float blinkLight = 0.2f;           // 다시 밝아지는 시간

    public int FloorCount => floors.Count;   // 이번에 지나갈 층 수 (CardManager가 판 이동에 씀)
    public bool GoingUp { get; private set; }   // 이번에 올라가는 중인지 (CardManager가 판 방향에 씀)
    public float FloorInterval => floorInterval;
    public bool Riding => riding;

    RectTransform rect;
    Vector2 doorLClosed, doorRClosed;
    bool riding;

    // 깜빡일 그림들과 원래 색 (이름판·이름 글자는 따로 관리)
    readonly List<Graphic> tints = new List<Graphic>();
    readonly List<Color> tintColors = new List<Color>();
    Color plateColor, nameColor;
    string nameString;
    Tween blink;

    void Awake()
    {
        rect = (RectTransform)transform;
        doorLClosed = doorL.anchoredPosition;   // 프리팹에서 닫힌 위치로 놓아 둔 값
        doorRClosed = doorR.anchoredPosition;
        doors.gameObject.SetActive(false);
    }

    // 풀로 돌아갈 때(꺼질 때) 타는 중이었다면 원래대로
    void OnDisable()
    {
        if (!riding) return;
        AudioManager.Stop(Sfx.ElevatorMove, 0.1f);
        blink?.Kill();
        doorL.DOKill();
        doorR.DOKill();
        RestoreLook();
        doors.gameObject.SetActive(false);
        riding = false;
    }

    // fromFloor층 → toFloor층 (층 번호: 3 = 3F, -2 = B2)
    public IEnumerator Ride(int fromFloor, int toFloor, Action onArrive, Action<int> onFloor = null)
    {
        if (riding) yield break;
        riding = true;
        floors = DungeonData.FloorsBetween(fromFloor, toFloor);
        GoingUp = toFloor > fromFloor;

        // ── 문 닫힘 ──
        float slide = doors.rect.width * 0.6f;
        doorL.anchoredPosition = doorLClosed + Vector2.left * slide;
        doorR.anchoredPosition = doorRClosed + Vector2.right * slide;
        doors.gameObject.SetActive(true);

        Sequence close = DOTween.Sequence().SetLink(gameObject)
            .Join(doorL.DOAnchorPos(doorLClosed, doorDuration).SetEase(Ease.OutQuad))
            .Join(doorR.DOAnchorPos(doorRClosed, doorDuration).SetEase(Ease.OutQuad));
        yield return close.WaitForCompletion();
        Rattle(1f);
        yield return new WaitForSeconds(0.2f);

        // ── 이름판 → 층 표시 ──
        CacheLook();
        plate.color = GameColors.I.outline;
        nameText.color = GameColors.I.red;
        AudioManager.Play(Sfx.ElevatorMove);   // 이동 시작 (도착하면 서서히 꺼짐)

        for (int i = 0; i < floors.Count; i++)
        {
            nameText.text = (GoingUp ? upArrow : downArrow) + floors[i];
            onFloor?.Invoke(i);   // 판 한 층 올리기 (CardManager)
            AudioManager.Play(Sfx.ElevatorMoveImpact);   // 층 하나 지날 때마다
            Rattle(1f);
            Blink();
            yield return new WaitForSeconds(floorInterval);
        }

        // ── 도착 ──
        nameText.text = DungeonData.FloorLabel(toFloor);   // 도착: 화살표 빼고 층 이름만
        AudioManager.Stop(Sfx.ElevatorMove, 0.15f);   // 이동음은 도착하며 서서히 꺼짐
        AudioManager.Play(Sfx.ElevatorArriveImpact);
        AudioManager.Play(Sfx.ElevatorArriveDing);
        blink?.Kill();
        SetTint(0f);
        yield return new WaitForSeconds(0.3f);

        // ── 원래 모습으로 → 직급 변경 (문 닫힌 동안) → 문 열림 ──
        RestoreLook();
        onArrive?.Invoke();

        Sequence open = DOTween.Sequence().SetLink(gameObject)
            .Join(doorL.DOAnchorPos(doorLClosed + Vector2.left * slide, doorDuration).SetEase(Ease.InQuad))
            .Join(doorR.DOAnchorPos(doorRClosed + Vector2.right * slide, doorDuration).SetEase(Ease.InQuad));
        yield return open.WaitForCompletion();

        doors.gameObject.SetActive(false);
        riding = false;
    }

    // 덜컹: 아래로 툭 + 살짝 납작 (power 1 = 층, 2 = 도착)
    void Rattle(float power)
    {
        rect.DOComplete();   // 이전 덜컹이 남아 있으면 끝내고 (위치가 밀리지 않게)
        rect.DOPunchAnchorPos(Vector2.down * rattle * power, 0.25f, 8, 0.5f).SetLink(gameObject);
        rect.DOPunchScale(new Vector3(squash, -squash, 0f) * power, 0.25f, 8, 0.5f).SetLink(gameObject);
    }

    // 층 지날 때 잠깐 어두워졌다 밝아짐
    void Blink()
    {
        blink?.Kill();
        blink = DOTween.Sequence().SetLink(gameObject)
            .Append(DOTween.To(SetTint, 0f, 1f, blinkDark))
            .Append(DOTween.To(SetTint, 1f, 0f, blinkLight));
    }

    // 0 = 원래 색, 1 = 회색을 곱한 어두운 색
    void SetTint(float t)
    {
        Color dark = GameColors.I.gray;
        for (int i = 0; i < tints.Count; i++)
        {
            Color c = tintColors[i];
            tints[i].color = Color.Lerp(c, c * new Color(dark.r, dark.g, dark.b, 1f), t);
        }
    }

    void CacheLook()
    {
        tints.Clear();
        tintColors.Clear();
        foreach (Graphic g in GetComponentsInChildren<Graphic>())   // 켜져 있는 그림만 (문 포함)
        {
            if (g == plate || g == nameText) continue;
            tints.Add(g);
            tintColors.Add(g.color);
        }
        plateColor = plate.color;
        nameColor = nameText.color;
        nameString = nameText.text;
    }

    void RestoreLook()
    {
        for (int i = 0; i < tints.Count; i++)
            if (tints[i] != null) tints[i].color = tintColors[i];
        tints.Clear();
        tintColors.Clear();

        if (nameString == null) return;   // 아직 층 표시 전에 끝났으면 바꾼 게 없음
        plate.color = plateColor;
        nameText.color = nameColor;
        nameText.text = nameString;
        nameString = null;
    }

#if UNITY_EDITOR
    // 버튼 옆 ▶를 펼쳐 층을 입력하고 누르면 from층 → to층으로 내려감 (판은 안 움직임)
    [Button("엘리베이터 테스트 (판 없이)")]
    void TestRide(int from = 3, int to = -3)
    {
        // 프리팹 편집 화면에서 돌리면 중간 상태가 프리팹에 저장되므로 막음
        if (!Application.isPlaying || UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogWarning("[ElevatorRide] 플레이 중인 씬의 카드에서만 테스트하세요.");
            return;
        }
        StartCoroutine(Ride(from, to, null));
    }
#endif
}
