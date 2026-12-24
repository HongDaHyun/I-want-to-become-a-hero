using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 게임 오버 연출 (퇴사)
//   1. 화면 어둡게 + 플레이어 카드 줌인
//   2. 카드가 서서히 흑백으로
//   3. 도장이 크게 나타나 쾅! → 도장이 사라지며 "퇴사" 자국이 남음
//   4. 캐릭터가 퇴사 박스를 들고 오른쪽으로 걸어 나감 (스탯은 0으로)
//   5. 카드가 사라지면서 인사기록카드가 나타남 (사진, 기록, 사유, 도장, 스펙업 하러 가기)
// 승진 연출(PromotionCutscene)과 같은 오브젝트에 붙이고, 어두운 판·도장·자국은 같은 것을 연결해서 쓴다
// 그리는 순서: 어두운 판 50 < 플레이어 카드 60 < 도장·자국 70 < 인사기록카드 80
// 사용: StartCoroutine(cutscene.Play(플레이어 카드, 최종 직급 데이터));
public class GameOverCutscene : MonoBehaviour
{
    [Title("공용 (승진 연출과 같은 오브젝트 연결)")]
    [SerializeField, Required] PromotionCutscene promotion;   // 도장 연출을 빌려 씀
    [SerializeField, Required] Image dim;
    [SerializeField, Required] RectTransform front;
    [SerializeField, Required] Image mark;
    [SerializeField, Required] RectTransform focus;

    [Title("시작")]
    [SerializeField] float startDelay = 0.4f;          // 죽은 직후 잠깐 멈춤 (피격 연출이 끝나도록)

    [Title("어둡게 / 줌인")]
    [SerializeField, Range(0f, 1f)] float dimAlpha = 0.65f;
    [SerializeField] float zoomScale = 1.6f;
    [SerializeField] float zoomDuration = 0.45f;
    [SerializeField] int cardSortOrder = 60;

    [Title("흑백")]
    [SerializeField, Required] Material grayMaterial;  // UI/Grayscale 셰이더로 만든 머티리얼
    [SerializeField] float grayDuration = 0.4f;
    [SerializeField] float grayHold = 0.3f;

    [Title("도장")]
    [SerializeField, Range(0f, 1f)] float inkAlpha = 0.85f;

    [Title("퇴사 박스")]
    [SerializeField, Required] Sprite quitBoxSprite;
    [SerializeField] float walkDuration = 1.5f;
    [SerializeField] float bobHeight = 12f;               // 걸을 때 위아래로 들썩이는 높이
    [SerializeField] float stepTime = 0.2f;               // 한 걸음 시간
    [SerializeField] float waddleAngle = 5f;              // 좌우로 뒤뚱거리는 각도
    [SerializeField] float iconPopScale = 1.3f;           // 숫자가 0으로 바뀔 때 아이콘이 커지는 크기

    [Title("인사기록카드")]
    [SerializeField, Required] CanvasGroup panelGroup;   // 패널 전체 (자체 Canvas Sort 80 + Graphic Raycaster)
    [SerializeField, Required] RectTransform panel;
    [SerializeField, Required] Button specUpButton;      // 스펙업 하러 가기 -> 퍽트리 씬
    [SerializeField] Image photo;                         // 사진 칸: 최종 직급의 모습
    [SerializeField] TMP_Text rankTxt, nameTxt, severanceTxt;              // 사진 옆 3줄 (직급, 이름, 퇴직금)
    [SerializeField] TMP_Text turnTxt, killTxt, coinTxt, reasonTxt;      // 아래 4줄
    [SerializeField] Image panelStamp;                    // 왼쪽 아래 도장 (흰색 틀, 빨간 잉크)
    [SerializeField] TMP_Text panelStampText;
    [SerializeField] float panelFade = 0.3f;
    [SerializeField, Range(0f, 1f)] float panelDimAlpha = 0.8f;
    [SerializeField] EndingReceipt receipt;              // 새로 모은 엔딩 영수증 (비우면 생략)
    [SerializeField] SpeechBubble speechBubble;          // 첫 게임 오버 안내용 말풍선 (비우면 안내 생략)
    const string GuideKey = "gameover.guideSeen";        // 안내를 이미 봤는지 (ES3)

    [Title("인사기록카드 글자")]
    [SerializeField] string turnFormat = "{0}일";
    [SerializeField] string killFormat = "{0}마리";
    [SerializeField] string severanceFormat = "{2}";   // 퇴직금 칸: {0} 직급 퇴직금 / {1} 이번 판에서 모은 코인 / {2} 합계 (통장에 들어간 금액). 나눠 보이려면 "{0} + {1}"
    [SerializeField] string perkTreeScene = "PerkTree";   // 스펙업 하러 가기로 넘어갈 씬 (Build Profiles의 Scene List에 있어야 함)

    readonly List<Image> cardImages = new List<Image>();
    Material grayInstance;
    bool restarting;
    int severance;
    EndingTab endTab;   // 이번 퇴사의 종류 (도장 글자와 색)

    void OnDestroy()
    {
        if (grayInstance != null) Destroy(grayInstance);
    }

    // tab: 체력 0으로 끝나면 순직 (나중에 죽지 않고 끝나는 퇴사 엔딩이 생기면 퇴사를 넘김)
    public IEnumerator Play(Card_Player card, PlayerData data, int severance, IReadOnlyList<EndingData> newEndings = null, EndingTab tab = EndingTab.순직)
    {
        endTab = tab;
        this.severance = severance;   // 이미 입금된 퇴직금 (표시만)

        yield return new WaitForSeconds(startDelay);

        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        mark.gameObject.SetActive(false);
        panelGroup.gameObject.SetActive(false);
        if (receipt != null) receipt.Hide();
        SetAlpha(dim, 0f);

        RectTransform cardRt = (RectTransform)card.transform;

        // 플레이어 카드만 어두운 판 위로 (임시 Canvas)
        Canvas cardCanvas = card.gameObject.AddComponent<Canvas>();
        cardCanvas.overrideSorting = true;
        cardCanvas.sortingOrder = cardSortOrder;

        // ── 1. 화면 어둡게 + 카드 줌인 ──
        AudioManager.Play(Sfx.UiDim);
        AudioManager.Play(Sfx.GameOverSound);
        cardRt.DOKill();
        Sequence zoomIn = DOTween.Sequence().SetLink(gameObject);
        zoomIn.Join(dim.DOFade(dimAlpha, zoomDuration));
        zoomIn.Join(cardRt.DOMove(focus.position, zoomDuration).SetEase(Ease.OutCubic));
        zoomIn.Join(cardRt.DOScale(zoomScale, zoomDuration).SetEase(Ease.OutBack));
        zoomIn.Join(cardRt.DOLocalRotate(Vector3.zero, zoomDuration).SetEase(Ease.OutCubic));   // 기울어져 있었으면 줌인하며 똑바로
        yield return zoomIn.WaitForCompletion();

        // ── 2. 도장 쾅! (퇴사 종류 + 그 탭 색. 인사기록카드 도장과 같음) ──
        Color ink = EndingPanel.TabColor(endTab);
        ink.a = inkAlpha;
        yield return promotion.Stamp(cardRt, endTab.ToString(), ink);

        // ── 3. 카드와 도장이 함께 서서히 흑백 ──
        AudioManager.Play(Sfx.UiFade);
        grayInstance = new Material(grayMaterial);
        grayInstance.SetFloat("_GrayAmount", 0f);
        card.GetComponentsInChildren(true, cardImages);
        foreach (Image img in cardImages) img.material = grayInstance;

        Sequence gray = DOTween.Sequence().SetLink(gameObject);
        gray.Join(grayInstance.DOFloat(1f, "_GrayAmount", grayDuration));
        gray.Join(promotion.GrayMark(grayDuration));
        yield return gray.WaitForCompletion();
        yield return new WaitForSeconds(grayHold);

        RectTransform markRt = mark.rectTransform;
        RectTransform portraitRt = card.Portrait.rectTransform;

        // ── 4. 퇴사 박스 들고 걸어 나가기 ──
        // 자국을 그림 바로 뒤로 (캐릭터가 자국 앞을 지나가게)
        markRt.SetParent(portraitRt.parent, true);
        markRt.SetSiblingIndex(portraitRt.GetSiblingIndex());

        // 숫자 아이콘: 톡 커졌다가, 가장 커진 순간 0으로 바뀌고 돌아옴
        Sequence zero = DOTween.Sequence().SetLink(gameObject);
        foreach (RectTransform icon in new[] { card.MainIcon, card.SubIcon })
        {
            if (icon == null) continue;
            icon.DOKill(true);
            zero.Join(icon.DOScale(iconPopScale, 0.08f).SetEase(Ease.OutQuad));
        }
        zero.AppendCallback(card.ClearStats);
        foreach (RectTransform icon in new[] { card.MainIcon, card.SubIcon })
        {
            if (icon == null) continue;
            zero.Join(icon.DOScale(1f, 0.2f).SetEase(Ease.OutBack));
        }

        // 캐릭터만 원래 색으로 + 박스 든 모습
        AudioManager.Play(Sfx.GameOverStep);   // 카드가 상자 든 인턴으로 바뀌는 순간
        card.Portrait.material = null;   // 캐릭터는 원래 색으로

        // 박스 그림을 캐릭터 그림 위에 같은 크기로 겹침 (직급마다 모습이 달라도 박스 하나로)
        Image box = new GameObject("QuitBox", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        RectTransform boxRt = box.rectTransform;
        boxRt.SetParent(portraitRt, false);
        boxRt.anchorMin = Vector2.zero;
        boxRt.anchorMax = Vector2.one;
        boxRt.offsetMin = boxRt.offsetMax = Vector2.zero;
        box.sprite = quitBoxSprite;
        box.preserveAspect = card.Portrait.preserveAspect;
        box.raycastTarget = false;
        card.Face(true, 0f);
        portraitRt.localScale = Vector3.one;
        portraitRt.localRotation = Quaternion.Euler(0f, 0f, waddleAngle);
        portraitRt.DOPunchScale(new Vector3(0.1f, -0.1f, 0f), 0.2f, 6, 0.5f).SetLink(gameObject);

        // 화면 오른쪽 끝 너머까지 걸어감
        Vector3 screenRight = front.TransformPoint(new Vector3(front.rect.xMax, 0f, 0f));
        float endX = ((RectTransform)portraitRt.parent).InverseTransformPoint(screenRight).x + portraitRt.rect.width;
        float baseY = portraitRt.anchoredPosition.y;

        bool walking = false;   // 출발 전 제자리 들썩임에서는 발소리 없음
        int halfSteps = 0;
        Tween bob = portraitRt.DOAnchorPosY(baseY + bobHeight, stepTime * 0.5f)
            .SetEase(Ease.OutQuad).SetLoops(-1, LoopType.Yoyo).SetLink(gameObject)
            .OnStepComplete(() =>
            {
                halfSteps++;
                if (walking && halfSteps % 2 == 0) AudioManager.Play(Sfx.GameOverStep);   // 내려와 땅에 닿는 순간
            });
        Tween waddle = portraitRt.DOLocalRotate(new Vector3(0f, 0f, -waddleAngle), stepTime)
            .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(gameObject);
        yield return new WaitForSeconds(0.25f);   // 박스 든 모습을 잠깐 보여 주고 출발
        walking = true;
        yield return portraitRt.DOAnchorPosX(endX, walkDuration).SetEase(Ease.InSine).SetLink(gameObject).WaitForCompletion();
        bob.Kill();
        waddle.Kill();

        // ── 5. 카드 → 인사기록카드 ──
        FillPanel(data, card.LastHit);

        if (!card.TryGetComponent(out CanvasGroup cardGroup))
            cardGroup = card.gameObject.AddComponent<CanvasGroup>();
        panelGroup.alpha = 0f;
        panelGroup.interactable = false;
        panelGroup.gameObject.SetActive(true);
        panel.localScale = Vector3.one * 0.95f;

        AudioManager.Play(Sfx.UiPanel);
        Sequence show = DOTween.Sequence().SetLink(gameObject);
        show.Join(cardGroup.DOFade(0f, panelFade));
        show.Join(panelGroup.DOFade(1f, panelFade));
        show.Join(panel.DOScale(1f, panelFade).SetEase(Ease.OutBack));
        show.Join(dim.DOFade(panelDimAlpha, panelFade));
        yield return show.WaitForCompletion();

        // 새 엔딩이 있으면 영수증이 쭉 (다 나온 뒤에 버튼을 누를 수 있음)
        if (receipt != null && newEndings != null && newEndings.Count > 0)
            yield return receipt.Play(newEndings);

        yield return FirstGuide();   // 처음 게임 오버일 때만 퇴직금·퇴직증명서·사원증 안내
        panelGroup.interactable = true;
        specUpButton.onClick.RemoveAllListeners();
        specUpButton.onClick.AddListener(GoSpecUp);
    }

    // 처음 게임 오버가 됐을 때만: 퇴직금 / 퇴직증명서 / 사원증 안내 (한 번 보면 다시 안 나옴)
    IEnumerator FirstGuide()
    {
        if (speechBubble == null || GameManager.LoadValue(GuideKey, false)) yield break;
        GameManager.SaveValue(GuideKey, true);   // 도중에 넘겨도 한 번만 보이게 먼저 저장

        // 1) 퇴직금 칸을 가리키며
        RectTransform severanceRt = severanceTxt != null ? severanceTxt.rectTransform : panel;
        yield return speechBubble.Say(severanceRt, new[]
        {
            "수고했어요!\n퇴직금은 이 회사에서 모은 돈에\n직급 퇴직금을 더한 금액이에요.",
        });

        // 2) 도장을 가리키며
        RectTransform stampRt = panelStamp != null ? panelStamp.rectTransform : panel;
        yield return speechBubble.Say(stampRt, new[]
        {
            "다양한 방식으로 퇴사할수록\n퇴직증명서가 한 장씩 모여요.",
            "퇴직증명서를 모으면\n승진 확률이 올라가요!",
        });

        // 3) 사원증(이름표)을 가리키며 (말풍선이 사원증 아래에 뜸)
        XPBar xp = FindAnyObjectByType<XPBar>();
        bool tagFound = xp != null && xp.NameTag != null;
        speechBubble.PlaceBelow = tagFound;
        yield return speechBubble.Say(tagFound ? xp.NameTag : panel, new[]
        {
            tagFound ? "이 사원증을 누르면\n모은 퇴직증명서를 볼 수 있어요."
                     : "게임 화면 왼쪽 위,\n직급이 적힌 사원증을 누르면\n모은 퇴직증명서를 볼 수 있어요.",
        });

        // 4) 스펙업 버튼 위에 열어 둠 (탭 막이 없이 → 버튼을 바로 누를 수 있음)
        yield return speechBubble.Say((RectTransform)specUpButton.transform, new[] { "그럼 스펙업 하러\n가볼까요?" }, true);
    }

    void FillPanel(PlayerData data, DeathCause cause)
    {
        GameManager gm = GameManager.Instance;

        // 사진 + 사진 옆 3줄
        if (photo != null) photo.sprite = data.sprite;
        if (rankTxt != null) rankTxt.text = data.JobName;
        if (severanceTxt != null)
            severanceTxt.text = string.Format(severanceFormat, severance, gm.coin, severance + gm.coin);

        // 아래 4줄
        if (turnTxt != null) turnTxt.text = string.Format(turnFormat, gm.turns);
        if (killTxt != null) killTxt.text = string.Format(killFormat, gm.kills);
        if (coinTxt != null) coinTxt.text = gm.coinsEarned.ToString();
        if (reasonTxt != null) reasonTxt.text = EndingManager.TypeOf(cause);   // 유형 (EndingManager에서 관리)

        // 도장: 퇴사 종류 (순직 / 퇴사) + 그 탭 색 (퇴직증명서·증명서와 같은 규칙)
        Color ink = EndingPanel.TabColor(endTab);
        if (panelStamp != null) panelStamp.color = ink;
        if (panelStampText != null)
        {
            panelStampText.color = ink;
            panelStampText.text = endTab.ToString();
        }
    }

    // 스펙업 하러 가기: 그 판의 코인 + 퇴직금을 통장에 넣고 퍽트리 씬으로
    // (기록 초기화는 퍽트리의 "구인하기"에서 → 퍽트리 배지에 마지막 직급이 보임)
    void GoSpecUp()
    {
        if (restarting) return;   // 연타 방지
        restarting = true;
        if (speechBubble != null) StartCoroutine(speechBubble.Close());   // 열어 둔 말풍선 닫기 + BGM 먹먹함 해제
        SceneFader.Load(perkTreeScene);
    }

    static void SetAlpha(Graphic g, float a)
    {
        Color c = g.color;
        c.a = a;
        g.color = c;
    }
}