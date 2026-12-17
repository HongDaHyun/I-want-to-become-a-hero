using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;

// 지하 창고 보스 파쇄기: 스킬 = 안개를 뿌리고(fogTurns턴 동안), 자기 상하좌우 카드를 전부 갈아서 무작위 새 카드로 바꾼다 (플레이어 제외)
//   안개가 깔린 동안 보스 카드만 안개 위로 올라와 항상 보임 (프리팹 루트의 Canvas로 순서만 올림)
//   보스가 쓰러지면(풀로 돌아가면) 안개도 바로 걷힘
// 프리팹: 루트에 Canvas(Override Sorting 끔) + Graphic Raycaster를 붙여 둔다
public class Card_Boss_Crusher : Card_Boss
{
    readonly List<Card> picks = new List<Card>();
    FogOfWar fog;
    Canvas raiseCanvas;
    int fogLeft;          // 안개가 걷히기까지 남은 턴
    bool appearing;       // 등장하면서 쓰는 스킬인지 (등장한 턴은 안개 턴을 세지 않음)

    public override IEnumerator OnAppear(CardManager board)
    {
        appearing = true;
        yield return base.OnAppear(board);
        appearing = false;
    }

    protected override IEnumerator UseSkill(CardManager board)
    {
        // 1) 안개 뿌리기 (이미 깔려 있으면 남은 턴만 다시 채움)
        fog = board.Fog;
        fogLeft = Mathf.Max(1, SkillValue) + (appearing ? 1 : 0);   // 안개 턴 수 = Bosses.csv의 skillValue
        RaiseAboveFog(true);
        if (fog != null && !fog.IsOn)
        {
            AudioManager.Play(Sfx.UiFade);   // 화면이 어두워짐
            yield return fog.SetOn(true)?.WaitForCompletion();
        }

        // 2) 파쇄기 상하좌우 카드를 전부 갈아서 새 카드로 (무작위 종류). 플레이어는 제외
        picks.Clear();
        foreach (Card c in board.Cards)
        {
            if (c == null || c == this || c is Card_Player) continue;
            if (board.Distance(c.Index, Index) != 1) continue;   // 상하좌우만
            picks.Add(c);
        }

        if (picks.Count > 0) yield return board.RemoveCards(picks, board.SpawnFresh);
    }

    // 턴 끝: 안개 남은 턴 -1 (0이면 걷힘) → 그다음 스킬 시계 (보스 공통)
    public override IEnumerator OnTurnEnd(CardManager board)
    {
        if (fogLeft > 0)
        {
            fogLeft--;
            if (fogLeft == 0) ClearFog();
        }
        yield return base.OnTurnEnd(board);
    }

    // 쓰러지거나 판이 바뀌어 풀로 돌아갈 때: 안개도 걷힘
    protected override void OnDisable()
    {
        base.OnDisable();
        if (!gameObject.scene.isLoaded) return;   // 씬을 닫는 중이면 아무것도 안 함
        if (fogLeft > 0 || (fog != null && fog.IsOn)) ClearFog();
    }

    void ClearFog()
    {
        fogLeft = 0;
        RaiseAboveFog(false);
        if (fog != null && fog.IsOn)
        {
            AudioManager.Play(Sfx.UiPanel);   // 안개가 걷힘
            fog.SetOn(false);
        }
    }

    // 보스 카드만 안개보다 위에 그리기 (켜면 루트 캔버스보다 한 칸 위 순서)
    void RaiseAboveFog(bool on)
    {
        if (raiseCanvas == null && !TryGetComponent(out raiseCanvas)) return;
        raiseCanvas.overrideSorting = on;
        if (on && raiseCanvas.rootCanvas != null)
            raiseCanvas.sortingOrder = raiseCanvas.rootCanvas.sortingOrder + 1;
    }
}
