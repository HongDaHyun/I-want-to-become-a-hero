using System;
using UnityEngine;
using System.Collections.Generic;   // 추가

// 카드 타입별 원본 데이터. CSV 헤더의 열 이름 = 필드 이름 (대소문자 무시).
// 항목을 추가하려면: 여기에 필드를 쓰고 → 해당 CSV에 같은 이름의 열을 추가하면 끝.
// Sprite 필드는 CSV에 스프라이트 "이름"을 적으면 불러올 때 자동으로 연결된다. (빈 칸이면 없음)

// 직급 (순서 = Player.txt의 줄 순서. 직급을 추가하면 둘 다 같은 자리에 추가)
public enum Rank
{ 인턴, 사원, 대리 }

[Serializable]
public struct PlayerData
{
    public Rank job;
    public int hp;
    public int promoteExp;      // 진급 시험까지 필요한 경험치
    public int promoteChance;   // 이 직급의 기본 승진 확률 (%, 예: 50)
    public int examTries;       // 이 직급에서 승진 시험을 볼 수 있는 횟수 (다 떨어지면 해고)
    public string band;         // 사원증 밴드 색 (16진수, 예: 4D9BE6)
    public int severance;       // 퇴직금 (이 직급에서 퇴사하면 통장에 들어가는 코인)
    public Sprite sprite;
    public Sprite hurtSprite;

    public Color BandColor => ColorUtility.TryParseHtmlString("#" + band, out Color c) ? c : Color.white;
    public string JobName => job.ToString();
    public float PromoteChance => promoteChance / 100f;   // 0 ~ 1
}

// 던전 (Dungeons.csv). 직급마다 하나: 진급하면 엘리베이터로 다음 던전 층까지 내려감
[Serializable]
public struct DungeonData
{
    public Rank rank;        // 이 직급일 때의 던전
    public string name;      // 던전 이름
    public string color;     // 바탕색 (16진수, 예: 3E3546)
    public int floor;        // 층 번호 (양수 = 지상 1F, 2F… / 음수 = 지하 B1, B2… / 0은 없음)
    public string boss;      // 이 던전의 진급 시험 보스 (PoolManager의 풀 이름, 예: Boss_Golem)
    public AudioClip bgm;    // 이 던전의 BGM (Sounds 폴더의 파일 이름, 비우면 곡을 바꾸지 않음)
    [CsvIgnore] public Sprite bgTop;     // floor_층_top (이름으로 자동 연결, CSV 열 없음)
    [CsvIgnore] public Sprite bgMidL;    // floor_층_midl
    [CsvIgnore] public Sprite bgMidR;    // floor_층_midr
    [CsvIgnore] public Sprite bgBottom;  // floor_층_bottom
    [CsvIgnore] public AudioClip bossBgm;   // 이 던전의 보스전 BGM (bgm 이름 + "-Boss" 파일을 자동 연결, CSV 열 없음)

    public Color BgColor => ColorUtility.TryParseHtmlString("#" + color, out Color c) ? c : Color.black;
    public string FloorName => FloorLabel(floor);

    // 층 번호 → 표시 글자 (3 → "3F", -2 → "B2")
    public static string FloorLabel(int f) => f > 0 ? $"{f}F" : $"B{-f}";

    // from층에서 to층까지 지나가는 층 글자 목록 (출발 층은 빼고 도착 층은 포함, 0층은 건너뜀)
    // 예: 3 → -3 = 2F, 1F, B1, B2, B3   /   같은 층이면 빈 목록
    public static List<string> FloorsBetween(int from, int to)
    {
        List<string> list = new List<string>();
        int dir = to < from ? -1 : 1;
        for (int f = from + dir; f != to + dir; f += dir)
        {
            if (f == 0) continue;
            list.Add(FloorLabel(f));
        }
        return list;
    }
}

[Serializable]
public struct MonsterData
{
    public string id;      // ← 추가: 엔딩 target 비교용 (예: grassSlime)
    public string name;
    public int hp;
    public Rank minRank;   // 이 직급부터 등장 (비우면 처음부터)
    public Rank maxRank;   // 이 직급까지 등장 (비우면 끝까지)
    public Sprite sprite;
    public Sprite hurtSprite;
    public MonsterTrait trait;   // 특성 (비우면 None)
    public Sprite altSprite;     // 해골: 뼈더미 그림 (비우면 그림은 그대로, 흐려지기만 함)
}

// 몬스터 특성 (Monsters.csv의 trait 열)
public enum MonsterTrait
{
    None,
    Thief,    // 고블린: 옆 코인을 훔치고, 오래 두면 도망
    Undead,   // 해골: 쓰러지면 뼈더미 → 안 밟으면 절반 체력으로 부활
    Runner,   // 쥐: 한 방에 안 죽으면 다른 카드와 자리 바꿈
    Split,    // 풀슬라임: 맞고 살아남으면 체력을 나눠 분신 생성
    Mini,     // 분열 슬라임: 풀슬라임이 분열해서만 나옴 (무작위 등장에서 제외)
}

// 보스 (Bosses.csv). id = PoolManager의 풀 이름 = Dungeons.txt의 boss 칸
[Serializable]
public struct BossData
{
    public string id;
    public string name;          // 화면 이름 (순직 엔딩의 target과 같아야 함)
    public int hp;
    public int skillCooldown;    // 스킬 주기 (턴)
    public bool skillOnAppear;   // 등장하자마자 스킬
    public int skillValue;       // 보스별 스킬 숫자 (골렘: 질문 카드 수, 파쇄기: 안개 턴 수)
    public string appearLines;   // 등장 대사 ( | = 다음 말풍선, / = 줄 바꿈 )
    public string skillLines;    // 스킬 대사 후보 ( | 로 구분, 쓸 때 하나 무작위 )
    public string examinerLines; // 보스전 전 인사담당 안내 대사 ( | = 다음 말풍선, / = 줄 바꿈 )
    public AudioClip bgm;        // 보스전 BGM (Sounds 폴더의 파일 이름, 비우면 던전 곡이 그대로 이어짐)
    public Sprite sprite;
    public Sprite hurtSprite;

    public string[] AppearLines => Lines(appearLines);
    public string[] SkillLines => Lines(skillLines);
    public string[] ExaminerLines => Lines(examinerLines);

    // "가/나|다" → { "가\n나", "다" }
    static string[] Lines(string s) => string.IsNullOrEmpty(s) ? new string[0] : s.Replace('/', '\n').Split('|');
}

// ───────── 트랩 (종류별 CSV) ─────────

[Serializable]
public struct CountTrapData       // CountTraps.csv: 턴제형 (곰 덫, 가시 함정)
{
    public string name;
    public int dmg;                // 공격력 (실제 값 = dmg ± 스테이지 레벨)
    public Sprite sprite;          // 활성 그림
    public Sprite offSprite;       // 비활성 그림
}

[Serializable]
public struct RotateTrapData      // RotateTraps.csv: 회전형 (화살 발사기)
{
    public string name;
    public int dmg;                // 공격력 (실제 값 = dmg ± 스테이지 레벨)
    public string dirs;            // 0도일 때 발사 방향 (예: Left;Right)
    public Sprite sprite;          // 0도일 때 그림
}

[Serializable]
public struct TimerTrapData       // TimerTraps.csv: 타이머형 (시한 폭탄, 질문 카드)
{
    public string name;
    public int dmg;                // 공격력 (실제 값 = dmg ± 스테이지 레벨)
    public int minCount, maxCount; // 폭발까지 남은 턴
    public bool playerOnly;        // true: 플레이어만 공격하는 질문 카드 (골렘 스킬 전용, 무작위 생성 제외)
}

// ───────── 아이템 (종류별 CSV) ─────────

[Serializable]
public struct PotionData          // Potions.csv
{
    public string name;            // 앞에 '작은'/'큰'이 붙는다
    public PotionEffect effect;    // Heal / Poison
    public float minRatio, maxRatio; // 총량 = 최대 체력 × 이 범위
    public int minTurns, maxTurns; // 서서히 효과 횟수 (0이면 즉시 효과)
    public Sprite sprite;          // 작은 포션
    public Sprite largeSprite;     // 큰 포션
}

[Serializable]
public struct RepairData          // Repairs.csv
{
    public string name;
    public RepairTarget target;    // Weapon(모루) / Shield(망치)
    public int maxAmount;   // 수리량 = 1 ~ (maxAmount + 스테이지 레벨 - 1)
    public Sprite sprite;
}

[Serializable]
public struct EnhanceData         // Enhances.csv
{
    public string name;
    public RepairTarget target;
    public int maxLevel;           // 레벨 = 1 ~ (maxLevel + 스테이지 레벨 - 1), 무기 기준 상승폭
    public Sprite sprite;
}

[Serializable]
public struct EquipmentData
{
    public string name;
    public EquipmentType type;
    public int mainValue;
    public int subValue;
    public Sprite sprite;
    public EquipmentSkill skill;   // 특수 능력 (없으면 None)

    // 코드에서는 아래 이름으로 읽는다 (CSV는 필드만 읽으므로 열이 늘지 않는다)
    public int Dmg => mainValue;   // 무기
    public int Durability => subValue;    // 무기
    public int Def => mainValue;   // 방패

    // 장비를 구분하는 키 = 스프라이트 이름 (해금·세이브할 때 사용)
    public string ID => sprite != null ? sprite.name : name;
}

public enum EquipmentType { Weapon, Shield }
// 장비 특수 능력 (Equipments.csv의 skill 열)
public enum EquipmentSkill
{
    None,
    Lifesteal,      // 무기: 몬스터 남은 체력보다 넘친 피해만큼 체력 회복
    PerfectBlock,   // 방패: 남은 수치보다 큰 피해도 전부 막고 사라짐
    Grow,           // 무기: 적을 처치할 때마다 공격력 +1
    Pickpocket,     // 무기: 적을 처치하면 코인 +1
    Dull,           // 무기: 공격할 때마다 공격력 -1 (최소 1)
    Absorb,         // 방패: 피해를 막을 때마다 체력 +1
    Scholar,        // 방패: 장착 중 경험치 +10%
    Quake,          // 방패: 맨손으로 처치하면 다른 몬스터 모두 1 피해
    Rust,           // 무기: 사용하지 않은 턴마다 내구도 -1
}

// NPC 목록 (Npcs.csv). id = 풀 이름 = 인맥 퍽의 key
[Serializable]
public struct NpcData
{
    public string id;
    public string name;
    public int hp;
    public bool invincible;      // 맞아도 체력이 안 줄어듦
    public bool spawn;           // 무작위로 등장하는지 (인사 담당은 FALSE)
    public string greetLines;    // 말을 걸면 하는 대사 ( | = 다음 말풍선, / = 줄 바꿈 )
    public string noLines;       // 선택지형: X를 골랐을 때
    public Sprite sprite;
    public Sprite hurtSprite;

    public string[] GreetLines => Lines(greetLines);
    public string[] NoLines => Lines(noLines);

    static string[] Lines(string s) => string.IsNullOrEmpty(s) ? new string[0] : s.Replace('/', '\n').Split('|');
}

// CardInfos.csv: 카드 설명 (key = 카드 이름 또는 카드 클래스 이름)
[Serializable]
public struct CardInfoData
{
    public string key;
    public string hint;   // 처음 만났을 때 말풍선 ( | = 다음 말풍선, / = 줄 바꿈 )
    public string desc;   // 정보창 설명 ( / = 줄 바꿈, {main} {sub} = 카드 숫자 )

    public string[] Hints => string.IsNullOrEmpty(hint) ? new string[0] : hint.Replace('/', '\n').Split('|');
    public string Desc => string.IsNullOrEmpty(desc) ? "" : desc.Replace('/', '\n');
}

// 퍽트리(스펙업) 데이터. Perks.csv 한 줄 = 노드 하나
// 분기 (가운데 플레이어에서 뻗어 나가는 6갈래)
public enum PerkBranch
{
    Charm,      // 처세술: 승진 확률 +value
    Finance,    // 재테크: 코인 획득량 +value배
    Health,     // 헬스: 최대 체력 +value
    License,    // 자격증: key 장비 해금
    Overtime,   // 야근: 경험치 획득량 +value배
    Network,    // 인맥: key NPC 해금 (CardManager의 NPC 풀 이름)
}

// 노드 크기 (모양)
public enum PerkSize
{
    Small,   // 일반 노드
    Mid,     // 특별한 노드 (톱니 테두리)
    Big,     // 분기 대표
}

// 퍽 효과. 비우면(Basic) 분기 기본 효과, 특수 능력일 때만 적는다
//   새 효과는 맨 아래에 추가하고, 게임에서 PerkManager.Stat(종류)로 읽는 곳을 만든다
public enum PerkStat
{
    Basic,             // (빈칸) 분기 기본 효과 → PerkBranch 주석 참고
    OverHp,            // 판 시작 시 초과 체력 +value
    StartPotion,       // 판 시작 시 key의 포션을 value개 놓음 (key = Potions.csv의 name)
    PotionImmune,      // key의 포션을 먹어도 효과 없음
    TrapExp,           // 덫을 밟아 제거할 때 경험치 = 덫 공격력 × value
    CoffeeLuck,        // 탕비실 커피 실패 확률을 value 비율만큼 성공으로
    ToadChance,      // 금꺼비 투자 성공 확률 +value
    YesBonus,          // 선택지 NPC에서 O를 고를 때마다 승진 확률 +value (승진하면 초기화)
    CoinInterest,      // 근무 이자: N일마다 코인 가방 코인 × value (N = CardManager.interestInterval)
    SeveranceBonus,    // 퇴직금 × (1 + value)
    BonusPay,          // 승진 성과급: 합격 때 새 직급 퇴직금 × value
    PromoteExpCut,     // 진급에 필요한 경험치 -value 비율 (0.1 = 10% 감소, 합계 최대 90%)
    RareWeapon,        // 무기 카드가 value 확률로 상위 무기로 바뀜
    RareShield,        // 방패 카드가 value 확률로 상위 방패로 바뀜
}

[Serializable]
public struct PerkData
{
    public string id;           // 고유 이름 (저장에 사용, 바꾸면 기존 저장이 끊김)
    public string name;         // 화면에 보이는 이름
    public string desc;         // 설명 (쉼표를 쓰려면 칸을 "..."로 감싸기)
    [CsvIgnore] public PerkBranch branch;   // CSV에 없음: 어느 파일에서 읽었는지로 정해진다 (PerkSet)
    public string parents;      // 선행 노드 id. 여러 개면 ;로 구분. 비우면 가운데(플레이어)에 바로 연결
    public int cost;            // 필요한 통장 코인
    public PerkStat stat;
    public float value;
    public string key;          // Unlock: 해금할 장비 ID (sprite 이름) / StartPotion: 포션 이름 (Potions.csv의 name)
    public PerkSize size;       // 노드 크기 (Small / Mid / Big)
    public Sprite sprite;       // 아이콘 (비워 두면 분기 기본 아이콘)

    public string[] Parents => string.IsNullOrWhiteSpace(parents)
        ? Array.Empty<string>()
        : parents.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
}

// 노드 상태
public enum PerkState
{
    Locked,      // 선행 노드가 없음
    Available,   // 살 수 있음 (선행 노드를 전부 보유)
    Owned,       // 보유
}

// 엔딩 수집 탭 (밴드 색도 이걸로 정함)
public enum EndingTab
{
    순직,   // 체력 0
    퇴사,   // 체력이 남아 있는데 끝남 (예: 오래 버티다 권고사직)
    특수    // 엔딩이 아닌 경험·업적 (예: 커피 10번 마시기)
}
// 엔딩 보안 등급 (값 = 승진 확률 증가량 %)
public enum Security
{
    일반 = 1,
    대외비 = 2,
    극비 = 3
}

[Serializable]
public struct EndingData
{
    public string id;           // 고유 이름 (저장에 사용. 엔딩마다 다르게, 한 번 정하면 바꾸지 않기)
    public string name;         // 이름 (카드에 표시)
    public EndingTab tab;
    public DeathCause cause;    // 순직: 사망 원인 / 퇴사·특수: None
    public string target;       // 순직 전용: 누구에게 죽었나 (비우면 그 원인 전체). 퇴사·특수는 비움
    public int count;           // 조건 횟수 (순직은 1)
    public string reason;       // 사유
    public string note;         // 비고 (/ = 줄바꿈)
    public string hint;         // 잠긴 엔딩을 눌렀을 때 보여 줄 힌트 (/ = 줄바꿈)
    public Security security;   // 보안 등급 (일반 +1% / 대외비 +2% / 극비 +3%)
    public Sprite iconSprite;      // 퇴직증명서 카드의 작은 그림 (비우면 없음)
    public Sprite portraitSprite;  // 퇴직 증명서의 큰 그림 (비우면 없음)

    public float Bonus => (int)security / 100f;   // 승진 확률 증가량 (보안 등급에서 계산, 0.01 = +1%)
}


// ───────── 구직 (JobBoard) ─────────

public enum WelfareType { 없음, 장비, 포션, 지원금 }
public enum RequireType { 없음, 경력, 직급, 자격증, 퇴직증명서 }   // 경력 = 누적 근무 일수, 직급 = 최고 도달 직급, 자격증 = 산 퍽 수, 퇴직증명서 = 모은 엔딩 수

// 회사 (Companies.csv): 이름과 로고만, 나머지 조건은 공고마다 무작위
[Serializable]
public struct CompanyData
{
    public string id;
    public string name;
    public Sprite logo;
}

// 복지 후보 (Welfares.csv)
[Serializable]
public struct WelfareData
{
    public WelfareType type;
    public string item;      // 장비·포션 이름 (Equipments / Potions의 name). 지원금·없음은 빈칸
    public string format;    // 화면 글자. {0} = 개수 (예: "회복 포션 {0}개")
    public int min, max;     // 개수 범위
    public int weight;       // 뽑힐 비중
    public float value;      // 1개당 좋음 점수
}

// 지원 자격 후보 (Requirements.csv)
[Serializable]
public struct RequireData
{
    public RequireType type;
    public string format;    // 화면 글자. {0} = 필요한 수 (직급이면 직급 이름. 예: "경력 {0}년 이상", "{0}급 이상")
    public int min, max;     // 필요한 수 범위
    public int scale;        // 숫자 1당 실제 값 (경력: 개월 30, 년 365 / 나머지 1)
    public int tier;         // 0 = 쉬움 … 높을수록 좋은 공고에 붙음
}

// 공고 헤드라인 후보 (Headlines.csv)
[Serializable]
public struct HeadlineData
{
    public string text;
}

// 기본 기사 (Articles.csv)
[Serializable]
public struct ArticleData
{
    public string headline;
    public string caption;
    public Sprite photo;     // 비어 있으면 사진 없음
}

// 실제로 뽑힌 공고 한 장 (구직 씬 → 게임 씬으로 넘겨줌)
[Serializable]
public struct JobOffer
{
    public CompanyData company;
    public string headline;
    public float salary;          // 코인 배율 (0.7 ~ 2.0)
    public Rank rank;             // 시작 직급
    public WelfareType welfare;
    public string welfareItem;
    public int welfareCount;
    public string welfareText;    // 화면 글자 (예: "회복 포션 2개")
    public RequireType require;
    public int requireNeed;       // 실제로 필요한 값 (경력이면 일수, 나머지는 개수·직급 번호)
    public string requireText;    // 화면 글자 (예: "경력 3개월 이상")
}

// ───────── 튜토리얼 ─────────

public enum TutorialCard { Guide, Equipment, Monster, Potion, CountTrap }

// 튜토리얼 판 한 칸: index번 칸에 kind 종류의 name 카드
[Serializable]
public class TutorialSlot
{
    public int index;
    public TutorialCard kind;
    public string name;   // CSV의 name (Guide는 비움)
    public int count;     // CountTrap: 활성 카운트 / Monster: 고정 체력 (0이면 평소처럼 무작위)
}

// 튜토리얼 한 단계: 인사 담당이 lines를 말하고, target번 칸을 누를 때까지 기다림
[Serializable]
public class TutorialStep
{
    public int target = -1;            // 눌러야 할 칸 (-1 = 설명만, 탭해서 넘김)
    [TextArea] public string lines;    // | = 다음 말풍선, / = 줄 바꿈

    public string[] Lines => string.IsNullOrEmpty(lines) ? new string[0] : lines.Replace('/', '\n').Split('|');
}

// ───────── 사운드 ─────────

// 효과음 종류 (Assets/Sounds/SFX의 파일 이름과 연결: card-move-1 → CardMove)
public enum Sfx
{
    Arrow, CardMove, Click, Coin, Corruption, Explosion,
    GemCollect, Heal, Hit, Potion, ShieldBlock, TimerTick,
    Pop, Transform, Equip, EquipBreak,
    CoinDrop, GemDrop, ChestShake, StampHit, Tukttak,
    EnhanceSuccess, BubbleClick,
    UiDim, UiFade, UiPanel, GameOverStep, GameOverSound, PromotionSound,
    Typing, TypingEnd, ElevatorMove, ElevatorMoveImpact, ElevatorArriveImpact, ElevatorArriveDing,
    PopBoss, Paper, Pencil, PencilDrawing, TrapActive, TrapInactive, EndingUnlock
}