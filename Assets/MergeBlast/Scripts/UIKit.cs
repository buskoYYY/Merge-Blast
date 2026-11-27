using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MergeBlast
{
    public static class K
    {
        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Img(Transform parent, Sprite s, Color c, Vector2 anchor, Vector2 pos, Vector2 size, bool sliced = false)
        {
            var rt = Place(Rect("Img", parent), anchor, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = s;
            img.color = c;
            img.raycastTarget = false;
            if (sliced) img.type = Image.Type.Sliced;
            return img;
        }

        public static Text Txt(Transform parent, string s, int size, Color c, Vector2 anchor, Vector2 pos, Vector2 box,
            TextAnchor align = TextAnchor.MiddleCenter, float outline = 4f)
        {
            var rt = Place(Rect("Txt", parent), anchor, pos, box);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Art.Font;
            t.text = s;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.color = c;
            t.alignment = align;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (outline > 0f)
            {
                var sh = rt.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.45f);
                sh.effectDistance = new Vector2(0f, -outline * 1.5f);
                var o = rt.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0.08f, 0.05f, 0.2f, 0.9f);
                o.effectDistance = new Vector2(outline, -outline);
            }
            return t;
        }

        public static ChunkyButton Button(Transform parent, string label, Color color, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, Action onClick)
        {
            var rt = Place(Rect("Btn", parent), anchor, pos, size);
            var shadow = Img(rt, Art.UIRounded, Art.Mul(color, 0.6f), new Vector2(0.5f, 0.5f), new Vector2(0f, -14f), size, true);
            var face = Img(rt, Art.UIRounded, color, new Vector2(0.5f, 0.5f), Vector2.zero, size, true);
            face.raycastTarget = true;
            var shine = Img(face.transform, Art.UIRounded, new Color(1f, 1f, 1f, 0.18f), new Vector2(0.5f, 1f), new Vector2(0f, -size.y * 0.2f), new Vector2(size.x - 24f, size.y * 0.32f), true);
            var text = Txt(face.transform, label, fontSize, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), size, TextAnchor.MiddleCenter, 3f);

            var btn = rt.gameObject.AddComponent<ChunkyButton>();
            btn.Init(face, shadow, text, color, onClick);
            _ = shine;
            return btn;
        }

        public static Image CoinIcon(Transform parent, Vector2 anchor, Vector2 pos, float size)
            => Img(parent, Art.Coin, Color.white, anchor, pos, new Vector2(size, size));
    }

    /// <summary>Juicy 3D-ish button: face sinks on press, pops back with overshoot.</summary>
    public class ChunkyButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerClickHandler
    {
        public Image Face { get; private set; }
        public Image ShadowImg { get; private set; }
        public Text Label { get; private set; }
        public bool Interactable = true;
        public Action OnClick;
        Color _color;
        bool _down;

        public void Init(Image face, Image shadow, Text label, Color color, Action onClick)
        {
            Face = face;
            ShadowImg = shadow;
            Label = label;
            _color = color;
            OnClick = onClick;
        }

        public void SetColor(Color c)
        {
            _color = c;
            Face.color = c;
            ShadowImg.color = Art.Mul(c, 0.6f);
        }

        public void OnPointerDown(PointerEventData e)
        {
            _down = true;
            var rt = (RectTransform)Face.transform;
            Tw.Run(0.06f, k =>
            {
                rt.anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, -10f, k));
                rt.localScale = Vector3.one * Mathf.Lerp(1f, 0.97f, k);
            }, Ease.OutQuad, 0f, null, (rt, "press"));
        }

        public void OnPointerUp(PointerEventData e) => Release();
        public void OnPointerExit(PointerEventData e) { if (_down) Release(); }

        void Release()
        {
            _down = false;
            var rt = (RectTransform)Face.transform;
            Vector2 from = rt.anchoredPosition;
            Tw.Run(0.25f, k =>
            {
                rt.anchoredPosition = Vector2.LerpUnclamped(from, Vector2.zero, k);
                rt.localScale = Vector3.one * Mathf.LerpUnclamped(0.97f, 1f, k);
            }, Ease.OutBack, 0f, null, (rt, "press"));
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (!Interactable)
            {
                Sfx.Play(Sfx.Deny, 0.5f);
                Tw.Shake((RectTransform)transform, 14f, 0.3f);
                return;
            }
            Sfx.Play(Sfx.Click, 0.7f);
            OnClick?.Invoke();
        }
    }

    public class Breathe : MonoBehaviour
    {
        public float Amount = 0.04f;
        public float Speed = 4f;
        public float StartDelay = 0.9f;
        float _t;

        void OnEnable() => _t = 0f;

        void Update()
        {
            // Waits for pop-in tweens on the same transform to finish, then fades the pulse in.
            _t += Time.unscaledDeltaTime;
            if (_t < StartDelay) return;
            float fade = Mathf.Clamp01((_t - StartDelay) / 0.4f);
            float s = 1f + Mathf.Sin((_t - StartDelay) * Speed) * Amount * fade;
            transform.localScale = new Vector3(s, s, 1f);
        }
    }

    public class Spin : MonoBehaviour
    {
        public float Speed = 40f;
        void Update() => transform.Rotate(0f, 0f, Speed * Time.unscaledDeltaTime);
    }

    public class SafeArea : MonoBehaviour
    {
        Rect _last;
        void Update()
        {
            var sa = Screen.safeArea;
            if (sa == _last || Screen.width == 0) return;
            _last = sa;
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            rt.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
