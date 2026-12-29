using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Sirenix.OdinInspector;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// 효과음 목록: 종류(Sfx) → 소리 파일들 + 볼륨 등 설정
// Assets/Resources/SfxLibrary.asset 로 저장되고 AudioManager가 자동으로 불러온다
public class SfxLibrary : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public Sfx id;
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 1f;
        [Range(0f, 0.3f)] public float pitchRandom = 0.05f;   // 피치를 이 정도 무작위로 흔듦 (같은 소리가 반복돼도 덜 지루함)
        [Min(0f)] public float cooldown = 0.04f;               // 같은 소리가 이 시간 안에 또 나오면 건너뜀
        [Min(1)] public int maxVoices = 3;                     // 같은 소리 동시에 최대 몇 개
        [Tooltip("-1: 무작위 / 0부터: 그 번호 소리만 (소리 비교용)")]
        public int fixedClip = -1;
    }

    public List<Entry> entries = new List<Entry>();
    [SerializeField] string folder = "Assets/Sounds/SFX";

    Dictionary<Sfx, Entry> map;

    public Entry Get(Sfx id)
    {
        if (map == null)
        {
            map = new Dictionary<Sfx, Entry>();
            foreach (Entry e in entries) map[e.id] = e;
        }
        map.TryGetValue(id, out Entry found);
        return found;
    }

#if UNITY_EDITOR
    [Button("폴더에서 불러오기", ButtonSizes.Large)]
    public void Import() => Import(true);

    public void Import(bool verbose)
    {
        // 기존 설정(볼륨 등)은 이름이 같으면 그대로 유지
        var old = new Dictionary<Sfx, Entry>();
        foreach (Entry e in entries) old[e.id] = e;

        var groups = new SortedDictionary<Sfx, List<AudioClip>>();
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            string key = Regex.Replace(name, @"[-_ ]?\d+$", "");   // card-move-3 → card-move
            if (!Enum.TryParse(ToPascal(key), true, out Sfx id))
            {
                Debug.LogWarning($"[SfxLibrary] '{name}'에 맞는 Sfx 종류가 없어 건너뜁니다 (Data.cs의 Sfx enum 확인)");
                continue;
            }
            if (!groups.TryGetValue(id, out List<AudioClip> list)) groups[id] = list = new List<AudioClip>();
            list.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(path));
        }

        entries.Clear();
        foreach (var kv in groups)
        {
            kv.Value.Sort((a, b) => string.CompareOrdinal(AssetDatabase.GetAssetPath(a), AssetDatabase.GetAssetPath(b)));
            Entry e;
            if (!old.TryGetValue(kv.Key, out e)) { e = new Entry { id = kv.Key }; Defaults(e); }
            e.clips = kv.Value.ToArray();
            entries.Add(e);
        }

        map = null;
        EditorUtility.SetDirty(this);
        AssetDatabase.SaveAssets();

        if (!verbose) return;   // 자동 갱신일 때는 조용히
        foreach (Sfx s in Enum.GetValues(typeof(Sfx)))
            if (!groups.ContainsKey(s)) Debug.LogWarning($"[SfxLibrary] {s}: 소리 파일이 없습니다");
        Debug.Log($"[SfxLibrary] {entries.Count}종류 불러옴");
    }

    // 새로 만들어지는 항목의 기본값 (이후에는 인스펙터에서 자유롭게 수정)
    static void Defaults(Entry e)
    {
        switch (e.id)
        {
            case Sfx.Hit: e.cooldown = 0.05f; e.maxVoices = 3; break;
            case Sfx.Click: e.cooldown = 0.05f; e.maxVoices = 2; break;
            case Sfx.Coin: e.cooldown = 0.03f; e.maxVoices = 4; break;
            case Sfx.GemCollect: e.cooldown = 0f; e.maxVoices = 4; e.pitchRandom = 0f; break;   // 음계로 올라가므로 무작위 피치 없음
            case Sfx.TimerTick: e.cooldown = 0.1f; e.maxVoices = 2; e.pitchRandom = 0.02f; break;
            case Sfx.Arrow: e.cooldown = 0.08f; e.maxVoices = 2; break;
            case Sfx.Explosion: e.cooldown = 0.1f; e.maxVoices = 2; break;
            case Sfx.Heal:
            case Sfx.Corruption:
            case Sfx.Potion:
            case Sfx.ShieldBlock: e.cooldown = 0.1f; e.maxVoices = 2; break;
            case Sfx.ElevatorMove: e.cooldown = 0f; e.maxVoices = 1; e.pitchRandom = 0f; break;
            case Sfx.ElevatorMoveImpact: e.cooldown = 0f; e.maxVoices = 3; e.pitchRandom = 0.03f; break;
            case Sfx.ElevatorArriveImpact:
            case Sfx.ElevatorArriveDing: e.cooldown = 0f; e.maxVoices = 1; e.pitchRandom = 0f; break;
            case Sfx.PromotionSound: e.cooldown = 0f; e.maxVoices = 1; e.pitchRandom = 0f; break;
            case Sfx.Typing: e.cooldown = 0f; e.maxVoices = 4; e.pitchRandom = 0.04f; break;   // 글자마다 (초당 30번쯤)
            case Sfx.TypingEnd: e.cooldown = 0.05f; e.maxVoices = 1; e.pitchRandom = 0f; break;
            case Sfx.Paper:
            case Sfx.Pencil:
            case Sfx.PencilDrawing: e.cooldown = 0.05f; e.maxVoices = 1; break;
            default: e.cooldown = 0.04f; e.maxVoices = 3; break;
        }
    }

    static string ToPascal(string s)
    {
        string r = "";
        foreach (string w in s.Split('-', '_', ' '))
            if (w.Length > 0) r += char.ToUpper(w[0]) + w.Substring(1);
        return r;
    }

    // ----- 자동 갱신 -----
    const string AssetPath = "Assets/Resources/SfxLibrary.asset";

    public static void AutoImport()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        SfxLibrary lib = AssetDatabase.LoadAssetAtPath<SfxLibrary>(AssetPath);
        if (lib != null) lib.Import(false);
    }

    // 스크립트가 다시 컴파일된 뒤 (Data.cs에 enum을 추가했을 때 등)
    [InitializeOnLoadMethod]
    static void OnScriptsReloaded() => EditorApplication.delayCall += AutoImport;

    // 메뉴로 에셋 만들기 + 불러오기 (처음 한 번)
    [MenuItem("Tools/효과음/라이브러리 만들기 + 불러오기")]
    static void CreateOrImport()
    {
        const string path = "Assets/Resources/SfxLibrary.asset";
        SfxLibrary lib = AssetDatabase.LoadAssetAtPath<SfxLibrary>(path);
        if (lib == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            lib = CreateInstance<SfxLibrary>();
            AssetDatabase.CreateAsset(lib, path);
        }
        lib.Import();
        Selection.activeObject = lib;
    }
#endif
#if UNITY_EDITOR
    // SFX 폴더에 소리 파일이 추가·삭제·이동되면 SfxLibrary를 자동으로 갱신
    public class SfxAutoImport : AssetPostprocessor
    {
        const string Folder = "Assets/Sounds/SFX/";

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (!Touches(imported) && !Touches(deleted) && !Touches(moved) && !Touches(movedFrom)) return;
            EditorApplication.delayCall += SfxLibrary.AutoImport;
        }

        static bool Touches(string[] paths)
        {
            foreach (string p in paths)
                if (p.StartsWith(Folder) && !p.EndsWith(".meta")) return true;
            return false;
        }
    }
#endif
}