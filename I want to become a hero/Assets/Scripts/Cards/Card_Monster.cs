using System.Collections;
using DG.Tweening;
using UnityEngine;

public class Card_Monster : Card
{
    public override CardType Type => CardType.Monster;
    public override bool FacesPlayer => true;

    // 이번 상호작용으로 몬스터가 처치됐는지 → 처치됐을 때만 플레이어가 이 칸으로 이동한다
    bool defeated;

    [Header("특성")]
    [SerializeField] int stealPerTurn = 1;   // 고블린: 턴마다 훔치는 양
    [SerializeField] int escapeAfter = 3;    // 고블린: 이만큼 훔치면 도망
    [SerializeField] int reviveTurns = 3;    // 해골: 뼈더미가 부활하기까지 턴

    MonsterData mData;
    MonsterTrait trait;
    public int Stolen { get; private set; }   // 고블린이 훔친 코인 (처치하면 돌려줌)
    int stealCount, reviveLeft;
    bool bones, revived;                      // 뼈더미 상태 / 이미 한 번 부활했음

    bool WillRise => trait == MonsterTrait.Undead && !revived;   // 지금 쓰러지면 뼈더미가 되는가

    public override bool AdvanceAfterInteract => false;   // 처치해도 플레이어는 이동하지 않음 (자리에 코인 카드가 생김)

    // 처치 시 경험치 (= 젬 개수) = 최대 체력 ÷ 2 (정수 나눗셈이라 자동 내림, 최소 1개)
    public int Exp => Mathf.Max(1, MaxHp / 2);

    // 체력 = CSV 체력 ± 스테이지 레벨 (Card.RollByStage)
    // fixedHp: 0보다 크면 무작위 대신 이 체력 (튜토리얼)
    public void Setup(int index, MonsterData data, int fixedHp = 0, bool noTrait = false)
    {
        this.mData = data;
        trait = noTrait ? MonsterTrait.None : data.trait;
        Init(index, data.name, data.sprite, data.hurtSprite,
             hp: fixedHp > 0 ? fixedHp : RollByStage(data.hp), id: data.id);   // 몬스터는 공격력 없음
        ShowCount(trait == MonsterTrait.Thief, escapeAfter);   // 고블린만 카운트 아이콘 (도망가기까지 남은 횟수)
    }

    public MonsterData Data => mData;

    protected override void OnReset()
    {
        defeated = false;
        Stolen = 0; stealCount = 0; reviveLeft = 0;
        bones = false; revived = false;
    }

    // 플레이어가 이 몬스터와 부딪혔을 때
    public override IEnumerator OnInteract(Card_Player player, CardManager board)
    {
        defeated = false;

        if (bones)   // 뼈더미를 밟음 → 완전 처치
        {
            yield return Stomp(player, board);
            yield break;
        }

        if (player.HasWeapon)
            yield return FightWithWeapon(player, board);
        else
        {
            EquipEffect shieldFx = player.ShieldFx;   // 이번 공격에 방패가 부서질 수 있어 미리 가져옴
            yield return FightBareHanded(player, board);
            if (defeated && !WillRise) yield return shieldFx.OnKill(player, board, this);
        }

        if (defeated && WillRise)   // 해골: 처치 대신 뼈더미
        {
            defeated = false;
            yield return BecomeBones(board);
        }
        else if (!defeated && !IsDead && !player.IsDead)   // 살아남음 → 쥐 도주 / 슬라임 분열
        {
            yield return OnSurvived(board);
        }

        if (defeated) yield return board.ReplaceCard(this);   // 추가: 처치 → 이 자리에 코인 카드
    }

    // 무기가 있을 때: 플레이어가 공격해서 몬스터 체력을 깎고, 무기 내구도가 1 줄어든다
    //   몬스터 체력 ≤ 공격력 → 처치 (플레이어가 이 칸으로 이동)
    //   몬스터 체력 > 공격력 → 체력만 깎이고 그 자리에 남는다 (플레이어는 이동하지 않음)
    //   내구도가 0이 되면 무기가 사라진다
    IEnumerator FightWithWeapon(Card_Player player, CardManager board)
    {
        int dmg = player.Dmg;
        EquipEffect fx = player.WeaponFx;   // 무기가 부서지기 전에 미리 가져옴
        int hpBefore = player.Hp;

        Sequence atk = DOTween.Sequence().SetLink(gameObject);
        atk.Append(player.PlayAttack());
        atk.InsertCallback(0.15f, () =>   // 플레이어의 돌진이 닿는 순간
        {
            int overkill = dmg - Hp;       // 몬스터 남은 체력보다 넘친 피해
            TakeDmg(dmg);
            board.PlayHitFx(this, dmg);
            fx.OnAttack(player, board, overkill);   // 공격 효과 (흡혈 등)
            player.UseWeapon();            // 내구도 -1 (0이 되면 무기 해제)
        });
        atk.Insert(0.15f, PlayHit());
        yield return atk.WaitForCompletion();

        if (player.Hp > hpBefore) yield return player.PlayHeal().WaitForCompletion();   // 회복했으면 하트 통통

        defeated = IsDead;
        if (defeated && !WillRise)
        {
            board.PlayExpGems(this, Exp);
            yield return fx.OnKill(player, board, this);   // 처치 효과
        }
    }

    // 무기가 없을 때: 몬스터의 현재 체력만큼 플레이어가 피해를 입는다
    //   몬스터 체력 < 플레이어 체력 → 피해를 입고 몬스터를 잡는다
    //   몬스터 체력 ≥ 플레이어 체력 → 체력이 0이 되어 게임 오버 (판정은 CardManager가 함)
    IEnumerator FightBareHanded(Card_Player player, CardManager board)
    {
        int dmg = Hp;

        // 방패 방어도보다 센 몬스터: 방패가 막아낸 만큼 몬스터도 깎이고, 방패는 부서지고, 다음 턴으로 (완벽 방어 방패는 제외)
        if (player.HasShield && (!player.ShieldFx.BlocksAll || this is Card_Boss) && dmg > player.ShieldDef)
        {
            yield return BlockWithShield(player, board);
            yield break;
        }

        Sequence atk = DOTween.Sequence().SetLink(gameObject);
        atk.Append(PlayAttack());
        atk.InsertCallback(0.15f, () =>   // 몬스터의 돌진이 닿는 순간
        {
            player.SetLastHit(this is Card_Boss ? DeathCause.Boss : DeathCause.Monster, this);
            player.TakeHit(dmg, out int blocked, out int hpLoss);   // 방패가 먼저 막는다
            if (hpLoss > 0) board.PlayHitFx(player, hpLoss);
            player.PlayHit(hpLoss == 0);                             // 다 막았으면 하늘색
        });
        yield return atk.WaitForCompletion();

        defeated = !player.IsDead;
        if (defeated)
        {
            TakeDmg(Hp);                     // 맨손으로 잡아도 쓰러진 것 → 체력 0 (처치 집계, 사라지기 전 숫자도 0)
            if (!WillRise) board.PlayExpGems(this, Exp);
        }
    }

    // 방패로 나눠 막기: 몬스터가 공격 → 방패가 방어도만큼 막고 부서짐 → 막아낸 만큼 몬스터 체력 감소
    //   플레이어 체력은 그대로, 몬스터는 남고 플레이어는 이동하지 않음 (다음 턴)
    IEnumerator BlockWithShield(Card_Player player, CardManager board)
    {
        int def = player.ShieldDef;

        Sequence atk = DOTween.Sequence().SetLink(gameObject);
        atk.Append(PlayAttack());
        atk.InsertCallback(0.15f, () =>   // 몬스터의 돌진이 방패에 닿는 순간
        {
            player.TakeHit(def, out _, out _);   // 방어도만큼만 → 방패가 전부 막고 0이 되어 부서짐
            TakeDmg(def);                        // 막아낸 만큼 몬스터 체력 감소
            board.PlayHitFx(this, def);
            player.PlayHit(true);                // 플레이어는 하늘색으로 흔들림 (피해 없음)
        });
        atk.Insert(0.15f, PlayHit(false, true));   // 몬스터는 소리 없이 연출만 (방패 소리만 나도록)
        yield return atk.WaitForCompletion();

        defeated = false;   // 몬스터는 남음 → 이 칸으로 이동하지 않음
    }

    // ───────── 특성 ─────────

    // 턴이 끝날 때: 고블린 도둑질 / 뼈더미 부활 카운트
    public override IEnumerator OnTurnEnd(CardManager board)
    {
        if (bones) { yield return ReviveTick(board); yield break; }
        if (trait == MonsterTrait.Thief && !IsDead) yield return StealTick(board);
    }

    // 고블린: 옆 코인 카드(양 2 이상) 중 하나에서 훔침. escapeAfter번 훔치면 도망
    IEnumerator StealTick(CardManager board)
    {
        Card_Coin target = null;
        int seen = 0;
        foreach (Vector2Int d in CardManager.AdjDirs)
            if (board.GetNeighbor(Index, d.x, d.y) is Card_Coin c && c.Amount >= 2 && Random.Range(0, ++seen) == 0)
                target = c;
        if (target == null) yield break;

        target.Steal(stealPerTurn);                        // 코인 카드 숫자는 바로 줄어듦
        yield return board.FlyStolenCoin(target, this);    // 코인 조각이 튀어나와 고블린에게 날아감
        Stolen += stealPerTurn;
        stealCount++;
        SetDmg(escapeAfter - stealCount);                  // 카운트 아이콘: 도망가기까지 남은 횟수
        PunchCount();
        yield return transform.DOPunchScale(Vector3.one * 0.12f, 0.2f, 6, 0.5f).SetLink(gameObject).WaitForCompletion();

        if (stealCount >= escapeAfter)   // 훔친 코인을 들고 도망 (다른 카드로 바뀜)
        {
            board.PlayTextFx(this, "도망!", GameColors.I.gray);
            yield return board.ReplaceCard(this, board.SpawnFresh);
        }
    }

    // 해골: 쓰러지면 뼈더미 (Hp는 0 그대로, 이름 옆 숫자 = 부활까지 남은 턴)
    IEnumerator BecomeBones(CardManager board)
    {
        bones = true;
        reviveLeft = reviveTurns + 1;
        SetName("쓰러진 " + CardName);
        ShowCount(true, reviveLeft);   // 부활까지 남은 턴
        if (mData.altSprite != null) ChangePortrait(mData.altSprite);
        board.PlayTextFx(this, "쓰러짐!", GameColors.I.gray);
        yield return transform.DOPunchScale(Vector3.one * 0.15f, 0.25f, 6, 0.5f).SetLink(gameObject).WaitForCompletion();
    }

    IEnumerator ReviveTick(CardManager board)
    {
        reviveLeft--;
        if (reviveLeft > 0) { SetDmg(reviveLeft); PunchCount(); yield break; }

        bones = false;
        revived = true;   // 한 번만 부활
        ShowCount(false);   // 부활하면 타이머 아이콘 숨김
        ChangePortrait(mData.sprite);
        SetName(CardName);
        SetHp(Mathf.CeilToInt(MaxHp / 2f));
        board.PlayTextFx(this, "부활!", GameColors.I.lime);
        yield return transform.DOPunchScale(Vector3.one * 0.2f, 0.3f, 6, 0.5f).SetLink(gameObject).WaitForCompletion();
    }

    // 뼈더미를 밟음: 완전 처치 (경험치 + 이 자리에 코인 카드)
    IEnumerator Stomp(Card_Player player, CardManager board)
    {
        yield return player.PlayAttack().WaitForCompletion();
        bones = false;
        if (EndingManager.HasInstance) EndingManager.Instance.AddCount("gravestone");   // 고인의 명복을 빔 (한 판에 뼈더미 밟은 횟수)
        revived = true;
        board.PlayExpGems(this, Exp);
        defeated = true;
        yield return board.ReplaceCard(this);   // Hp가 0이라 처치로 집계됨
    }

    // 맞고 살아남았을 때
    IEnumerator OnSurvived(CardManager board)
    {
        switch (trait)
        {
            case MonsterTrait.Runner:
                yield return board.SwapWithRandom(this);
                break;
            case MonsterTrait.Split:
                yield return Split(board);
                break;
        }
    }

    // 풀슬라임: 남은 체력을 반으로 나눠, 나와 옆 카드를 둘 다 분열 슬라임으로 바꾼다
    IEnumerator Split(CardManager board)
    {
        if (Hp < 2) yield break;
        Card victim = board.PickSplitTarget(this);
        if (victim == null) yield break;

        int other = Hp / 2;   // 새로 생기는 쪽 (내림), 맞은 쪽은 올림
        board.PlayTextFx(this, "분열!", GameColors.I.lime);
        yield return board.SplitSlime(this, victim, Hp - other, other);
    }

    // 카운트 아이콘 (카드 오른쪽 위): 켜고 끄기 / 숫자 바꾸기
    void ShowCount(bool on, int value = 0)
    {
        if (subValueIcon == null) return;
        subValueIcon.gameObject.SetActive(on);
        if (on) SetDmg(value);
    }

    void PunchCount()
    {
        if (subValueIcon == null) return;
        subValueIcon.DOKill(true);
        subValueIcon.localScale = Vector3.one;
        subValueIcon.DOPunchScale(Vector3.one * 0.3f, 0.25f, 6, 0.5f).SetLink(gameObject);
    }
}