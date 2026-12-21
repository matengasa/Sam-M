using System.Collections;
using UnityEngine;

namespace FerryRush
{
    // One ferry: two lanes of four deck spaces, packed best-fit. Vehicles parent to the ferry
    // when they arrive so they sail away with it.
    public class Ferry : MonoBehaviour
    {
        public int ColorIndex { get; private set; }
        public bool Docked { get; private set; }
        public int Pending { get; private set; }     // reserved, still driving here
        public int Loaded { get; private set; }      // vehicles on board
        readonly int[] m_Used = new int[Layout.Lanes];
        readonly System.Collections.Generic.List<Transform> m_Pips = new();

        public int FreeIn(int lane) => Layout.LaneUnits - m_Used[lane];
        public int MaxFree => Mathf.Max(FreeIn(0), FreeIn(1));
        public bool IsFull => MaxFree == 0;
        public int UnitsUsed => m_Used[0] + m_Used[1];

        public static Ferry Create(Transform parent, int color)
        {
            var go = new GameObject("Ferry");
            go.transform.SetParent(parent, false);
            var f = go.AddComponent<Ferry>();
            f.ColorIndex = color;
            f.BuildLook();
            return f;
        }

        void BuildLook()
        {
            var c = Palette.Match[ColorIndex];
            float len = Layout.LaneUnits * Layout.Cell + 1.4f;
            float wid = Layout.LaneSpacing * 2f + 0.5f;
            var t = transform;
            // Hull: white with a band of the ferry's colour, a rounded bow, and a deck.
            ArtKit.Part(PrimitiveType.Cube, t, new Vector3(0f, -0.45f, 0f), new Vector3(len, 0.8f, wid), Palette.Paint, default, 0.5f, "Hull");
            ArtKit.Part(PrimitiveType.Cube, t, new Vector3(0f, -0.28f, 0f), new Vector3(len + 0.02f, 0.22f, wid + 0.02f), c, default, 0.5f, "Band");
            ArtKit.Part(PrimitiveType.Cylinder, t, new Vector3(len * 0.5f, -0.45f, 0f), new Vector3(wid, 0.4f, wid), Palette.Paint, default, 0.5f, "Bow");
            ArtKit.Part(PrimitiveType.Cylinder, t, new Vector3(len * 0.5f, -0.28f, 0f), new Vector3(wid + 0.02f, 0.11f, wid + 0.02f), c, default, 0.5f, "BowBand");
            ArtKit.Part(PrimitiveType.Cube, t, new Vector3(0f, -0.03f, 0f), new Vector3(len - 0.2f, 0.04f, wid - 0.3f), Palette.Asphalt, default, 0.2f, "Deck");
            // Lane divider and deck edge rails.
            ArtKit.Part(PrimitiveType.Cube, t, new Vector3(0f, -0.004f, 0f), new Vector3(len - 0.6f, 0.02f, 0.06f), Palette.Accent, default, 0.3f, "LaneLine");
            ArtKit.Part(PrimitiveType.Cube, t, new Vector3(0.1f, 0.2f, wid * 0.5f - 0.1f), new Vector3(len - 0.4f, 0.25f, 0.08f), c, default, 0.4f, "RailN");
            ArtKit.Part(PrimitiveType.Cube, t, new Vector3(0.1f, 0.2f, -wid * 0.5f + 0.1f), new Vector3(len - 0.4f, 0.25f, 0.08f), c, default, 0.4f, "RailS");
            // Bridge at the bow with a funnel in the ferry's colour.
            float bx = len * 0.5f + 0.15f;
            ArtKit.Part(PrimitiveType.Cube, t, new Vector3(bx, 0.55f, 0f), new Vector3(0.7f, 0.9f, wid - 0.6f), Palette.Paint, default, 0.5f, "Bridge");
            ArtKit.Part(PrimitiveType.Cube, t, new Vector3(bx - 0.36f, 0.75f, 0f), new Vector3(0.04f, 0.25f, wid - 0.8f), Palette.Shadow, default, 0.8f, "BridgeWindows");
            ArtKit.Part(PrimitiveType.Cylinder, t, new Vector3(bx + 0.05f, 1.25f, 0f), new Vector3(0.36f, 0.3f, 0.36f), c, default, 0.4f, "Funnel");
            ArtKit.Part(PrimitiveType.Cylinder, t, new Vector3(bx + 0.05f, 1.56f, 0f), new Vector3(0.38f, 0.04f, 0.38f), Palette.Shadow, default, 0.3f, "FunnelTop");
            // Deck-space pips: one per space, lit in the ferry colour as spaces fill.
            for (int lane = 0; lane < Layout.Lanes; lane++)
            for (int u = 0; u < Layout.LaneUnits; u++)
            {
                float x = Layout.BowLocalX - (u + 0.5f) * Layout.Cell;
                float z = (lane - 0.5f) * Layout.LaneSpacing;
                var pip = ArtKit.Part(PrimitiveType.Cube, t, new Vector3(x, -0.006f, z), new Vector3(Layout.Cell * 0.8f, 0.02f, 0.9f),
                    Palette.AsphaltDark, default, 0.2f, "Space");
                m_Pips.Add(pip.transform);
            }
        }

        // Best-fit: the lane with the least room that still takes this length.
        public bool TryReserve(int length, out int lane, out float localX)
        {
            lane = -1;
            int best = int.MaxValue;
            for (int i = 0; i < Layout.Lanes; i++)
            {
                int free = FreeIn(i);
                if (free >= length && free < best) { best = free; lane = i; }
            }
            localX = 0f;
            if (lane < 0 || !Docked) return false;
            localX = Layout.BowLocalX - (m_Used[lane] + length * 0.5f) * Layout.Cell;
            for (int u = m_Used[lane]; u < m_Used[lane] + length; u++)
                m_Pips[lane * Layout.LaneUnits + u].GetComponent<MeshRenderer>().sharedMaterial = ArtKit.Lit(Palette.Match[ColorIndex], 0.3f);
            m_Used[lane] += length;
            Pending++;
            return true;
        }

        public Vector3 LaneWorld(int lane, float localX) =>
            transform.TransformPoint(new Vector3(localX, 0f, (lane - 0.5f) * Layout.LaneSpacing));

        public Vector3 LaneEntryWorld(int lane) =>
            transform.TransformPoint(new Vector3(-Layout.LaneUnits * Layout.Cell * 0.5f - 0.6f, 0f, (lane - 0.5f) * Layout.LaneSpacing));

        public void Arrived(Vehicle v)
        {
            Pending--;
            Loaded++;
            v.Where = VehicleWhere.Ferry;
            v.transform.SetParent(transform, true);
        }

        public IEnumerator SailIn(Vector3 dockPos)
        {
            Docked = false;
            var from = dockPos + new Vector3(16f, 0f, 0f);
            transform.position = from;
            yield return Ease.Tween(1.1f, k => transform.position = Vector3.LerpUnclamped(from, dockPos, k), Ease.OutCubic, false);
            Docked = true;
        }

        public IEnumerator SailOut()
        {
            Docked = false;
            var from = transform.position;
            var to = from + new Vector3(18f, 0f, 0f);
            yield return Ease.Tween(1.3f, k => transform.position = Vector3.LerpUnclamped(from, to, k), Ease.InCubic, false);
        }

        void Update()
        {
            // Gentle rocking on the swell.
            float t = Time.time;
            var p = transform.position;
            p.y = Mathf.Sin(t * 1.3f) * 0.05f;
            transform.position = p;
            transform.rotation = Quaternion.Euler(Mathf.Sin(t * 0.9f) * 1.2f, 0f, Mathf.Sin(t * 1.1f + 1f) * 0.8f);
        }
    }
}
