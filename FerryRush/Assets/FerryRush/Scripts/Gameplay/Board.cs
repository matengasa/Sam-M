using System.Collections.Generic;
using UnityEngine;

namespace FerryRush
{
    // The parking lot: who occupies which cell, and the tap rule (drive out if the way is clear,
    // bump the blocker if not).
    public class Board : MonoBehaviour
    {
        public Dock dock;

        Vehicle[,] m_Grid;
        readonly List<Vehicle> m_Lot = new();

        public int TotalVehicles { get; private set; }
        public IReadOnlyList<Vehicle> LotVehicles => m_Lot;

        public void Build(int level)
        {
            m_Grid = new Vehicle[Layout.LotW, Layout.LotH];
            var specs = LevelGen.Generate(level, Layout.LotW, Layout.LotH);
            foreach (var s in specs)
            {
                var v = Vehicle.Create(s, transform, Layout.VehicleCenter(s.rear, s.dir, s.length), Layout.Cell);
                for (int k = 0; k < s.length; k++) { var c = s.rear + s.dir * k; m_Grid[c.x, c.y] = v; }
                m_Lot.Add(v);
            }
            TotalVehicles = m_Lot.Count;
        }

        // The first vehicle in the way of v, or null if v can drive out.
        public Vehicle Blocker(Vehicle v)
        {
            for (var c = v.Head + v.Dir; InLot(c); c += v.Dir)
                if (m_Grid[c.x, c.y] != null) return m_Grid[c.x, c.y];
            return null;
        }

        public bool CanLeave(Vehicle v) => Blocker(v) == null;

        static bool InLot(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < Layout.LotW && c.y < Layout.LotH;

        public static event System.Action<Vehicle> TapBlocked;

        // The player's verb. Public so touch, mouse and checks all drive the same path.
        public void Tap(Vehicle v)
        {
            var loop = GameLoop.Instance;
            if (loop == null || loop.State != RunState.Running) return;
            if (v == null || v.Where != VehicleWhere.Lot) return;

            var blocker = Blocker(v);
            if (blocker != null)
            {
                loop.CountTap(true);
                v.Bump(0.28f);
                blocker.Wobble();
                FeelFx.Instance?.Blocked(v, blocker);
                TapBlocked?.Invoke(v);
                return;
            }

            loop.CountTap(false);
            if (!dock.CanAccept(v))
            {
                // Nowhere to go: the bays are full and this one can't board.
                FeelFx.Instance?.Blocked(v, null);
                v.Bump(0.28f);
                loop.Lose("All five bays are full");
                return;
            }

            Remove(v);
            FeelFx.Instance?.Launch(v);
            dock.Accept(v);
        }

        void Remove(Vehicle v)
        {
            for (int k = 0; k < v.Length; k++)
            {
                var c = v.Rear + v.Dir * k;
                if (m_Grid[c.x, c.y] == v) m_Grid[c.x, c.y] = null;
            }
            m_Lot.Remove(v);
        }

        // Any vehicle in the lot of this colour no longer than maxLen?
        public bool HasInLot(int color, int maxLen)
        {
            foreach (var v in m_Lot)
                if (v.ColorIndex == color && v.Length <= maxLen) return true;
            return false;
        }

        public int UnitsInLot(int color)
        {
            int u = 0;
            foreach (var v in m_Lot) if (v.ColorIndex == color) u += v.Length;
            return u;
        }
    }
}
