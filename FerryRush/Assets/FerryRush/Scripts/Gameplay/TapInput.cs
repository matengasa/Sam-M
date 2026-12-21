using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace FerryRush
{
    // Tap / click a vehicle. Reads the project-wide UI/Click and UI/Point actions (mouse, pen and
    // touch bindings), records the press in the callback and acts in Update after checking the
    // pointer is not over UI. UI/Cancel (Escape, gamepad B) toggles pause.
    public class TapInput : MonoBehaviour
    {
        public Board board;
        public Camera cam;
        public LayerMask vehicleMask = ~0;

        InputAction m_Click, m_Point, m_Cancel;
        bool m_Pressed;
        Vector2 m_PressPos;

        void OnEnable()
        {
            var actions = InputSystem.actions;
            m_Click = actions.FindAction("UI/Click", true);
            m_Point = actions.FindAction("UI/Point", true);
            m_Cancel = actions.FindAction("UI/Cancel", true);
            m_Click.Enable(); m_Point.Enable(); m_Cancel.Enable();
            m_Click.performed += OnClick;
            m_Cancel.performed += OnCancel;
        }

        void OnDisable()
        {
            if (m_Click != null) m_Click.performed -= OnClick;
            if (m_Cancel != null) m_Cancel.performed -= OnCancel;
        }

        void OnClick(InputAction.CallbackContext ctx)
        {
            // Press only (Click is a pass-through button: performed fires on press and release).
            if (ctx.ReadValueAsButton())
            {
                m_Pressed = true;
                m_PressPos = m_Point.ReadValue<Vector2>();
            }
        }

        void OnCancel(InputAction.CallbackContext ctx) => GameLoop.Instance?.TogglePause();

        void Update()
        {
            if (!m_Pressed) return;
            m_Pressed = false;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            TapAtScreen(m_PressPos);
        }

        // Public so checks (and on-screen tools) can drive the same path as a finger.
        public Vehicle TapAtScreen(Vector2 screenPos)
        {
            if (!cam) return null;
            var ray = cam.ScreenPointToRay(screenPos);
            if (!Physics.Raycast(ray, out var hit, 200f, vehicleMask)) return null;
            var v = hit.collider.GetComponentInParent<Vehicle>();
            if (v) board.Tap(v);
            return v;
        }
    }
}
