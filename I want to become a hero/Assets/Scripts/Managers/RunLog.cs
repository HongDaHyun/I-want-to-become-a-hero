using System;
using System.IO;
using System.Text;
using UnityEngine;

// 난이도 조절용 기록: 판이 끝날 때 runs.csv, 진급 시험마다 exams.csv에 한 줄씩 추가
//   저장 위치: Application.persistentDataPath (game.json과 같은 폴더)
//   엑셀에서 한글이 깨지지 않게 UTF-8 BOM으로 저장
public static class RunLog
{
#if UNITY_WEBGL && !UNITY_EDITOR
    public static bool Enabled = false;   // 웹은 로그 파일을 볼 수 없어서 끔
#else
    public static bool Enabled = true;    // 디버그 로그
#endif

    const string RunsFile = "runs.csv";
    const string ExamsFile = "exams.csv";

    const string RunsHeader = "날짜,끝난 직급,최고 직급,근무 일수,끝난 이유,원인 카드,모은 코인,퇴직금,처치 수,경험치,필요 경험치,시험 횟수,합격 횟수,보유 퍽,보유 엔딩";
    const string ExamsHeader = "날짜,직급,처음 가는 직급,시도,보이는 확률,실제 확률,결과";

    public static string Folder => Application.persistentDataPath;

    public static void Run(string rank, string bestRank, int days, string reason, string by,
                           int coins, int severance, int kills, int exp, int needExp,
                           int exams, int passes, int perks, int endings)
    {
        Append(RunsFile, RunsHeader,
               Now(), rank, bestRank, days, reason, by,
               coins, severance, kills, exp, needExp, exams, passes, perks, endings);
    }

    public static void Exam(string rank, bool firstTime, int attempt, float shown, float actual, bool pass)
    {
        Append(ExamsFile, ExamsHeader,
               Now(), rank, firstTime ? "O" : "X", attempt,
               Mathf.RoundToInt(shown * 100f), Mathf.RoundToInt(actual * 100f), pass ? "합격" : "불합격");
    }

    static string Now() => DateTime.Now.ToString("yyyy-MM-dd HH:mm");

    static void Append(string file, string header, params object[] values)
    {
        if (!Enabled) return;
        try
        {
            string path = Path.Combine(Folder, file);
            bool isNew = !File.Exists(path);

            StringBuilder sb = new StringBuilder();
            if (isNew) sb.AppendLine(header);
            for (int i = 0; i < values.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Escape(values[i]));
            }
            sb.AppendLine();

            File.AppendAllText(path, sb.ToString(), new UTF8Encoding(isNew));   // 새 파일일 때만 BOM
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[RunLog] 기록 실패: {e.Message}");
        }
    }

    // 쉼표·따옴표·줄바꿈이 있으면 "..."로 감쌈
    static string Escape(object v)
    {
        string s = v?.ToString() ?? "";
        if (s.IndexOfAny(new[] { ',', '"', '\n' }) < 0) return s;
        return "\"" + s.Replace("\"", "\"\"") + "\"";
    }
}