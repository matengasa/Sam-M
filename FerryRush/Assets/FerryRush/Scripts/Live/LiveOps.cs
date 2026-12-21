using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.CloudSave;
using Unity.Services.Core;
using Unity.Services.Leaderboards;
using Unity.Services.RemoteConfig;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FerryRush
{
    // The live floor on Unity Gaming Services. Boot never waits on it:
    //  - identity: anonymous sign-in at startup (device-local account),
    //  - Cloud Save: one "progress" slot, read at boot, written on each run end and on quit,
    //  - Leaderboards: the run's score submitted on a win; rank shown on the end screen,
    //  - Remote Config: the liveops_enabled kill switch, re-fetched on scene load and on a timer.
    public static class LiveOps
    {
        public const string LeaderboardId = "ferry_rush_score";
        public const string ProgressKey = "progress";
        public const string FlagKey = "liveops_enabled";
        public const float RefetchSeconds = 120f;

        public static bool Initialized => UnityServices.State == ServicesInitializationState.Initialized;
        public static bool SignedIn => Initialized && AuthenticationService.Instance.IsSignedIn;
        public static string PlayerId => SignedIn ? AuthenticationService.Instance.PlayerId : "";
        public static bool LiveOpsEnabled { get; private set; } = true; // flag default: on
        public static bool ConfigFetched { get; private set; }
        public static float LastFetchTime { get; private set; } = -1f;
        public static int FetchCount { get; private set; }
        public static string LastError { get; private set; } = "";
        public static string RankText { get; private set; } = "Rank: unavailable";
        public static Task Ready { get; private set; } = Task.CompletedTask;

        public static event Action<string> RankChanged;

        struct UserAttributes { }
        struct AppAttributes { }

        // After scene load, so every services package has registered its initializer first.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            LiveOpsEnabled = true;
            ConfigFetched = false;
            FetchCount = 0;
            RankText = "Rank: unavailable";
            var host = new GameObject("LiveOps");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.hideFlags = HideFlags.HideInHierarchy;
            host.AddComponent<LiveOpsRunner>();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Ready = InitAsync();
        }

        static async Task InitAsync()
        {
            try
            {
                await UnityServices.InitializeAsync();
                if (!AuthenticationService.Instance.IsSignedIn)
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }
            catch (Exception e)
            {
                Fail("sign-in", e);
                return;
            }
            await FetchConfigAsync();
            await LoadProgressAsync();
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m)
        {
            if (SignedIn) _ = FetchConfigAsync();
        }

        // The re-fetch path: scene load and the runner's timer both come here.
        public static async Task FetchConfigAsync()
        {
            if (!SignedIn) return;
            try
            {
                var cfg = await RemoteConfigService.Instance.FetchConfigsAsync(new UserAttributes(), new AppAttributes());
                LiveOpsEnabled = cfg.GetBool(FlagKey, true);
                ConfigFetched = true;
            }
            catch (Exception e)
            {
                Fail("remote config", e);
            }
            LastFetchTime = Time.realtimeSinceStartup;
            FetchCount++;
        }

        public static async Task LoadProgressAsync()
        {
            if (!SignedIn || !LiveOpsEnabled) return;
            try
            {
                var data = await CloudSaveService.Instance.Data.Player.LoadAsync(new HashSet<string> { ProgressKey });
                if (data.TryGetValue(ProgressKey, out var item))
                    Progress.MergeFromCloud(item.Value.GetAs<string>());
            }
            catch (Exception e)
            {
                Fail("cloud load", e);
            }
        }

        public static async Task SaveProgressAsync()
        {
            if (!SignedIn || !LiveOpsEnabled) return;
            try
            {
                await CloudSaveService.Instance.Data.Player.SaveAsync(new Dictionary<string, object> { { ProgressKey, Progress.ToJson() } });
            }
            catch (Exception e)
            {
                Fail("cloud save", e);
            }
        }

        public static async Task SubmitScoreAsync(int score, int level)
        {
            if (!SignedIn || !LiveOpsEnabled)
            {
                SetRank("Rank: unavailable");
                return;
            }
            try
            {
                SetRank("Rank: ...");
                await LeaderboardsService.Instance.AddPlayerScoreAsync(LeaderboardId, score);
                Telemetry.PostScore(score, level, LeaderboardId);
                var me = await LeaderboardsService.Instance.GetPlayerScoreAsync(LeaderboardId);
                SetRank($"Rank #{me.Rank + 1}  ·  {me.PlayerName}");
            }
            catch (Exception e)
            {
                // Until the leaderboard is deployed this degrades quietly.
                LastError = "leaderboard: " + e.Message;
                SetRank("Rank: unavailable");
            }
        }

        static void SetRank(string text)
        {
            RankText = text;
            RankChanged?.Invoke(text);
        }

        static void Fail(string what, Exception e)
        {
            LastError = what + ": " + e.Message;
            Debug.LogWarning($"[LiveOps] {what} failed: {e.Message}");
        }

        // Run-end hooks, called by the runner from GameLoop's transitions.
        internal static void OnRunEnded(bool won, int score, int level)
        {
            _ = SaveProgressAsync();
            if (won) _ = SubmitScoreAsync(score, level);
            else SetRank(RankText);
        }
    }

    // Lives across scene loads: drives the Remote Config timer and wires the run-end hooks.
    public class LiveOpsRunner : MonoBehaviour
    {
        float m_Timer;
        GameLoop m_Bound;

        void Update()
        {
            m_Timer += Time.unscaledDeltaTime;
            if (m_Timer >= LiveOps.RefetchSeconds)
            {
                m_Timer = 0f;
                _ = LiveOps.FetchConfigAsync();
            }

            var loop = GameLoop.Instance;
            if (loop && loop != m_Bound)
            {
                m_Bound = loop;
                loop.StateChanged += s =>
                {
                    if (s == RunState.Won || s == RunState.Lost)
                        LiveOps.OnRunEnded(s == RunState.Won, loop.Score, loop.Level);
                };
            }
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) _ = LiveOps.SaveProgressAsync();
        }

        void OnApplicationQuit()
        {
            _ = LiveOps.SaveProgressAsync();
        }
    }
}
