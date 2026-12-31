using System.Reflection;
using UnityEngine;
using Sirenix.OdinInspector;

// 카드 데이터 에셋. Project 창 우클릭 > Create > Cards > Card Database
//
// 새 카드 타입을 추가하는 방법 (총 3단계)
//   1) CardData.cs 에 struct 추가         예) public struct EquipmentData { ... }
//   2) 아래에 CsvSet 필드 한 줄 추가       예) public CsvSet<EquipmentData> equipments = new CsvSet<EquipmentData>();
//   3) 인스펙터에서 CSV 파일 연결
// 불러오기 코드는 따로 고칠 필요 없다. (CsvSet 필드를 자동으로 찾아서 전부 불러온다)
[CreateAssetMenu(menuName = "Cards/Card Database")]
public class CardDatabase : ScriptableObject
{
    [Title("스프라이트를 찾을 폴더 (CSV의 sprite 열에 적은 이름으로 검색)")]
    [SerializeField] string spriteFolder = "Assets/Sprites";   // 예: Assets/Sprites/Cards  (좁을수록 빠르고 이름 충돌이 적음)

    [Title("오디오를 찾을 폴더 (CSV의 bgm 열에 적은 이름으로 검색)")]
    [SerializeField] string audioFolder = "Assets/Sounds";

    [Title("게임씬 DB")]
    public CsvSet<PlayerData> players = new CsvSet<PlayerData>();
    public CsvSet<MonsterData> monsters = new CsvSet<MonsterData>();
    public CsvSet<BossData> bosses = new CsvSet<BossData>();
    public CsvSet<CountTrapData> countTraps = new CsvSet<CountTrapData>();
    public CsvSet<RotateTrapData> rotateTraps = new CsvSet<RotateTrapData>();
    public CsvSet<TimerTrapData> timerTraps = new CsvSet<TimerTrapData>();
    public CsvSet<PotionData> potions = new CsvSet<PotionData>();
    public CsvSet<RepairData> repairs = new CsvSet<RepairData>();
    public CsvSet<EnhanceData> enhances = new CsvSet<EnhanceData>();
    public CsvSet<EndingData> endings = new CsvSet<EndingData>();
    public CsvSet<DungeonData> dungeons = new CsvSet<DungeonData>();
    public CsvSet<EquipmentData> equipments = new CsvSet<EquipmentData>();
    public CsvSet<NpcData> npcs = new CsvSet<NpcData>();
    public CsvSet<CardInfoData> cardInfos = new CsvSet<CardInfoData>();

    [Title("구직 DB")]
    public CsvSet<CompanyData> companies = new CsvSet<CompanyData>();
    public CsvSet<WelfareData> welfares = new CsvSet<WelfareData>();
    public CsvSet<RequireData> requirements = new CsvSet<RequireData>();
    public CsvSet<HeadlineData> headlines = new CsvSet<HeadlineData>();
    public CsvSet<ArticleData> articles = new CsvSet<ArticleData>();

    [Title("전역 DB")]
    public PerkSet perks = new PerkSet();   // 분기별 CSV 여러 장


    // ───────── 직급 (Rank 순서 = Player.txt 줄 순서) ─────────

    // 직급 → Player.txt 데이터 (범위를 벗어나면 가장 가까운 줄)
    public PlayerData PlayerOf(Rank r) => players.rows[Mathf.Clamp((int)r, 0, players.Count - 1)];

    // 다음 직급이 Player.txt에 있는지 (마지막 직급이면 더 승진할 수 없음)
    public bool HasNextRank(Rank r) => (int)r + 1 < players.Count;

    // 직급 → Dungeons.csv 데이터 (그 직급 줄이 없으면 가장 가까운 아래 직급, 그것도 없으면 첫 줄)
    public DungeonData DungeonOf(Rank r)
    {
        DungeonData best = dungeons.Count > 0 ? dungeons.rows[0] : default;
        foreach (DungeonData d in dungeons.rows)
            if (d.rank <= r && d.rank >= best.rank) best = d;
        return best;
    }

    // id(풀 이름)로 보스 데이터 찾기
    public bool TryGetBoss(string id, out BossData data)
    {
        foreach (BossData b in bosses.rows)
            if (b.id == id) { data = b; return true; }
        data = default;
        return false;
    }

    // 카드 설명 찾기: 카드 이름(InfoKey)이 같은 줄을 먼저, 없으면 카드 클래스 이름 줄
    public bool TryGetInfo(Card card, out CardInfoData data)
    {
        foreach (CardInfoData i in cardInfos.rows)
            if (i.key == card.InfoKey) { data = i; return true; }

        string group = card.GetType().Name;   // 예: Card_Weapon
        foreach (CardInfoData i in cardInfos.rows)
            if (i.key == group) { data = i; return true; }

        data = default;
        return false;
    }

    // CSV 파일을 저장하면 에디터가 자동으로 호출한다(CardDatabaseAutoImport). 수동으로 눌러도 된다.
    [Button("CSV 모두 불러오기")]
    public void ImportAll()
    {
        CsvTable.PrepareImport(spriteFolder, audioFolder);   // 스프라이트·오디오 검색 폴더 지정 + 캐시 초기화

        int count = 0;
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        foreach (FieldInfo field in GetType().GetFields(flags))
        {
            if (field.GetValue(this) is ICsvSet set)
            {
                set.Import();
                count++;
            }
        }

#if UNITY_EDITOR
        LinkBossBgm();
        UnityEditor.EditorUtility.SetDirty(this);   // 불러온 결과(스프라이트 연결 포함)를 에셋에 저장
#endif
        Debug.Log($"[CardDatabase] {name}: CSV {count}개를 불러왔습니다.");
    }

#if UNITY_EDITOR
    // 던전 곡 이름 + "-Boss" 파일이 있으면 그 던전의 보스전 곡으로 자동 연결
    void LinkBossBgm()
    {
        for (int i = 0; i < dungeons.rows.Count; i++)
        {
            DungeonData d = dungeons.rows[i];
            d.bossBgm = d.bgm != null ? CsvTable.FindClip(d.bgm.name + "-Boss") : null;
            d.bgTop = CsvTable.FindSprite($"floor_{d.floor}_top");
            d.bgMidL = CsvTable.FindSprite($"floor_{d.floor}_midl");
            d.bgMidR = CsvTable.FindSprite($"floor_{d.floor}_midr");
            d.bgBottom = CsvTable.FindSprite($"floor_{d.floor}_bottom");

            dungeons.rows[i] = d;
        }
    }
#endif
}
