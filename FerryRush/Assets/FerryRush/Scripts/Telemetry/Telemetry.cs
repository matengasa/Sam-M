using System.Collections.Generic;
using System.Globalization;
using Unity.Insights.Events;
using UnityEngine;

namespace FerryRush
{
    // Owns every telemetry context (session, play, attempt, screens) and listens to the game's
    // seams: GameLoop.RunStateChanged/RunLeft, Dock.FerryDeparted, Board.TapBlocked and
    // GameUI.SettingsVisibilityChanged. Ids come from Assets/Resources/Telemetry/telemetry_registry.ugtr.
    // Gameplay code never calls Enter*/Exit* itself.
    public static class Telemetry
    {
        const string ModeId = "mode_classic";
        const string NodeEntityType = "progression.nodes";

        enum Kind { Play, Attempt, Screen }

        struct Frame
        {
            public Kind Kind;
            public string Id;
            public int Run; // the GameLoop instance a play/attempt belongs to; 0 for screens

            public bool Same(Frame o) => Kind == o.Kind && Id == o.Id && Run == o.Run;
        }

        static readonly List<Frame> s_Stack = new List<Frame>();
        static readonly Dictionary<string, string> s_Registered = new Dictionary<string, string>();
        static bool s_SessionOpen;
        static bool s_SettingsOpen;
        static float s_MusicAtOpen, s_SfxAtOpen;

        // ---- Bootstrap ---------------------------------------------------------------------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            s_Stack.Clear();
            s_Registered.Clear();
            s_SessionOpen = false;
            s_SettingsOpen = false;

            // Every collector in the first chain. Services Core is initialized by LiveOps, so no
            // second InitializeAsync here; collectors hold their deliveries until it is ready.
            Events.Configure()
                .WithSandbox(Debug.isDebugBuild || Application.isEditor)
                .Add(Collectors.Log())
                .Add(Collectors.GameTelemetry())
                .Apply();

            GameLoop.RunStateChanged -= OnRunState;
            GameLoop.RunStateChanged += OnRunState;
            GameLoop.RunLeft -= OnRunLeft;
            GameLoop.RunLeft += OnRunLeft;
            Dock.FerryDeparted -= OnFerryDeparted;
            Dock.FerryDeparted += OnFerryDeparted;
            Board.TapBlocked -= OnTapBlocked;
            Board.TapBlocked += OnTapBlocked;
            GameUI.SettingsVisibilityChanged -= OnSettingsVisibility;
            GameUI.SettingsVisibilityChanged += OnSettingsVisibility;
        }

        // Fallback opener: the engine writes its session id at the first scene load, so the
        // session frame opens here at the earliest, and only once.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void OpenSessionFallback() => EnsureSession();

        static void EnsureSession()
        {
            if (s_SessionOpen) return;
            s_SessionOpen = true;
            Events.EnterSession();
        }

        // ---- Seams -------------------------------------------------------------------------

        static void OnRunState(GameLoop loop, RunState state)
        {
            switch (state)
            {
                case RunState.Ready:
                    Relayout(new List<Frame> { Screen("scr_title") });
                    break;
                case RunState.Running:
                case RunState.Paused:
                    Relayout(RunFrames(loop, state == RunState.Paused));
                    break;
                case RunState.Won:
                    Relayout(new List<Frame> { Screen("scr_ended") }, loop, Outcome.Completed, null);
                    break;
                case RunState.Lost:
                    Relayout(new List<Frame> { Screen("scr_ended") }, loop, Outcome.Failed, "bays_full");
                    break;
            }
        }

        // Retry or Title pressed while a run is live: the attempt is abandoned, not failed.
        static void OnRunLeft(GameLoop loop, string why)
        {
            s_SettingsOpen = false;
            Relayout(new List<Frame>(), loop, Outcome.Abandoned, why);
        }

        static void OnSettingsVisibility(bool shown)
        {
            if (shown == s_SettingsOpen) return;
            s_SettingsOpen = shown;
            var loop = GameLoop.Instance;
            if (shown)
            {
                s_MusicAtOpen = AudioGain.Music;
                s_SfxAtOpen = AudioGain.Sfx;
            }
            else
            {
                // One record per setting the player actually changed, with the value they left.
                EnsureSession();
                if (!Mathf.Approximately(s_MusicAtOpen, AudioGain.Music))
                    Events.SendSettingsChanged("music_volume", Volume(AudioGain.Music));
                if (!Mathf.Approximately(s_SfxAtOpen, AudioGain.Sfx))
                    Events.SendSettingsChanged("sfx_volume", Volume(AudioGain.Sfx));
            }
            if (loop && loop.State == RunState.Paused) Relayout(RunFrames(loop, true));
        }

        static void OnFerryDeparted(Ferry ferry, bool full)
        {
            if (!ferry) return;
            EnsureSession();
            Events.SendFerrySailed(full, ferry.UnitsUsed, FerryColor(ferry.ColorIndex));
        }

        static void OnTapBlocked(Vehicle v)
        {
            if (!v) return;
            EnsureSession();
            Events.SendVehicleBlocked(v.Length);
        }

        // Called from LiveOps.SubmitScoreAsync, beside the leaderboard write.
        public static void PostScore(int score, int level, string board)
        {
            EnsureSession();
            Events.SendPostScore(score, NodeId(level), board);
        }

        // ---- Context stack -----------------------------------------------------------------

        static List<Frame> RunFrames(GameLoop loop, bool paused)
        {
            int run = loop.GetInstanceID();
            var frames = new List<Frame>
            {
                new Frame { Kind = Kind.Play, Id = ModeId, Run = run },
                new Frame { Kind = Kind.Attempt, Id = NodeId(loop.Level), Run = run },
                Screen("scr_hud"),
            };
            if (paused)
            {
                frames.Add(Screen("scr_pause"));
                if (s_SettingsOpen) frames.Add(Screen("scr_settings"));
            }
            return frames;
        }

        // Moves the open contexts to `target`: exits what differs, innermost first, then enters
        // the rest. Play and attempt exits carry the outcome the caller knows.
        static void Relayout(List<Frame> target, GameLoop loop = null, Outcome runOutcome = Outcome.Abandoned, string reason = null)
        {
            EnsureSession();
            int keep = 0;
            while (keep < s_Stack.Count && keep < target.Count && s_Stack[keep].Same(target[keep])) keep++;

            for (int i = s_Stack.Count - 1; i >= keep; i--)
            {
                var f = s_Stack[i];
                switch (f.Kind)
                {
                    case Kind.Screen:
                        Events.ExitScreen();
                        break;
                    case Kind.Attempt:
                        if (loop)
                            Events.ExitAttempt(runOutcome, reason, objectivesDone: loop.Delivered,
                                objectivesTotal: loop.TotalVehicles, score: loop.Score);
                        else
                            Events.ExitAttempt(runOutcome, reason);
                        break;
                    case Kind.Play:
                        Events.ExitPlay(runOutcome, reason);
                        break;
                }
                s_Stack.RemoveAt(i);
            }

            for (int i = keep; i < target.Count; i++)
            {
                var f = target[i];
                switch (f.Kind)
                {
                    case Kind.Screen:
                        bool overlay = f.Id == "scr_pause" || f.Id == "scr_settings";
                        Events.EnterScreen(f.Id, NavDirection.Unspecified, overlay);
                        break;
                    case Kind.Play:
                        Events.EnterPlay(f.Id);
                        break;
                    case Kind.Attempt:
                        var current = GameLoop.Instance;
                        RegisterNode(f.Id, current ? current.Level : 0, current ? current.TotalVehicles : 0);
                        Events.EnterAttempt(f.Id);
                        break;
                }
                s_Stack.Add(f);
            }
        }

        // Levels are generated from their number, so each node joins the registry the first time
        // it is played (and again if its generated shape ever changes).
        static void RegisterNode(string id, int level, int vehicles)
        {
            string attrs = "{\"colors\":" + LevelGen.ColorsFor(level).ToString(CultureInfo.InvariantCulture)
                         + ",\"vehicles\":" + vehicles.ToString(CultureInfo.InvariantCulture) + "}";
            if (s_Registered.TryGetValue(id, out var sent) && sent == attrs) return;
            s_Registered[id] = attrs;
            Events.SendRegistryDelta(NodeEntityType, id, "Level " + level.ToString(CultureInfo.InvariantCulture), attrs);
        }

        // ---- Ids and values ----------------------------------------------------------------

        static Frame Screen(string id) => new Frame { Kind = Kind.Screen, Id = id };

        static string NodeId(int level) => "node_level_" + level.ToString(CultureInfo.InvariantCulture);

        static string Volume(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        static Events.FerrySailedColor FerryColor(int index)
        {
            switch (index)
            {
                case 1: return Events.FerrySailedColor.Sunflower;
                case 2: return Events.FerrySailedColor.Mint;
                case 3: return Events.FerrySailedColor.Violet;
                default: return Events.FerrySailedColor.Coral;
            }
        }
    }
}
