using System.Collections;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;

// TODO: 회식부장 오우거

// 보스 공통: 전투는 몬스터와 같다 (무기 공격 / 맨손이면 보스 체력만큼 피해)
// 데이터 대신 프리팹 인스펙터에서 이름, 그림, 체력을 정한다
// 스킬: sub 칸(시계)에 남은 턴을 보여 주고, 턴이 끝날 때마다 -1 → 0이 되면 스킬 사용 후 다시 쿨타임부터
//   등장할 때도 한 번 스킬을 쓰고, 등장한 턴에는 시계가 줄지 않는다
// 보스마다 UseSkill만 재정의하면 된다
public abstract class Card_Boss : Card_Monster
{
    public override CardType Type => CardType.Boss;

    [Title("보스")]
    [SerializeField] protected string bossName = "보스";
    [SerializeField] protected Sprite bossSprite;
    [SerializeField] protected Sprite bossHurtSprite;
    [SerializeField] protected int bossHp = 20;
    [SerializeField, TextArea] protected string[] appearLines;

    [Title("스킬")]
    [SerializeField, Min(1)] protected int skillCooldown = 3;   // 스킬 주기 (턴)
    [SerializeField] protected bool skillOnAppear = true;       // 등장하자마자 한 번 사용
    [SerializeField, TextArea] protected string[] skillLines;   // 스킬 쓸 때 이 중 하나를 무작위로 말함
    readonly string[] oneLine = new string[1];                  // 고른 대사 하나를 담아 말풍선에 넘기는 용도

    public int SkillTimer { get; private set; }
    bool skipTick;   // 등장한 턴에는 시계가 줄지 않게

    public void Setup(int index)
    {
        Init(index, bossName, bossSprite, bossHurtSprite, hp: bossHp, dmg: skillCooldown);   // main: 체력, sub: 남은 턴
        SkillTimer = skillCooldown;
        skipTick = true;
    }

    // 등장: 대사 → (선택) 스킬
    public virtual IEnumerator OnAppear(CardManager board)
    {
        yield return board.Say(this, appearLines);
        if (skillOnAppear) yield return CastSkill(board);
    }

    // 턴 끝: 시계 -1 → 0이면 스킬
    public override IEnumerator OnTurnEnd(CardManager board)
    {
        if (skipTick) { skipTick = false; yield break; }

        SetTimer(SkillTimer - 1);
        PunchTimer();
        if (SkillTimer > 0) yield break;

        yield return CastSkill(board);
    }

    IEnumerator CastSkill(CardManager board)
    {
        // 스킬 대사: 미리 정한 대사 중 무작위 하나
        if (skillLines != null && skillLines.Length > 0)
        {
            oneLine[0] = skillLines[Random.Range(0, skillLines.Length)];
            yield return board.Say(this, oneLine);
        }

        // 스킬 직전: 쿵! 하고 힘을 주는 느낌
        transform.DOKill(true);
        yield return transform.DOPunchScale(Vector3.one * 0.15f, 0.35f, 6, 0.5f).SetLink(gameObject).WaitForCompletion();

        yield return UseSkill(board);
        SetTimer(skillCooldown);   // 다시 쿨타임부터
        PunchTimer();
    }

    // 보스별 스킬
    protected abstract IEnumerator UseSkill(CardManager board);

    void SetTimer(int t)
    {
        SkillTimer = Mathf.Max(0, t);
        SetDmg(SkillTimer);   // sub 칸 숫자 갱신
    }

    void PunchTimer()
    {
        if (subValueIcon == null) return;
        subValueIcon.DOKill(true);
        subValueIcon.localScale = Vector3.one;
        subValueIcon.DOPunchScale(Vector3.one * 0.3f, 0.3f, 6, 0.5f).SetLink(gameObject);
    }
}
