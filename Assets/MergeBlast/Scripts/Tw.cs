using System;
using System.Collections.Generic;
using UnityEngine;

namespace MergeBlast
{
    public enum Ease { Linear, InQuad, OutQuad, InOutQuad, OutCubic, OutBack, OutElastic }

    /// <summary>Tiny unscaled-time tween runner (no DOTween dependency).</summary>
    public class Tw : MonoBehaviour
    {
        class Item
        {
            public object Owner;
            public float Delay, Duration, Time;
            public Action<float> Update;
            public Action Done;
            public Ease Ease;
            public bool Killed;
        }

        static Tw _inst;
        readonly List<Item> _items = new();
        readonly List<Item> _adding = new();

        static Tw Inst
        {
            get
            {
                if (_inst == null)
                {
                    var go = new GameObject("Tweens");
                    DontDestroyOnLoad(go);
                    _inst = go.AddComponent<Tw>();
                }
                return _inst;
            }
        }

        public static void Run(float duration, Action<float> update, Ease ease = Ease.OutQuad, float delay = 0f, Action done = null, object owner = null)
        {
            if (owner != null) Kill(owner);
            Inst._adding.Add(new Item { Owner = owner, Duration = duration, Update = update, Ease = ease, Delay = delay, Done = done });
        }

        public static void Delay(float delay, Action action) => Run(0f, null, Ease.Linear, delay, action);

        public static void Kill(object owner)
        {
            if (_inst == null || owner == null) return;
            foreach (var it in _inst._items) if (Equals(it.Owner, owner)) it.Killed = true;
            foreach (var it in _inst._adding) if (Equals(it.Owner, owner)) it.Killed = true;
        }

        void Update()
        {
            if (_adding.Count > 0)
            {
                _items.AddRange(_adding);
                _adding.Clear();
            }

            float dt = UnityEngine.Time.unscaledDeltaTime;
            for (int i = 0; i < _items.Count; i++)
            {
                var it = _items[i];
                if (it.Killed) continue;
                if (it.Delay > 0f)
                {
                    it.Delay -= dt;
                    if (it.Delay > 0f) continue;
                }

                it.Time += dt;
                float k = it.Duration <= 0f ? 1f : Mathf.Clamp01(it.Time / it.Duration);
                try
                {
                    it.Update?.Invoke(Evaluate(it.Ease, k));
                    if (k >= 1f)
                    {
                        it.Killed = true;
                        it.Done?.Invoke();
                    }
                }
                catch (Exception)
                {
                    it.Killed = true;
                }
            }
            _items.RemoveAll(x => x.Killed);
        }

        public static float Evaluate(Ease e, float k)
        {
            switch (e)
            {
                case Ease.InQuad: return k * k;
                case Ease.OutQuad: return 1f - (1f - k) * (1f - k);
                case Ease.InOutQuad: return k < 0.5f ? 2f * k * k : 1f - Mathf.Pow(-2f * k + 2f, 2f) / 2f;
                case Ease.OutCubic: return 1f - Mathf.Pow(1f - k, 3f);
                case Ease.OutBack:
                {
                    const float c1 = 1.70158f, c3 = c1 + 1f;
                    return 1f + c3 * Mathf.Pow(k - 1f, 3f) + c1 * Mathf.Pow(k - 1f, 2f);
                }
                case Ease.OutElastic:
                {
                    if (k <= 0f) return 0f;
                    if (k >= 1f) return 1f;
                    const float c4 = 2f * Mathf.PI / 3f;
                    return Mathf.Pow(2f, -10f * k) * Mathf.Sin((k * 10f - 0.75f) * c4) + 1f;
                }
                default: return k;
            }
        }

        public static void Punch(Transform t, float amount = 0.2f, float dur = 0.35f, float baseScale = 1f)
        {
            if (t == null) return;
            Run(dur, k =>
            {
                float s = baseScale * (1f + amount * Mathf.Sin(k * Mathf.PI * 3f) * (1f - k));
                t.localScale = new Vector3(s, s, 1f);
            }, Ease.Linear, 0f, () => t.localScale = new Vector3(baseScale, baseScale, 1f), (t, "scale"));
        }

        public static void PopIn(Transform t, float dur = 0.4f, float delay = 0f, float target = 1f)
        {
            if (t == null) return;
            t.localScale = Vector3.zero;
            Run(dur, k => t.localScale = new Vector3(k, k, 1f) * target, Ease.OutBack, delay, null, (t, "scale"));
        }

        public static void Shake(RectTransform t, float amount = 18f, float dur = 0.3f)
        {
            if (t == null) return;
            Vector2 basePos = t.anchoredPosition;
            Run(dur, k => t.anchoredPosition = basePos + new Vector2(Mathf.Sin(k * Mathf.PI * 8f) * amount * (1f - k), 0f),
                Ease.Linear, 0f, () => t.anchoredPosition = basePos, (t, "shake"));
        }
    }
}
