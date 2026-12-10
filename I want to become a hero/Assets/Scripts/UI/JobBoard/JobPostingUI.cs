using System;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 구인 공고 한 장 (JobPosting 프리팹 루트에 붙인다)
//   JobBoard가 뽑은 공고(JobOffer)를 글자·로고로 보여 주고, 눌리면 Clicked로 알린다
//   큰 공고(big)만 로고·헤드라인(Hero)과 마감 표시를 보여 준다
//   지원 자격이 안 되면 자격 줄을 빨간색으로 (눌러서 고를 수는 있고, 도장을 찍을 때 "자격 미달")
public class JobPostingUI : MonoBehaviour
{
    [Title("머리띠 / 큰 공고 전용")]
    [SerializeField, Required] TMP_Text companyTxt;
    [SerializeField] GameObject hero;            // 로고 + 헤드라인 묶음 (큰 공고만 켬)
    [SerializeField] Image logoImg;
    [SerializeField] TMP_Text headlineTxt;
    [SerializeField] TMP_Text deadlineTxt;       // "마감 임박! D-1" (큰 공고만 켬)
    [SerializeField] string deadlineFormat = "마감 임박! D-{0}";
    [SerializeField] Vector2Int deadlineRange = new Vector2Int(1, 7);

    [Title("조건 4줄 (값 글자)")]
    [SerializeField, Required] TMP_Text salaryTxt;
    [SerializeField, Required] TMP_Text rankTxt;
    [SerializeField, Required] TMP_Text welfareTxt;
    [SerializeField, Required] TMP_Text requireTxt;
    [SerializeField] string salaryFormat = "코인 x{0:0.0}";

    [Title("클릭")]
    [SerializeField, Required] Button button;    // 공고 박스 전체 (루트 Image)

    public event Action<JobPostingUI> Clicked;

    public JobOffer Offer { get; private set; }
    public bool Qualified { get; private set; }
    public RectTransform Rect => (RectTransform)transform;

    Color requireColor;
    bool cached;

    void Awake()
    {
        Cache();
        button.onClick.AddListener(() => Clicked?.Invoke(this));
    }

    void Cache()
    {
        if (cached) return;
        cached = true;
        requireColor = requireTxt.color;
    }

    public void Show(JobOffer offer, bool big, bool qualified)
    {
        Cache();
        Offer = offer;
        Qualified = qualified;

        companyTxt.text = offer.company.name;

        if (hero != null) hero.SetActive(big);
        if (big)
        {
            if (logoImg != null)
            {
                logoImg.sprite = offer.company.logo;
                logoImg.enabled = offer.company.logo != null;
            }
            if (headlineTxt != null) headlineTxt.text = offer.headline;
        }

        if (deadlineTxt != null)
        {
            deadlineTxt.gameObject.SetActive(big);
            if (big) deadlineTxt.text = string.Format(deadlineFormat, UnityEngine.Random.Range(deadlineRange.x, deadlineRange.y + 1));
        }

        salaryTxt.text = string.Format(salaryFormat, offer.salary);
        rankTxt.text = offer.rank.ToString();
        welfareTxt.text = offer.welfareText;
        requireTxt.text = offer.requireText;
        requireTxt.color = qualified ? requireColor : GameColors.I.red;   // 자격 미달이면 빨간 글자
    }

    public void SetInteractable(bool on) => button.interactable = on;
}
