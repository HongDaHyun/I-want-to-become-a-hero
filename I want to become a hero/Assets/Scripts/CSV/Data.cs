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
    public int dmg;
    public int minLv;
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

[Serializable]
public struct TrapData
{
    public string name;
    public int dmg;
    public Sprite sprite;
}

[Serializable]
public struct ItemData
{
    public string name;
    public int value;   // 예: 회복량
    public Sprite sprite;
}

[Serializable]
public struct EquipmentData
{
    public string id;
    public string name;
    public EquipmentType type;
    public int dmg;
    public int durability;
    public int price;
    public Sprite sprite;
}

public enum EquipmentType { Weapon, Shield }

// 새 타입 예시 (필요할 때 추가)
// [Serializable]
// public struct EquipmentData
// {
//     public string name;
//     public int bonus;
//     public Sprite sprite;
// }
