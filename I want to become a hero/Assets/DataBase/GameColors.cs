using Sirenix.OdinInspector;
using UnityEngine;

// 게임에서 쓰는 색을 한곳에 모아 둔 팔레트 (Resurrect 64)
// 용도(데미지, 회복...)가 아니라 색 이름으로 부른다 → 어디서든 GameColors.I.red 처럼 사용
// 에셋 위치: Assets/Resources/GameColors.asset (Resources 폴더에 있어야 자동으로 불러온다)
// 만들기: Resources 폴더 우클릭 > Create > Game > Game Colors
[CreateAssetMenu(menuName = "Game/Game Colors", fileName = "GameColors")]
public class GameColors : ScriptableObject
{
    static GameColors instance;
    public static GameColors I => instance != null ? instance : (instance = Resources.Load<GameColors>("GameColors"));

    [Title("Resurrect 64")]
    public Color red = Hex(0xE83B3B);   // 데미지, 경고, 강화 실패
    public Color pink = Hex(0xF68181);   // 피격 시 그림 번쩍
    public Color green = Hex(0x1EBC73);   // 회복, 재생
    public Color purple = Hex(0x905EA9);   // 독
    public Color blue = Hex(0x4D9BE6);   // 방패로 막은 양
    public Color navy = Hex(0x4D65B4);   // 불합격 도장
    public Color skyBlue = Hex(0x8FD3FF);   // 수리
    public Color gold = Hex(0xF9C22B);   // 강화 성공, 코인
    public Color orange = Hex(0xF79617);
    public Color gray = Hex(0x9BABB2);   // 무적, 비활성, 지난 턴
    public Color lime = Hex(0x91DB69);   // 오버 체력
    public Color white = Hex(0xFFFFFF);
    public Color outline = Hex(0x2E222F);   // 외곽선, 어두운 글자
    public Color paleYellow = Hex(0xFBFF86);
    public Color apricot = Hex(0xFBB954);
    public Color lavender = Hex(0xA884F3);
    public Color mint = Hex(0xC7DCD0);   // 못 모은 엔딩 카드 몸통, 빈 막대

    static Color Hex(uint rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
}