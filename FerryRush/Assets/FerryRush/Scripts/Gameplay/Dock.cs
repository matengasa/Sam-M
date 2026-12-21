using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace FerryRush
{
    // The dock: the active ferry and the five waiting bays. A vehicle of the ferry's colour that
    // fits boards; anything else waits in a bay. A full ferry, or one that nothing left can fill,
    // sails and the next ferry comes in for the colour that is waiting.
    public class Dock : MonoBehaviour
    {
        public Board board;

        readonly Vehicle[] m_Bays = new Vehicle[Layout.Bays];
        Ferry m_Ferry;
        bool m_Swapping;

        public Ferry CurrentFerry => m_Ferry;
        public int BaysUsed { get { int n = 0; foreach (var v in m_Bays) if (v) n++; return n; } }
        public int BaysTotal => Layout.Bays;
        public int FerryColor => m_Ferry ? m_Ferry.ColorIndex : -1;
        public event Action Changed;
        public static event Action<Ferry, bool> FerryDeparted;

        // Called by GameLoop once the lot is built: the first ferry sails in behind the title.
        public void Begin()
        {
            int c = PickNextColor();
            if (c >= 0) StartCoroutine(BringFerry(c));
        }

        bool CanBoardNow(Vehicle v) =>
            m_Ferry && m_Ferry.Docked && !m_Swapping && m_Ferry.ColorIndex == v.ColorIndex && m_Ferry.MaxFree >= v.Length;

        int FreeBay()
        {
            for (int i = 0; i < m_Bays.Length; i++) if (!m_Bays[i]) return i;
            return -1;
        }

        public bool CanAccept(Vehicle v) => CanBoardNow(v) || FreeBay() >= 0;

        public void Accept(Vehicle v)
        {
            var route = Layout.ExitToNorthRoad(v);
            if (CanBoardNow(v) && m_Ferry.TryReserve(v.Length, out int lane, out float localX))
            {
                var ferry = m_Ferry;
                Layout.RoadToFerry(route, ferry.LaneEntryWorld(lane), ferry.LaneWorld(lane, localX));
                v.DriveAlong(route, () => OnBoarded(ferry, v), Vector3.right);
            }
            else
            {
                int bay = FreeBay();
                m_Bays[bay] = v;
                Layout.RoadToBay(route, bay);
                v.DriveAlong(route, () => OnParked(v, bay), Vector3.forward);
            }
            Changed?.Invoke();
        }

        void OnBoarded(Ferry ferry, Vehicle v)
        {
            ferry.Arrived(v);
            GameLoop.Instance?.OnVehicleDelivered();
            FeelFx.Instance?.Boarded(v);
            Changed?.Invoke();
            TryDepart();
        }

        void OnParked(Vehicle v, int bay)
        {
            v.Where = VehicleWhere.Waiting;
            FeelFx.Instance?.Parked(v);
            Changed?.Invoke();
            // The ferry may have arrived for this colour while it was driving.
            BoardWaiting();
        }

        // Waiting vehicles of the ferry's colour board, biggest first.
        void BoardWaiting()
        {
            if (!m_Ferry || !m_Ferry.Docked || m_Swapping) return;
            var order = new List<int>();
            for (int i = 0; i < m_Bays.Length; i++)
                if (m_Bays[i] && m_Bays[i].Where == VehicleWhere.Waiting && m_Bays[i].ColorIndex == m_Ferry.ColorIndex) order.Add(i);
            order.Sort((a, b) => m_Bays[b].Length.CompareTo(m_Bays[a].Length));
            foreach (int i in order)
            {
                var v = m_Bays[i];
                if (!m_Ferry.TryReserve(v.Length, out int lane, out float localX)) continue;
                m_Bays[i] = null;
                var ferry = m_Ferry;
                var route = Layout.BayToFerry(i, ferry.LaneEntryWorld(lane), ferry.LaneWorld(lane, localX));
                v.DriveAlong(route, () => OnBoarded(ferry, v), Vector3.right);
            }
            Changed?.Invoke();
            TryDepart();
        }

        bool AnythingLeftFits(Ferry f)
        {
            int max = f.MaxFree;
            if (max == 0) return false;
            if (board.HasInLot(f.ColorIndex, max)) return true;
            foreach (var v in m_Bays)
                if (v && v.ColorIndex == f.ColorIndex && v.Length <= max) return true;
            return false;
        }

        void TryDepart()
        {
            if (!m_Ferry || !m_Ferry.Docked || m_Swapping || m_Ferry.Pending > 0) return;
            if (!m_Ferry.IsFull && AnythingLeftFits(m_Ferry)) return;
            StartCoroutine(Swap());
        }

        IEnumerator Swap()
        {
            m_Swapping = true;
            var old = m_Ferry;
            bool full = old.IsFull;
            FeelFx.Instance?.FerrySails(old, full);
            GameLoop.Instance?.OnFerrySailed(full);
            FerryDeparted?.Invoke(old, full);
            Changed?.Invoke();
            yield return old.SailOut();
            Destroy(old.gameObject);
            m_Ferry = null;

            int next = PickNextColor();
            if (next < 0)
            {
                m_Swapping = false;
                Changed?.Invoke();
                GameLoop.Instance?.Win();
                yield break;
            }
            yield return BringFerry(next);
        }

        IEnumerator BringFerry(int color)
        {
            m_Swapping = true;
            m_Ferry = Ferry.Create(transform, color);
            var dockPos = new Vector3(Layout.FerryX, 0f, Layout.FerryZ);
            Changed?.Invoke();
            yield return m_Ferry.SailIn(dockPos);
            FeelFx.Instance?.FerryArrives(m_Ferry);
            m_Swapping = false;
            Changed?.Invoke();
            BoardWaiting();
        }

        // Prefer the colour with the most units waiting in the bays (relieves pressure), then
        // the colour with the most units still in the lot. -1 when everything has shipped.
        int PickNextColor()
        {
            int best = -1, bestScore = 0;
            for (int c = 0; c < Palette.Match.Length; c++)
            {
                int waiting = 0;
                foreach (var v in m_Bays) if (v && v.ColorIndex == c) waiting += v.Length;
                int lot = board.UnitsInLot(c);
                int score = waiting * 100 + lot;
                if (waiting + lot > 0 && score > bestScore) { best = c; bestScore = score; }
            }
            return best;
        }
    }
}
