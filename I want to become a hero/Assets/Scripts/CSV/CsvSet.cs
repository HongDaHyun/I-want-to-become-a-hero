using System;
using System.Collections.Generic;
using UnityEngine;

// CardDatabase가 "불러올 수 있는 표"를 한꺼번에 다루기 위한 인터페이스
public interface ICsvSet
{
    void Import();
}

// CSV 파일 하나 + 그 내용을 파싱한 목록 + 랜덤 뽑기.
// 타입이 늘어나도 이 클래스는 수정할 필요가 없다.
[Serializable]
public class CsvSet<T> : ICsvSet where T : new()
{
    public TextAsset csv;
    public List<T> rows = new List<T>();

    public int Count => rows.Count;

    public void Import()
    {
        if (csv == null)
        {
            Debug.LogWarning($"[CsvSet<{typeof(T).Name}>] csv가 연결되지 않아 건너뜁니다.");
            return;
        }
        rows = CsvTable.Parse<T>(csv.text);
    }

    // 목록에서 하나를 무작위로 고른다. 비어 있으면 false.
    public bool TryPickRandom(out T data)
    {
        if (rows.Count == 0)
        {
            data = default;
            return false;
        }
        data = rows[UnityEngine.Random.Range(0, rows.Count)];
        return true;
    }

    // 조건(filter)을 만족하는 항목 중에서 무작위로 하나를 고른다. 하나도 없으면 false.
    public bool TryPickRandom(Predicate<T> filter, out T data)
    {
        data = default;
        int matched = 0;

        for (int i = 0; i < rows.Count; i++)
        {
            if (!filter(rows[i])) continue;

            matched++;
            if (UnityEngine.Random.Range(0, matched) == 0)   // 1/matched 확률로 후보를 교체
                data = rows[i];
        }

        return matched > 0;
    }

    // 조건(filter)을 만족하는 항목 중 keySelector 값이 가장 큰 것을 반환한다. 하나도 없으면 false.
    // 값이 같으면 목록에서 먼저 나오는 것이 선택된다.
    public bool TryFindMax(Predicate<T> filter, Func<T, int> keySelector, out T data)
    {
        data = default;
        bool found = false;
        int bestKey = int.MinValue;

        for (int i = 0; i < rows.Count; i++)
        {
            if (!filter(rows[i])) continue;

            int key = keySelector(rows[i]);
            if (!found || key > bestKey)
            {
                found = true;
                bestKey = key;
                data = rows[i];
            }
        }

        return found;
    }
}
