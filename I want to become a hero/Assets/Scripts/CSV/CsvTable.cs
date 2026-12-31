using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using Unity.VisualScripting.FullSerializer;
using UnityEngine;

// 헤더(첫 줄)의 열 이름과 T의 public 필드 이름을 맞춰서 자동으로 채워주는 범용 CSV 파서.
// - 열 순서는 상관없음 / CSV에 없는 열은 기본값 / struct에 없는 열은 무시
// - 따옴표("...")로 감싼 칸 안의 쉼표와 줄바꿈, \r\n, UTF-8 BOM 처리
// - 지원 타입: string, int, float, bool, enum (enum은 대소문자 무시)
public static class CsvTable
{
    public static List<T> Parse<T>(string text) where T : new()
    {
        var result = new List<T>();
        List<List<string>> rows = ReadRows(text);

        if (rows.Count < 2)
        {
            Debug.LogWarning($"[CsvTable] {typeof(T).Name}: 헤더 아래에 데이터 행이 없습니다.");
            return result;
        }

        FieldInfo[] fields = Array.FindAll(typeof(T).GetFields(BindingFlags.Public | BindingFlags.Instance),
                                           f => !f.IsDefined(typeof(CsvIgnoreAttribute), false));   // [CsvIgnore]는 CSV에서 안 읽음
        List<string> header = rows[0];

        // 필드별로 CSV의 몇 번째 열인지 찾아둔다.
        int[] col = new int[fields.Length];
        for (int f = 0; f < fields.Length; f++)
        {
            col[f] = header.FindIndex(h => string.Equals(h, fields[f].Name, StringComparison.OrdinalIgnoreCase));
            if (col[f] < 0)
                Debug.LogWarning($"[CsvTable] {typeof(T).Name}.{fields[f].Name}: CSV 헤더에 같은 이름의 열이 없습니다.");
        }

        for (int r = 1; r < rows.Count; r++)
        {
            List<string> row = rows[r];
            object boxed = new T();   // struct도 필드를 채울 수 있게 박싱해서 사용

            for (int f = 0; f < fields.Length; f++)
            {
                if (col[f] < 0) continue;

                string cell = col[f] < row.Count ? row[col[f]] : "";
                if (TryConvert(cell, fields[f].FieldType, out object value))
                    fields[f].SetValue(boxed, value);
                else
                    Debug.LogError($"[CsvTable] {typeof(T).Name}: {r + 1}번째 줄 '{header[col[f]]}' 열의 값 '{cell}'을(를) {fields[f].FieldType.Name}으로 변환할 수 없습니다.");
            }

            result.Add((T)boxed);
        }

        return result;
    }

    static bool TryConvert(string s, Type t, out object value)
    {
        value = null;
        try
        {
            if (t == typeof(Sprite)) return TryFindSprite(s, out value);   // 이름으로 스프라이트 찾기 (에디터 전용)
            if (t == typeof(AudioClip)) return TryFindClip(s, out value);   // 이름으로 오디오 클립 찾기 (에디터 전용)
            if (t == typeof(string)) { value = s; return true; }
            if (t == typeof(int)) { value = int.Parse(s, CultureInfo.InvariantCulture); return true; }
            if (t == typeof(float)) { value = float.Parse(s, CultureInfo.InvariantCulture); return true; }
            if (t == typeof(bool)) { value = bool.Parse(s); return true; }
            if (t.IsEnum)
            {
                if (string.IsNullOrWhiteSpace(s)) { value = Activator.CreateInstance(t); return true; }   // 빈칸 = 첫 번째 값 (None, Basic 등)
                object parsed = Enum.Parse(t, s, true);
                if (!Enum.IsDefined(t, parsed)) return false;   // "99" 같은 정의되지 않은 값 방지
                value = parsed;
                return true;
            }
        }
        catch (Exception)
        {
            return false;
        }

        return false;   // 지원하지 않는 타입
    }

    // ───────── Sprite 자동 연결 ─────────
    // CSV의 칸에 스프라이트 "이름"을 적으면, 불러올 때 에디터가 이름이 같은 스프라이트를 찾아 필드에 넣는다.
    // 불러오기는 에디터에서만 실행되고 결과는 에셋에 저장되므로 빌드/실행 중에는 이 코드가 필요 없다.
    // 빈 칸이면 null(스프라이트 없음)로 두고, 이름을 못 찾으면 에러 로그를 남긴다.

    public static void PrepareImport(string spriteFolder, string audioFolder = "Assets/Sounds")
    {
#if UNITY_EDITOR
        SpriteFolder = string.IsNullOrWhiteSpace(spriteFolder) ? "Assets" : spriteFolder;
        spriteCache = null;
        AudioFolder = string.IsNullOrWhiteSpace(audioFolder) ? "Assets" : audioFolder;
        clipCache = null;
#endif
    }

#if UNITY_EDITOR
    static string SpriteFolder = "Assets";
    static Dictionary<string, Sprite> spriteCache;

    static bool TryFindSprite(string spriteName, out object value)
    {
        value = null;
        if (string.IsNullOrEmpty(spriteName)) return true;   // 빈 칸 = 스프라이트 없음

        if (spriteCache == null) BuildSpriteCache();

        if (spriteCache.TryGetValue(spriteName, out Sprite sprite))
        {
            value = sprite;
            return true;
        }
        return false;
    }

    // 폴더 안의 모든 스프라이트(잘라 놓은 시트의 조각 포함)를 이름으로 모아 둔다.
    static void BuildSpriteCache()
    {
        spriteCache = new Dictionary<string, Sprite>();

        if (!UnityEditor.AssetDatabase.IsValidFolder(SpriteFolder))
        {
            Debug.LogError($"[CsvTable] 스프라이트 폴더 '{SpriteFolder}'를 찾을 수 없습니다.");
            return;
        }

        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:Sprite", new[] { SpriteFolder }))
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            foreach (UnityEngine.Object obj in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (obj is Sprite sp)
                {
                    if (spriteCache.ContainsKey(sp.name))
                        Debug.LogWarning($"[CsvTable] 스프라이트 이름 '{sp.name}'이(가) 중복됩니다. 먼저 찾은 것을 사용합니다. ({path})");
                    else
                        spriteCache[sp.name] = sp;
                }
            }
        }
    }
    // ───────── AudioClip 자동 연결 (Sprite와 같은 방식) ─────────
    // CSV의 칸에 오디오 파일 "이름"(확장자 없이)을 적으면, 불러올 때 에디터가 같은 이름의 클립을 찾아 넣는다.
    static string AudioFolder = "Assets/Sounds";
    static Dictionary<string, AudioClip> clipCache;

    static bool TryFindClip(string clipName, out object value)
    {
        value = null;
        if (string.IsNullOrEmpty(clipName)) return true;   // 빈 칸 = 소리 없음

        if (clipCache == null) BuildClipCache();

        if (clipCache.TryGetValue(clipName, out AudioClip clip))
        {
            value = clip;
            return true;
        }
        return false;
    }

    static void BuildClipCache()
    {
        clipCache = new Dictionary<string, AudioClip>();

        if (!UnityEditor.AssetDatabase.IsValidFolder(AudioFolder))
        {
            Debug.LogError($"[CsvTable] 오디오 폴더 '{AudioFolder}'를 찾을 수 없습니다.");
            return;
        }

        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:AudioClip", new[] { AudioFolder }))
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            AudioClip clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) continue;

            if (clipCache.ContainsKey(clip.name))
                Debug.LogWarning($"[CsvTable] 오디오 이름 '{clip.name}'이(가) 중복됩니다. 먼저 찾은 것을 사용합니다. ({path})");
            else
                clipCache[clip.name] = clip;
        }
    }

    // 이름으로 스프라이트 찾기 (없으면 null)
    public static Sprite FindSprite(string spriteName)
    {
        TryFindSprite(spriteName, out object value);
        return value as Sprite;
    }

    // 이름으로 오디오 클립 찾기 (없으면 null)
    public static AudioClip FindClip(string clipName)
    {
        if (string.IsNullOrEmpty(clipName)) return null;
        if (clipCache == null) BuildClipCache();
        clipCache.TryGetValue(clipName, out AudioClip clip);
        return clip;
    }
#else
    static bool TryFindSprite(string spriteName, out object value)
    {
        value = null;
        return false;   // 빌드에서는 스프라이트를 이름으로 찾지 않는다 (에디터에서 미리 연결해 둠)
    }
    
    static bool TryFindClip(string clipName, out object value)
    {
        value = null;
        return false;   // 빌드에서는 이름으로 찾지 않는다 (에디터에서 미리 연결해 둠)
    }
#endif

    // 문자 단위로 읽으며 행/열로 나눈다. 따옴표 안의 쉼표와 줄바꿈은 구분자로 취급하지 않는다.
    static List<List<string>> ReadRows(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        bool inQuotes = false;

        void EndCell()
        {
            row.Add(cell.ToString().Trim());
            cell.Clear();
        }

        void EndRow()
        {
            EndCell();
            // 빈 줄(엑셀이 붙이는 ",,,," 포함)은 건너뛴다.
            if (row.Exists(c => c.Length > 0)) rows.Add(row);
            row = new List<string>();
        }

        int start = (text.Length > 0 && text[0] == '﻿') ? 1 : 0;   // UTF-8 BOM 제거

        for (int i = start; i < text.Length; i++)
        {
            char c = text[i];

            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }   // "" → "
                    else inQuotes = false;
                }
                else cell.Append(c);
            }
            else
            {
                switch (c)
                {
                    case '"': inQuotes = true; break;
                    case ',': EndCell(); break;
                    case '\r': break;
                    case '\n': EndRow(); break;
                    default: cell.Append(c); break;
                }
            }
        }

        if (cell.Length > 0 || row.Count > 0) EndRow();   // 마지막 줄에 줄바꿈이 없는 경우
        return rows;
    }
}
// 이 필드는 CSV에서 읽지 않는다 (코드에서 채우는 값)
[AttributeUsage(AttributeTargets.Field)]
public class CsvIgnoreAttribute : Attribute { }