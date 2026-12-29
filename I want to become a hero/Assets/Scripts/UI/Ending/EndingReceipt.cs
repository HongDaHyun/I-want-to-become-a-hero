using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 인사기록카드 아래로 나오는 영수증: 이번 퇴사로 새로 모은 엔딩
//   줄: NEW + 이름 + 보너스 뱃지 (최대 rows 개수만큼)
//   더 많으면: "... 외 N개" + 나머지 보너스 합
//   2개 이상이면: 점선 + 합계 (승진 확률 +N%)
//   연출: 카드 뒤에서 영수증이 쭉 내려옴 (패널보다 먼저 그려서 패널 뒤에 숨어 있다가 나옴)
public class EndingReceipt : MonoBehaviour
{
    [Serializable]
    public class Row
    {
        public GameObject root;
        public TMP_Text nameTxt;
        public TMP_Text bonusTxt;   // 뱃지 안 글자
    }

    [Title("구성")]
    [SerializeField, Required] RectTransform receipt;   // 영수증 본체 (높이는 Content Size Fitter가 자동으로)
    [SerializeField] Row[] rows = new Row[3];
    [SerializeField, Required] GameObject moreRow;      // ... 외 N개
    [SerializeField, Required] TMP_Text moreTxt;
    [SerializeField, Required] TMP_Text moreBonusTxt;
    [SerializeField, Required] GameObject totalGroup;   // 점선 + 합계 줄
    [SerializeField, Required] TMP_Text totalTxt;

    [Title("글자")]
    [SerializeField] string bonusFormat = "+{0}%";
    [SerializeField] string moreFormat = "... 외 {0}개";
    [SerializeField] string totalFormat = "승진 확률 +{0}%";

    [Title("연출")]
    [SerializeField] float slideDuration = 0.6f;   // 영수증이 내려오는 시간
    [SerializeField] float totalPunch = 0.2f;      // 다 나온 뒤 합계가 톡

    float shownY;
    bool initialized;

    public void Hide() => gameObject.SetActive(false);

    public IEnumerator Play(IReadOnlyList<EndingData> list)
    {
        if (list == null || list.Count == 0) { Hide(); yield break; }

        gameObject.SetActive(true);
        if (!initialized)   // 씬에 놓아 둔 위치 = 다 나온 위치
        {
            shownY = receipt.anchoredPosition.y;
            initialized = true;
        }

        Fill(list);
        LayoutRebuilder.ForceRebuildLayoutImmediate(receipt);   // 줄 수에 맞춰 높이를 먼저 계산

        // 영수증 높이만큼 위(패널 뒤)에서 시작 → 아래로 쭉
        receipt.DOKill();
        receipt.anchoredPosition = new Vector2(receipt.anchoredPosition.x, shownY + receipt.rect.height);
        yield return receipt.DOAnchorPosY(shownY, slideDuration).SetEase(Ease.OutCubic).SetLink(gameObject).WaitForCompletion();

        if (totalGroup.activeSelf)
        {
            RectTransform t = totalTxt.rectTransform;
            t.DOKill(true);
            t.localScale = Vector3.one;
            t.DOPunchScale(Vector3.one * totalPunch, 0.3f, 6, 0.5f).SetLink(gameObject);
        }
    }

    void Fill(IReadOnlyList<EndingData> list)
    {
        float total = 0f;
        foreach (EndingData e in list) total += e.Bonus;

        // NEW 줄
        int shown = Mathf.Min(list.Count, rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            bool on = i < shown;
            rows[i].root.SetActive(on);
            if (!on) continue;
            rows[i].nameTxt.text = list[i].name;
            rows[i].bonusTxt.text = Percent(list[i].Bonus, bonusFormat);
        }

        // ... 외 N개
        int rest = list.Count - shown;
        moreRow.SetActive(rest > 0);
        if (rest > 0)
        {
            float restBonus = 0f;
            for (int i = shown; i < list.Count; i++) restBonus += list[i].Bonus;
            moreTxt.text = string.Format(moreFormat, rest);
            moreBonusTxt.text = Percent(restBonus, bonusFormat);
        }

        // 합계 (2개 이상일 때만)
        totalGroup.SetActive(list.Count >= 2);
        totalTxt.text = Percent(total, totalFormat);
    }

    static string Percent(float v, string format) => string.Format(format, Mathf.RoundToInt(v * 100f));
}