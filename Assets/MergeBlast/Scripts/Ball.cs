using UnityEngine;

namespace MergeBlast
{
    public class Ball
    {
        const int RingSegments = 40;
        static int _ids;

        public int Rank;
        public int Value => 1 << Rank;
        public bool Golden;
        /// <summary>Wildcard: merges with any rank. Only the spawned golden ball has it, not its descendants.</summary>
        public bool Joker;

        public Vector2 Pos, Vel;
        public float R;
        public float Hp, MaxHp;
        public float NoMerge;
        public bool Entered;
        public bool Dead;

        public float Flash, Punch, Squash, Appear;

        public readonly GameObject Go;
        readonly Transform _vis;
        readonly SpriteRenderer _rim, _body, _flash, _shine, _halo;
        readonly TextMesh _label, _labelShadow;
        readonly LineRenderer _ring;
        float _lastRingHp = -1f;
        float _time;

        public Ball(Transform parent)
        {
            int order = 10 + (_ids++ % 300) * 7;
            Go = new GameObject("Ball");
            Go.transform.SetParent(parent, false);
            _vis = new GameObject("Vis").transform;
            _vis.SetParent(Go.transform, false);

            _halo = Sprite(_vis, Art.Glow, order, 2.2f);
            _rim = Sprite(_vis, Art.Circle, order + 1, 1.0f);
            _body = Sprite(_vis, Art.Circle, order + 2, 0.86f);
            _flash = Sprite(_vis, Art.Circle, order + 3, 0.86f);
            _shine = Sprite(_vis, Art.Circle, order + 4, 0.3f);
            _shine.transform.localPosition = new Vector3(-0.18f, 0.2f, 0f);
            _shine.transform.localScale = new Vector3(0.3f, 0.2f, 1f);
            _shine.transform.localRotation = Quaternion.Euler(0, 0, 40f);
            _shine.color = new Color(1f, 1f, 1f, 0.35f);

            var ringGo = new GameObject("Ring");
            ringGo.transform.SetParent(_vis, false);
            _ring = ringGo.AddComponent<LineRenderer>();
            _ring.useWorldSpace = false;
            _ring.sharedMaterial = Art.SpriteMat;
            _ring.sortingOrder = order + 5;
            _ring.numCapVertices = 4;
            _ring.startColor = _ring.endColor = new Color(1f, 1f, 1f, 0.85f);

            _labelShadow = Label(_vis, order + 5, new Color(0f, 0f, 0f, 0.35f));
            _labelShadow.transform.localPosition = new Vector3(0.02f, -0.035f, 0f);
            _label = Label(_vis, order + 6, Color.white);
        }

        static SpriteRenderer Sprite(Transform parent, Sprite s, int order, float scale)
        {
            var go = new GameObject("S");
            go.transform.SetParent(parent, false);
            go.transform.localScale = new Vector3(scale, scale, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            return sr;
        }

        static TextMesh Label(Transform parent, int order, Color c)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            var tm = go.AddComponent<TextMesh>();
            tm.font = Art.Font;
            tm.fontSize = 96;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = c;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Art.Font.material;
            mr.sortingOrder = order;
            return tm;
        }

        public static float Radius(int rank) => 0.36f + 0.13f * rank;

        public void Setup(int rank, bool golden, bool joker, float hpMul)
        {
            Rank = rank;
            Golden = golden;
            Joker = joker;
            R = Radius(rank);
            // Tuned so base DPS (~11×1.35) clears an 8 in ~0.25s and a 16 in ~0.5s.
            MaxHp = Hp = (0.45f + 0.3f * Value) * hpMul;
            Dead = false;
            NoMerge = 0f;
            Flash = Punch = Squash = 0f;
            Appear = 0f;
            _lastRingHp = -1f;

            var c = golden ? Art.Gold : Art.BallColor(rank);
            _body.color = c;
            _rim.color = golden ? Art.GoldDark : Art.Mul(c, 0.62f);
            _flash.color = new Color(1f, 1f, 1f, 0f);
            _halo.enabled = golden;
            _halo.color = Art.A(joker ? Color.white : Art.Gold, joker ? 0.55f : 0.35f);

            string txt = Value.ToString();
            _label.text = _labelShadow.text = txt;
            float cs = 0.05f * (txt.Length <= 2 ? 1f : txt.Length == 3 ? 0.78f : 0.62f);
            _label.characterSize = _labelShadow.characterSize = cs;
            _label.color = golden ? Art.Hex("7A4A00") : Color.white;

            _ring.widthMultiplier = 0.11f * R;
            UpdateRing();
        }

        public void Tick(float dt)
        {
            _time += dt;
            Flash = Mathf.Max(0f, Flash - dt * 9f);
            Punch = Mathf.Max(0f, Punch - dt * 7f);
            Squash = Mathf.MoveTowards(Squash, 0f, dt * 5f);
            Appear = Mathf.Min(1f, Appear + dt * 5f);

            float app = Tw.Evaluate(Ease.OutBack, Appear);
            float p = 1f + Punch * 0.07f;
            float sx = (1f + Squash * 0.22f) * p * app;
            float sy = (1f - Squash * 0.22f) * p * app;
            Go.transform.position = new Vector3(Pos.x, Pos.y, 0f);
            _vis.localScale = new Vector3(2f * R * sx, 2f * R * sy, 1f);
            _vis.localPosition = new Vector3(0f, -Squash * 0.22f * R, 0f);

            _flash.color = new Color(1f, 1f, 1f, Flash * 0.85f);
            if (Golden)
            {
                float pulse = 1f + Mathf.Sin(_time * (Joker ? 9f : 4f)) * 0.08f;
                _halo.transform.localScale = Vector3.one * (Joker ? 2.5f : 2.1f) * pulse;
            }

            if (!Mathf.Approximately(_lastRingHp, Hp)) UpdateRing();
        }

        void UpdateRing()
        {
            _lastRingHp = Hp;
            float frac = Mathf.Clamp01(Hp / MaxHp);
            int n = Mathf.Max(2, Mathf.CeilToInt(RingSegments * frac) + 1);
            _ring.positionCount = n;
            const float r = 0.36f;
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.PI / 2f - (i / (float)(n - 1)) * frac * Mathf.PI * 2f;
                _ring.SetPosition(i, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
            }
            _ring.enabled = frac < 0.999f;
            var c = Golden ? Art.Hex("FFF3C4") : new Color(1f, 1f, 1f, 0.9f);
            _ring.startColor = _ring.endColor = c;
        }

        public void Destroy() => Object.Destroy(Go);
    }
}
