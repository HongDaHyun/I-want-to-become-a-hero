using System;
using System.Collections.Generic;
using UnityEngine;

// 퍽 CSV 한 장 = 분기 하나 (분기는 CSV에 적지 않고 여기서 정한다)
[Serializable]
public class PerkSheet
{
    public PerkBranch branch;
    public TextAsset csv;
}

// 분기별 퍽 CSV 여러 장을 읽어 하나의 목록(rows)으로 합친다
//   CardDatabase의 "CSV 모두 불러오기"(CSV 저장 시 자동)가 Import를 부른다
//   stat 칸이 비어 있으면 = Basic (분기 기본 효과)
[Serializable]
public class PerkSet : ICsvSet
{
    public List<PerkSheet> sheets = new List<PerkSheet>();
    public List<PerkData> rows = new List<PerkData>();

    public int Count => rows.Count;

    public void Import()
    {
        rows = new List<PerkData>();

        foreach (PerkSheet sheet in sheets)
        {
            if (sheet == null || sheet.csv == null)
            {
                Debug.LogWarning("[PerkSet] csv가 연결되지 않은 분기가 있어 건너뜁니다.");
                continue;
            }

            foreach (PerkData p in CsvTable.Parse<PerkData>(sheet.csv.text))
            {
                PerkData row = p;
                row.branch = sheet.branch;   // 분기 = 파일

                if (row.stat == PerkStat.Basic && string.IsNullOrEmpty(row.key)
                    && (sheet.branch == PerkBranch.License || sheet.branch == PerkBranch.Network))
                    Debug.LogWarning($"[PerkSet] {row.id}: 해금할 대상(key)이 비어 있습니다.");

                rows.Add(row);
            }
        }
    }
}
