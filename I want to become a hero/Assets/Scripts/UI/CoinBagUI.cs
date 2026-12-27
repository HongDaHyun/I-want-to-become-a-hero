using DG.Tweening;
using Redcode.Pools;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 코인 가방 UI (양손 사이): 오른쪽 위 코인 아이콘에 보유 코인 수를 표시
// 코인 카드를 먹으면 코인 조각들이 튀어나와 가방으로 빨려 들어간다
//   첫 조각이 날아오기 시작하면 가방이 열리고, 마지막 조각이 들어가면 닫힌다
// 코인 조각은 경험치 젬(ExpGem) 스크립트를 그대로 쓰는 CoinGem 프리팹
public class CoinBagUI : MonoBehaviour
{
    [Title("가방")]
    [SerializeField, Required] Image bagImg;
    [SerializeField, Required] Sprite closedSprite;
    [SerializeField, Required] Sprite openSprite;
    [SerializeField, Required] RectTransform mouth;      // 코인이 들어가는 입구 (가방 위쪽 가운데)

    [Title("보유 코인 표시")]
    [SerializeField, Required] RectTransform coinIcon;   // 오른쪽 위 코인 아이콘
    [SerializeField, Required] TMP_Text amountTxt;       // 코인 아이콘 안(또는 옆)의 숫자
    [SerializeField] float countDuration = 0.25f;        // 숫자가 굴러 올라가는 시간

    [Title("코인 조각")]
    [SerializeField, Required] RectTransform fxLayer;    // 조각이 날아다닐 부모 (최상위 Canvas)
    [SerializeField] string piecePool = "CoinGem";
    [SerializeField] string redPiecePool = "RedCoinGem";   // 빨간 코인을 먹었을 때 날아가는 조각
    [SerializeField] int maxPieces = 8;                  // 코인이 많아도 조각은 최대 이만큼 (양은 나눠 담음)
    [SerializeField] float pieceInterval = 0.06f;        // 조각이 하나씩 도착하는 간격
    [SerializeField] float flyDuration = 0.4f;           // 가방까지 날아가는 시간
    [SerializeField] float closeDelay = 0.15f;           // 마지막 조각이 들어가고 닫히기까지
    [SerializeField] float popupSize = 400f;             // 이자·성과급 팝업 글자 크기 기준

    int shown;          // 화면에 보이는 숫자
    int flying;         // 아직 날아오는 중인 조각 수
    Tween closeTween;
    GameManager gm;

    void Start()
    {
        gm = GameManager.Instance;
        gm.CoinChanged += OnCoinChanged;
        shown = gm.coin;
        amountTxt.text = shown.ToString();
        bagImg.sprite = closedSprite;
    }

    void OnDestroy()
    {
        if (gm != null) gm.CoinChanged -= OnCoinChanged;
    }

    // 코인 아이콘 위에 글자 팝업 (이자, 성과급)
    public void ShowPopup(string text, Color color)
    {
        PopUp_Text p = PoolManager.Instance.GetFromPool<PopUp_Text>("PopUp_Text");
        p.transform.SetParent(fxLayer, false);
        Vector2 pos = (Vector2)fxLayer.InverseTransformPoint(coinIcon.position) - fxLayer.rect.center;
        p.Play(text, color, pos, popupSize);
    }

    // worldFrom에서 amount만큼의 코인이 조각으로 흩어져 나와 가방으로 들어간다 (도착할 때 코인 획득)
    public void PlayCoins(Vector3 worldFrom, int amount, float spread, bool red = false)
    {
        if (amount <= 0) return;

        int perPiece = red ? 2 : 1;   // 빨간 코인은 조각 하나에 2씩 → 조각 수 절반
        int count = Mathf.Clamp(Mathf.CeilToInt((float)amount / perPiece), 1, maxPieces);
        int share = amount / count;
        int rest = amount - share * count;   // 나머지는 앞 조각부터 1씩 더 담음

        Vector2 from = (Vector2)fxLayer.InverseTransformPoint(worldFrom) - fxLayer.rect.center;
        Open();
        DOVirtual.DelayedCall(0.1f, () => AudioManager.Play(Sfx.CoinDrop)).SetLink(gameObject);

        for (int i = 0; i < count; i++)
        {
            int value = share + (i < rest ? 1 : 0);
            Gem piece = PoolManager.Instance.GetFromPool<Gem>(red ? redPiecePool : piecePool);
            piece.transform.SetParent(fxLayer, false);

            Vector2 scatter = from + Random.insideUnitCircle * spread;
            flying++;
            piece.Play(from, scatter, mouth, 0.1f + i * pieceInterval, flyDuration, () => OnPieceArrive(value));
        }
    }

    // 보너스 코인: 조각 하나가 떨어졌다가 가방으로 (연봉 배율 없음)
    public void PlayBonusCoin(Vector3 worldFrom, int amount, float spread)
    {
        Gem piece = PoolManager.Instance.GetFromPool<Gem>(piecePool);
        piece.transform.SetParent(fxLayer, false);
        Vector2 from = (Vector2)fxLayer.InverseTransformPoint(worldFrom) - fxLayer.rect.center;
        Vector2 scatter = from + Vector2.down * spread * 0.5f;   // 아래로 톡 떨어짐

        Open();
        AudioManager.Play(Sfx.CoinDrop);
        flying++;
        piece.Play(from, scatter, mouth, 0.3f, flyDuration, () => OnPieceArrive(amount, true));
    }

    // 코인 조각 하나가 worldFrom에서 튀어나와 target으로 날아간다 (코인 수는 바뀌지 않음, 고블린 도둑질용)
    public void FlyPiece(Vector3 worldFrom, RectTransform target, float spread, System.Action onArrive)
    {
        Vector2 from = (Vector2)fxLayer.InverseTransformPoint(worldFrom) - fxLayer.rect.center;
        Gem piece = PoolManager.Instance.GetFromPool<Gem>(piecePool);
        piece.transform.SetParent(fxLayer, false);

        AudioManager.Play(Sfx.CoinDrop);
        Vector2 scatter = from + Random.insideUnitCircle * spread;
        piece.Play(from, scatter, target, 0.05f, flyDuration, onArrive);
    }

    // 가방에서 코인 조각이 빠져나가 target으로 날아간다 (숫자는 바로 줄어듦). 다 도착하면 onDone
    public void TakeCoins(RectTransform target, int amount, float spread, System.Action onDone)
    {
        if (amount <= 0) { onDone?.Invoke(); return; }

        gm.AddCoin(-amount);   // 숫자가 굴러 내려감

        int count = Mathf.Clamp(amount, 1, maxPieces);
        Vector2 from = (Vector2)fxLayer.InverseTransformPoint(mouth.position) - fxLayer.rect.center;
        Open();

        int left = count;
        for (int i = 0; i < count; i++)
        {
            Gem piece = PoolManager.Instance.GetFromPool<Gem>(piecePool);
            piece.transform.SetParent(fxLayer, false);

            Vector2 scatter = from + Vector2.up * spread + Random.insideUnitCircle * spread;   // 가방 위로 톡 튀어나와서
            piece.Play(from, scatter, target, 0.1f + i * pieceInterval, flyDuration, () =>
            {
                if (--left > 0) return;
                closeTween?.Kill();
                closeTween = DOVirtual.DelayedCall(closeDelay, Close).SetLink(gameObject);
                onDone?.Invoke();
            });
        }
    }

    // 조각 하나가 가방에 들어감: 코인 획득, 가방이 살짝 통통
    void OnPieceArrive(int value, bool bonus = false)
    {
        if (bonus) gm.GiveCoin(value);
        else gm.AddCoin(value);
        AudioManager.Play(Sfx.Coin);

        RectTransform bag = bagImg.rectTransform;
        bag.DOKill(true);
        bag.localScale = Vector3.one;
        bag.DOPunchScale(new Vector3(0.08f, -0.06f, 0f), 0.15f, 4, 0.5f).SetLink(gameObject);

        flying--;
        if (flying <= 0)
        {
            flying = 0;
            closeTween?.Kill();
            closeTween = DOVirtual.DelayedCall(closeDelay, Close).SetLink(gameObject);
        }
    }

    void Open()
    {
        closeTween?.Kill();   // 닫히려던 중에 또 들어오면 계속 열어 둠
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
        bag.DOPunchScale(new Vector3(0.12f, -0.12f, 0f), 0.25f, 5, 0.5f).SetLink(gameObject);   // 꾹 닫히는 느낌
    }

    // 보유 코인이 바뀌면 숫자가 굴러 올라가고 아이콘이 통통
    void OnCoinChanged()
    {
        DOTween.Kill(this);
        DOTween.To(() => shown, v => { shown = v; amountTxt.text = v.ToString(); }, gm.coin, countDuration)
               .SetTarget(this).SetLink(gameObject);

        coinIcon.DOKill(true);
        coinIcon.localScale = Vector3.one;
        coinIcon.DOPunchScale(Vector3.one * 0.25f, 0.18f, 4, 0.5f).SetLink(gameObject);
    }

#if UNITY_EDITOR
    public void TestCoins() => PlayCoins(fxLayer.position, 30, 150f);
#endif
}
