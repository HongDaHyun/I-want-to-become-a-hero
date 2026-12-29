using System.Collections;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;

// 강화 아이템 카드: 생성될 때 황금 모루(무기) / 황금 망치(방패) 중 하나가 무작위로 정해진다
// 레벨(무기 기준 상승폭)은 1 ~ (maxLevel + 스테이지 레벨 - 1)에서 무작위, 성공 확률은 60% ÷ 레벨
// 성공: 무기는 공격력과 내구도 + 상승폭, 방패는 방어도 + 상승폭(레벨 × 1.5, 올림) / 실패: 장비 파괴
// 카드 표시: main = 상승폭(공격력 / 방패 아이콘), sub = 성공 확률(클로버)
// 장비가 없으면 아무 효과 없이 사라진다
public class Card_Enhance : Card
{
    public override CardType Type => CardType.Item;

    const float BaseChance = 0.6f;                                    // 레벨 1일 때 성공 확률 (레벨이 오르면 ÷ 레벨)
    [SerializeField] float shieldMul = 2f;                          // 방패 상승폭 = 레벨 × 이 값 (올림)

    [Title("두근두근 연출")]
    [SerializeField] float suspense = 0.45f;   // 결과 전에 카드가 떨리는 시간

    public RepairTarget Target { get; private set; }
    public int Amount { get; private set; }    // 성공 시 상승폭
    public int Percent { get; private set; }   // 성공 확률 (%)
    bool IsWeapon => Target == RepairTarget.Weapon;

    public void Setup(int index, EnhanceData data)
    {
        Target = data.target;

        int maxLevel = Mathf.Max(1, data.maxLevel + StageLevel - 1);      // 스테이지마다 최대 +1 (1스테이지 = CSV 값 그대로)
        int level = UnityEngine.Random.Range(1, maxLevel + 1);            // 1 ~ maxLevel
        Amount = IsWeapon ? level : Mathf.CeilToInt(level * shieldMul);   // 방패는 2배
        Percent = Mathf.RoundToInt(BaseChance * 100f / level);            // 60% ÷ 레벨

        Init(index, data.name, data.sprite, hp: Amount, dmg: Percent);    // main: 상승폭, sub: 확률
        subValueTxt.text = $"{Percent}<size=70%>%</size>";
    }

    // 숫자가 새로 그려질 때마다 확률에 %를 다시 붙임 (Card가 숫자만 덮어쓰기 때문)
    protected override void RefreshStatsUI()
    {
        base.RefreshStatsUI();
        if (subValueTxt != null) subValueTxt.text = $"{Percent}<size=70%>%</size>";
    }

    // 피격으로 숫자가 깎이면 실제 상승폭도 맞춘다 (main = 상승폭)
    protected override void OnHitValueChanged(int value) => Amount = Hp;

    public override IEnumerator OnInteract(Card_Player p, CardManager board)
    {
        if (IsWeapon ? !p.HasWeapon : !p.HasShield) yield break;   // 장비 없음 → 효과 없이 사라짐

        // 결과 전에 카드가 부들부들 떨린다
        yield return transform.DOShakeRotation(suspense, new Vector3(0f, 0f, 12f), 20, 90f, false)
                              .SetLink(gameObject).WaitForCompletion();

        bool success = Random.Range(0, 100) < Percent;   // 카드에 보이는 % 그대로 판정
        board.PlayEnhanceFx(this, success);   // 추가: 카드 위치에 결과 팝업
        if (IsWeapon) { if (success) p.EnhanceWeapon(Amount); else p.DestroyWeapon(); }
        else { if (success) p.EnhanceShield(Amount); else p.DestroyShield(); }

        yield return new WaitForSeconds(0.25f);
    }
}