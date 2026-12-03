using System;
using UnityEngine;

// 카드 타입별 원본 데이터. CSV 헤더의 열 이름 = 필드 이름 (대소문자 무시).
// 항목을 추가하려면: 여기에 필드를 쓰고 → 해당 CSV에 같은 이름의 열을 추가하면 끝.
// Sprite 필드는 CSV에 스프라이트 "이름"을 적으면 불러올 때 자동으로 연결된다. (빈 칸이면 없음)

[Serializable]
public struct PlayerData
{
    public string job;
    public int hp;
    public Sprite sprite;
    public Sprite hurtSprite;
}

[Serializable]
public struct MonsterData
{
    public string name;
    public int hp;
    public int minLv;
    public int maxLv;
    public Sprite sprite;
    public Sprite hurtSprite;
}

// ───────── 트랩 (종류별 CSV) ─────────

[Serializable]
public struct CountTrapData       // CountTraps.csv: 턴제형 (곰 덫, 가시 함정)
{
    public string name;
    public int minDmg, maxDmg;     // 공격력 범위 (둘 다 포함)
    public int minCount, maxCount; // 활성 카운트 범위
    public Sprite sprite;          // 활성 그림
    public Sprite offSprite;       // 비활성 그림
}

[Serializable]
public struct RotateTrapData      // RotateTraps.csv: 회전형 (화살 발사기)
{
    public string name;
    public int minDmg, maxDmg;
    public string dirs;            // 0도일 때 발사 방향 (예: Left;Right)
    public Sprite sprite;          // 0도일 때 그림
}

[Serializable]
public struct TimerTrapData       // TimerTraps.csv: 타이머형 (시한 폭탄, 질문 카드)
{
    public string name;
    public int minDmg, maxDmg;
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
    public int minAmount, maxAmount; // 수리량
    public Sprite sprite;
}

[Serializable]
public struct EnhanceData         // Enhances.csv
{
    public string name;
    public RepairTarget target;
    public int minLevel, maxLevel; // 무기 기준 상승폭
    public float chance;           // 레벨 1일 때 성공 확률
    public Sprite sprite;
}

[Serializable]
public struct EquipmentData
{
    public string name;
    public EquipmentType type;
    public int mainValue;
    public int subValue;
    public int price;
    public Sprite sprite;

    // 코드에서는 아래 이름으로 읽는다 (CSV는 필드만 읽으므로 열이 늘지 않는다)
    public int Dmg => mainValue;   // 무기
    public int Durability => subValue;    // 무기
    public int Def => mainValue;   // 방패

    // 장비를 구분하는 키 = 스프라이트 이름 (해금·세이브할 때 사용)
    public string ID => sprite != null ? sprite.name : name;
}

public enum EquipmentType { Weapon, Shield }

// 퍽트리(스펙업) 데이터. Perks.csv 한 줄 = 노드 하나

// 분기 (가운데 플레이어에서 뻗어 나가는 6갈래)
public enum PerkBranch
{
    Charm,      // 처세술: 승진 확률
    Finance,    // 재테크: 소득
    Health,     // 헬스: 체력
    License,    // 자격증: 장비 해금
    Overtime,   // 야근: 경험치
    Network,    // 인맥: NPC 관련
}

// 노드 크기 (모양)
public enum PerkSize
{
    Small,   // 일반 노드
    Mid,     // 특별한 노드 (톱니 테두리)
    Big,     // 분기 대표
}

// 노드가 올려 주는 능력치 종류. 새 효과가 필요하면 여기에 추가하고, 게임에서 읽는 곳 한 군데만 만들면 된다
public enum PerkStat
{
    None,
    PromotionChance,   // 승진 확률 +value (0.05 = +5%p)
    CoinMul,           // 코인 획득량 +value 배 (0.1 = +10%)
    MaxHp,             // 시작·승진 시 최대 체력 +value
    Unlock,            // key의 장비 해금 (value 안 씀)
    ExpMul,            // 경험치 획득량 +value 배
    CoffeeLuck,        // 탕비실 요정 커피 실패 확률을 value 비율만큼 성공으로
    TraderChance,      // 금꺼비 투자 성공 확률 +value
}

[Serializable]
public struct PerkData
{
    public string id;           // 고유 이름 (저장에 사용, 바꾸면 기존 저장이 끊김)
    public string name;         // 화면에 보이는 이름
    public string desc;         // 설명 (쉼표를 쓰려면 칸을 "..."로 감싸기)
    public PerkBranch branch;
    public string parents;      // 선행 노드 id. 여러 개면 ;로 구분. 비우면 가운데(플레이어)에 바로 연결
    public int cost;            // 필요한 통장 코인
    public PerkStat stat;
    public float value;
    public string key;          // Unlock일 때 해금할 장비 ID (Equipments.csv의 sprite 이름)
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
    Available,   // 살 수 있음 (선행 노드 중 하나라도 보유)
    Owned,       // 보유
}
