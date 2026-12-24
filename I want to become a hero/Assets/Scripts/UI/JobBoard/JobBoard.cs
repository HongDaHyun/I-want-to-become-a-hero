using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

// 구직 씬 (주간 용사일보)
//   공고 = 회사(Companies.csv, 한 호에 중복 없음) + 무작위 연봉·직급·복지·헤드라인
//        → 연봉·직급·복지로 "좋음 점수"를 계산해 점수에 맞는 단계(tier)의 지원 자격을 붙인다
//   직급은 지금까지 올라가 본 최고 직급까지만 나온다
//   지원 자격: 경력 = 누적 근무 일수, 직급 = 최고 직급, 자격증 = 산 퍽 수, 퇴직증명서 = 모은 엔딩 수
//   종이 3장 + 면(NewsPage) 2장: 맨 위 종이 = 지금 호, 바로 밑 종이 = 다음 호를 미리 찍어 둠
//   다음 호 보기: 맨 위 종이가 날아가고(1→2→3 이 2→3→1), 비용은 누를 때마다 2배
public class JobBoard : MonoBehaviour
{
    [Title("데이터")]
    [SerializeField, Required] CardDatabase db;

    [Title("종이와 면")]
    [SerializeField, Required] RectTransform[] sheets;   // 종이 3장 (PaperStack의 자식, 순서 상관없음)
    [SerializeField, Required] NewsPage[] pages;         // 면 3장 (종이마다 하나씩, 종이의 자식)

    [Title("연봉")]
    [SerializeField] Vector2 salaryRange = new Vector2(0.7f, 2.0f);
    [SerializeField] float salaryStep = 0.1f;

    [Title("좋음 점수 → 지원 자격 단계")]
    [SerializeField] float salaryWeight = 4f;
    [SerializeField] float rankWeight = 2f;
    [SerializeField] float[] tierThresholds = { 1.5f, 3.5f };

    [Title("신문 머리 (일간: 한 호 = 하루)")]
    [SerializeField] string issueFormat = "제 {0}호 · 던전력 {1}년 {2}월 {3}일";
    [SerializeField] Vector3Int firstDate = new Vector3Int(3, 12, 10);   // 1일째 = 던전력 3년 12월 10일 (년, 월, 일)
    [SerializeField] string priceFormat = "{0}코인";
    [SerializeField] int firstPrice = 1;                                 // 처음 보는 호의 가격 (이후는 다음 호 보기 비용)

    [Title("고르기 (펜 동그라미)")]
    [SerializeField, Required] Image penCircle;
    [SerializeField, Required] Sprite penTall;
    [SerializeField, Required] Sprite penWide;
    [SerializeField] Vector2 penPad = new Vector2(1.15f, 1.1f);
    [SerializeField] float penDuration = 0.3f;

    [Title("씬")]
    [SerializeField] string gameScene = "InGame";        // 지원하면 (Build Profiles의 Scene List에 있어야 함)
    [SerializeField] float acceptDelay = 0.6f;           // "지원" 도장을 보여 주는 시간

    [Title("다음 호 보기")]
    [SerializeField] BankWalletUI wallet;                // 아래 가운데 지갑 (돈 쓸 때 코인이 떨어지는 연출)
    [SerializeField] int nextBaseCost = 5;
    [SerializeField] float flipOutTime = 0.3f;
    [SerializeField] float flipInTime = 0.35f;
    [SerializeField] Vector2 flipOffset = new Vector2(1400f, -120f);
    [SerializeField] float flipAngle = -20f;

    readonly List<CompanyData> companyBag = new List<CompanyData>();
    readonly List<RequireData> tierPicks = new List<RequireData>();
    readonly List<RectTransform> stack = new List<RectTransform>();    // 위에서부터
    readonly List<Color> depthColors = new List<Color>();              // 위에서부터 깊이별 종이 색

    public NewsPage TopPage => top;              // 도움말이 가리킬 지금 면
    public bool HasSelection => selected != null;   // 공고를 골랐는지
    NewsPage top;            // 지금 보이는 면
    int topIssue;            // 지금 호가 처음 호에서 몇 번째인지
    JobPostingUI selected;
    bool busy;
    int nextCost;
    Color costColor;

    static NewsPage PageOf(RectTransform sheet) => sheet.GetComponentInChildren<NewsPage>(true);   // 그 종이에 찍힌 면

    void Start()
    {
        SortStack();
        foreach (RectTransform s in stack) depthColors.Add(s.GetComponent<Image>().color);

        foreach (NewsPage page in pages)
        {
            NewsPage p = page;
            foreach (JobPostingUI post in p.postings) post.Clicked += OnPostingClicked;
            p.stamp.Pressed += () => { if (p == top) OnStampPressed(); };
            p.nextIssueButton.onClick.AddListener(() => { if (p == top) OnNextIssue(); });
        }

        nextCost = nextBaseCost;
        costColor = pages[0].nextCostTxt.color;

        // 종이마다 면 하나: 위에서부터 지금 호, 다음 호, 그다음 호
        for (int i = 0; i < stack.Count; i++)
        {
            NewsPage p = PageOf(stack[i]);
            Publish(p, i);
            p.SetTop(i == 0);
        }
        top = PageOf(stack[0]);
        ClearSelection();
    }

    // 면 하나에 한 호 찍기: 호수·날짜, 공고 3장, 기사, 비용
    void Publish(NewsPage page, int issueOffset)
    {
        ShowIssue(page, issueOffset);
        RollPostings(page);
        RollArticle(page);
        page.stamp.Clear();
        page.nextCostTxt.text = nextCost.ToString();
    }

    // ───────── 공고 ─────────

    void RollPostings(NewsPage page)
    {
        companyBag.Clear();
        companyBag.AddRange(db.companies.rows);

        for (int i = 0; i < page.postings.Length; i++)
        {
            if (companyBag.Count == 0) { page.postings[i].gameObject.SetActive(false); continue; }

            int c = Random.Range(0, companyBag.Count);
            CompanyData company = companyBag[c];
            companyBag.RemoveAt(c);   // 한 호에 같은 회사 없음

            JobOffer offer = Roll(company);
            page.postings[i].gameObject.SetActive(true);
            page.postings[i].Show(offer, i == 0, IsQualified(offer));
        }

        // 지원 가능한 공고가 하나도 없으면: 무작위 한 장을 지원 가능해질 때까지 다시 뽑기
        bool any = false;
        foreach (JobPostingUI p in page.postings)
            if (p.gameObject.activeSelf && p.Qualified) { any = true; break; }
        if (any) return;

        int pick = Random.Range(0, page.postings.Length);
        JobPostingUI target = page.postings[pick];
        if (!target.gameObject.activeSelf) return;

        JobOffer fixedOffer = target.Offer;
        for (int t = 0; t < 20 && !IsQualified(fixedOffer); t++)
            fixedOffer = Roll(target.Offer.company);   // 같은 회사로 다시 뽑기

        if (!IsQualified(fixedOffer) && TryPickRequire(0, out RequireData easy))   // 그래도 안 되면 자격을 tier 0으로
        {
            fixedOffer.require = easy.type;
            fixedOffer.requireNeed = 0;
            fixedOffer.requireText = easy.format;
        }
        target.Show(fixedOffer, pick == 0, true);
    }

    JobOffer Roll(CompanyData company)
    {
        JobOffer o = new JobOffer { company = company };

        if (db.headlines.Count > 0) o.headline = db.headlines.rows[Random.Range(0, db.headlines.Count)].text;

        float s = Random.Range(salaryRange.x, salaryRange.y);
        o.salary = Mathf.Round(s / salaryStep) * salaryStep;

        Rank best = GameManager.HasInstance ? GameManager.Instance.BestRank : Rank.인턴;
        o.rank = (Rank)Random.Range(0, (int)best + 1);

        float welfareScore = 0f;
        if (TryPickWelfare(out WelfareData w))
        {
            o.welfare = w.type;
            o.welfareItem = w.item;
            o.welfareCount = Random.Range(w.min, w.max + 1);
            o.welfareText = string.Format(w.format, o.welfareCount);
            welfareScore = w.value * o.welfareCount;
        }

        float score = (o.salary - 1f) * salaryWeight + (int)o.rank * rankWeight + welfareScore;
        int tier = 0;
        while (tier < tierThresholds.Length && score >= tierThresholds[tier]) tier++;

        if (TryPickRequire(tier, out RequireData r))
        {
            int value = Random.Range(r.min, r.max + 1);
            o.require = r.type;
            o.requireNeed = value * Mathf.Max(1, r.scale);
            o.requireText = r.type == RequireType.직급
                ? string.Format(r.format, (Rank)value)
                : string.Format(r.format, value);
        }
        return o;
    }

    bool TryPickWelfare(out WelfareData picked)
    {
        picked = default;
        int total = 0;
        foreach (WelfareData w in db.welfares.rows) total += Mathf.Max(0, w.weight);
        if (total <= 0) return false;

        int roll = Random.Range(0, total);
        foreach (WelfareData w in db.welfares.rows)
        {
            roll -= Mathf.Max(0, w.weight);
            if (roll < 0) { picked = w; return true; }
        }
        return false;
    }

    bool TryPickRequire(int tier, out RequireData picked)
    {
        for (int t = tier; t >= 0; t--)
        {
            tierPicks.Clear();
            foreach (RequireData r in db.requirements.rows)
                if (r.tier == t) tierPicks.Add(r);
            if (tierPicks.Count > 0)
            {
                picked = tierPicks[Random.Range(0, tierPicks.Count)];
                return true;
            }
        }
        picked = default;
        return false;
    }

    public static bool IsQualified(JobOffer o)
    {
        switch (o.require)
        {
            case RequireType.경력:      return (GameManager.HasInstance ? GameManager.Instance.TotalDays : 0) >= o.requireNeed;
            case RequireType.직급:      return (int)(GameManager.HasInstance ? GameManager.Instance.BestRank : Rank.인턴) >= o.requireNeed;
            case RequireType.자격증:    return (PerkManager.HasInstance ? PerkManager.Instance.OwnedCount : 0) >= o.requireNeed;
            case RequireType.퇴직증명서: return (EndingManager.HasInstance ? EndingManager.Instance.OwnedCount : 0) >= o.requireNeed;
            default:                    return true;
        }
    }

    // ───────── 신문 머리 / 기사 ─────────

    // 호수 = 오늘 일수 (누적 근무 일수 + 넘긴 호 수 + 1), 날짜 = 1일째(firstDate)부터 하루씩 (한 달 30일, 1년 12달)
    //   가격 = 첫 호 firstPrice, 이후는 그 호를 보는 데 낸 비용 (5, 10, 20 …)
    void ShowIssue(NewsPage page, int issueOffset)
    {
        int day = (GameManager.HasInstance ? GameManager.Instance.TotalDays : 0) + issueOffset + 1;

        if (page.issueTxt != null)
        {
            int total = (firstDate.x - 1) * 360 + (firstDate.y - 1) * 30 + (firstDate.z - 1) + (day - 1);
            int year = total / 360 + 1;
            int month = total % 360 / 30 + 1;
            int date = total % 30 + 1;
            page.issueTxt.text = string.Format(issueFormat, day - 1, year, month, date);
        }

        if (page.priceTxt != null)
        {
            int price = issueOffset == 0 ? firstPrice : nextBaseCost * (1 << (issueOffset - 1));
            page.priceTxt.text = string.Format(priceFormat, price);
        }
    }

    void RollArticle(NewsPage page)
    {
        if (db.articles.Count == 0) return;
        ArticleData a = db.articles.rows[Random.Range(0, db.articles.Count)];

        if (page.articleHeadline != null) page.articleHeadline.text = a.headline;
        if (page.articleCaption != null) page.articleCaption.text = a.caption;
        if (page.articlePhoto != null) page.articlePhoto.sprite = a.photo;
        if (page.articlePhotoRoot != null) page.articlePhotoRoot.SetActive(a.photo != null);
    }

    // ───────── 고르기 / 도장 ─────────

    void OnPostingClicked(JobPostingUI p)
    {
        if (busy || System.Array.IndexOf(top.postings, p) < 0) return;   // 맨 위 면의 공고만
        selected = p;
        DrawCircle(p);
        top.stamp.SetReady(true);
    }

    // 공고를 펜 동그라미로 감싸기 (큰 공고 = Tall, 작은 공고 = Wide)
    void DrawCircle(JobPostingUI p)
    {
        AudioManager.Play(Sfx.Pencil);
        RectTransform pen = penCircle.rectTransform;
        RectTransform target = p.Rect;
        Vector2 size = target.rect.size;

        penCircle.sprite = p == top.postings[0] ? penTall : penWide;
        penCircle.color = GameColors.I.red;

        pen.gameObject.SetActive(true);
        pen.position = target.TransformPoint(target.rect.center);
        pen.rotation = target.rotation;
        pen.sizeDelta = new Vector2(size.x * penPad.x, size.y * penPad.y);

        penCircle.DOKill();
        penCircle.fillAmount = 0f;
        penCircle.DOFillAmount(1f, penDuration).SetEase(Ease.OutQuad).SetLink(gameObject);
    }

    void ClearSelection()
    {
        selected = null;
        penCircle.DOKill();
        penCircle.gameObject.SetActive(false);
        top.stamp.Clear();
    }

    void OnStampPressed()
    {
        if (busy || selected == null) return;
        StartCoroutine(StampRoutine());
    }

    IEnumerator StampRoutine()
    {
        busy = true;
        bool ok = selected.Qualified;
        yield return top.stamp.Play(ok);

        if (!ok) { busy = false; yield break; }   // 자격 미달: 다시 고르기

        // 지원 완료 → 이 공고로 입사
        yield return new WaitForSeconds(acceptDelay);
        Hire(selected.Offer);
    }

    // 입사: 한 판 기록을 새로 하고, 공고 조건을 GameManager에 넣고 게임 씬으로
    void Hire(JobOffer offer)
    {
        GameManager gm = GameManager.Instance;
        gm.ResetRun();
        gm.offer = offer;
        gm.hasOffer = true;
        gm.rank = offer.rank;   // 시작 직급

        SceneFader.Load(gameScene);
    }

    // ───────── 다음 호 보기 ─────────

    void OnNextIssue()
    {
        if (busy) return;

        if (!GameManager.HasInstance || !GameManager.Instance.TryWithdraw(nextCost))
        {
            // 돈이 모자람: 비용 숫자가 빨갛게 깜빡 + 링크가 툭
            top.nextCostTxt.DOKill();
            top.nextCostTxt.color = GameColors.I.red;
            top.nextCostTxt.DOColor(costColor, 0.4f).SetLink(gameObject);
            RectTransform link = (RectTransform)top.nextIssueButton.transform;
            link.DOKill(true);
            link.DOPunchAnchorPos(new Vector2(10f, 0f), 0.3f, 10, 0.5f).SetLink(gameObject);
            return;
        }

        if (wallet != null) wallet.Spend(nextCost);   // 지갑에서 코인이 튀어나와 떨어짐 (숫자는 통장이 줄면서 굴러감)
        nextCost *= 2;   // 누를 때마다 2배
        StartCoroutine(FlipRoutine());
    }

    // 1→2→3 이 2→3→1 로: 맨 위 종이가 지금 호를 실은 채 오른쪽으로 날아감
    //   → 밑 종이에 미리 찍어 둔 다음 호가 맨 위가 됨 (빈 종이가 보이지 않음)
    //   → 날아간 종이는 왼쪽에서 들어와 맨 아래로 (자기 위치·기울기로)
    //   → 날아간 종이는 화면 밖에서 새 호(지금 + 2)가 찍힌 뒤 왼쪽에서 들어와 맨 아래로
    IEnumerator FlipRoutine()
    {
        busy = true;
        penCircle.DOKill();
        penCircle.gameObject.SetActive(false);
        selected = null;

        SortStack();
        RectTransform flying = stack[0];
        NewsPage oldPage = top;
        Vector2 homePos = flying.anchoredPosition;
        Vector3 homeRot = flying.localEulerAngles;

        // 새 맨 위 면 (이미 다음 호가 찍혀 있음)
        oldPage.SetTop(false);
        top = PageOf(stack[1]);   // 바로 밑 종이 (다음 호가 이미 찍혀 있음)
        topIssue++;
        top.nextCostTxt.text = nextCost.ToString();
        top.SetTop(true);

        // 1) 맨 위 종이가 오른쪽으로
        yield return DOTween.Sequence().SetLink(gameObject)
            .Join(flying.DOAnchorPos(homePos + flipOffset, flipOutTime).SetEase(Ease.InQuad))
            .Join(flying.DOLocalRotate(homeRot + new Vector3(0f, 0f, flipAngle), flipOutTime).SetEase(Ease.InQuad))
            .WaitForCompletion();
        // 화면 밖에 있는 동안 날아간 종이의 면에 새 호 (맨 아래로 들어올 때 이미 찍혀 있음)
        Publish(oldPage, topIssue + 2);

        // 2) 맨 아래로 보내고 왼쪽 화면 밖에서 원래 자리로
        flying.SetAsFirstSibling();
        flying.anchoredPosition = homePos + new Vector2(-flipOffset.x, flipOffset.y);
        flying.localEulerAngles = homeRot - new Vector3(0f, 0f, flipAngle);

        SortStack();
        Sequence back = DOTween.Sequence().SetLink(gameObject)
            .Join(flying.DOAnchorPos(homePos, flipInTime).SetEase(Ease.OutQuad))
            .Join(flying.DOLocalRotate(homeRot, flipInTime).SetEase(Ease.OutQuad));
        for (int i = 0; i < stack.Count && i < depthColors.Count; i++)
            back.Join(stack[i].GetComponent<Image>().DOColor(depthColors[i], flipInTime));
        yield return back.WaitForCompletion();

        busy = false;
    }

    void SortStack()
    {
        stack.Clear();
        stack.AddRange(sheets);
        stack.Sort((a, b) => b.GetSiblingIndex().CompareTo(a.GetSiblingIndex()));
    }

    // ───────── 테스트 ─────────

    public void TestPublish()
    {
        ClearSelection();
        Publish(top, topIssue);
    }
}
