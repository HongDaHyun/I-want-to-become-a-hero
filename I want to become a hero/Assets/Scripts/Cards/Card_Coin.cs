using System.Collections;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;

// 코인 카드: 몬스터를 처치하거나 상자를 열면 그 자리에 생긴다. 먹으면 코인 획득 + 플레이어가 이 칸으로 이동
// 가로 한 줄 또는 세로 한 줄이 모두 노란 코인이면 빨간 코인으로 바뀌고 코인 양이 두 배 (CardManager가 판정)
// 코인 양이 bagThreshold를 넘으면 보따리 그림으로 보인다
public class Card_Coin : Card
{
    public override CardType Type => CardType.Coin;

    [Title("코인")]
    [SerializeField] int bagThreshold = 100;   // 이 양을 넘으면 보따리

    [Title("노란 코인")]
    [SerializeField] Sprite yellowCoin;
    [SerializeField] Sprite yellowBag;
    [SerializeField] string yellowCoinName = "코인";
    [SerializeField] string yellowBagName = "코인 보따리";
    [SerializeField] Sprite yellowIcon;   // 카드 숫자 아이콘 (노란 코인)

    [Title("빨간 코인")]
    [SerializeField] Sprite redCoin;
    [SerializeField] Sprite redBag;
    [SerializeField] string redCoinName = "빨간 코인";
    [SerializeField] string redBagName = "빨간 코인 보따리";
    [SerializeField] Sprite redIcon;      // 카드 숫자 아이콘 (빨간 코인)

    public int Amount { get; private set; }
    public bool IsRed { get; private set; }

    bool IsBag => Amount > bagThreshold;
    Sprite CurrentSprite => IsRed ? (IsBag ? redBag : redCoin) : (IsBag ? yellowBag : yellowCoin);
    string CurrentName => IsRed ? (IsBag ? redBagName : redCoinName) : (IsBag ? yellowBagName : yellowCoinName);
    Sprite CurrentIcon => IsRed ? redIcon : yellowIcon;

    public void Setup(int index, int amount)
    {
        IsRed = false;
        Amount = Mathf.Max(1, amount);
        Init(index, CurrentName, CurrentSprite, hp: Amount);   // main: 코인 양
        if (mainValueImg != null) mainValueImg.sprite = CurrentIcon;   // 노란 코인 아이콘
    }

    // 노란 코인 → 파란 코인 (양 두 배)
    public void UpgradeToRed()
    {
        if (IsRed) return;

        IsRed = true;
        Amount *= 2;
        Init(Index, CurrentName, CurrentSprite, hp: Amount);   // 이름, 그림(보따리 여부 포함), 숫자 갱신

        if (mainValueImg != null)
        {
            mainValueImg.sprite = CurrentIcon;                        // 빨간 코인 아이콘으로
            mainValueIcon.DOKill(true);
            mainValueIcon.localScale = Vector3.one;
            mainValueIcon.DOPunchScale(Vector3.one * 0.3f, 0.3f, 6, 0.5f).SetLink(gameObject);   // 아이콘도 통통
        }

        transform.DOKill(true);
        transform.DOPunchScale(Vector3.one * 0.2f, 0.3f, 6, 0.5f).SetLink(gameObject);
    }

    // 고블린이 훔침 (최소 1은 남김)
    public void Steal(int n)
    {
        Amount = Mathf.Max(1, Amount - n);
        Init(Index, CurrentName, CurrentSprite, hp: Amount);
        transform.DOKill(true);
        transform.DOPunchScale(Vector3.one * 0.1f, 0.2f, 6, 0.5f).SetLink(gameObject);
    }

    // 고블린이 토해낸 코인을 더함
    public void AddAmount(int n)
    {
        Amount += n;
        Init(Index, CurrentName, CurrentSprite, hp: Amount);
    }

    // 피격으로 숫자가 깎이면 실제 양과 그림(보따리 → 코인)도 맞춘다
    protected override void OnHitValueChanged(int value)
    {
        Amount = Hp;
        if (Amount <= 0) return;
        ChangePortrait(CurrentSprite);
        SetName(CurrentName);
    }

    public override IEnumerator OnInteract(Card_Player player, CardManager board)
    {
        board.PlayCoinFx(this, Amount);          // 카드 위 +N 팝업
        board.PlayCoinPieces(this, Amount);      // 조각이 가방으로 날아가며 도착할 때 코인 획득
        yield return new WaitForSeconds(0.15f);
    }
}
