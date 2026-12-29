using System.Collections;
using DG.Tweening;
using UnityEngine;

// TODO: 회식부장 오우거

// 보스 공통: 전투는 몬스터와 같다 (무기 공격 / 맨손이면 보스 체력만큼 피해)
// 이름, 그림, 체력, 스킬 주기, 대사는 Bosses.csv에서 (SpawnBoss가 Setup으로 넣어 줌). 프리팹에는 스크립트와 카드 모양만
// 스킬: sub 칸(시계)에 남은 턴을 보여 주고, 턴이 끝날 때마다 -1 → 0이 되면 스킬 사용 후 다시 쿨타임부터
//   등장할 때도(skillOnAppear) 한 번 스킬을 쓰고, 등장한 턴에는 시계가 줄지 않는다
// 보스마다 UseSkill만 재정의하면 된다. 보스별 숫자는 SkillValue (Bosses.csv의 skillValue)
public abstract class Card_Boss : Card_Monster
{
    public override CardType Type => CardType.Boss;
    public override int TurnOrder => 1;   // Card_Boss

    protected BossData data;                        // Bosses.csv 한 줄
    protected int SkillValue => data.skillValue;    // 보스별 스킬 숫자 (골렘: 질문 카드 수, 파쇄기: 안개 턴 수)
    int Cooldown => Mathf.Max(1, data.skillCooldown);

    string[] appearLines, skillLines;               // CSV 대사를 말풍선 단위로 나눠 둔 것
    readonly string[] oneLine = new string[1];      // 고른 대사 하나를 담아 말풍선에 넘기는 용도

    public int SkillTimer { get; private set; }
    bool skipTick;   // 등장한 턴에는 시계가 줄지 않게

    public void Setup(int index, BossData d)
    {
        data = d;
        appearLines = d.AppearLines;
        skillLines = d.SkillLines;

        Init(index, d.name, d.sprite, d.hurtSprite, hp: d.hp, dmg: Cooldown, id: d.id);
        SkillTimer = Cooldown;
        skipTick = true;
    }

    // 등장: 대사 → (선택) 스킬
    public virtual IEnumerator OnAppear(CardManager board)
    {
        yield return board.Say(this, appearLines);
        if (data.skillOnAppear) yield return CastSkill(board);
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
        SetTimer(Cooldown);   // 다시 쿨타임부터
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
