using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;

// 타이머형 트랩: 턴이 끝날 때마다 카운트 -1, 0이 되면 맵 전체(플레이어, 몬스터)에 공격력만큼 피해를 주고 사라진다
// 그 전에 밟으면 피해 없이 해체
public class Card_Trap_Timer : Card_Trap
{
    [Title("타이머형")]
    [SerializeField] Sprite[] fuseSprites;   // 도화선 긴 순서 (Bomb_0 → Bomb_4). 마지막 = 카운트 1

    public bool PlayerOnly => data.playerOnly;   // true: 터질 때 플레이어만 공격 (골렘의 질문 카드)

    TimerTrapData data;

    public void Setup(int index, bool skipFirstTick, TimerTrapData data)
    {
        this.data = data;
        SetupTrap(index, skipFirstTick, data.dmg);
    }

    // 남은 카운트에 맞는 그림: 카운트 1이면 마지막 그림, 카운트가 그림 수보다 많으면 가장 긴 그림
    Sprite FuseSprite(int count)
    {
        if (fuseSprites == null || fuseSprites.Length == 0) return null;
        int i = Mathf.Clamp(fuseSprites.Length - count, 0, fuseSprites.Length - 1);
        return fuseSprites[i];
    }

    readonly List<Card> targets = new List<Card>();
    readonly List<Card> removeList = new List<Card>();

    protected override void OnSetup(int index)
    {
        int count = Random.Range(data.minCount, data.maxCount + 1);
        Init(index, data.name, FuseSprite(count), hp: Power, dmg: count);   // main: 공격력, sub: 카운트
        SetCount(count);
    }

    protected override IEnumerator OnTick(CardManager board)
    {
        SetCount(Count - 1);
        if (Count > 0)
        {
            ShowAboveFog(true);
            ChangePortrait(FuseSprite(Count));   // 도화선이 한 칸 짧아짐
            AudioManager.Play(Sfx.TimerTick);
            transform.DOKill(true);
            yield return transform.DOPunchScale(Vector3.one * 0.08f, 0.25f, 6, 0.5f).SetLink(gameObject).WaitForCompletion();
            ShowAboveFog(false);
            yield break;
        }
        yield return Explode(board);
    }

    IEnumerator Explode(CardManager board)
    {
        ShowAboveFog(true);   // 터지는 동안 안개 위에
        // 터지기 직전 부들부들
        transform.DOKill(true);
        yield return transform.DOShakeRotation(0.4f, new Vector3(0f, 0f, 15f), 25, 90f, false)
                              .SetLink(gameObject).WaitForCompletion();
        AudioManager.Play(Sfx.Explosion);

        targets.Clear();
        targets.AddRange(board.Cards);   // 피해를 주는 도중 배열이 바뀌어도 안전하게 복사

        removeList.Clear();
        removeList.Add(this);            // 트랩 자신도 사라짐
        foreach (Card c in targets)
        {
            if (c == null || c == this) continue;
            if (PlayerOnly && !(c is Card_Player)) continue;   // 질문 카드는 플레이어만
            if (board.HitCard(c, Power, PlayerOnly ? DeathCause.Question : DeathCause.Trap, this)) removeList.Add(c);
        }

        yield return new WaitForSeconds(0.35f);
        yield return board.RemoveCards(removeList);
        ShowAboveFog(false);
    }

    // 밟으면 피해 없이 해체
    public override IEnumerator OnInteract(Card_Player player, CardManager board)
    {
        yield break;
    }
}
