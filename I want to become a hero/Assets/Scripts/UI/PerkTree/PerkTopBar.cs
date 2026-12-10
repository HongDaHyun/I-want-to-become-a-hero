using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 퍽트리 위쪽 막대
//   < 구인하기: 게임 씬으로 돌아가 인턴부터 다시 시작 (재입사)
//   통장: 숫자는 PerkTreeView가 갱신하고, 여기서는 바뀔 때 톡 튀는 연출만
public class PerkTopBar : MonoBehaviour
{
    [Title("구인하기")]
    [SerializeField, Required] Button hireLink;
    [SerializeField] string gameScene = "JobBoard";   // 구직하기 → 구직 신문 씬 (Build Profiles의 Scene List에 있어야 함)

    [Title("통장")]
    [SerializeField] RectTransform bank;                  // 숫자가 바뀔 때 톡 튀게 할 묶음
    [SerializeField] float bankPunch = 0.15f;

    PerkManager pm;
    int lastBank;
    bool leaving;

    void Start()
    {
        hireLink.onClick.AddListener(Hire);

        pm = PerkManager.Instance;
        lastBank = pm.Bank;
        pm.Changed += OnPerkChanged;
    }

    void OnDestroy()
    {
        if (pm != null) pm.Changed -= OnPerkChanged;
    }

    void OnPerkChanged()
    {
        if (pm.Bank == lastBank) return;   // 통장이 그대로면 연출 없음
        lastBank = pm.Bank;

        if (bank == null) return;
        bank.DOKill(true);
        bank.DOPunchScale(Vector3.one * bankPunch, 0.25f, 6, 0.5f).SetLink(gameObject);
    }

    // 재입사: 한 판 기록을 초기화하고 게임 씬으로
    void Hire()
    {
        if (leaving) return;   // 연타 방지
        leaving = true;

        if (GameManager.HasInstance) GameManager.Instance.ResetRun();
        DOTween.KillAll();
        SceneManager.LoadScene(gameScene);
    }
}
