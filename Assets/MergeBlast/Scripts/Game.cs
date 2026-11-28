using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;

namespace MergeBlast
{
    public enum GameState { Menu, Playing, Dying, Won }

    public class Game : MonoBehaviour
    {
        // ---- Tuning ---------------------------------------------------------
        const float FieldHalfW = 4.5f;
        const float Gravity = 19f;
        const float BulletSpeed = 28f;
        const float SplitImmunity = 0.45f;
        const float MergeImmunity = 0.35f;
        const float JokerCoinMul = 3f;

        struct Spawn
        {
            public float T;
            public int Rank;
            public bool Joker;
            /// <summary>Pair of equal balls from both sides on a collision course — a guaranteed merge showcase.</summary>
            public bool Twin;
            public Spawn(float t, int rank, bool joker = false, bool twin = false) { T = t; Rank = rank; Joker = joker; Twin = twin; }
        }

        class Bullet { public Transform T; public Vector2 Pos; public bool Alive; }

        class Particle
        {
            public Transform T; public SpriteRenderer Sr;
            public Vector2 Pos, Vel; public float Life, MaxLife, Size, Grav, Spin, Rot;
            public bool Alive, Shrink;
            public Color Color;
        }

        class Coin
        {
            public Transform T; public Vector2 Pos, Vel, From, Ctrl; public float Timer, FlyT; public bool Flying; public int Value;
        }

        class Floater { public Transform T; public TextMesh Tm, Shadow; public Vector2 Pos; public float Life; public float Scale; }

        public static Game I;

        public GameState State { get; private set; } = GameState.Menu;
        public int RunCoins { get; private set; }
        public int Popped { get; private set; }
        public int Merges { get; private set; }
        public int BestValue { get; private set; }
        public bool LastWin { get; private set; }
        public float Progress => _totalValue <= 0 ? 0f : Mathf.Clamp01(_removedValue / _totalValue);
        public int CurrentWave { get; private set; }

        Camera _cam;
        float _halfH, _floorY, _topY, _aspect;
        Vector3 _camBase;
        Transform _world;
        SpriteRenderer _bg, _floor, _floorLine, _wallL, _wallR;

        Transform _cannon, _barrel, _muzzle;
        SpriteRenderer _muzzleSr;
        float _cannonX, _targetX, _dragStartPointer, _dragStartCannon, _fireCd, _recoil, _muzzleFlash;
        bool _wasPressed, _needRelease, _barrelSide, _touchedOnce;

        readonly List<Ball> _balls = new();
        readonly List<Bullet> _bullets = new();
        readonly List<Particle> _particles = new();
        readonly List<Coin> _coins = new();
        readonly List<Floater> _floaters = new();

        List<Spawn> _wave;
        int _spawnIndex;
        float _time, _hpMul, _fireRate, _damage, _income, _coinAccum;
        float _totalValue, _removedValue;
        float _shake, _hitstop, _slowmo, _endTimer, _hitSfxCd, _coinPitch;
        UI _ui;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I != null) return;
            new GameObject("MergeBlast").AddComponent<Game>();
        }

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None)) light.gameObject.SetActive(false);
            EnsureEventSystem();
            SetupCamera();
            BuildWorld();
            Sfx.Init(gameObject);
            _ui = gameObject.AddComponent<UI>();
            _ui.Build(this);
            CurrentWave = Meta.Wave;
            _ui.ShowStart();
        }

        static void EnsureEventSystem()
        {
            var es = FindAnyObjectByType<EventSystem>();
            if (es == null) es = new GameObject("EventSystem").AddComponent<EventSystem>();
            var legacy = es.GetComponent<StandaloneInputModule>();
            if (legacy != null) Destroy(legacy);
            var module = es.GetComponent<InputSystemUIInputModule>();
            if (module == null) module = es.gameObject.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        void SetupCamera()
        {
            _cam = Camera.main;
            if (_cam == null) _cam = new GameObject("Camera").AddComponent<Camera>();
            _cam.orthographic = true;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = Art.Floor;
            _cam.transform.SetPositionAndRotation(new Vector3(0f, 0f, -10f), Quaternion.identity);
            var data = _cam.GetComponent<UniversalAdditionalCameraData>();
            if (data != null) data.renderPostProcessing = false;
            _camBase = _cam.transform.position;
        }

        void BuildWorld()
        {
            _world = new GameObject("World").transform;
            _bg = MakeSprite(_world, Art.Gradient(Art.Bg, Art.BgBottom), -100);
            _wallL = MakeSprite(_world, Art.Square, -90);
            _wallR = MakeSprite(_world, Art.Square, -90);
            _wallL.color = _wallR.color = Art.A(Art.Floor, 0.85f);
            _floor = MakeSprite(_world, Art.Square, -80);
            _floor.color = Art.Floor;
            _floorLine = MakeSprite(_world, Art.Square, -79);
            _floorLine.color = Art.Hex("6B5BD6");

            var rnd = new System.Random(3);
            for (int i = 0; i < 40; i++)
            {
                var s = MakeSprite(_world, Art.Circle, -95);
                float sz = 0.03f + (float)rnd.NextDouble() * 0.07f;
                s.transform.localScale = Vector3.one * sz;
                s.transform.position = new Vector3(((float)rnd.NextDouble() * 2f - 1f) * FieldHalfW, ((float)rnd.NextDouble() * 2f - 1f) * 10f, 0f);
                s.color = new Color(1f, 1f, 1f, 0.08f + (float)rnd.NextDouble() * 0.15f);
            }

            BuildCannon();
            Layout();
        }

        void BuildCannon()
        {
            _cannon = new GameObject("Cannon").transform;
            _cannon.SetParent(_world, false);

            _barrel = new GameObject("Barrel").transform;
            _barrel.SetParent(_cannon, false);
            for (int i = -1; i <= 1; i += 2)
            {
                var b = MakeSprite(_barrel, Art.WorldRounded, 2000);
                b.drawMode = SpriteDrawMode.Sliced;
                b.size = new Vector2(0.2f, 0.7f);
                b.color = Art.Hex("DDE6FF");
                b.transform.localPosition = new Vector3(i * 0.13f, 0.95f, 0f);
                var tip = MakeSprite(_barrel, Art.WorldRounded, 2001);
                tip.drawMode = SpriteDrawMode.Sliced;
                tip.size = new Vector2(0.26f, 0.14f);
                tip.color = Art.Hex("FF8A3D");
                tip.transform.localPosition = new Vector3(i * 0.13f, 1.27f, 0f);
            }

            var body = MakeSprite(_cannon, Art.WorldRounded, 2002);
            body.drawMode = SpriteDrawMode.Sliced;
            body.size = new Vector2(1.05f, 0.62f);
            body.color = Art.Hex("4C8DFF");
            body.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            var bodyTop = MakeSprite(_cannon, Art.WorldRounded, 2003);
            bodyTop.drawMode = SpriteDrawMode.Sliced;
            bodyTop.size = new Vector2(0.85f, 0.18f);
            bodyTop.color = Art.Hex("8DB6FF");
            bodyTop.transform.localPosition = new Vector3(0f, 0.7f, 0f);

            for (int i = -1; i <= 1; i += 2)
            {
                var w = MakeSprite(_cannon, Art.Circle, 2004);
                w.transform.localScale = Vector3.one * 0.42f;
                w.transform.localPosition = new Vector3(i * 0.32f, 0.21f, 0f);
                w.color = Art.Hex("2A2550");
                var hub = MakeSprite(_cannon, Art.Circle, 2005);
                hub.transform.localScale = Vector3.one * 0.16f;
                hub.transform.localPosition = new Vector3(i * 0.32f, 0.21f, 0f);
                hub.color = Art.Hex("A9A3E0");
            }

            _muzzle = new GameObject("Muzzle").transform;
            _muzzle.SetParent(_cannon, false);
            _muzzle.localPosition = new Vector3(0f, 1.35f, 0f);
            _muzzleSr = MakeSprite(_muzzle, Art.Glow, 2006);
            _muzzleSr.color = Art.A(Art.Hex("FFE07A"), 0f);
            _muzzleSr.transform.localScale = Vector3.one * 1.1f;
        }

        void Layout()
        {
            _aspect = _cam.aspect;
            float size = Mathf.Max(FieldHalfW / _aspect, 8f);
            _cam.orthographicSize = size;
            _halfH = size;
            _floorY = -_halfH + 2.3f;
            _topY = _halfH - 1.9f;
            float halfScreenW = size * _aspect;

            // Gradient sprite is 1 x 64 units, Square is 1 x 1 unit.
            _bg.transform.localScale = new Vector3(halfScreenW * 2f + 1f, _halfH * 2f / 64f + 0.1f, 1f);
            _bg.transform.position = Vector3.zero;

            _floor.transform.position = new Vector3(0f, (_floorY - _halfH) / 2f, 0f);
            _floor.transform.localScale = new Vector3(halfScreenW * 2f + 1f, _floorY + _halfH + 0.05f, 1f);
            _floorLine.transform.position = new Vector3(0f, _floorY - 0.04f, 0f);
            _floorLine.transform.localScale = new Vector3(halfScreenW * 2f + 1f, 0.08f, 1f);

            float wallW = Mathf.Max(0f, halfScreenW - FieldHalfW);
            _wallL.enabled = _wallR.enabled = wallW > 0.01f;
            _wallL.transform.position = new Vector3(-FieldHalfW - wallW / 2f, 0f, 0f);
            _wallR.transform.position = new Vector3(FieldHalfW + wallW / 2f, 0f, 0f);
            _wallL.transform.localScale = _wallR.transform.localScale = new Vector3(wallW, _halfH * 2f, 1f);

            _cannon.position = new Vector3(_cannonX, _floorY, 0f);
        }

        static SpriteRenderer MakeSprite(Transform parent, Sprite s, int order)
        {
            var go = new GameObject("S");
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            return sr;
        }

        // ---- Run lifecycle ---------------------------------------------------

        public void StartRun()
        {
            ClearField();
            CurrentWave = Meta.Wave;
            _wave = BuildWave(CurrentWave);
            _hpMul = 1f + 0.08f * CurrentWave;
            _spawnIndex = 0;
            _time = 0f;
            _totalValue = 0f;
            foreach (var s in _wave) _totalValue += 1 << s.Rank;
            _removedValue = 0f;
            RunCoins = Popped = Merges = 0;
            BestValue = 0;
            _coinAccum = 0f;
            _fireRate = Meta.FireRate();
            _damage = Meta.Damage();
            _income = Meta.Income();
            _cannonX = _targetX = 0f;
            _cannon.localScale = Vector3.one;
            _cannon.gameObject.SetActive(true);
            _needRelease = true;
            _touchedOnce = false;
            _slowmo = 0f;
            Time.timeScale = 1f;
            State = GameState.Playing;
            _ui.ShowHud();
        }

        void ClearField()
        {
            foreach (var b in _balls) b.Destroy();
            _balls.Clear();
            foreach (var b in _bullets) { b.Alive = false; b.T.gameObject.SetActive(false); }
            foreach (var c in _coins) Destroy(c.T.gameObject);
            _coins.Clear();
        }

        static List<Spawn> BuildWave(int w)
        {
            // Wave 0 is an easy, fast tutorial: max rank 4 (16), and the merge is shown early, on harmless 4s.
            if (w <= 0)
            {
                return new List<Spawn>
                {
                    new(1.0f, 2),                       // warm-up 4
                    new(4.0f, 2, twin: true),           // 4 + 4 collide mid-air → 8: merge showcase
                    new(9.0f, 3),
                    new(13f, 2, true),                  // first joker
                    new(17f, 4),                        // first 16, alone
                    new(23f, 3, twin: true),            // 8 + 8 threat, now player knows the rule
                    new(29f, 3),
                    new(33f, 2, true),
                    new(37f, 4),
                    new(43f, 3), new(44f, 2),
                };
            }

            int up = Mathf.Min(w / 2, 3);
            var list = new List<Spawn>
            {
                new(1.0f, 3),
                new(5f, 4),
                new(10f, 3, twin: true),
                new(15f, 2, true),
                new(20f, 4 + (up > 0 ? 1 : 0)),
                new(26f, 4),
                new(31f, 3, twin: true),
                new(36f, 2, true),
                new(41f, 5),                            // first 32 appears from wave 1
                new(47f, 4),
            };
            if (w >= 2) list.Add(new Spawn(52f, 5 + up));
            if (w >= 3) list.Add(new Spawn(55f, 4, twin: true));
            if (w >= 4) list.Add(new Spawn(58f, 6));
            return list;
        }

        void Update()
        {
            float udt = Time.unscaledDeltaTime;
            if (!Mathf.Approximately(_cam.aspect, _aspect)) Layout();

            if (_hitstop > 0f) _hitstop -= udt;
            if (_slowmo > 0f) _slowmo -= udt;
            Time.timeScale = _hitstop > 0f ? 0.05f : _slowmo > 0f ? 0.3f : 1f;

            float dt = Time.deltaTime;
            if (State == GameState.Playing)
            {
                UpdateInput(dt);
                UpdateSpawns(dt);
                UpdateBullets(dt);
                UpdateBalls(dt);
                CheckMerges();
                CheckCannonHit();
                CheckWin();
            }
            else if (State == GameState.Menu)
            {
                _cannon.position = new Vector3(_cannonX, _floorY + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f)) * 0.08f, 0f);
                UpdateBalls(dt);
            }
            else
            {
                UpdateBalls(dt);
                UpdateBullets(dt);
                _endTimer -= udt;
                if (_endTimer <= 0f) FinishRun();
            }

            UpdateCannonVisual(dt);
            UpdateParticles(dt);
            UpdateCoins(dt);
            UpdateFloaters(dt);
            UpdateShake(udt);
            _hitSfxCd -= udt;
            _coinPitch = Mathf.MoveTowards(_coinPitch, 0f, udt * 0.6f);
        }

        // ---- Input & cannon --------------------------------------------------

        void UpdateInput(float dt)
        {
            var p = Pointer.current;
            bool pressed = p != null && p.press.isPressed;
            if (_needRelease)
            {
                if (!pressed) _needRelease = false;
                pressed = false;
            }

            if (pressed)
            {
                float wx = _cam.ScreenToWorldPoint(p.position.ReadValue()).x;
                if (!_wasPressed)
                {
                    _dragStartPointer = wx;
                    _dragStartCannon = _targetX;
                    if (!_touchedOnce) { _touchedOnce = true; _ui.HideHint(); }
                }
                _targetX = Mathf.Clamp(_dragStartCannon + (wx - _dragStartPointer) * 1.3f, -FieldHalfW + 0.6f, FieldHalfW - 0.6f);
            }
            _wasPressed = pressed;

            _cannonX = Mathf.Lerp(_cannonX, _targetX, 1f - Mathf.Exp(-dt * 30f));

            _fireCd -= dt;
            if (pressed)
            {
                int guard = 0;
                while (_fireCd <= 0f && guard++ < 3)
                {
                    Fire();
                    _fireCd += 1f / _fireRate;
                }
            }
            else _fireCd = Mathf.Max(_fireCd, 0f);
        }

        void Fire()
        {
            _barrelSide = !_barrelSide;
            var pos = new Vector2(_cannonX + (_barrelSide ? 0.13f : -0.13f), _floorY + 1.3f);
            var b = GetBullet();
            b.Pos = pos;
            b.Alive = true;
            b.T.gameObject.SetActive(true);
            b.T.position = pos;
            _recoil = 1f;
            _muzzleFlash = 1f;
            Sfx.PlayVar(Sfx.Shoot, 0.25f, 0.12f);
        }

        Bullet GetBullet()
        {
            foreach (var b in _bullets) if (!b.Alive) return b;
            var sr = MakeSprite(_world, Art.Capsule, 1500);
            sr.color = Art.Hex("FFF3B0");
            sr.transform.localScale = new Vector3(0.32f, 0.5f, 1f);
            var glow = MakeSprite(sr.transform, Art.Glow, 1499);
            glow.color = Art.A(Art.Hex("FFC83D"), 0.5f);
            glow.transform.localScale = new Vector3(1.6f, 1.2f, 1f);
            var nb = new Bullet { T = sr.transform };
            _bullets.Add(nb);
            return nb;
        }

        void UpdateCannonVisual(float dt)
        {
            if (State != GameState.Menu) _cannon.position = new Vector3(_cannonX, _floorY, 0f);
            _recoil = Mathf.MoveTowards(_recoil, 0f, dt * 12f);
            _muzzleFlash = Mathf.MoveTowards(_muzzleFlash, 0f, dt * 14f);
            _barrel.localPosition = new Vector3(0f, -_recoil * 0.08f, 0f);
            _muzzleSr.color = Art.A(Art.Hex("FFE07A"), _muzzleFlash * 0.7f);
            float tilt = Mathf.Clamp((_targetX - _cannonX) * -8f, -10f, 10f);
            _cannon.localRotation = Quaternion.Euler(0f, 0f, tilt);
        }

        // ---- Spawning ------------------------------------------------------

        void UpdateSpawns(float dt)
        {
            if (_spawnIndex >= _wave.Count) return;

            // Don't pile on while the field is already busy — stretches the wave for struggling players.
            int maxBalls = CurrentWave == 0 ? 4 : 5;
            float mass = 0f;
            for (int i = 0; i < _balls.Count; i++) mass += _balls[i].Value;
            float maxMass = CurrentWave == 0 ? 28f : 44f;
            bool crowded = _balls.Count >= maxBalls || mass >= maxMass;

            if (!crowded || _balls.Count == 0) _time += dt;

            // Keep the pace: if the field is clear, pull the next spawn forward.
            if (_balls.Count == 0 && _wave[_spawnIndex].T - _time > 1.0f) _time = _wave[_spawnIndex].T - 1.0f;

            if (crowded && _balls.Count > 0) return;

            while (_spawnIndex < _wave.Count && _wave[_spawnIndex].T <= _time)
            {
                var s = _wave[_spawnIndex++];
                int side = Random.value < 0.5f ? -1 : 1;
                float r = Ball.Radius(s.Rank);
                if (s.Twin)
                {
                    // Mirrored pair, same height and speed: they meet exactly at the centre in ~1.5 s.
                    float y = _topY - r - 0.4f;
                    for (int k = -1; k <= 1; k += 2)
                    {
                        var t = CreateBall(s.Rank, false, false, new Vector2(k * (FieldHalfW + r), y), new Vector2(-k * 3.2f, 0f));
                        t.Entered = false;
                        t.Appear = 1f;
                    }
                    break;
                }
                var b = CreateBall(s.Rank, s.Joker, s.Joker,
                    new Vector2(side * (FieldHalfW + r), _topY - r - Random.Range(0.3f, 2.2f)),
                    new Vector2(-side * HorizontalSpeed(s.Rank), 1.5f));
                b.Entered = false;
                b.Appear = 1f;
                if (s.Joker) SpawnFloater(new Vector2(-side * 1.2f, _topY - 2.5f), "ЗОЛОТОЙ ДЖОКЕР!", Art.Gold, 1.1f);
                // One spawn per frame so crowded check can catch up after twins.
                break;
            }
        }

        static float HorizontalSpeed(int rank) => Mathf.Max(1.2f, 2.3f - 0.12f * rank);

        Ball CreateBall(int rank, bool golden, bool joker, Vector2 pos, Vector2 vel)
        {
            var b = new Ball(_world);
            b.Setup(rank, golden, joker, _hpMul);
            b.Pos = pos;
            b.Vel = vel;
            b.Entered = true;
            _balls.Add(b);
            BestValue = Mathf.Max(BestValue, b.Value);
            b.Tick(0f);
            return b;
        }

        // ---- Simulation ----------------------------------------------------

        void UpdateBalls(float dt)
        {
            for (int i = 0; i < _balls.Count; i++)
            {
                var b = _balls[i];
                b.NoMerge -= dt;
                b.Vel.y -= Gravity * dt;
                b.Pos += b.Vel * dt;

                if (!b.Entered)
                {
                    if (Mathf.Abs(b.Pos.x) <= FieldHalfW - b.R) b.Entered = true;
                }
                else
                {
                    if (b.Pos.x < -FieldHalfW + b.R) { b.Pos.x = -FieldHalfW + b.R; b.Vel.x = Mathf.Abs(b.Vel.x); }
                    if (b.Pos.x > FieldHalfW - b.R) { b.Pos.x = FieldHalfW - b.R; b.Vel.x = -Mathf.Abs(b.Vel.x); }
                    if (b.Pos.y > _topY - b.R) { b.Pos.y = _topY - b.R; b.Vel.y = -Mathf.Abs(b.Vel.y) * 0.5f; }
                }

                if (b.Pos.y < _floorY + b.R)
                {
                    b.Pos.y = _floorY + b.R;
                    b.Vel.y = BounceSpeed(b);
                    b.Squash = 1f;
                    if (b.Rank >= 4) _shake = Mathf.Max(_shake, 0.06f * (b.Rank - 3));
                    for (int k = 0; k < 4; k++)
                        SpawnParticle(new Vector2(b.Pos.x + Random.Range(-b.R, b.R), _floorY + 0.05f),
                            new Vector2(Random.Range(-2f, 2f), Random.Range(0.5f, 2f)), Art.A(Art.TextDim, 0.6f), 0.12f, 0.35f, 4f);
                    if (State == GameState.Playing) Sfx.PlayVar(Sfx.Bounce, 0.2f + 0.05f * b.Rank, 0.1f);
                }
                b.Tick(dt);
            }
        }

        float BounceSpeed(Ball b)
        {
            // Apex as a fraction of the play field so tall phones get tall arcs too: 2 → ~55%, 16 → ~73%.
            float field = _topY - _floorY;
            float h = field * (0.49f + 0.06f * b.Rank);
            h = Mathf.Min(h, field - 2f * b.R - 0.3f);
            return Mathf.Sqrt(2f * Gravity * h);
        }

        void UpdateBullets(float dt)
        {
            foreach (var bu in _bullets)
            {
                if (!bu.Alive) continue;
                bu.Pos.y += BulletSpeed * dt;
                bu.T.position = bu.Pos;
                if (bu.Pos.y > _halfH + 1f) { Kill(bu); continue; }
                if (State != GameState.Playing) continue;

                for (int i = 0; i < _balls.Count; i++)
                {
                    var b = _balls[i];
                    if ((bu.Pos - b.Pos).sqrMagnitude < b.R * b.R)
                    {
                        Kill(bu);
                        HitBall(b, bu.Pos);
                        break;
                    }
                }
            }
        }

        static void Kill(Bullet b) { b.Alive = false; b.T.gameObject.SetActive(false); }

        void HitBall(Ball b, Vector2 at)
        {
            b.Hp -= _damage;
            b.Flash = 1f;
            b.Punch = 1f;
            var c = b.Golden ? Art.Gold : Art.BallColor(b.Rank);
            for (int k = 0; k < 2; k++)
                SpawnParticle(at, new Vector2(Random.Range(-3f, 3f), Random.Range(-1f, -4f)), c, 0.14f, 0.25f, 0f);
            if (_hitSfxCd <= 0f)
            {
                _hitSfxCd = 0.045f;
                Sfx.PlayVar(Sfx.Hit, 0.35f, 0.15f);
            }
            if (b.Hp <= 0f) BreakBall(b);
        }

        void BreakBall(Ball b)
        {
            _balls.Remove(b);
            var c = b.Golden ? Art.Gold : Art.BallColor(b.Rank);
            Burst(b.Pos, c, 8 + b.Rank * 3, 2.5f + b.Rank * 0.6f);
            Shockwave(b.Pos, c, b.R * 2.6f);

            if (b.Rank == 1)
            {
                Popped++;
                _removedValue += b.Value;
                Sfx.PlayVar(Sfx.Pop, 0.55f, 0.12f);
                DropCoins(b.Pos, 1f * (b.Golden ? JokerCoinMul : 1f));
            }
            else
            {
                Popped++;
                Sfx.Play(Sfx.Split, 0.6f, Mathf.Lerp(1.3f, 0.7f, b.Rank / 7f));
                _shake = Mathf.Max(_shake, 0.12f + 0.04f * b.Rank);
                if (b.Rank >= 4) _hitstop = 0.035f;
                // Boomerang split: the half heading to the nearer wall is fast, bounces back and
                // catches its slow twin in ~2 s — the merge threat arises naturally from every split.
                float hr = Ball.Radius(b.Rank - 1);
                int toWall = b.Pos.x >= 0f ? 1 : -1;
                for (int s = -1; s <= 1; s += 2)
                {
                    bool fast = s == toWall;
                    var h = CreateBall(b.Rank - 1, b.Golden, false,
                        new Vector2(Mathf.Clamp(b.Pos.x + s * hr * 0.6f, -FieldHalfW + hr, FieldHalfW - hr), b.Pos.y),
                        new Vector2(s * (fast ? 3.0f : 0.7f), fast ? 8f : 9.5f));
                    h.NoMerge = SplitImmunity;
                    h.Appear = 0.4f;
                }
                if (b.Rank >= 3) DropCoins(b.Pos, 1f * (b.Golden ? JokerCoinMul : 1f));
            }
            b.Destroy();
        }

        void CheckMerges()
        {
            for (int i = 0; i < _balls.Count; i++)
            {
                var a = _balls[i];
                if (a.NoMerge > 0f || !a.Entered) continue;
                for (int j = i + 1; j < _balls.Count; j++)
                {
                    var b = _balls[j];
                    if (b.NoMerge > 0f || !b.Entered) continue;
                    if (a.Rank != b.Rank && !a.Joker && !b.Joker) continue;
                    float rr = (a.R + b.R) * 0.85f;
                    if ((a.Pos - b.Pos).sqrMagnitude > rr * rr) continue;
                    MergeBalls(a, b);
                    return; // list changed; continue next frame
                }
            }
        }

        void MergeBalls(Ball a, Ball b)
        {
            int rank = Mathf.Max(a.Rank, b.Rank) + 1;
            bool golden = a.Golden || b.Golden;
            float wa = a.R * a.R, wb = b.R * b.R;
            var pos = (a.Pos * wa + b.Pos * wb) / (wa + wb);
            float vx = (a.Vel.x * wa + b.Vel.x * wb) / (wa + wb);
            if (Mathf.Abs(vx) < 0.8f) vx = (Random.value < 0.5f ? -1f : 1f) * HorizontalSpeed(rank);
            float r = Ball.Radius(rank);
            pos.x = Mathf.Clamp(pos.x, -FieldHalfW + r, FieldHalfW - r);
            pos.y = Mathf.Max(pos.y, _floorY + r);

            _totalValue += (1 << rank) - a.Value - b.Value;
            _balls.Remove(a);
            _balls.Remove(b);
            a.Destroy();
            b.Destroy();

            int va = a.Value, vb = b.Value;
            bool firstMerge = Merges == 0;
            var m = CreateBall(rank, golden, false, pos, new Vector2(vx, 9f));
            m.NoMerge = MergeImmunity;
            m.Appear = 0.3f;
            m.Punch = 1f;
            m.Flash = 1f;
            Merges++;

            var c = golden ? Art.Gold : Art.Red;
            Shockwave(pos, c, r * 4f);
            Burst(pos, c, 18, 5f);
            _shake = Mathf.Max(_shake, 0.45f);
            _hitstop = 0.06f;
            Sfx.Play(Sfx.Merge, 0.8f, 1f);
            if (golden) Sfx.Play(Sfx.Coin, 0.5f, 0.8f);
            SpawnFloater(pos + Vector2.up * (r + 0.4f), golden ? $"ЗОЛОТО {m.Value}!" : $"{va} + {vb} = {m.Value}!", golden ? Art.Gold : Art.Red, firstMerge ? 1.4f : 1f);
            if (firstMerge)
            {
                // Spotlight the first merge of the run so the rule reads even in a 30 s video.
                _slowmo = 0.6f;
                SpawnFloater(pos + Vector2.up * (r + 1.4f), "СЛИЯНИЕ!", Color.white, 1.1f);
            }
            Vibrate();
        }

        void CheckCannonHit()
        {
            // Slightly forgiving hitbox: grazing the barrel tips shouldn't kill.
            float hw = 0.45f, bottom = _floorY, top = _floorY + 1.0f;
            foreach (var b in _balls)
            {
                float cx = Mathf.Clamp(b.Pos.x, _cannonX - hw, _cannonX + hw);
                float cy = Mathf.Clamp(b.Pos.y, bottom, top);
                float dx = b.Pos.x - cx, dy = b.Pos.y - cy;
                float rr = b.R * 0.8f;
                if (dx * dx + dy * dy < rr * rr)
                {
                    Die();
                    return;
                }
            }
        }

        void CheckWin()
        {
            if (_spawnIndex < _wave.Count || _balls.Count > 0) return;
            State = GameState.Won;
            LastWin = true;
            _endTimer = 1.4f;
            Sfx.Play(Sfx.Win, 0.7f);
            for (int i = 0; i < 70; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                var p = SpawnParticle(new Vector2(side * FieldHalfW, _floorY),
                    new Vector2(-side * Random.Range(2f, 7f), Random.Range(9f, 16f)),
                    Art.BallColor(Random.Range(1, 9)), Random.Range(0.12f, 0.22f), Random.Range(1.2f, 2f), 9f);
                if (p != null) { p.Shrink = false; p.Spin = Random.Range(-600f, 600f); p.Sr.sprite = Art.Square; }
            }
            _ui.HideHud();
        }

        void Die()
        {
            State = GameState.Dying;
            LastWin = false;
            _endTimer = 1.5f;
            _slowmo = 0.9f;
            _shake = 1f;
            Burst(_cannon.position + Vector3.up * 0.5f, Art.Hex("FF8A3D"), 40, 8f);
            Burst(_cannon.position + Vector3.up * 0.5f, Art.Hex("4C8DFF"), 20, 5f);
            Shockwave(_cannon.position + Vector3.up * 0.5f, Color.white, 6f);
            Sfx.Play(Sfx.Boom, 0.9f);
            Sfx.Play(Sfx.Lose, 0.6f);
            Vibrate();
            _cannon.gameObject.SetActive(false);
            foreach (var bu in _bullets) if (bu.Alive) Kill(bu);
            _ui.FlashScreen(Art.Red);
            _ui.HideHud();
        }

        void FinishRun()
        {
            // Credit coins still in flight so nothing is lost by the screen switch.
            foreach (var c in _coins) { RunCoins += c.Value; Destroy(c.T.gameObject); }
            _coins.Clear();
            Time.timeScale = 1f;
            _slowmo = _hitstop = 0f;
            State = GameState.Menu;
            int bonus = LastWin ? 30 + 8 * CurrentWave : 0;
            int stars = !LastWin ? 0 : Merges == 0 ? 3 : Merges <= 2 ? 2 : 1;
            if (LastWin) Meta.Wave = CurrentWave + 1;
            int before = Meta.Coins;
            Meta.Coins = before + RunCoins + bonus;
            _ui.ShowResults(new UI.ResultData
            {
                Win = LastWin,
                Coins = RunCoins,
                Bonus = bonus,
                Stars = stars,
                Popped = Popped,
                Merges = Merges,
                BestValue = BestValue,
                Progress = Progress,
                Wave = CurrentWave,
                TotalBefore = before,
            });
            _cannon.gameObject.SetActive(true);
            _cannon.localScale = Vector3.one;
        }

        // ---- Coins -----------------------------------------------------------

        void DropCoins(Vector2 pos, float amount)
        {
            _coinAccum += amount * _income;
            int n = Mathf.FloorToInt(_coinAccum);
            if (n <= 0) return;
            _coinAccum -= n;
            int visuals = Mathf.Min(n, 5);
            for (int i = 0; i < visuals; i++)
            {
                int value = n / visuals + (i < n % visuals ? 1 : 0);
                var sr = MakeSprite(_world, Art.Coin, 3000);
                sr.transform.localScale = Vector3.one * 0.42f;
                _coins.Add(new Coin
                {
                    T = sr.transform,
                    Pos = pos,
                    Vel = new Vector2(Random.Range(-3f, 3f), Random.Range(4f, 8f)),
                    Timer = Random.Range(0.3f, 0.45f),
                    Value = value,
                });
            }
        }

        void UpdateCoins(float dt)
        {
            if (_coins.Count == 0) return;
            Vector3 targetScreen = _ui.CoinTargetScreen;
            targetScreen.z = 10f;
            Vector2 target = _cam.ScreenToWorldPoint(targetScreen);
            float udt = Time.unscaledDeltaTime;

            for (int i = _coins.Count - 1; i >= 0; i--)
            {
                var c = _coins[i];
                if (!c.Flying)
                {
                    c.Vel.y -= 20f * dt;
                    c.Pos += c.Vel * dt;
                    c.Timer -= dt;
                    if (c.Timer <= 0f)
                    {
                        c.Flying = true;
                        c.From = c.Pos;
                        c.Ctrl = c.Pos + new Vector2(Random.Range(-2.5f, 2.5f), Random.Range(-1f, 1.5f));
                    }
                }
                else
                {
                    c.FlyT += udt / 0.55f;
                    float k = Tw.Evaluate(Ease.InQuad, Mathf.Clamp01(c.FlyT));
                    var a = Vector2.Lerp(c.From, c.Ctrl, k);
                    var b = Vector2.Lerp(c.Ctrl, target, k);
                    c.Pos = Vector2.Lerp(a, b, k);
                    if (c.FlyT >= 1f)
                    {
                        RunCoins += c.Value;
                        _coinPitch = Mathf.Min(_coinPitch + 0.04f, 0.6f);
                        Sfx.Play(Sfx.Coin, 0.35f, 1f + _coinPitch);
                        _ui.OnRunCoinArrived(RunCoins);
                        Destroy(c.T.gameObject);
                        _coins.RemoveAt(i);
                        continue;
                    }
                }
                c.T.position = c.Pos;
                float s = 0.42f * (c.Flying ? Mathf.Lerp(1f, 0.7f, c.FlyT) : 1f);
                c.T.localScale = new Vector3(s * Mathf.Abs(Mathf.Cos(Time.time * 8f + i)), s, 1f);
            }
        }

        // ---- FX ----------------------------------------------------------------

        Particle SpawnParticle(Vector2 pos, Vector2 vel, Color c, float size, float life, float grav)
        {
            Particle p = null;
            foreach (var q in _particles) if (!q.Alive) { p = q; break; }
            if (p == null)
            {
                if (_particles.Count > 400) return null;
                var sr = MakeSprite(_world, Art.Circle, 2500);
                p = new Particle { T = sr.transform, Sr = sr };
                _particles.Add(p);
            }
            p.Sr.sprite = Art.Circle;
            p.Pos = pos; p.Vel = vel; p.Color = c; p.Size = size; p.Life = p.MaxLife = life; p.Grav = grav;
            p.Alive = true; p.Shrink = true; p.Spin = 0f; p.Rot = Random.Range(0f, 360f);
            p.T.gameObject.SetActive(true);
            return p;
        }

        void Burst(Vector2 pos, Color c, int count, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                var dir = Random.insideUnitCircle.normalized * Random.Range(0.3f, 1f) * speed;
                SpawnParticle(pos, dir, i % 4 == 0 ? Color.white : c, Random.Range(0.1f, 0.26f), Random.Range(0.3f, 0.6f), 6f);
            }
        }

        void Shockwave(Vector2 pos, Color c, float size)
        {
            var p = SpawnParticle(pos, Vector2.zero, c, size, 0.35f, 0f);
            if (p == null) return;
            p.Sr.sprite = Art.Ring;
            p.Shrink = false;
        }

        void UpdateParticles(float dt)
        {
            foreach (var p in _particles)
            {
                if (!p.Alive) continue;
                p.Life -= dt;
                if (p.Life <= 0f) { p.Alive = false; p.T.gameObject.SetActive(false); continue; }
                p.Vel.y -= p.Grav * dt;
                p.Vel *= 1f - dt * 1.5f;
                p.Pos += p.Vel * dt;
                p.Rot += p.Spin * dt;
                float k = p.Life / p.MaxLife;
                float s = p.Sr.sprite == Art.Ring ? p.Size * (1f - k * k) : p.Shrink ? p.Size * k : p.Size;
                p.T.position = p.Pos;
                p.T.localScale = new Vector3(s, s, 1f);
                p.T.localRotation = Quaternion.Euler(0f, 0f, p.Rot);
                p.Sr.color = Art.A(p.Color, p.Sr.sprite == Art.Ring ? k : Mathf.Min(1f, k * 2f));
            }
        }

        void SpawnFloater(Vector2 pos, string text, Color c, float scale)
        {
            var go = new GameObject("Floater");
            go.transform.SetParent(_world, false);
            var f = new Floater { T = go.transform, Pos = pos, Life = 1.1f, Scale = scale };
            f.Shadow = MakeText(go.transform, text, new Color(0f, 0f, 0f, 0.6f), 3500);
            f.Shadow.transform.localPosition = new Vector3(0.04f, -0.06f, 0f);
            f.Tm = MakeText(go.transform, text, c, 3501);
            f.Pos.x = Mathf.Clamp(f.Pos.x, -FieldHalfW + 1.8f * scale, FieldHalfW - 1.8f * scale);
            _floaters.Add(f);
        }

        static TextMesh MakeText(Transform parent, string text, Color c, int order)
        {
            var go = new GameObject("T");
            go.transform.SetParent(parent, false);
            var tm = go.AddComponent<TextMesh>();
            tm.font = Art.Font;
            tm.fontSize = 80;
            tm.characterSize = 0.06f;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.text = text;
            tm.color = c;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Art.Font.material;
            mr.sortingOrder = order;
            return tm;
        }

        void UpdateFloaters(float dt)
        {
            float udt = Time.unscaledDeltaTime;
            for (int i = _floaters.Count - 1; i >= 0; i--)
            {
                var f = _floaters[i];
                f.Life -= udt;
                if (f.Life <= 0f) { Destroy(f.T.gameObject); _floaters.RemoveAt(i); continue; }
                float age = 1.1f - f.Life;
                f.Pos.y += udt * 1.2f;
                float s = f.Scale * Tw.Evaluate(Ease.OutBack, Mathf.Clamp01(age / 0.25f));
                f.T.position = f.Pos;
                f.T.localScale = new Vector3(s, s, 1f);
                float a = Mathf.Clamp01(f.Life / 0.3f);
                f.Tm.color = Art.A(f.Tm.color, a);
                f.Shadow.color = new Color(0f, 0f, 0f, 0.6f * a);
            }
        }

        void UpdateShake(float udt)
        {
            _shake = Mathf.MoveTowards(_shake, 0f, udt * 2.2f);
            float s = _shake * _shake * 0.5f;
            _cam.transform.position = _camBase + new Vector3(Random.Range(-s, s), Random.Range(-s, s), 0f);
        }

        static void Vibrate()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
        }
    }
}
