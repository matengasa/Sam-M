using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FerryRush
{
    public enum RunState { Ready, Running, Paused, Won, Lost }

    // The one owner of run state. Shell screens, feel moments, live services and telemetry
    // subscribe to StateChanged instead of reaching into gameplay code.
    public class GameLoop : MonoBehaviour
    {
        public static GameLoop Instance { get; private set; }

        // Carried across the scene reload on purpose: "Retry"/"Next" skip the title screen.
        // Consumed (reset) in Start, so it never leaks into a later run.
        static bool s_AutoStart;

        public Board board;
        public Dock dock;

        [Header("Scoring (tunable live)")]
        public int pointsPerVehicle = 10;
        public int fullFerryBonus = 25;
        public int clearBonus = 100;

        public RunState State { get; private set; } = RunState.Ready;
        public int Level { get; private set; }
        public int Score { get; private set; }
        public int Delivered { get; private set; }
        public int FerriesSailed { get; private set; }
        public int Taps { get; private set; }
        public int Bumps { get; private set; }
        public float RunSeconds { get; private set; }
        public int TotalVehicles => board ? board.TotalVehicles : 0;
        public int VehiclesLeft => TotalVehicles - Delivered;
        public string EndReason { get; private set; } = "";

        public event Action<RunState> StateChanged;
        public event Action ProgressChanged;

        // Static mirrors for listeners that outlive the scene (telemetry): every state the run
        // enters, the starting state included, and a live run left by Retry or Title.
        public static event Action<GameLoop, RunState> RunStateChanged;
        public static event Action<GameLoop, string> RunLeft;

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            Level = Progress.Level;
        }

        void Start()
        {
            board.Build(Level);
            dock.Begin();
            ProgressChanged?.Invoke();
            if (s_AutoStart)
            {
                s_AutoStart = false;
                StartRun();
            }
            else
            {
                RunStateChanged?.Invoke(this, State);
            }
        }

        void Update()
        {
            if (State == RunState.Running) RunSeconds += Time.deltaTime;
        }

        public void StartRun()
        {
            if (State != RunState.Ready) return;
            Set(RunState.Running);
        }

        public void Pause()
        {
            if (State != RunState.Running) return;
            Time.timeScale = 0f;
            Set(RunState.Paused);
        }

        public void Resume()
        {
            if (State != RunState.Paused) return;
            Time.timeScale = 1f;
            Set(RunState.Running);
        }

        public void TogglePause()
        {
            if (State == RunState.Running) Pause();
            else if (State == RunState.Paused) Resume();
        }

        public void Win()
        {
            if (State != RunState.Running) return;
            AddScore(clearBonus);
            EndReason = "Harbor clear!";
            Progress.RecordWin(Score);
            Set(RunState.Won);
        }

        public void Lose(string reason = "All five bays are full")
        {
            if (State != RunState.Running) return;
            EndReason = reason;
            Progress.RecordLoss(Score);
            Set(RunState.Lost);
        }

        // Reload for a clean run; after a win Progress has already moved to the next level.
        public void Restart()
        {
            s_AutoStart = true;
            Reload("restart");
        }

        public void ToTitle()
        {
            s_AutoStart = false;
            Reload("to_title");
        }

        void Reload(string why)
        {
            if (State == RunState.Running || State == RunState.Paused) RunLeft?.Invoke(this, why);
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        // Called by the dock as gameplay happens.
        public void CountTap(bool bumped)
        {
            Taps++;
            if (bumped) Bumps++;
        }

        public void OnVehicleDelivered()
        {
            Delivered++;
            AddScore(pointsPerVehicle);
        }

        public void OnFerrySailed(bool full)
        {
            FerriesSailed++;
            if (full) AddScore(fullFerryBonus);
            else ProgressChanged?.Invoke();
        }

        void AddScore(int points)
        {
            Score += points;
            ProgressChanged?.Invoke();
        }

        void Set(RunState s)
        {
            State = s;
            StateChanged?.Invoke(s);
            RunStateChanged?.Invoke(this, s);
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) Pause();
        }
    }
}
