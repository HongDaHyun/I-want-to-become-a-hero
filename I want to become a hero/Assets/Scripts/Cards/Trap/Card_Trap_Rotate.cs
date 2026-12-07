using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;

// 회전형 트랩: 종류(화살 발사기 1·2·3방향 등)마다 발사구 방향이 다르다
// 턴이 끝날 때마다 시계방향으로 90도 돌고, 발사 방향도 같이 돈다
// 밟으면 현재 발사 방향들의 바로 옆 칸에 피해를 주고 사라진다 (그 방향에 플레이어가 있으면 플레이어도 피해)
// 그림은 명암 없이, 몸통 중심이 캔버스 정중앙에 오도록 그린다
public class Card_Trap_Rotate : Card_Trap
{
    public enum Dir { Up, Right, Down, Left }

    [SerializeField] float rotateDuration = 0.3f;

    int step;                                     // 시계방향으로 몇 번 돌았는지 (0~3)
    readonly List<Card> dead = new List<Card>();

    RotateTrapData data;
    readonly List<Dir> dirs = new List<Dir>();   // CSV의 dirs를 읽어 둔 발사 방향

    public void Setup(int index, bool skipFirstTick, RotateTrapData data)
    {
        this.data = data;
        SetupTrap(index, skipFirstTick, data.minDmg, data.maxDmg);
    }

    protected override void OnSetup(int index)
    {
        dirs.Clear();
        foreach (string s in (data.dirs ?? "").Split(';'))   // "Left;Right" → Left, Right
            if (Enum.TryParse(s.Trim(), true, out Dir d)) dirs.Add(d);
        Init(index, data.name, data.sprite, hp: Power);   // main: 공격력, 카운트 없음

        step = UnityEngine.Random.Range(0, 4);                   // 처음 방향도 무작위
        portraitRect.DOKill();
        CenterPivot();   // Card가 발밑으로 바꿔 둔 피벗을 가운데로 (제자리 회전용)
        portraitRect.localRotation = Quaternion.Euler(0f, 0f, -90f * step);
    }

    // 그림 피벗을 가운데로: 늘어나는 앵커라 offset을 보존하면 위치는 그대로
    void CenterPivot()
    {
        Vector2 center = new Vector2(0.5f, 0.5f);
        if (portraitRect.pivot == center) return;   // 풀에서 재사용될 때는 이미 가운데

        Vector2 oMin = portraitRect.offsetMin, oMax = portraitRect.offsetMax;
        portraitRect.pivot = center;
        portraitRect.offsetMin = oMin;
        portraitRect.offsetMax = oMax;
        portraitPos = portraitRect.anchoredPosition;   // 피격 연출 기준 위치도 갱신
    }

    // 턴이 끝날 때마다 시계방향 90도
    protected override IEnumerator OnTick(CardManager board)
    {
        step = (step + 1) % 4;
        yield return portraitRect.DOLocalRotate(new Vector3(0f, 0f, -90f), rotateDuration, RotateMode.LocalAxisAdd)
                                 .SetEase(Ease.OutBack).SetLink(gameObject).WaitForCompletion();
    }

    public override IEnumerator OnInteract(Card_Player player, CardManager board)
    {
        dead.Clear();
        Tween last = null;
        foreach (Dir d in dirs)
        {
            Vector2Int v = Rotate(ToVector(d), step);
            last = board.ShootArrow(Index, v, () =>                 // 화살이 도착하는 순간 피해
            {
                Card c = board.GetNeighbor(Index, v.x, v.y);
                if (c != null && board.HitCard(c, Power, DeathCause.Trap, this)) dead.Add(c);
            });
        }

        portraitRect.DOPunchScale(Vector3.one * 0.2f, 0.25f, 6, 0.5f).SetLink(gameObject);   // 발사 반동
        if (last != null) yield return last.WaitForCompletion();   // 화살이 모두 꽂힐 때까지 (동시에 쏴서 마지막 것만 기다리면 됨)
        yield return new WaitForSeconds(0.35f);                    // 피격 연출
        yield return board.RemoveCards(dead);                      // 죽은 몬스터 정리
    }

    // 보드 좌표 기준 방향 (y는 아래가 +)
    static Vector2Int ToVector(Dir d)
    {
        switch (d)
        {
            case Dir.Up: return new Vector2Int(0, -1);
            case Dir.Right: return new Vector2Int(1, 0);
            case Dir.Down: return new Vector2Int(0, 1);
            default: return new Vector2Int(-1, 0);
        }
    }

    // 시계방향 90도 × times (오른쪽 → 아래 → 왼쪽 → 위)
    static Vector2Int Rotate(Vector2Int v, int times)
    {
        for (int i = 0; i < times; i++) v = new Vector2Int(-v.y, v.x);
        return v;
    }
}