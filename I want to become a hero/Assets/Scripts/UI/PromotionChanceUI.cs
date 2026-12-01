using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;

// 경험치 바 위 가운데: 지금 승진 확률 표시 (예: 승진 확률: 50%)
// 확률이 바뀌면 숫자가 바뀌면서 통통 튄다
public class PromotionChanceUI : MonoBehaviour
{
    [SerializeField, Required] TMP_Text text;
    [SerializeField] string format = "승진 확률: {0}%";

    GameManager gm;
    int shown = -1;

    void Start()
    {
        gm = GameManager.Instance;
        gm.PromotionChanged += Refresh;
        Refresh();
    }

    void OnDestroy()
    {
        if (gm != null) gm.PromotionChanged -= Refresh;
    }

    void Refresh()
    {
        int percent = Mathf.RoundToInt(gm.PromotionChance * 100f);
        text.text = string.Format(format, percent);

        if (shown >= 0 && percent != shown)   // 처음 표시할 때는 튀지 않음
        {
            RectTransform rt = text.rectTransform;
            rt.DOKill(true);
            rt.localScale = Vector3.one;
            rt.DOPunchScale(Vector3.one * 0.25f, 0.3f, 6, 0.5f).SetLink(gameObject);
        }
        shown = percent;
    }
}