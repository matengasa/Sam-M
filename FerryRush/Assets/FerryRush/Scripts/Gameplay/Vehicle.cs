using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace FerryRush
{
    public enum VehicleWhere { Lot, Driving, Waiting, Ferry }

    // One vehicle: its lot cells, its look (compound primitives, palette-tinted), and motion.
    public class Vehicle : MonoBehaviour
    {
        public int Length { get; private set; }
        public int ColorIndex { get; private set; }
        public Vector2Int Rear { get; private set; }
        public Vector2Int Dir { get; private set; }
        public VehicleWhere Where { get; set; } = VehicleWhere.Lot;
        public Vector2Int Head => Rear + Dir * (Length - 1);
        public Color Color => Palette.Match[ColorIndex];

        public float driveSpeed = 16f;   // world units per second
        public float turnSpeed = 1080f;   // degrees per second

        Transform m_Body;          // visual root (bob, pop, bump act on this)
        Vector3 m_BodyBase;
        float m_Phase;
        Coroutine m_Motion;

        public Transform Body => m_Body;

        public static Vehicle Create(VehicleSpec spec, Transform parent, Vector3 worldCenter, float cell)
        {
            var go = new GameObject(spec.length switch { 1 => "Car", 2 => "Van", _ => "BoatTrailer" });
            go.transform.SetParent(parent, false);
            go.transform.position = worldCenter;
            go.transform.rotation = Quaternion.LookRotation(new Vector3(spec.dir.x, 0f, spec.dir.y));
            var v = go.AddComponent<Vehicle>();
            v.Length = spec.length;
            v.ColorIndex = spec.color;
            v.Rear = spec.rear;
            v.Dir = spec.dir;
            v.m_Phase = UnityEngine.Random.value * 10f;

            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(cell * 0.86f, 0.9f, cell * spec.length - cell * 0.12f);
            col.center = new Vector3(0f, 0.45f, 0f);

            v.m_Body = new GameObject("Body").transform;
            v.m_Body.SetParent(go.transform, false);
            float half = cell * spec.length * 0.5f;
            switch (spec.length)
            {
                case 1: BuildCar(v.m_Body, Vector3.zero, v.Color); break;
                case 2: BuildVan(v.m_Body, v.Color); break;
                default: BuildTrailerRig(v.m_Body, half, cell, v.Color); break;
            }
            v.m_BodyBase = v.m_Body.localScale;
            return v;
        }

        // ---- Looks -------------------------------------------------------------------------

        static void Wheel(Transform p, float x, float z, float r = 0.15f)
        {
            ArtKit.Part(PrimitiveType.Cylinder, p, new Vector3(x, r, z), new Vector3(r * 2f, 0.06f, r * 2f),
                Palette.Shadow, new Vector3(0f, 0f, 90f), 0.1f, "Wheel");
        }

        static void BuildCar(Transform p, Vector3 offset, Color paint)
        {
            var car = new GameObject("CarShape").transform;
            car.SetParent(p, false);
            car.localPosition = offset;
            // Body: a low, slightly rounded slab with a lighter roof cabin set back.
            ArtKit.Part(PrimitiveType.Cube, car, new Vector3(0f, 0.3f, 0f), new Vector3(0.72f, 0.28f, 0.98f), paint, default, 0.45f, "Chassis");
            ArtKit.Part(PrimitiveType.Sphere, car, new Vector3(0f, 0.33f, 0.36f), new Vector3(0.72f, 0.3f, 0.34f), paint, default, 0.45f, "Hood");
            ArtKit.Part(PrimitiveType.Cube, car, new Vector3(0f, 0.55f, -0.08f), new Vector3(0.6f, 0.26f, 0.5f), Color.Lerp(paint, Palette.Paint, 0.25f), default, 0.45f, "Cabin");
            ArtKit.Part(PrimitiveType.Cube, car, new Vector3(0f, 0.56f, 0.18f), new Vector3(0.54f, 0.2f, 0.04f), Palette.Shadow, new Vector3(-20f, 0f, 0f), 0.8f, "Windshield");
            ArtKit.Part(PrimitiveType.Cube, car, new Vector3(0f, 0.56f, -0.34f), new Vector3(0.54f, 0.18f, 0.04f), Palette.Shadow, new Vector3(15f, 0f, 0f), 0.8f, "RearWindow");
            ArtKit.Part(PrimitiveType.Cube, car, new Vector3(0.22f, 0.34f, 0.5f), new Vector3(0.14f, 0.07f, 0.03f), Palette.Accent, default, 0.6f, "LampL");
            ArtKit.Part(PrimitiveType.Cube, car, new Vector3(-0.22f, 0.34f, 0.5f), new Vector3(0.14f, 0.07f, 0.03f), Palette.Accent, default, 0.6f, "LampR");
            Wheel(car, 0.37f, 0.3f); Wheel(car, -0.37f, 0.3f);
            Wheel(car, 0.37f, -0.3f); Wheel(car, -0.37f, -0.3f);
        }

        static void BuildVan(Transform p, Color paint)
        {
            // A tall box with a short sloped nose; two-tone stripe along the side.
            ArtKit.Part(PrimitiveType.Cube, p, new Vector3(0f, 0.6f, -0.18f), new Vector3(0.8f, 0.82f, 1.7f), paint, default, 0.4f, "Box");
            ArtKit.Part(PrimitiveType.Cube, p, new Vector3(0f, 0.42f, 0.8f), new Vector3(0.8f, 0.5f, 0.42f), paint, default, 0.4f, "Nose");
            ArtKit.Part(PrimitiveType.Cube, p, new Vector3(0f, 0.74f, 0.66f), new Vector3(0.72f, 0.3f, 0.05f), Palette.Shadow, new Vector3(-28f, 0f, 0f), 0.8f, "Windshield");
            ArtKit.Part(PrimitiveType.Cube, p, new Vector3(0f, 0.48f, -0.18f), new Vector3(0.82f, 0.12f, 1.5f), Palette.Paint, default, 0.4f, "Stripe");
            ArtKit.Part(PrimitiveType.Cube, p, new Vector3(0f, 1.03f, -0.3f), new Vector3(0.5f, 0.06f, 0.9f), Color.Lerp(paint, Palette.Paint, 0.35f), default, 0.4f, "RoofRack");
            ArtKit.Part(PrimitiveType.Cube, p, new Vector3(0.25f, 0.42f, 1.02f), new Vector3(0.14f, 0.08f, 0.03f), Palette.Accent, default, 0.6f, "LampL");
            ArtKit.Part(PrimitiveType.Cube, p, new Vector3(-0.25f, 0.42f, 1.02f), new Vector3(0.14f, 0.08f, 0.03f), Palette.Accent, default, 0.6f, "LampR");
            Wheel(p, 0.41f, 0.62f, 0.17f); Wheel(p, -0.41f, 0.62f, 0.17f);
            Wheel(p, 0.41f, -0.7f, 0.17f); Wheel(p, -0.41f, -0.7f, 0.17f);
        }

        static void BuildTrailerRig(Transform p, float half, float cell, Color paint)
        {
            // Car in the front cell, boat on a trailer behind it over the two rear cells.
            float carZ = half - cell * 0.5f;
            BuildCar(p, new Vector3(0f, 0f, carZ), paint);
            float trailerZ = carZ - cell * 1.5f;
            ArtKit.Part(PrimitiveType.Cube, p, new Vector3(0f, 0.22f, carZ - 0.62f), new Vector3(0.08f, 0.06f, 0.4f), Palette.Shadow, default, 0.2f, "Hitch");
            ArtKit.Part(PrimitiveType.Cube, p, new Vector3(0f, 0.26f, trailerZ), new Vector3(0.6f, 0.08f, cell * 1.75f), Palette.Shadow, default, 0.2f, "TrailerBed");
            Wheel(p, 0.36f, trailerZ - 0.15f, 0.14f); Wheel(p, -0.36f, trailerZ - 0.15f, 0.14f);
            // Boat: white hull with a coloured stripe, a pointy bow and a little windscreen.
            ArtKit.Part(PrimitiveType.Cube, p, new Vector3(0f, 0.48f, trailerZ - 0.08f), new Vector3(0.7f, 0.34f, cell * 1.45f), Palette.Paint, default, 0.55f, "Hull");
            ArtKit.Part(PrimitiveType.Cube, p, new Vector3(0f, 0.48f, trailerZ + cell * 0.72f), new Vector3(0.5f, 0.34f, 0.5f), Palette.Paint, new Vector3(0f, 45f, 0f), 0.55f, "Bow");
            ArtKit.Part(PrimitiveType.Cube, p, new Vector3(0f, 0.56f, trailerZ - 0.08f), new Vector3(0.72f, 0.08f, cell * 1.47f), paint, default, 0.5f, "HullStripe");
            ArtKit.Part(PrimitiveType.Cube, p, new Vector3(0f, 0.72f, trailerZ + 0.25f), new Vector3(0.5f, 0.18f, 0.05f), Palette.Shadow, new Vector3(-25f, 0f, 0f), 0.8f, "BoatScreen");
            ArtKit.Part(PrimitiveType.Cube, p, new Vector3(0f, 0.68f, trailerZ - 0.45f), new Vector3(0.5f, 0.06f, 0.5f), Palette.Dock, default, 0.2f, "Seat");
        }

        // ---- Life --------------------------------------------------------------------------

        void Update()
        {
            if (!m_Body) return;
            // Engine idle: a small sine bob so nothing in the lot is statuary.
            float k = Where == VehicleWhere.Driving ? 0.03f : 0.012f;
            float f = Where == VehicleWhere.Driving ? 14f : 5f;
            float s = 1f + Mathf.Sin((Time.time + m_Phase) * f) * k;
            var b = m_BodyBase;
            if (m_PopScale == 1f) m_Body.localScale = new Vector3(b.x, b.y * s, b.z);
        }

        float m_PopScale = 1f;

        public void Pop(float peak = 1.18f, float duration = 0.16f)
        {
            StartCoroutine(PopRoutine(peak, duration));
        }

        IEnumerator PopRoutine(float peak, float duration)
        {
            m_PopScale = peak;
            yield return Ease.Pop(m_Body, m_BodyBase, peak, duration);
            m_Body.localScale = m_BodyBase;
            m_PopScale = 1f;
        }

        // Lurch toward the blocker and spring back.
        public void Bump(float distance)
        {
            if (m_Motion != null) return;
            m_Motion = StartCoroutine(BumpRoutine(distance));
        }

        IEnumerator BumpRoutine(float distance)
        {
            var start = m_Body.localPosition;
            var fwd = Vector3.forward * distance;
            yield return Ease.Tween(0.08f, k => m_Body.localPosition = start + fwd * k, Ease.OutCubic, false);
            yield return Ease.Tween(0.22f, k => m_Body.localPosition = start + fwd * (1f - k), Ease.OutElastic, false);
            m_Body.localPosition = start;
            m_Motion = null;
        }

        // Shake sideways (the vehicle that was hit).
        public void Wobble()
        {
            StartCoroutine(WobbleRoutine());
        }

        IEnumerator WobbleRoutine()
        {
            var start = m_Body.localRotation;
            yield return Ease.Tween(0.3f, k =>
            {
                float a = Mathf.Sin(k * Mathf.PI * 5f) * (1f - k) * 7f;
                m_Body.localRotation = start * Quaternion.Euler(0f, 0f, a);
            }, Ease.Linear, false);
            m_Body.localRotation = start;
        }

        // Drive along world-space waypoints (the vehicle's centre), facing along each leg.
        public void DriveAlong(List<Vector3> points, Action onArrive, Vector3? finalFacing = null)
        {
            if (m_Motion != null) StopCoroutine(m_Motion);
            m_Body.localPosition = Vector3.zero;
            Where = VehicleWhere.Driving;
            m_Motion = StartCoroutine(DriveRoutine(points, onArrive, finalFacing));
        }

        IEnumerator DriveRoutine(List<Vector3> points, Action onArrive, Vector3? finalFacing)
        {
            var t = transform;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 target = points[i];
                Vector3 from = t.position;
                Vector3 leg = target - from;
                leg.y = 0f;
                float dist = leg.magnitude;
                if (dist < 0.001f) continue;
                var look = Quaternion.LookRotation(leg.normalized);
                // Turn on the spot quickly, then roll; first leg eases in, last leg eases out.
                while (Quaternion.Angle(t.rotation, look) > 1f)
                {
                    t.rotation = Quaternion.RotateTowards(t.rotation, look, turnSpeed * Time.deltaTime);
                    yield return null;
                }
                t.rotation = look;
                float dur = dist / driveSpeed;
                Func<float, float> ease = points.Count == 1 ? Ease.InOutCubic
                    : i == 0 ? (Func<float, float>)Ease.InCubic
                    : i == points.Count - 1 ? Ease.OutCubic : Ease.Linear;
                yield return Ease.Tween(dur, k => t.position = Vector3.LerpUnclamped(from, target, k), ease, false);
            }
            if (finalFacing.HasValue)
            {
                var look = Quaternion.LookRotation(finalFacing.Value);
                while (Quaternion.Angle(t.rotation, look) > 1f)
                {
                    t.rotation = Quaternion.RotateTowards(t.rotation, look, turnSpeed * Time.deltaTime);
                    yield return null;
                }
                t.rotation = look;
            }
            m_Motion = null;
            onArrive?.Invoke();
        }
    }
}
