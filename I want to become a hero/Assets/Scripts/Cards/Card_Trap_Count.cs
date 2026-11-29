using System.Collections;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;
using System;
using System.Collections.Generic;

// 턴제형 트랩: 카운트가 남아 있는 동안 활성 → 밟으면 피해를 입고 트랩은 사라진다
// 턴이 끝날 때마다 카운트 -1, 0이 되면 비활성 → 이때 밟으면 피해 없이 해체
// 비활성인 채로 한 턴이 지나면 다시 최대 카운트로 활성화
public class Card_Trap_Count : Card_Trap
{
    [Title("턴제형")]
    [SerializeField] Vector2Int countRange = new Vector2Int(2, 4);
    [SerializeField] Sprite atkOnIcon;    // 활성: 기본 공격력 아이콘
    [SerializeField] Sprite atkOffIcon;   // 비활성: 회색 공격력 아이콘

    [Serializable]
    public class Variant
    {
        public string name;        // 트랩 이름 (예: 곰 덫, 가시 함정)
        public Sprite active;      // 활성 그림
        public Sprite inactive;    // 비활성 그림
    }
    [SerializeField] List<Variant> variants = new List<Variant>();

    Variant current;

    int maxCount;
    public bool Active => Count > 0;

    protected override void OnSetup(int index)
    {
        current = variants[UnityEngine.Random.Range(0, variants.Count)];   // 곰 덫 / 가시 중 무작위
        maxCount = UnityEngine.Random.Range(countRange.x, countRange.y + 1);
        Init(index, current.name, current.active, hp: Power, dmg: maxCount);   // main: 공격력, sub: 카운트
        SetCount(maxCount);
    }

    // 비활성(카운트 0)일 때는 공격력을 회색 0으로 보여 준다 (실제 Power, Hp는 그대로)
    protected override void RefreshStatsUI()
    {
        base.RefreshStatsUI();
        if (mainValueTxt == null) return;

        if (!Active) mainValueTxt.text = "0";
        if (mainValueImg != null && atkOnIcon != null && atkOffIcon != null)
            mainValueImg.sprite = Active ? atkOnIcon : atkOffIcon;
    }

    protected override IEnumerator OnTick(CardManager board)
    {
        if (Active)
        {
            SetCount(Count - 1);
            if (!Active) ChangePortrait(current.inactive);   // 0 → 비활성
        }
        else
        {
            SetCount(maxCount);                            // 못 밟고 지나감 → 다시 활성
            ChangePortrait(current.active);
        }
        yield return PlayTick().WaitForCompletion();
    }

    public override IEnumerator OnInteract(Card_Player player, CardManager board)
    {
        if (!Active) yield break;          // 비활성: 피해 없이 해체
        board.HitCard(player, Power);      // 활성: 피해를 입고 트랩은 사라짐
        yield return new WaitForSeconds(0.35f);
    }

    Tween PlayTick()
    {
        transform.DOKill(true);
        return transform.DOPunchScale(Vector3.one * 0.08f, 0.25f, 6, 0.5f).SetLink(gameObject);
    }
}
