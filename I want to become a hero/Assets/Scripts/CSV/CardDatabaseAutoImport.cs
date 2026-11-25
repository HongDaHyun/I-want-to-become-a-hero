#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;

// .csv 파일이 저장/임포트되면 모든 CardDatabase 에셋을 자동으로 다시 불러온다.
// 그래서 CSV를 수정하고 저장만 하면 인스펙터 버튼을 누를 필요가 없다.
// (이 파일은 Editor 폴더에 없어도 되도록 #if UNITY_EDITOR 로 감쌌다)
public class CardDatabaseAutoImport : AssetPostprocessor
{
    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        if (!imported.Any(p => p.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))) return;

        // 임포트가 끝난 뒤 실행해야 안전하다.
        EditorApplication.delayCall += () =>
        {
            foreach (string guid in AssetDatabase.FindAssets("t:CardDatabase"))
            {
                var db = AssetDatabase.LoadAssetAtPath<CardDatabase>(AssetDatabase.GUIDToAssetPath(guid));
                if (db != null) db.ImportAll();
            }
            AssetDatabase.SaveAssets();
        };
    }
}
#endif
