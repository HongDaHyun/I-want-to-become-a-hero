using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

// 구직 씬 아래 가운데 지갑: 통장 잔액(GameManager.Bank)을 보여 준다
//   잔액이 바뀌면 숫자가 굴러가고 아이콘이 통통
//   Spend(n): 지갑이 열리며 코인 조각이 위로 톡 튀어나와 화면 아래 바닥으로 떨어진다 (숫자는 GameManager가 줄임)
// 인게임 CoinBag과 같은 모양. 코인 조각은 원본을 복사해 쓰고, 다 떨어진 조각은 모아 뒀다가 다시 씀
public class BankWalletUI : MonoBehaviour
{
    [Title("지갑")]
    [SerializeField, Required] Image bagImg;
    [SerializeField, Required] Sprite closedSprite;
    [SerializeField, Required] Sprite openSprite;
    [SerializeField, Required] RectTransform mouth;      // 코인이 튀어나오는 입구 (지갑 위쪽 가운데)

    [Title("잔액 표시")]
    [SerializeField, Required] RectTransform coinIcon;
    [SerializeField, Required] TMP_Text amountTxt;
    [SerializeField] float countDuration = 0.25f;

    [Title("떨어지는 코인")]
    [SerializeField, Required] RectTransform fxLayer;    // 조각이 날아다닐 부모 (Canvas)
    [SerializeField, Required] Image pieceTemplate;      // 코인 조각 원본 (꺼 둔 Image, 복사해서 씀)
    [SerializeField] int maxPieces = 8;
    [SerializeField] float pieceInterval = 0.05f;
    [SerializeField] Vector2 jumpHeight = new Vector2(120f, 260f);   // 톡 튀어 오르는 높이 (무작위)
    [SerializeField] float spreadX = 260f;               // 옆으로 퍼지는 정도
    [SerializeField] float fallTime = 0.7f;
    [SerializeField] float closeDelay = 0.2f;

    int shown;
    Tween closeTween;
    readonly Stack<Image> pool = new Stack<Image>();   // 다 떨어진 조각을 모아 뒀다가 다시 씀
    GameManager gm;

    void Start()
    {
        gm = GameManager.Instance;
        gm.BankChanged += OnBankChanged;
        shown = gm.Bank;
        amountTxt.text = shown.ToString();
        bagImg.sprite = closedSprite;
        pieceTemplate.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (gm != null) gm.BankChanged -= OnBankChanged;
    }

    // 돈을 쓸 때: 코인 조각이 지갑에서 튀어나와 화면 아래로 떨어짐
    public void Spend(int amount)
    {
        if (amount <= 0) return;
        Open();

        int count = Mathf.Clamp(amount, 1, maxPieces);
        Vector2 from = (Vector2)fxLayer.InverseTransformPoint(mouth.position);
        float bottom = fxLayer.rect.yMin - 120f;   // 화면 아래 밖

        for (int i = 0; i < count; i++)
        {
            Image piece = pool.Count > 0 ? pool.Pop() : Instantiate(pieceTemplate, fxLayer);   // 모아 둔 게 없을 때만 새로
            piece.transform.SetAsLastSibling();
            piece.gameObject.SetActive(true);
            RectTransform rt = piece.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = from - fxLayer.rect.center;
            rt.localScale = Vector3.zero;
            rt.localEulerAngles = Vector3.zero;

            Vector2 land = new Vector2(from.x + Random.Range(-spreadX, spreadX), bottom) - fxLayer.rect.center;
            float jump = Random.Range(jumpHeight.x, jumpHeight.y);
            float delay = i * pieceInterval;

            DOTween.Sequence().SetLink(piece.gameObject)
                .AppendInterval(delay)
                .Append(rt.DOScale(1f, 0.08f))
                .Join(rt.DOJumpAnchorPos(land, jump, 1, fallTime).SetEase(Ease.Linear))
                .Join(rt.DOLocalRotate(new Vector3(0f, 0f, Random.Range(-540f, 540f)), fallTime, RotateMode.FastBeyond360))
                .OnComplete(() =>
                {
                    piece.gameObject.SetActive(false);
                    pool.Push(piece);   // 다음 결제 때 다시 씀
                });
        }

        closeTween?.Kill();
        closeTween = DOVirtual.DelayedCall(count * pieceInterval + closeDelay, Close).SetLink(gameObject);
    }

    void Open()
    {
        closeTween?.Kill();
        if (bagImg.sprite == openSprite) return;
        bagImg.sprite = openSprite;
        RectTransform bag = bagImg.rectTransform;
        bag.DOKill(true);
        bag.localScale = Vector3.one;
        bag.DOPunchScale(new Vector3(0.1f, 0.15f, 0f), 0.2f, 5, 0.5f).SetLink(gameObject);
    }

    void Close()
    {
        bagImg.sprite = closedSprite;
        RectTransform bag = bagImg.rectTransform;
        bag.DOKill(true);
        bag.localScale = Vector3.one;
        bag.DOPunchScale(new Vector3(0.12f, -0.12f, 0f), 0.25f, 5, 0.5f).SetLink(gameObject);
    }

    // 잔액이 바뀌면 숫자가 굴러가고 아이콘이 통통
    void OnBankChanged()
    {
        DOTween.Kill(this);
        DOTween.To(() => shown, v => { shown = v; amountTxt.text = v.ToString(); }, gm.Bank, countDuration)
               .SetTarget(this).SetLink(gameObject);

        coinIcon.DOKill(true);
        coinIcon.localScale = Vector3.one;
        coinIcon.DOPunchScale(Vector3.one * 0.25f, 0.18f, 4, 0.5f).SetLink(gameObject);
    }

#if UNITY_EDITOR
    [Button("테스트: 5코인 쓰기 연출"), EnableIf("@UnityEngine.Application.isPlaying")]
    void TestSpend() => Spend(5);
#endif
}
