using Unity.Cinemachine;
using UnityEngine;

namespace FerryRush
{
    // The feel layer: every player-visible change gets a visible and audible answer. Particle
    // systems are created once and reused with Emit (pooled by construction).
    public class FeelFx : MonoBehaviour
    {
        public static FeelFx Instance { get; private set; }

        [Header("Tunables")]
        public float launchPop = 1.18f;
        public float bumpShake = 0.25f;
        public float sailShake = 0.35f;
        public float loseShake = 0.8f;

        ParticleSystem m_Puff, m_Burst, m_Confetti, m_Motes;
        CinemachineImpulseSource m_Impulse;

        public ParticleSystem Puff => m_Puff;
        public ParticleSystem Burst => m_Burst;
        public ParticleSystem Confetti => m_Confetti;
        public ParticleSystem Motes => m_Motes;

        void Awake()
        {
            Instance = this;
            m_Impulse = GetComponent<CinemachineImpulseSource>();
            if (!m_Impulse) m_Impulse = gameObject.AddComponent<CinemachineImpulseSource>();
            m_Impulse.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            m_Impulse.ImpulseDefinition.ImpulseDuration = 0.2f;
            m_Impulse.DefaultVelocity = new Vector3(0f, -0.5f, 0.3f);

            m_Puff = MakeSystem("Puff", 0.45f, 0.25f, 0.5f, 1.5f, -0.05f, 40);
            m_Burst = MakeSystem("Burst", 0.6f, 0.12f, 2.2f, 3.2f, 0.5f, 120);
            m_Confetti = MakeSystem("Confetti", 1.4f, 0.3f, 4f, 7f, 1.1f, 240);
            m_Motes = MakeSystem("Motes", 7f, 0.08f, 0.05f, 0.2f, -0.01f, 40);
            var shape = m_Motes.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(16f, 3f, 22f);
            m_Motes.transform.position = new Vector3(0f, 2.5f, 9f);
            var em = m_Motes.emission;
            em.enabled = true;
            em.rateOverTime = 3f;
            var main = m_Motes.main;
            main.startColor = Palette.WithAlpha(Palette.Paint, 0.45f);
            m_Motes.Play();

            var cs = m_Confetti.shape;
            cs.enabled = true;
            cs.shapeType = ParticleSystemShapeType.Cone;
            cs.angle = 28f;
            cs.radius = 0.4f;
            cs.rotation = new Vector3(-90f, 0f, 0f);
            var cr = m_Confetti.rotationOverLifetime;
            cr.enabled = true;
            cr.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
        }

        ParticleSystem MakeSystem(string name, float life, float size, float speedMin, float speedMax, float gravity, int max)
        {
            var go = new GameObject("FX_" + name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = name == "Motes";
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size * 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.gravityModifier = gravity;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = Palette.Paint;
            var em = ps.emission;
            em.enabled = false;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.15f;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 0.8f), new Keyframe(1f, 0f)));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Palette.Paint, 0f), new GradientColorKey(Palette.Paint, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var mat = ArtKit.Particle(Palette.Paint);
            mat.mainTexture = Shapes.SoftDot;
            r.sharedMaterial = mat;
            return ps;
        }

        void Emit(ParticleSystem ps, Vector3 pos, Color c, int count)
        {
            var ep = new ParticleSystem.EmitParams { position = pos, startColor = c, applyShapeToPosition = true };
            ps.Emit(ep, count);
        }

        void Start()
        {
            GameLoop.Instance.StateChanged += OnState;
        }

        void OnDestroy()
        {
            if (GameLoop.Instance) GameLoop.Instance.StateChanged -= OnState;
        }

        void Shake(float force) => m_Impulse.GenerateImpulseWithForce(force);

        // ---- Gameplay moments ------------------------------------------------------------

        public void Launch(Vehicle v)
        {
            v.Pop(launchPop);
            Emit(m_Puff, v.transform.position + Vector3.up * 0.1f, Palette.Dock, 6);
            GameAudio.Instance?.Play(GameAudio.Instance.Vroom, 0.8f, 0.08f);
        }

        public void Blocked(Vehicle v, Vehicle blocker)
        {
            Shake(bumpShake);
            GameAudio.Instance?.Play(GameAudio.Instance.Thud, 1f, 0.05f);
            var at = blocker ? blocker.transform.position : v.transform.position;
            Emit(m_Puff, at + Vector3.up * 0.4f, Palette.Shadow, 5);
            GameUI.Instance?.FloatText(at + Vector3.up * 1.2f, blocker ? "Blocked!" : "No room!", Palette.Coral);
        }

        public void Boarded(Vehicle v)
        {
            v.Pop(1.15f, 0.14f);
            Emit(m_Burst, v.transform.position + Vector3.up * 0.6f, v.Color, 10);
            GameAudio.Instance?.Play(GameAudio.Instance.Blip, 1f, 0.08f);
            GameUI.Instance?.FloatText(v.transform.position + Vector3.up * 1.2f, "+" + GameLoop.Instance.pointsPerVehicle, Palette.Accent);
        }

        public void Parked(Vehicle v)
        {
            v.Pop(1.08f, 0.12f);
            Emit(m_Puff, v.transform.position + Vector3.up * 0.1f, Palette.Dock, 5);
            GameAudio.Instance?.Play(GameAudio.Instance.Park, 0.8f, 0.05f);
        }

        public void FerrySails(Ferry f, bool full)
        {
            Shake(sailShake);
            GameAudio.Instance?.Play(GameAudio.Instance.Horn, 0.9f);
            var top = f.transform.position + Vector3.up * 1.5f;
            if (full)
            {
                Emit(m_Confetti, top, Palette.Match[f.ColorIndex], 30);
                Emit(m_Confetti, top, Palette.Accent, 20);
                // In front of the hull, clear of the deck's "+10" pops and the HUD, and bigger:
                // the round's payoff reads first.
                GameUI.Instance?.FloatText(f.transform.position + new Vector3(0f, 1f, -2.5f), "FULL! +" + GameLoop.Instance.fullFerryBonus, Palette.Accent, 84f);
            }
            else
            {
                Emit(m_Burst, top, Palette.Paint, 8);
            }
        }

        public void FerryArrives(Ferry f)
        {
            Emit(m_Puff, f.transform.position + new Vector3(-3f, 0.1f, 0f), Palette.Paint, 8);
            GameAudio.Instance?.Play(GameAudio.Instance.Park, 0.6f, 0f, 0.6f);
        }

        void OnState(RunState s)
        {
            var center = new Vector3(0f, 1.5f, Layout.LotMaxZ * 0.5f + 2f);
            switch (s)
            {
                case RunState.Won:
                    GameAudio.Instance?.Play(GameAudio.Instance.Sting, 1f);
                    Emit(m_Confetti, center, Palette.Accent, 16);
                    Emit(m_Confetti, center, Palette.Coral, 12);
                    Emit(m_Confetti, center, Palette.Mint, 12);
                    break;
                case RunState.Lost:
                    Shake(loseShake);
                    GameAudio.Instance?.Play(GameAudio.Instance.Lose, 1f);
                    break;
                case RunState.Running:
                    GameAudio.Instance?.Play(GameAudio.Instance.Click, 0.8f);
                    break;
            }
        }
    }
}
