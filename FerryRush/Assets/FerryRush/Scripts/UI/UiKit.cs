using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FerryRush
{
    // Small uGUI construction helpers, all palette-styled (no default skin).
    public static class UiKit
    {
        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Panel(string name, Transform parent, Color color, Sprite sprite = null, bool raycast = false)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sprite ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        public static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center, float spacing = 3f, float outline = 0.18f)
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.fontStyle = FontStyles.Bold;
            t.characterSpacing = spacing;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            if (outline > 0f)
            {
                t.outlineWidth = outline;
                t.outlineColor = Palette.Shadow;
            }
            return t;
        }

        public static Button Button(string name, Transform parent, string label, Color fill, Color textColor, Action onClick,
            float fontSize = 54f)
        {
            var img = Panel(name, parent, fill, Shapes.Pill, raycast: true);
            var b = img.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.targetGraphic = img;
            b.onClick.AddListener(() =>
            {
                GameAudio.Instance?.Play(GameAudio.Instance.Click, 1f, 0.05f);
                onClick?.Invoke();
            });
            img.gameObject.AddComponent<PressFeedback>();
            // Drop shadow under the pill so buttons read as pressable.
            var shadow = Panel("Shadow", img.transform, Palette.WithAlpha(Palette.Shadow, 0.55f), Shapes.Pill);
            Stretch(shadow.rectTransform);
            shadow.rectTransform.offsetMin = new Vector2(0f, -10f);
            shadow.rectTransform.offsetMax = new Vector2(0f, -10f);
            shadow.transform.SetAsFirstSibling();
            var face = Panel("Face", img.transform, fill, Shapes.Pill);
            Stretch(face.rectTransform);
            img.color = Palette.WithAlpha(fill, 0f); // the hit area; Face draws the button
            if (label != null)
            {
                var t = Text("Label", face.transform, label, fontSize, textColor);
                Stretch(t.rectTransform);
            }
            return b;
        }

        public static Slider Slider(string name, Transform parent, float value, Action<float> onChange)
        {
            var root = Rect(name, parent);
            var s = root.gameObject.AddComponent<Slider>();
            s.transition = Selectable.Transition.None;
            var bg = Panel("Track", root, Palette.Shadow, Shapes.Pill, raycast: true);
            Stretch(bg.rectTransform);
            bg.rectTransform.offsetMin = new Vector2(0f, 22f);
            bg.rectTransform.offsetMax = new Vector2(0f, -22f);
            var fillArea = Rect("FillArea", root);
            Stretch(fillArea);
            fillArea.offsetMin = new Vector2(10f, 26f);
            fillArea.offsetMax = new Vector2(-10f, -26f);
            var fill = Panel("Fill", fillArea, Palette.Accent, Shapes.Pill);
            fill.rectTransform.sizeDelta = Vector2.zero;
            var handleArea = Rect("HandleArea", root);
            Stretch(handleArea);
            handleArea.offsetMin = new Vector2(30f, 0f);
            handleArea.offsetMax = new Vector2(-30f, 0f);
            var handle = Panel("Handle", handleArea, Palette.Water, Shapes.Circle, raycast: true);
            handle.rectTransform.sizeDelta = new Vector2(64f, 0f);
            var dot = Panel("Dot", handle.transform, Palette.Paint, Shapes.Circle);
            Place(dot.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 24f));
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.minValue = 0f; s.maxValue = 1f;
            s.value = value;
            s.onValueChanged.AddListener(v => onChange?.Invoke(v));
            return s;
        }
    }

    // Press feedback for buttons: squash on press, spring back on release (unscaled time).
    public class PressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        Coroutine m_Run;

        public void OnPointerDown(PointerEventData e) => To(0.93f);
        public void OnPointerUp(PointerEventData e) => To(1f);

        void To(float s)
        {
            if (!isActiveAndEnabled) return;
            if (m_Run != null) StopCoroutine(m_Run);
            var from = transform.localScale.x;
            m_Run = StartCoroutine(Ease.Tween(0.12f, k => transform.localScale = Vector3.one * Mathf.LerpUnclamped(from, s, k), Ease.OutBack));
        }

        void OnDisable() => transform.localScale = Vector3.one;
    }
}
