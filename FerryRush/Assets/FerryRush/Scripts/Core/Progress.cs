using System;
using UnityEngine;

namespace FerryRush
{
    // The player's progression: the level they are on and their best score. Cached locally in
    // PlayerPrefs and synced to the Cloud Save "progress" slot by LiveOps.
    [Serializable]
    public class ProgressData
    {
        public int level = 1;
        public int best;
        public int wins;
    }

    public static class Progress
    {
        const string Key = "ferryrush.progress";
        static ProgressData s_Data;

        public static ProgressData Data
        {
            get
            {
                if (s_Data == null) Load();
                return s_Data;
            }
        }

        public static int Level => Data.level;
        public static event Action Changed;

        static void Load()
        {
            var json = PlayerPrefs.GetString(Key, "");
            s_Data = string.IsNullOrEmpty(json) ? new ProgressData() : JsonUtility.FromJson<ProgressData>(json);
            if (s_Data.level < 1) s_Data.level = 1;
        }

        public static string ToJson() => JsonUtility.ToJson(Data);

        public static void SaveLocal()
        {
            PlayerPrefs.SetString(Key, ToJson());
            PlayerPrefs.Save();
        }

        public static void RecordWin(int score)
        {
            Data.wins++;
            Data.level++;
            Data.best = Mathf.Max(Data.best, score);
            SaveLocal();
            Changed?.Invoke();
        }

        public static void RecordLoss(int score)
        {
            Data.best = Mathf.Max(Data.best, score);
            SaveLocal();
            Changed?.Invoke();
        }

        // Cloud copy wins when it is further along (the device may have been reset).
        public static void MergeFromCloud(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            var cloud = JsonUtility.FromJson<ProgressData>(json);
            if (cloud == null) return;
            bool changed = false;
            if (cloud.level > Data.level) { Data.level = cloud.level; changed = true; }
            if (cloud.best > Data.best) { Data.best = cloud.best; changed = true; }
            if (cloud.wins > Data.wins) { Data.wins = cloud.wins; changed = true; }
            if (changed) { SaveLocal(); Changed?.Invoke(); }
        }
    }
}
