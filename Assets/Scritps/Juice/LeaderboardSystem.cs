using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class RunRecord
{
    public int score;
    public int distanceMeters;
    public int maxCombo;
    public int bestDrift;
    public int durationSeconds;
    public int carIndex;
    public string carName;
    public string date;
    public bool continued;
}

public class LeaderboardSummary
{
    public int bestScore;
    public int bestDistance;
    public int bestCombo;
    public int totalRuns;
}

public class LeaderboardSubmitResult
{
    public int rank;
    public bool isNewBest;
    public bool isTop10;
    public int entryIndex = -1;
}

[Serializable]
internal class LeaderboardTable
{
    public int version = 1;
    public int totalRuns;
    public List<RunRecord> runs = new List<RunRecord>();
}

/// <summary>
/// Local top-10 leaderboard stored as JSON in PlayerPrefs. Corrupt data is
/// treated as an empty board instead of throwing during boot.
/// </summary>
public static class LeaderboardSystem
{
    public const int MaxEntries = 10;
    private const string PlayerPrefsKey = "RonRun.Leaderboard.v1";

    private static readonly Comparison<RunRecord> Comparer = (a, b) =>
    {
        if (a == null && b == null) return 0;
        if (a == null) return 1;
        if (b == null) return -1;
        int byScore = b.score.CompareTo(a.score);
        if (byScore != 0) return byScore;
        int byDistance = b.distanceMeters.CompareTo(a.distanceMeters);
        if (byDistance != 0) return byDistance;
        return a.durationSeconds.CompareTo(b.durationSeconds);
    };

    private static LeaderboardTable LoadTable()
    {
        LeaderboardTable table = null;
        try
        {
            string json = PlayerPrefs.GetString(PlayerPrefsKey, string.Empty);
            if (!string.IsNullOrEmpty(json)) table = JsonUtility.FromJson<LeaderboardTable>(json);
        }
        catch (Exception)
        {
            table = null;
        }

        if (table == null) table = new LeaderboardTable();
        if (table.runs == null) table.runs = new List<RunRecord>();
        table.runs.RemoveAll(r => r == null);
        table.runs.Sort(Comparer);
        if (table.runs.Count > MaxEntries) table.runs.RemoveRange(MaxEntries, table.runs.Count - MaxEntries);
        if (table.totalRuns < table.runs.Count) table.totalRuns = table.runs.Count;
        return table;
    }

    private static void SaveTable(LeaderboardTable table)
    {
        try
        {
            PlayerPrefs.SetString(PlayerPrefsKey, JsonUtility.ToJson(table));
            PlayerPrefs.Save();
        }
        catch (Exception)
        {
            // Losing a local leaderboard write is preferable to breaking the results screen.
        }
    }

    public static List<RunRecord> GetTop()
    {
        return new List<RunRecord>(LoadTable().runs);
    }

    public static LeaderboardSummary GetSummary()
    {
        LeaderboardTable table = LoadTable();
        LeaderboardSummary summary = new LeaderboardSummary { totalRuns = table.totalRuns };
        for (int i = 0; i < table.runs.Count; i++)
        {
            RunRecord r = table.runs[i];
            if (r.score > summary.bestScore) summary.bestScore = r.score;
            if (r.distanceMeters > summary.bestDistance) summary.bestDistance = r.distanceMeters;
            if (r.maxCombo > summary.bestCombo) summary.bestCombo = r.maxCombo;
        }
        return summary;
    }

    public static int GetBestScore()
    {
        LeaderboardTable table = LoadTable();
        return table.runs.Count > 0 ? table.runs[0].score : 0;
    }

    public static LeaderboardSubmitResult Submit(RunRecord record)
    {
        LeaderboardSubmitResult result = new LeaderboardSubmitResult();
        if (record == null) return result;
        if (string.IsNullOrEmpty(record.carName)) record.carName = CarCatalog.Name(record.carIndex);
        if (string.IsNullOrEmpty(record.date)) record.date = DateTime.Now.ToString("MMM dd");

        LeaderboardTable table = LoadTable();
        int previousBest = table.runs.Count > 0 ? table.runs[0].score : 0;

        table.totalRuns++;
        table.runs.Add(record);
        table.runs.Sort(Comparer);
        int index = table.runs.IndexOf(record);
        int rank = index >= 0 ? index + 1 : MaxEntries + 1;
        bool top10 = index >= 0 && index < MaxEntries;

        if (table.runs.Count > MaxEntries)
        {
            table.runs.RemoveRange(MaxEntries, table.runs.Count - MaxEntries);
        }

        SaveTable(table);

        result.rank = rank;
        result.isTop10 = top10;
        result.entryIndex = top10 ? index : -1;
        result.isNewBest = record.score > previousBest && record.score > 0;
        return result;
    }
}
