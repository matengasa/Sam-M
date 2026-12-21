using System.Collections.Generic;
using UnityEngine;

namespace FerryRush
{
    // World layout shared by gameplay and the scene builder. The lot sits south, a ring road
    // runs around it, the waiting bays and the pier sit north, and the ferry docks beyond them.
    public static class Layout
    {
        public const int LotW = 6, LotH = 7;
        public const float Cell = 1.15f;

        public static float LotMinX => -LotW * Cell * 0.5f;
        public static float LotMaxX => LotW * Cell * 0.5f;
        public const float LotMinZ = 0f;
        public static float LotMaxZ => LotH * Cell;

        // Ring road centre lines.
        public static float RoadW => LotMinX - 0.8f;
        public static float RoadE => LotMaxX + 0.8f;
        public const float RoadS = -0.8f;
        public static float RoadN => LotMaxZ + 0.8f;

        // Waiting bays (the pressure): five, side by side, vehicles park facing north.
        public const int Bays = 5;
        public const float BayWidth = 1.3f;
        public const float BayDepth = 3.7f;
        public static float BayCenterZ => RoadN + 0.75f + BayDepth * 0.5f;
        public static float BayX(int i) => (i - (Bays - 1) * 0.5f) * BayWidth;

        // Pier edge and ferry.
        public static float PierZ => BayCenterZ + BayDepth * 0.5f + 0.5f;
        public const int Lanes = 2, LaneUnits = 4;
        public static float FerryX => 0.6f;
        public static float FerryZ => PierZ + 2.0f;
        public const float LaneSpacing = 1.25f;
        public static float LaneZ(int lane) => FerryZ + (lane - 0.5f) * LaneSpacing;
        // Vehicles fill each lane from the bow (+x) backwards; positions are ferry-local.
        public static float BowLocalX => LaneUnits * Cell * 0.5f;
        public static float GangwayX => RoadW;

        public static Vector3 CellCenter(Vector2Int c) =>
            new(LotMinX + (c.x + 0.5f) * Cell, 0f, LotMinZ + (c.y + 0.5f) * Cell);

        public static Vector3 VehicleCenter(Vector2Int rear, Vector2Int dir, int len) =>
            (CellCenter(rear) + CellCenter(rear + dir * (len - 1))) * 0.5f;

        public static Vector3 BayCenter(int i) => new(BayX(i), 0f, BayCenterZ);

        // From a vehicle leaving the lot to a point on the north road, along the ring road.
        public static List<Vector3> ExitToNorthRoad(Vehicle v)
        {
            var pts = new List<Vector3>();
            var center = VehicleCenter(v.Rear, v.Dir, v.Length);
            if (v.Dir.y > 0) // north: straight out onto the north road
            {
                pts.Add(new Vector3(center.x, 0f, RoadN));
            }
            else if (v.Dir.y < 0) // south: out, then west, then north
            {
                pts.Add(new Vector3(center.x, 0f, RoadS));
                pts.Add(new Vector3(RoadW, 0f, RoadS));
                pts.Add(new Vector3(RoadW, 0f, RoadN));
            }
            else if (v.Dir.x < 0) // west
            {
                pts.Add(new Vector3(RoadW, 0f, center.z));
                pts.Add(new Vector3(RoadW, 0f, RoadN));
            }
            else // east
            {
                pts.Add(new Vector3(RoadE, 0f, center.z));
                pts.Add(new Vector3(RoadE, 0f, RoadN));
            }
            return pts;
        }

        public static void RoadToBay(List<Vector3> pts, int bay)
        {
            var b = BayCenter(bay);
            pts.Add(new Vector3(b.x, 0f, RoadN));
            pts.Add(b);
        }

        // From the north road to the gangway, then onto the ferry lane (world positions).
        public static void RoadToFerry(List<Vector3> pts, Vector3 laneEntry, Vector3 parkPos)
        {
            pts.Add(new Vector3(GangwayX, 0f, RoadN));
            pts.Add(new Vector3(GangwayX, 0f, laneEntry.z));
            pts.Add(laneEntry);
            pts.Add(parkPos);
        }

        public static List<Vector3> BayToFerry(int bay, Vector3 laneEntry, Vector3 parkPos)
        {
            var b = BayCenter(bay);
            var pts = new List<Vector3> { new Vector3(b.x, 0f, RoadN) };
            RoadToFerry(pts, laneEntry, parkPos);
            return pts;
        }
    }
}
