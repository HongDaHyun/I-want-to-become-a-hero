using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 퍽트리 가운데 사원증: 지금 직급의 모습과 이름을 보여 준다
// 직급 = GameManager.rank (재입사 후라면 0 = 인턴). 퍽트리 씬을 바로 실행해서 GameManager가 없으면 0
public class PerkBadgeUI : MonoBehaviour
{
    [SerializeField, Required] CardDatabase db;
    [SerializeField, Required] Image portrait;
    [SerializeField, Required] TMP_Text jobTxt;

    void Start()
    {
        if (db.players.Count == 0) return;

        int rank = GameManager.HasInstance ? (int)GameManager.Instance.rank : 0;
        rank = Mathf.Clamp(rank, 0, db.players.Count - 1);

        PlayerData data = db.players.rows[rank];
        portrait.sprite = data.sprite;
        jobTxt.text = data.JobName;
    }
}
