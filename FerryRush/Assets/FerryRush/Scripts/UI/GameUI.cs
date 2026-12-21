using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FerryRush
{
    // The shell and HUD, laid out for portrait. Screens follow GameLoop's run state:
    // Ready = Title, Running = HUD, Paused = Pause (and Settings), Won/Lost = Ended.
    // Every screen change crosses a 0.3 s fade; all UI motion runs on unscaled time.
    [RequireComponent(typeof(Canvas))]
    public class GameUI : MonoBehaviour
    {
        public static GameUI Instance { get; private set; }

        public Camera worldCamera;

        RectTransform m_Safe, m_FloatLayer;
        CanvasGroup m_Title, m_Hud, m_Pause, m_Settings, m_Ended;
        Image m_Fade, m_Flash;
        TextMeshProUGUI m_TitlePrompt, m_TitleSub, m_Level, m_Score, m_Goal, m_FerryLabel, m_BaysLabel;
        TextMeshProUGUI m_EndBanner, m_EndReason, m_EndStats, m_EndRank, m_EndPrimaryLabel;
        Image[] m_BayPips;
        Image m_FerrySwatch;
        Button m_PauseButton, m_TitleButton;
        float m_ShownScore;
        int m_LastBays;
        InputAction m_Submit;
        bool m_Transitioning;

        public Button PauseButton => m_PauseButton;
        public Button TitleButton => m_TitleButton;
        public RectTransform SafeRoot => m_Safe;
        public CanvasGroup TitleGroup => m_Title;
        public CanvasGroup HudGroup => m_Hud;
        public CanvasGroup PauseGroup => m_Pause;
        public CanvasGroup SettingsGroup => m_Settings;
        public CanvasGroup EndedGroup => m_Ended;
        public string RankText { get; private set; } = "Rank: ...";

        void Awake()
        {
            Instance = this;
            Build();
        }

        void OnEnable()
        {
            m_Submit = InputSystem.actions.FindAction("UI/Submit", false);
            if (m_Submit != null) { m_Submit.Enable(); m_Submit.performed += OnSubmit; }
        }

        void OnDisable()
        {
            if (m_Submit != null) m_Submit.performed -= OnSubmit;
        }

        void Start()
        {
            var loop = GameLoop.Instance;
            loop.StateChanged += OnState;
            loop.ProgressChanged += RefreshHud;
            loop.dock.Changed += RefreshHud;
            LiveOps.RankChanged += OnRank;
            RankText = LiveOps.RankText;
            ShowOnly(m_Title);
            RefreshTitle();
            RefreshHud();
            m_ShownScore = loop.Score;
            if (loop.State != RunState.Ready) OnState(loop.State);
        }

        void OnDestroy()
        {
            LiveOps.RankChanged -= OnRank;
            var loop = GameLoop.Instance;
            if (!loop) return;
            loop.StateChanged -= OnState;
            loop.ProgressChanged -= RefreshHud;
            if (loop.dock) loop.dock.Changed -= RefreshHud;
        }

        // Enter / Space on the title starts, on an end screen it restarts.
        void OnSubmit(InputAction.CallbackContext _)
        {
            var loop = GameLoop.Instance;
            if (!loop || m_Transitioning) return;
            if (loop.State == RunState.Ready) loop.StartRun();
            else if (loop.State == RunState.Won || loop.State == RunState.Lost) loop.Restart();
        }

        // ---- Construction ----------------------------------------------------------------

        void Build()
        {
            var root = (RectTransform)transform;

            m_FloatLayer = UiKit.Stretch(UiKit.Rect("FloatText", root));
            m_Safe = UiKit.Stretch(UiKit.Rect("SafeArea", root));
            m_Safe.gameObject.AddComponent<SafeAreaFitter>();

            BuildHud();
            BuildTitle(root);
            BuildPause(root);
            BuildSettings(root);
            BuildEnded(root);

            m_Flash = UiKit.Panel("Flash", root, Palette.WithAlpha(Palette.Accent, 0f));
            UiKit.Stretch(m_Flash.rectTransform);
            m_Fade = UiKit.Panel("Fade", root, Palette.WithAlpha(Palette.Shadow, 0f));
            UiKit.Stretch(m_Fade.rectTransform);
        }

        CanvasGroup Group(string name, Transform parent)
        {
            var rt = UiKit.Stretch(UiKit.Rect(name, parent));
            return rt.gameObject.AddComponent<CanvasGroup>();
        }

        void BuildHud()
        {
            m_Hud = Group("HUD", m_Safe);
            var t = m_Hud.transform;

            // Top bar: level pill (left), score (centre), pause button (right).
            var levelPill = UiKit.Panel("LevelPill", t, Palette.WithAlpha(Palette.Shadow, 0.85f), Shapes.Pill);
            UiKit.Place(levelPill.rectTransform, new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(260f, 96f), new Vector2(0f, 1f));
            m_Level = UiKit.Text("Level", levelPill.transform, "LEVEL 1", 44f, Palette.Paint);
            UiKit.Stretch(m_Level.rectTransform);

            m_Score = UiKit.Text("Score", t, "0", 96f, Palette.Accent);
            UiKit.Place(m_Score.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(420f, 120f), new Vector2(0.5f, 1f));

            m_PauseButton = UiKit.Button("PauseButton", t, null, Palette.Paint, Palette.Shadow, () => GameLoop.Instance.Pause());
            UiKit.Place((RectTransform)m_PauseButton.transform, new Vector2(1f, 1f), new Vector2(-40f, -40f), new Vector2(110f, 110f), new Vector2(1f, 1f));
            var face = m_PauseButton.transform.Find("Face");
            ((Image)face.GetComponent<Image>()).sprite = Shapes.Circle;
            m_PauseButton.transform.Find("Shadow").GetComponent<Image>().sprite = Shapes.Circle;
            for (int i = 0; i < 2; i++)
            {
                var bar = UiKit.Panel("Bar" + i, face, Palette.Shadow, Shapes.Pill);
                UiKit.Place(bar.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(i == 0 ? -14f : 14f, 0f), new Vector2(16f, 48f));
            }

            m_Goal = UiKit.Text("Goal", t, "Ship every vehicle", 40f, Palette.Paint, TextAlignmentOptions.Center, 2f);
            UiKit.Place(m_Goal.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(900f, 60f), new Vector2(0.5f, 1f));

            // Bottom: ferry chip and the bays meter (the pressure).
            var bottom = UiKit.Panel("BottomBar", t, Palette.WithAlpha(Palette.Shadow, 0.85f), Shapes.Rounded);
            UiKit.Place(bottom.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1000f, 170f), new Vector2(0.5f, 0f));

            m_FerrySwatch = UiKit.Panel("FerrySwatch", bottom.transform, Palette.Coral, Shapes.Circle);
            UiKit.Place(m_FerrySwatch.rectTransform, new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(84f, 84f), new Vector2(0f, 0.5f));
            m_FerryLabel = UiKit.Text("FerryLabel", bottom.transform, "FERRY\n0/8", 36f, Palette.Paint, TextAlignmentOptions.Left, 2f);
            m_FerryLabel.textWrappingMode = TextWrappingModes.Normal;
            UiKit.Place(m_FerryLabel.rectTransform, new Vector2(0f, 0.5f), new Vector2(140f, 0f), new Vector2(260f, 130f), new Vector2(0f, 0.5f));

            m_BaysLabel = UiKit.Text("BaysLabel", bottom.transform, "BAYS 0/5", 36f, Palette.Paint, TextAlignmentOptions.Right, 2f);
            UiKit.Place(m_BaysLabel.rectTransform, new Vector2(1f, 0.5f), new Vector2(-40f, 36f), new Vector2(480f, 50f), new Vector2(1f, 0.5f));
            m_BayPips = new Image[Layout.Bays];
            for (int i = 0; i < Layout.Bays; i++)
            {
                var pip = UiKit.Panel("Bay" + i, bottom.transform, Palette.AsphaltDark, Shapes.Pill);
                UiKit.Place(pip.rectTransform, new Vector2(1f, 0.5f), new Vector2(-40f - (Layout.Bays - 1 - i) * 92f, -28f), new Vector2(80f, 40f), new Vector2(1f, 0.5f));
                m_BayPips[i] = pip;
            }
        }

        void BuildTitle(Transform root)
        {
            m_Title = Group("Title", root);
            var t = m_Title.transform;
            // A full-screen tap target: tap anywhere to play.
            var hit = UiKit.Panel("TapAnywhere", t, Palette.WithAlpha(Palette.Shadow, 0f), null, raycast: true);
            UiKit.Stretch(hit.rectTransform);
            m_TitleButton = hit.gameObject.AddComponent<Button>();
            m_TitleButton.transition = Selectable.Transition.None;
            m_TitleButton.onClick.AddListener(() =>
            {
                GameAudio.Instance?.Play(GameAudio.Instance.Click);
                GameLoop.Instance.StartRun();
            });

            var scrim = UiKit.Panel("Scrim", t, Palette.WithAlpha(Palette.Shadow, 0.6f), Shapes.Rounded);
            UiKit.Place(scrim.rectTransform, new Vector2(0.5f, 0.6f), Vector2.zero, new Vector2(980f, 330f));

            var shadow = UiKit.Text("NameShadow", t, "FERRY RUSH", 150f, Palette.Shadow, TextAlignmentOptions.Center, 6f, 0f);
            UiKit.Place(shadow.rectTransform, new Vector2(0.5f, 0.6f), new Vector2(6f, 24f), new Vector2(900f, 200f));
            var name = UiKit.Text("Name", t, "FERRY RUSH", 150f, Palette.Accent, TextAlignmentOptions.Center, 6f, 0.12f);
            UiKit.Place(name.rectTransform, new Vector2(0.5f, 0.6f), new Vector2(0f, 30f), new Vector2(900f, 200f));
            // The wordmark fits inside the scrim at any portrait width; the shadow follows its size.
            foreach (var label in new[] { name, shadow })
            {
                label.enableWordWrapping = false;
                label.enableAutoSizing = true;
                label.fontSizeMin = 80f;
                label.fontSizeMax = 150f;
            }
            m_TitleSub = UiKit.Text("Sub", t, "LEVEL 1", 46f, Palette.Paint, TextAlignmentOptions.Center, 4f);
            UiKit.Place(m_TitleSub.rectTransform, new Vector2(0.5f, 0.6f), new Vector2(0f, -100f), new Vector2(900f, 60f));

            m_TitlePrompt = UiKit.Text("Prompt", t, "TAP TO PLAY", 52f, Palette.WithAlpha(Palette.Paint, 0.7f), TextAlignmentOptions.Center, 10f);
            UiKit.Place(m_TitlePrompt.rectTransform, new Vector2(0.5f, 0.25f), Vector2.zero, new Vector2(900f, 80f));
        }

        RectTransform Card(CanvasGroup g, string title, float height, out TextMeshProUGUI heading)
        {
            var dim = UiKit.Panel("Dim", g.transform, Palette.WithAlpha(Palette.Shadow, 0.7f), null, raycast: true);
            UiKit.Stretch(dim.rectTransform);
            // The card sits in a safe-area-fitted root so it never slides under a notch.
            var safe = UiKit.Stretch(UiKit.Rect("Safe", g.transform));
            safe.gameObject.AddComponent<SafeAreaFitter>();
            var card = UiKit.Panel("Card", safe, Palette.Paint, Shapes.Rounded);
            UiKit.Place(card.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860f, height));
            var band = UiKit.Panel("Band", card.transform, Palette.Water, Shapes.Rounded);
            UiKit.Place(band.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(812f, 150f), new Vector2(0.5f, 1f));
            heading = UiKit.Text("Heading", band.transform, title, 84f, Palette.Paint, TextAlignmentOptions.Center, 6f);
            UiKit.Stretch(heading.rectTransform);
            heading.rectTransform.offsetMin = new Vector2(30f, 0f);
            heading.rectTransform.offsetMax = new Vector2(-30f, 0f);
            heading.enableAutoSizing = true;
            heading.fontSizeMin = 40f;
            heading.fontSizeMax = 84f;
            return card.rectTransform;
        }

        void AddButton(RectTransform card, string label, Color fill, Color text, float y, System.Action a, out Button b)
        {
            b = UiKit.Button(label, card, label, fill, text, a);
            UiKit.Place((RectTransform)b.transform, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(640f, 130f), new Vector2(0.5f, 1f));
        }

        void BuildPause(Transform root)
        {
            m_Pause = Group("Pause", root);
            var card = Card(m_Pause, "PAUSED", 900f, out _);
            AddButton(card, "RESUME", Palette.Mint, Palette.Paint, -220f, () => GameLoop.Instance.Resume(), out _);
            AddButton(card, "RESTART", Palette.Sunflower, Palette.Shadow, -380f, () => GameLoop.Instance.Restart(), out _);
            AddButton(card, "SETTINGS", Palette.Water, Palette.Paint, -540f, () => Swap(m_Pause, m_Settings), out _);
            AddButton(card, "TITLE", Palette.Shadow, Palette.Paint, -700f, () => GameLoop.Instance.ToTitle(), out _);
        }

        void BuildSettings(Transform root)
        {
            m_Settings = Group("Settings", root);
            var card = Card(m_Settings, "SETTINGS", 760f, out _);
            void Row(string label, float y, float value, System.Action<float> set)
            {
                var l = UiKit.Text(label, card, label, 44f, Palette.Shadow, TextAlignmentOptions.Left, 3f, 0f);
                UiKit.Place(l.rectTransform, new Vector2(0.5f, 1f), new Vector2(-300f, y), new Vector2(260f, 70f), new Vector2(0f, 1f));
                var s = UiKit.Slider(label + "Slider", card, value, set);
                UiKit.Place((RectTransform)s.transform, new Vector2(0.5f, 1f), new Vector2(-20f, y), new Vector2(380f, 70f), new Vector2(0f, 1f));
            }
            Row("MUSIC", -230f, AudioGain.Music, v => AudioGain.Music = v);
            Row("SFX", -340f, AudioGain.Sfx, v => { AudioGain.Sfx = v; });
            AddButton(card, "BACK", Palette.Mint, Palette.Paint, -540f, () => Swap(m_Settings, m_Pause), out _);
        }

        void BuildEnded(Transform root)
        {
            m_Ended = Group("Ended", root);
            var card = Card(m_Ended, "HARBOR CLEAR!", 1060f, out m_EndBanner);
            m_EndReason = UiKit.Text("Reason", card, "", 44f, Palette.Shadow, TextAlignmentOptions.Center, 2f, 0f);
            UiKit.Place(m_EndReason.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(800f, 70f), new Vector2(0.5f, 1f));
            m_EndStats = UiKit.Text("Stats", card, "", 46f, Palette.Shadow, TextAlignmentOptions.Center, 2f, 0f);
            m_EndStats.textWrappingMode = TextWrappingModes.Normal;
            m_EndStats.lineSpacing = 12f;
            UiKit.Place(m_EndStats.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -280f), new Vector2(800f, 300f), new Vector2(0.5f, 1f));
            m_EndRank = UiKit.Text("Rank", card, "Rank: ...", 40f, Palette.Water, TextAlignmentOptions.Center, 2f, 0f);
            UiKit.Place(m_EndRank.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -590f), new Vector2(800f, 60f), new Vector2(0.5f, 1f));
            AddButton(card, "NEXT LEVEL", Palette.Mint, Palette.Paint, -690f, () => GameLoop.Instance.Restart(), out var primary);
            m_EndPrimaryLabel = primary.GetComponentInChildren<TextMeshProUGUI>();
            AddButton(card, "TITLE", Palette.Shadow, Palette.Paint, -850f, () => GameLoop.Instance.ToTitle(), out _);
        }

        // ---- State -----------------------------------------------------------------------

        void OnState(RunState s)
        {
            switch (s)
            {
                case RunState.Ready: Swap(null, m_Title); break;
                case RunState.Running: Swap(null, m_Hud); break;
                case RunState.Paused: Swap(null, m_Pause, keepHud: true); break;
                case RunState.Won:
                case RunState.Lost:
                    FillEnded(s == RunState.Won);
                    StartCoroutine(EndMoment(s == RunState.Won));
                    break;
            }
        }

        // Raised where the settings card is actually shown or hidden (telemetry's overlay seam).
        public static event System.Action<bool> SettingsVisibilityChanged;
        bool m_SettingsShown;

        void ShowOnly(CanvasGroup g, bool keepHud = false)
        {
            bool settings = g == m_Settings;
            if (settings != m_SettingsShown)
            {
                m_SettingsShown = settings;
                SettingsVisibilityChanged?.Invoke(settings);
            }
            foreach (var c in new[] { m_Title, m_Hud, m_Pause, m_Settings, m_Ended })
            {
                bool on = c == g || (keepHud && c == m_Hud);
                c.alpha = on ? 1f : 0f;
                c.interactable = on && c == g;
                c.blocksRaycasts = on && c == g;
                c.gameObject.SetActive(on);
            }
        }

        Coroutine m_FadeRoutine;

        void Swap(CanvasGroup from, CanvasGroup to, bool keepHud = false)
        {
            if (m_FadeRoutine != null) StopCoroutine(m_FadeRoutine);
            m_FadeRoutine = StartCoroutine(FadeSwap(to, keepHud || to == m_Settings || to == m_Pause));
        }

        IEnumerator FadeSwap(CanvasGroup to, bool keepHud)
        {
            m_Transitioning = true;
            yield return Ease.Tween(0.15f, k => m_Fade.color = Palette.WithAlpha(Palette.Shadow, k * 0.85f), Ease.OutCubic);
            ShowOnly(to, keepHud);
            yield return Ease.Tween(0.15f, k => m_Fade.color = Palette.WithAlpha(Palette.Shadow, (1f - k) * 0.85f), Ease.OutCubic);
            m_Transitioning = false;
        }

        // The milestone: flash -> sting (FeelFx) -> banner scales in -> stats -> hold.
        IEnumerator EndMoment(bool won)
        {
            var flashColor = won ? Palette.Accent : Palette.Coral;
            StartCoroutine(Ease.Tween(0.1f, k => m_Flash.color = Palette.WithAlpha(flashColor, 0.6f * (1f - k)), Ease.OutCubic));
            yield return new WaitForSecondsRealtime(0.35f);
            yield return FadeSwap(m_Ended, false);
            var banner = m_EndBanner.transform.parent;
            banner.localScale = Vector3.zero;
            yield return new WaitForSecondsRealtime(0.05f);
            yield return Ease.Tween(0.35f, k => banner.localScale = Vector3.one * k, Ease.OutBack);
        }

        void FillEnded(bool won)
        {
            var loop = GameLoop.Instance;
            m_EndBanner.text = won ? "HARBOR CLEAR!" : "DOCK JAMMED";
            m_EndBanner.transform.parent.GetComponent<Image>().color = won ? Palette.Mint : Palette.Coral;
            m_EndReason.text = won ? $"Level {loop.Level} complete" : loop.EndReason;
            int secs = Mathf.RoundToInt(loop.RunSeconds);
            m_EndStats.text = $"SCORE  {loop.Score}\nFERRIES  {loop.FerriesSailed}\nSHIPPED  {loop.Delivered}/{loop.TotalVehicles}\nTIME  {secs / 60}:{secs % 60:00}\nBEST  {Progress.Data.best}";
            m_EndPrimaryLabel.text = won ? "NEXT LEVEL" : "RETRY";
            m_EndRank.text = RankText;
        }

        void OnRank(string text)
        {
            RankText = text;
            if (m_EndRank) m_EndRank.text = text;
        }

        void RefreshTitle()
        {
            int best = Progress.Data.best;
            m_TitleSub.text = best > 0 ? $"LEVEL {Progress.Level}   ·   BEST {best}" : $"LEVEL {Progress.Level}";
        }

        void RefreshHud()
        {
            var loop = GameLoop.Instance;
            if (!loop) return;
            m_Level.text = "LEVEL " + loop.Level;
            int left = loop.VehiclesLeft;
            m_Goal.text = left > 0 ? $"Ship every vehicle  ·  {left} left" : "All aboard!";
            var dock = loop.dock;
            int used = dock.BaysUsed;
            m_BaysLabel.text = $"BAYS {used}/{dock.BaysTotal}";
            m_BaysLabel.color = used >= dock.BaysTotal - 1 ? Palette.Coral : Palette.Paint;
            for (int i = 0; i < m_BayPips.Length; i++)
                m_BayPips[i].color = i < used ? (used >= dock.BaysTotal - 1 ? Palette.Coral : Palette.Sunflower) : Palette.AsphaltDark;
            if (used > m_LastBays && used >= dock.BaysTotal - 1) StartCoroutine(Ease.Pop(m_BaysLabel.transform, Vector3.one, 1.25f, 0.25f, true));
            m_LastBays = used;
            var f = dock.CurrentFerry;
            if (f)
            {
                m_FerrySwatch.color = Palette.Match[f.ColorIndex];
                m_FerryLabel.text = $"{Palette.MatchNames[f.ColorIndex].ToUpperInvariant()}\nFERRY {f.UnitsUsed}/{Layout.Lanes * Layout.LaneUnits}";
            }
            else
            {
                m_FerrySwatch.color = Palette.AsphaltDark;
                m_FerryLabel.text = "NEXT\nFERRY...";
            }
        }

        void Update()
        {
            // Prompt pulse 0.5 <-> 1.0 over 1.6 s.
            if (m_Title.gameObject.activeSelf)
                m_TitlePrompt.alpha = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / 1.6f);

            // Score counts up, never snaps.
            var loop = GameLoop.Instance;
            if (loop && Mathf.Abs(m_ShownScore - loop.Score) > 0.01f)
            {
                // Rate scales with the gap so any gain takes about a third of a second to count up.
                m_ShownScore = Mathf.MoveTowards(m_ShownScore, loop.Score, Mathf.Max(20f, Mathf.Abs(loop.Score - m_ShownScore) * 3f) * Time.unscaledDeltaTime);
                m_Score.text = Mathf.RoundToInt(m_ShownScore).ToString();
                m_Score.transform.localScale = Vector3.one * (1f + Mathf.Min(0.2f, Mathf.Abs(loop.Score - m_ShownScore) * 0.01f));
            }
            else if (m_Score) m_Score.transform.localScale = Vector3.one;
        }

        // Floating "+10" style text at a world position, rising and fading over 0.6 s.
        public void FloatText(Vector3 world, string text, Color color, float size = 56f)
        {
            var cam = worldCamera ? worldCamera : Camera.main;
            if (!cam) return;
            var screen = cam.WorldToScreenPoint(world);
            if (screen.z < 0f) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(m_FloatLayer, screen, null, out var local);
            var t = UiKit.Text("Float", m_FloatLayer, text, size, color);
            t.rectTransform.sizeDelta = new Vector2(500f, 90f);
            t.rectTransform.anchoredPosition = local;
            StartCoroutine(FloatRoutine(t, local));
        }

        IEnumerator FloatRoutine(TextMeshProUGUI t, Vector2 start)
        {
            t.transform.localScale = Vector3.one * 0.6f;
            StartCoroutine(Ease.Tween(0.15f, k => { if (t) t.transform.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, k); }, Ease.OutBack));
            yield return Ease.Tween(0.9f, k =>
            {
                if (!t) return;
                t.rectTransform.anchoredPosition = start + new Vector2(0f, 110f * k);
                t.alpha = k < 0.6f ? 1f : 1f - (k - 0.6f) * 2.5f;
            }, Ease.OutCubic);
            if (t) Destroy(t.gameObject);
        }
    }
}
