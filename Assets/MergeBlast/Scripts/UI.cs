using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MergeBlast
{
    public class UI : MonoBehaviour
    {
        public class ResultData
        {
            public bool Win;
            public int Coins, Bonus, Stars, Popped, Merges, BestValue, Wave, TotalBefore;
            public float Progress;
        }

        static readonly Vector2 C = new(0.5f, 0.5f);
        static readonly Vector2 Top = new(0.5f, 1f);
        static readonly Vector2 Bottom = new(0.5f, 0f);
        const float ProgressW = 480f;

        Game _g;
        Canvas _canvas;
        CanvasScaler _scaler;
        RectTransform _root, _start, _hud, _results, _meta, _overlay;
        Image _flash;

        // Global coin badge
        RectTransform _badge, _badgeIcon;
        Text _badgeText;
        int _shownTotal;

        // Start
        Text _startWave;
        GameObject _startDot;
        RectTransform _title1, _title2, _ruleCard;
        ChunkyButton _playBtn, _startUpBtn;

        // HUD
        Image _progressFill;
        RectTransform _progressBg;
        Text _hudWave, _runCoinsText;
        RectTransform _runCoinIcon, _runCoinPill, _hint, _hintHand;
        readonly Image[] _hudStars = new Image[3];
        int _shownMerges;
        float _shownProgress;

        // Results
        RectTransform _resPanel, _resRewardBox;
        Text _resTitle, _resSub, _resReward, _resBonus;
        Text[] _resStatLabels = new Text[3], _resStatValues = new Text[3];
        readonly Image[] _resStars = new Image[3];
        ChunkyButton _resAgain, _resUpgrade;
        GameObject _resUpDot;

        // Meta
        class Card
        {
            public Upgrade U;
            public RectTransform Root;
            public Text Stat;
            public Image[] Pips;
            public ChunkyButton Buy;
            public Image BuyCoin;
        }
        readonly List<Card> _cards = new();
        RectTransform _metaTitle;
        ChunkyButton _fightBtn;
        Text _metaWave;

        public Vector3 CoinTargetScreen => _runCoinIcon.position;

        public void Build(Game g)
        {
            _g = g;
            var cgo = new GameObject("Canvas", typeof(RectTransform));
            cgo.transform.SetParent(transform, false);
            _canvas = cgo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;
            _scaler = cgo.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.referenceResolution = new Vector2(1080f, 1920f);
            _scaler.matchWidthOrHeight = 0f;
            cgo.AddComponent<GraphicRaycaster>();

            _flash = K.Img(cgo.transform, Art.Square, new Color(1f, 1f, 1f, 0f), C, Vector2.zero, Vector2.zero);
            K.Stretch(_flash.rectTransform);

            _root = K.Stretch(K.Rect("Safe", cgo.transform));
            _root.gameObject.AddComponent<SafeArea>();

            _start = MakeScreen("Start");
            _hud = MakeScreen("Hud");
            _results = MakeScreen("Results");
            _meta = MakeScreen("Meta");
            _overlay = K.Stretch(K.Rect("Overlay", _root));

            BuildBadge();
            BuildStart();
            BuildHud();
            BuildResults();
            BuildMeta();

            _shownTotal = Meta.Coins;
            _badgeText.text = _shownTotal.ToString();
        }

        void Update()
        {
            var cam = Camera.main;
            float aspect = cam != null ? cam.aspect : 0.56f;
            _scaler.matchWidthOrHeight = aspect < 0.7f ? 0f : 1f;

            if (_hud.gameObject.activeSelf)
            {
                _shownProgress = Mathf.MoveTowards(_shownProgress, _g.Progress, Time.unscaledDeltaTime * 0.8f);
                float w = Mathf.Max(56f, (ProgressW - 8f) * _shownProgress);
                _progressFill.rectTransform.sizeDelta = new Vector2(w, 48f);
                _progressFill.enabled = _shownProgress > 0.005f;
                if (_g.Merges != _shownMerges) OnMerge(_g.Merges);
            }
        }

        RectTransform MakeScreen(string name)
        {
            var rt = K.Stretch(K.Rect(name, _root));
            rt.gameObject.AddComponent<CanvasGroup>();
            rt.gameObject.SetActive(false);
            return rt;
        }

        void Show(RectTransform screen)
        {
            foreach (var s in new[] { _start, _hud, _results, _meta }) s.gameObject.SetActive(s == screen);
            foreach (Transform child in _overlay) Destroy(child.gameObject);
            var cg = screen.GetComponent<CanvasGroup>();
            cg.alpha = 0f;
            Tw.Run(0.18f, k => cg.alpha = k, Ease.OutQuad, 0f, null, (cg, "alpha"));
        }

        // ---- Coin badge --------------------------------------------------------

        void BuildBadge()
        {
            _badge = K.Place(K.Rect("Badge", _root), new Vector2(1f, 1f), new Vector2(-180f, -90f), new Vector2(290f, 96f));
            var bg = K.Img(_badge, Art.UIRounded, Art.A(Art.PanelDark, 0.9f), C, Vector2.zero, new Vector2(290f, 96f), true);
            _ = bg;
            _badgeIcon = K.CoinIcon(_badge, new Vector2(0f, 0.5f), new Vector2(20f, 0f), 110f).rectTransform;
            _badgeText = K.Txt(_badge, "0", 58, Art.Gold, C, new Vector2(30f, 2f), new Vector2(220f, 90f));
        }

        void SetBadgeVisible(bool v) => _badge.gameObject.SetActive(v);

        void AnimateBadgeTo(int target, float dur)
        {
            int from = _shownTotal;
            Tw.Run(dur, k =>
            {
                _shownTotal = Mathf.RoundToInt(Mathf.Lerp(from, target, k));
                _badgeText.text = _shownTotal.ToString();
            }, Ease.OutQuad, 0f, null, (_badgeText, "count"));
        }

        void SnapBadge()
        {
            Tw.Kill((_badgeText, "count"));
            _shownTotal = Meta.Coins;
            _badgeText.text = _shownTotal.ToString();
        }

        // ---- Start -------------------------------------------------------------

        void BuildStart()
        {
            var dim = K.Img(_start, Art.Square, new Color(0.05f, 0.03f, 0.15f, 0.45f), C, Vector2.zero, Vector2.zero);
            K.Stretch(dim.rectTransform);

            _title1 = K.Txt(_start, "MERGE", 170, Color.white, Top, new Vector2(-40f, -330f), new Vector2(900f, 200f), TextAnchor.MiddleCenter, 8f).rectTransform;
            _title2 = K.Txt(_start, "BLAST", 210, Art.Hex("FF8A3D"), Top, new Vector2(40f, -510f), new Vector2(900f, 230f), TextAnchor.MiddleCenter, 9f).rectTransform;
            _title1.localRotation = Quaternion.Euler(0, 0, 4f);
            _title2.localRotation = Quaternion.Euler(0, 0, -4f);

            _ruleCard = K.Place(K.Rect("Rule", _start), C, new Vector2(0f, 120f), new Vector2(920f, 470f));
            K.Img(_ruleCard, Art.UIRounded, Art.A(Art.PanelDark, 0.85f), C, Vector2.zero, new Vector2(920f, 470f), true);
            UIBall(_ruleCard, 4, new Vector2(-260f, 120f), 150f);
            K.Txt(_ruleCard, "→", 80, Art.TextDim, C, new Vector2(-110f, 125f), new Vector2(100f, 100f));
            UIBall(_ruleCard, 3, new Vector2(40f, 120f), 120f);
            UIBall(_ruleCard, 3, new Vector2(180f, 120f), 120f);
            K.Txt(_ruleCard, "Стреляй — шар делится пополам", 40, Color.white, C, new Vector2(0f, 20f), new Vector2(880f, 60f), TextAnchor.MiddleCenter, 2f);

            UIBall(_ruleCard, 3, new Vector2(-300f, -95f), 110f);
            K.Txt(_ruleCard, "+", 70, Art.TextDim, C, new Vector2(-210f, -95f), new Vector2(80f, 100f));
            UIBall(_ruleCard, 3, new Vector2(-120f, -95f), 110f);
            K.Txt(_ruleCard, "→", 80, Art.Red, C, new Vector2(20f, -90f), new Vector2(100f, 100f));
            UIBall(_ruleCard, 4, new Vector2(170f, -95f), 150f);
            K.Txt(_ruleCard, "!", 90, Art.Red, C, new Vector2(290f, -90f), new Vector2(80f, 120f));
            K.Txt(_ruleCard, "Не дай половинкам встретиться!", 40, Art.Red, C, new Vector2(0f, -195f), new Vector2(880f, 60f), TextAnchor.MiddleCenter, 2f);

            _startWave = K.Txt(_start, "ВОЛНА 1", 56, Art.TextDim, Bottom, new Vector2(0f, 600f), new Vector2(600f, 80f));
            _playBtn = K.Button(_start, "ИГРАТЬ", Art.Green, Bottom, new Vector2(0f, 440f), new Vector2(680f, 210f), 96, () => _g.StartRun());
            _playBtn.gameObject.AddComponent<Breathe>();
            _startUpBtn = K.Button(_start, "ПРОКАЧКА", Art.Blue, Bottom, new Vector2(0f, 200f), new Vector2(520f, 150f), 60, ShowMeta);
            _startDot = AlertDot(_startUpBtn.transform, new Vector2(240f, 60f));
        }

        RectTransform UIBall(Transform parent, int rank, Vector2 pos, float size)
        {
            var c = Art.BallColor(rank);
            var rim = K.Img(parent, Art.Circle, Art.Mul(c, 0.62f), C, pos, new Vector2(size, size));
            K.Img(rim.transform, Art.Circle, c, C, Vector2.zero, new Vector2(size * 0.86f, size * 0.86f));
            var shine = K.Img(rim.transform, Art.Circle, new Color(1f, 1f, 1f, 0.35f), C, new Vector2(-size * 0.18f, size * 0.2f), new Vector2(size * 0.3f, size * 0.2f));
            shine.rectTransform.localRotation = Quaternion.Euler(0, 0, 40f);
            K.Txt(rim.transform, (1 << rank).ToString(), Mathf.RoundToInt(size * 0.42f), Color.white, C, new Vector2(0f, 2f), new Vector2(size, size), TextAnchor.MiddleCenter, 2f);
            return rim.rectTransform;
        }

        GameObject AlertDot(Transform parent, Vector2 pos)
        {
            var dot = K.Img(parent, Art.Circle, Art.Red, C, pos, new Vector2(64f, 64f));
            K.Txt(dot.transform, "!", 46, Color.white, C, new Vector2(0f, 2f), new Vector2(64f, 64f), TextAnchor.MiddleCenter, 0f);
            dot.gameObject.AddComponent<Breathe>().Amount = 0.15f;
            return dot.gameObject;
        }

        public void ShowStart()
        {
            Show(_start);
            SetBadgeVisible(true);
            SnapBadge();
            _startWave.text = $"ВОЛНА {Meta.Wave + 1}";
            _startDot.SetActive(Meta.AnyAffordable);
            Tw.PopIn(_title1, 0.5f, 0.05f);
            Tw.PopIn(_title2, 0.5f, 0.15f);
            Tw.PopIn(_ruleCard, 0.45f, 0.3f);
            Tw.PopIn(_playBtn.transform, 0.45f, 0.45f);
            Tw.PopIn(_startUpBtn.transform, 0.45f, 0.55f);
        }

        // ---- HUD ---------------------------------------------------------------

        void BuildHud()
        {
            _progressBg = K.Place(K.Rect("Progress", _hud), Top, new Vector2(-10f, -90f), new Vector2(ProgressW, 56f));
            var bg = K.Img(_progressBg, Art.UIRounded, Art.A(Art.PanelDark, 0.9f), C, Vector2.zero, new Vector2(ProgressW, 56f), true);
            bg.pixelsPerUnitMultiplier = 1.8f;
            _progressFill = K.Img(_progressBg, Art.UIRounded, Art.Green, new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(56f, 48f), true);
            _progressFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            _progressFill.pixelsPerUnitMultiplier = 1.8f;
            _hudWave = K.Txt(_progressBg, "ВОЛНА 1", 34, Color.white, C, new Vector2(0f, 1f), new Vector2(ProgressW, 56f), TextAnchor.MiddleCenter, 2f);

            for (int i = 0; i < 3; i++)
            {
                _hudStars[i] = K.Img(_hud, Art.Star, Art.Gold, new Vector2(0f, 1f), new Vector2(60f + i * 56f, -90f), new Vector2(58f, 58f));
            }

            _runCoinPill = K.Place(K.Rect("RunCoins", _hud), new Vector2(1f, 1f), new Vector2(-150f, -90f), new Vector2(230f, 90f));
            K.Img(_runCoinPill, Art.UIRounded, Art.A(Art.PanelDark, 0.9f), C, Vector2.zero, new Vector2(230f, 90f), true);
            _runCoinIcon = K.CoinIcon(_runCoinPill, new Vector2(0f, 0.5f), new Vector2(15f, 0f), 100f).rectTransform;
            _runCoinsText = K.Txt(_runCoinPill, "0", 56, Art.Gold, C, new Vector2(30f, 2f), new Vector2(160f, 90f));

            _hint = K.Place(K.Rect("Hint", _hud), Bottom, new Vector2(0f, 470f), new Vector2(900f, 260f));
            _hint.gameObject.AddComponent<CanvasGroup>();
            K.Txt(_hint, "ЗАЖМИ И ВЕДИ ПАЛЬЦЕМ", 54, Color.white, C, new Vector2(0f, 70f), new Vector2(900f, 80f));
            _hintHand = K.Img(_hint, Art.Circle, new Color(1f, 1f, 1f, 0.8f), C, new Vector2(0f, -40f), new Vector2(90f, 90f)).rectTransform;
            K.Img(_hintHand, Art.Ring, Color.white, C, Vector2.zero, new Vector2(150f, 150f)).gameObject.AddComponent<Breathe>().Amount = 0.15f;
        }

        public void ShowHud()
        {
            Show(_hud);
            SetBadgeVisible(false);
            _hudWave.text = $"ВОЛНА {_g.CurrentWave + 1}";
            _runCoinsText.text = "0";
            _shownProgress = 0f;
            _shownMerges = 0;
            foreach (var s in _hudStars) { s.color = Art.Gold; s.rectTransform.localScale = Vector3.one; }
            _hint.gameObject.SetActive(true);
            _hint.GetComponent<CanvasGroup>().alpha = 1f;
            Tw.Run(100f, k =>
            {
                float t = Time.unscaledTime;
                _hintHand.anchoredPosition = new Vector2(Mathf.Sin(t * 2.5f) * 220f, -40f);
            }, Ease.Linear, 0f, null, (_hintHand, "loop"));
            Tw.PopIn(_progressBg, 0.4f, 0.1f);
            Tw.PopIn(_runCoinPill, 0.4f, 0.2f);
        }

        public void HideHint()
        {
            var cg = _hint.GetComponent<CanvasGroup>();
            Tw.Run(0.3f, k => cg.alpha = 1f - k, Ease.OutQuad, 0f, () =>
            {
                Tw.Kill((_hintHand, "loop"));
                _hint.gameObject.SetActive(false);
            });
        }

        public void HideHud()
        {
            var cg = _hud.GetComponent<CanvasGroup>();
            Tw.Run(0.3f, k => cg.alpha = 1f - k, Ease.OutQuad, 0.3f, null, (cg, "alpha"));
        }

        public void OnRunCoinArrived(int total)
        {
            _runCoinsText.text = total.ToString();
            Tw.Punch(_runCoinIcon, 0.35f, 0.3f);
            Tw.Punch(_runCoinsText.transform, 0.2f, 0.3f);
        }

        void OnMerge(int merges)
        {
            _shownMerges = merges;
            int lit = merges == 0 ? 3 : merges <= 2 ? 2 : 1;
            for (int i = 0; i < 3; i++)
            {
                var s = _hudStars[i];
                bool on = i < lit;
                if (!on && s.color != Art.A(Color.black, 0.35f))
                {
                    s.color = Art.A(Color.black, 0.35f);
                    Tw.Punch(s.rectTransform, 0.5f, 0.4f);
                }
            }
        }

        public void FlashScreen(Color c)
        {
            Tw.Run(0.6f, k => _flash.color = Art.A(c, 0.55f * (1f - k)), Ease.OutQuad, 0f, null, (_flash, "flash"));
        }

        // ---- Results -----------------------------------------------------------

        void BuildResults()
        {
            var dim = K.Img(_results, Art.Square, new Color(0.03f, 0.02f, 0.1f, 0.7f), C, Vector2.zero, Vector2.zero);
            K.Stretch(dim.rectTransform);

            _resPanel = K.Place(K.Rect("Panel", _results), C, new Vector2(0f, 120f), new Vector2(920f, 1180f));
            K.Img(_resPanel, Art.UIRounded, Art.PanelDark, C, new Vector2(0f, -16f), new Vector2(920f, 1180f), true);
            K.Img(_resPanel, Art.UIRounded, Art.Panel, C, Vector2.zero, new Vector2(920f, 1180f), true);

            _resTitle = K.Txt(_resPanel, "ПОБЕДА!", 120, Art.Gold, C, new Vector2(0f, 480f), new Vector2(900f, 150f), TextAnchor.MiddleCenter, 7f);
            _resSub = K.Txt(_resPanel, "", 44, Art.TextDim, C, new Vector2(0f, 385f), new Vector2(900f, 60f), TextAnchor.MiddleCenter, 0f);

            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 210f;
                float y = i == 1 ? 250f : 220f;
                float sz = i == 1 ? 190f : 160f;
                K.Img(_resPanel, Art.Star, Art.A(Color.black, 0.3f), C, new Vector2(x, y), new Vector2(sz, sz));
                _resStars[i] = K.Img(_resPanel, Art.Star, Art.Gold, C, new Vector2(x, y), new Vector2(sz, sz));
            }

            string[] labels = { "Разбито шаров", "Допущено слияний", "Крупнейший шар" };
            for (int i = 0; i < 3; i++)
            {
                float y = 70f - i * 78f;
                K.Img(_resPanel, Art.UIRounded, Art.A(Art.PanelDark, 0.5f), C, new Vector2(0f, y), new Vector2(800f, 66f), true).pixelsPerUnitMultiplier = 1.8f;
                _resStatLabels[i] = K.Txt(_resPanel, labels[i], 40, Color.white, C, new Vector2(-370f, y), new Vector2(600f, 66f), TextAnchor.MiddleLeft, 0f);
                _resStatLabels[i].rectTransform.pivot = new Vector2(0f, 0.5f);
                _resStatValues[i] = K.Txt(_resPanel, "0", 44, Art.Gold, C, new Vector2(370f, y), new Vector2(300f, 66f), TextAnchor.MiddleRight, 0f);
                _resStatValues[i].rectTransform.pivot = new Vector2(1f, 0.5f);
            }

            _resRewardBox = K.Place(K.Rect("Reward", _resPanel), C, new Vector2(0f, -280f), new Vector2(720f, 190f));
            K.Img(_resRewardBox, Art.UIRounded, Art.PanelDark, C, Vector2.zero, new Vector2(720f, 190f), true);
            K.CoinIcon(_resRewardBox, C, new Vector2(-180f, 0f), 130f);
            _resReward = K.Txt(_resRewardBox, "+0", 104, Art.Gold, C, new Vector2(70f, 4f), new Vector2(400f, 150f), TextAnchor.MiddleCenter, 6f);
            _resBonus = K.Txt(_resPanel, "", 40, Art.Green, C, new Vector2(0f, -425f), new Vector2(880f, 60f), TextAnchor.MiddleCenter, 2f);

            _resUpgrade = K.Button(_results, "ПРОКАЧКА", Art.Blue, Bottom, new Vector2(-235f, 230f), new Vector2(440f, 180f), 58, ShowMeta);
            _resUpDot = AlertDot(_resUpgrade.transform, new Vector2(200f, 75f));
            _resAgain = K.Button(_results, "ЕЩЁ РАЗ", Art.Green, Bottom, new Vector2(235f, 230f), new Vector2(440f, 180f), 64, () => _g.StartRun());
        }

        public void ShowResults(ResultData d)
        {
            Show(_results);
            SetBadgeVisible(true);
            _shownTotal = d.TotalBefore;
            _badgeText.text = _shownTotal.ToString();

            _resTitle.text = d.Win ? "ПОБЕДА!" : "ПОРАЖЕНИЕ";
            _resTitle.color = d.Win ? Art.Gold : Art.Red;
            _resSub.text = d.Win ? $"Волна {d.Wave + 1} пройдена" : $"Волна {d.Wave + 1} пройдена на {Mathf.RoundToInt(d.Progress * 100f)}%";
            _resStatValues[0].text = d.Popped.ToString();
            _resStatValues[1].text = d.Merges == 0 ? "0 — чисто!" : d.Merges.ToString();
            _resStatValues[1].color = d.Merges == 0 ? Art.Green : Art.Red;
            _resStatValues[2].text = d.BestValue.ToString();
            _resReward.text = "+0";
            _resBonus.text = "";

            Tw.PopIn(_resPanel, 0.45f);
            Tw.PopIn(_resTitle.transform, 0.5f, 0.15f);

            for (int i = 0; i < 3; i++)
            {
                var s = _resStars[i];
                s.gameObject.SetActive(i < d.Stars);
                if (i < d.Stars)
                {
                    int idx = i;
                    Tw.PopIn(s.rectTransform, 0.4f, 0.45f + i * 0.2f);
                    Tw.Delay(0.45f + i * 0.2f, () => Sfx.Play(Sfx.Pop, 0.6f, 1f + idx * 0.15f));
                }
            }

            // Reward counts up, then flies into the global coin badge.
            int total = d.Coins + d.Bonus;
            float countStart = 0.8f;
            int lastTick = -1;
            Tw.Run(0.9f, k =>
            {
                int v = Mathf.RoundToInt(d.Coins * k);
                _resReward.text = "+" + v;
                int tick = Mathf.FloorToInt(k * 10f);
                if (tick != lastTick && d.Coins > 0) { lastTick = tick; Sfx.Play(Sfx.Coin, 0.25f, 1f + k * 0.4f); }
            }, Ease.OutQuad, countStart, () => Tw.Punch(_resRewardBox, 0.12f, 0.35f), (_resReward, "count"));

            float flyStart = countStart + 1.0f;
            if (d.Bonus > 0)
            {
                Tw.Delay(countStart + 1.0f, () =>
                {
                    _resBonus.text = $"+{d.Bonus} бонус за победу";
                    Tw.PopIn(_resBonus.transform, 0.35f);
                    _resReward.text = "+" + total;
                    Tw.Punch(_resReward.transform, 0.3f, 0.4f);
                    Sfx.Play(Sfx.Buy, 0.5f);
                });
                flyStart += 0.6f;
            }

            Tw.Delay(flyStart, () =>
            {
                if (!_results.gameObject.activeSelf || total <= 0) return;
                FlyCoins(_resRewardBox.position, _badgeIcon, Mathf.Clamp(total / 4, 5, 14), 0f, total, null);
            });

            _resUpDot.SetActive(false);
            Tw.Delay(flyStart + 1.2f, () =>
            {
                if (!_results.gameObject.activeSelf) return;
                bool can = Meta.AnyAffordable;
                _resUpDot.SetActive(can);
                if (can) Tw.PopIn(_resUpDot.transform, 0.35f);
            });

            foreach (var b in new[] { _resUpgrade, _resAgain })
            {
                var br = b.GetComponent<Breathe>();
                if (br != null) Destroy(br);
            }
            Tw.PopIn(_resUpgrade.transform, 0.4f, 0.5f);
            Tw.PopIn(_resAgain.transform, 0.4f, 0.6f, 1f);
            Tw.Delay(1.1f, () => (Meta.AnyAffordable ? _resUpgrade : _resAgain).gameObject.AddComponent<Breathe>());
        }

        /// <summary>Spawns coin images flying from a screen point into a target icon, ticking the badge.</summary>
        void FlyCoins(Vector3 fromScreen, RectTransform target, int count, float delay, int amount, RectTransform targetOverride)
        {
            int perCoin = Mathf.Max(1, amount / count);
            int startTotal = _shownTotal;
            int arrived = 0;
            for (int i = 0; i < count; i++)
            {
                int idx = i;
                var img = K.CoinIcon(_overlay, C, Vector2.zero, 90f);
                var rt = img.rectTransform;
                rt.position = fromScreen;
                rt.localScale = Vector3.zero;
                var start = rt.position + (Vector3)(Random.insideUnitCircle * 120f * _canvas.scaleFactor);
                var dest = (targetOverride != null ? targetOverride : target);
                Tw.Run(0.75f, k =>
                {
                    float burst = Mathf.Clamp01(k / 0.3f);
                    float fly = Mathf.Clamp01((k - 0.3f) / 0.7f);
                    var a = Vector3.Lerp(fromScreen, start, Tw.Evaluate(Ease.OutCubic, burst));
                    var end = dest.position;
                    var ctrl = new Vector3(a.x, end.y, 0f);
                    float f = Tw.Evaluate(Ease.InQuad, fly);
                    rt.position = Vector3.Lerp(Vector3.Lerp(a, ctrl, f), Vector3.Lerp(ctrl, end, f), f);
                    float s = k < 0.3f ? Tw.Evaluate(Ease.OutBack, burst) : Mathf.Lerp(1f, 0.6f, fly);
                    rt.localScale = new Vector3(s, s, 1f);
                }, Ease.Linear, delay + i * 0.06f, () =>
                {
                    Destroy(rt.gameObject);
                    arrived++;
                    int v = arrived == count ? startTotal + amount : startTotal + Mathf.Min(amount, arrived * perCoin);
                    _shownTotal = v;
                    _badgeText.text = v.ToString();
                    Tw.Punch(_badgeIcon, 0.35f, 0.3f);
                    Sfx.Play(Sfx.Coin, 0.35f, 1f + idx * 0.04f);
                });
            }
        }

        // ---- Meta --------------------------------------------------------------

        void BuildMeta()
        {
            _metaTitle = K.Txt(_meta, "ПРОКАЧКА", 120, Color.white, Top, new Vector2(0f, -260f), new Vector2(900f, 150f), TextAnchor.MiddleCenter, 7f).rectTransform;
            K.Txt(_meta, "Монеты из боя делают пушку сильнее", 40, Art.TextDim, Top, new Vector2(0f, -360f), new Vector2(900f, 60f), TextAnchor.MiddleCenter, 0f);

            var ups = new[] { Upgrade.FireRate, Upgrade.Damage, Upgrade.Income };
            var colors = new[] { Art.Hex("FF8A3D"), Art.Red, Art.Gold };
            for (int i = 0; i < ups.Length; i++)
            {
                var u = ups[i];
                var card = new Card { U = u };
                card.Root = K.Place(K.Rect("Card", _meta), C, new Vector2(0f, 330f - i * 300f), new Vector2(960f, 260f));
                K.Img(card.Root, Art.UIRounded, Art.PanelDark, C, new Vector2(0f, -12f), new Vector2(960f, 260f), true);
                K.Img(card.Root, Art.UIRounded, Art.Panel, C, Vector2.zero, new Vector2(960f, 260f), true);

                var iconBg = K.Img(card.Root, Art.Circle, colors[i], C, new Vector2(-355f, 0f), new Vector2(180f, 180f));
                K.Img(iconBg.transform, Art.Circle, Art.Mul(colors[i], 1.2f), C, new Vector2(0f, 6f), new Vector2(150f, 150f));
                BuildIcon(u, iconBg.rectTransform);

                var title = K.Txt(card.Root, Meta.Title(u), 44, Color.white, C, new Vector2(-240f, 65f), new Vector2(480f, 60f), TextAnchor.MiddleLeft, 3f);
                title.rectTransform.pivot = new Vector2(0f, 0.5f);
                card.Stat = K.Txt(card.Root, "", 34, Art.TextDim, C, new Vector2(-240f, 5f), new Vector2(480f, 50f), TextAnchor.MiddleLeft, 0f);
                card.Stat.rectTransform.pivot = new Vector2(0f, 0.5f);

                card.Pips = new Image[Meta.MaxLevel];
                for (int p = 0; p < Meta.MaxLevel; p++)
                {
                    var pip = K.Img(card.Root, Art.UIRounded, Art.PanelDark, C, new Vector2(-222f + p * 40f, -62f), new Vector2(32f, 34f), true);
                    pip.pixelsPerUnitMultiplier = 3f;
                    card.Pips[p] = pip;
                }

                card.Buy = K.Button(card.Root, "", Art.Green, C, new Vector2(330f, -5f), new Vector2(230f, 150f), 52, () => Buy(card));
                card.Buy.Label.rectTransform.anchoredPosition = new Vector2(28f, 4f);
                card.BuyCoin = K.CoinIcon(card.Buy.Face.transform, C, new Vector2(-62f, 0f), 66f);
                _cards.Add(card);
            }

            _metaWave = K.Txt(_meta, "ВОЛНА 1", 50, Art.TextDim, Bottom, new Vector2(0f, 430f), new Vector2(600f, 70f));
            _fightBtn = K.Button(_meta, "В БОЙ!", Art.Green, Bottom, new Vector2(0f, 250f), new Vector2(680f, 210f), 96, () => _g.StartRun());
            _fightBtn.gameObject.AddComponent<Breathe>();
        }

        void BuildIcon(Upgrade u, RectTransform parent)
        {
            switch (u)
            {
                case Upgrade.FireRate:
                    for (int i = -1; i <= 1; i++)
                        K.Img(parent, Art.Capsule, Color.white, C, new Vector2(i * 34f, 6f + (i == 0 ? 12f : 0f)), new Vector2(24f, 70f));
                    break;
                case Upgrade.Damage:
                    K.Img(parent, Art.Glow, Art.A(Color.white, 0.8f), C, new Vector2(0f, 6f), new Vector2(140f, 140f));
                    K.Img(parent, Art.Capsule, Color.white, C, new Vector2(0f, 6f), new Vector2(40f, 90f));
                    break;
                default:
                    K.CoinIcon(parent, C, new Vector2(-14f, -4f), 80f);
                    K.CoinIcon(parent, C, new Vector2(16f, 18f), 80f);
                    break;
            }
        }

        void RefreshCard(Card c)
        {
            int lvl = Meta.Level(c.U);
            c.Stat.text = Meta.StatLine(c.U);
            for (int p = 0; p < c.Pips.Length; p++) c.Pips[p].color = p < lvl ? Art.Green : Art.PanelDark;
            bool maxed = Meta.IsMaxed(c.U);
            c.BuyCoin.gameObject.SetActive(!maxed);
            c.Buy.Label.text = maxed ? "МАКС" : Meta.Cost(c.U).ToString();
            c.Buy.Label.rectTransform.anchoredPosition = new Vector2(maxed ? 0f : 28f, 4f);
            bool can = Meta.CanBuy(c.U);
            c.Buy.Interactable = can;
            c.Buy.SetColor(can ? Art.Green : Art.Hex("5A5490"));
            var br = c.Buy.GetComponent<Breathe>();
            if (can && br == null) c.Buy.gameObject.AddComponent<Breathe>().Amount = 0.03f;
            if (!can && br != null) { Destroy(br); c.Buy.transform.localScale = Vector3.one; }
        }

        void ShowMeta()
        {
            Show(_meta);
            SetBadgeVisible(true);
            SnapBadge();
            _metaWave.text = $"ВОЛНА {Meta.Wave + 1}";
            Tw.PopIn(_metaTitle, 0.45f);
            for (int i = 0; i < _cards.Count; i++)
            {
                RefreshCard(_cards[i]);
                var rt = _cards[i].Root;
                var target = new Vector2(0f, 330f - i * 300f);
                rt.anchoredPosition = target + new Vector2(1100f, 0f);
                Tw.Run(0.45f, k => rt.anchoredPosition = Vector2.LerpUnclamped(target + new Vector2(1100f, 0f), target, k),
                    Ease.OutBack, 0.08f + i * 0.08f, null, (rt, "slide"));
            }
            Tw.PopIn(_fightBtn.transform, 0.45f, 0.35f);
        }

        void Buy(Card c)
        {
            int cost = Meta.Cost(c.U);
            if (!Meta.TryBuy(c.U)) return;
            Sfx.Play(Sfx.Buy, 0.7f);
            int from = _shownTotal;
            int to = Meta.Coins;
            Tw.Run(0.4f, k =>
            {
                _shownTotal = Mathf.RoundToInt(Mathf.Lerp(from, to, k));
                _badgeText.text = _shownTotal.ToString();
            }, Ease.OutQuad, 0f, null, (_badgeText, "count"));
            Tw.Punch(_badgeIcon, 0.3f, 0.3f);

            // Coins fly from the wallet into the card.
            for (int i = 0; i < Mathf.Clamp(cost / 10, 3, 8); i++)
            {
                var img = K.CoinIcon(_overlay, C, Vector2.zero, 70f);
                var rt = img.rectTransform;
                Vector3 a = _badgeIcon.position, b = c.Buy.transform.position;
                var ctrl = new Vector3(Mathf.Lerp(a.x, b.x, 0.3f) + Random.Range(-150f, 150f) * _canvas.scaleFactor, a.y, 0f);
                rt.position = a;
                Tw.Run(0.4f, k =>
                {
                    rt.position = Vector3.Lerp(Vector3.Lerp(a, ctrl, k), Vector3.Lerp(ctrl, b, k), k);
                    float s = Mathf.Lerp(1f, 0.5f, k);
                    rt.localScale = new Vector3(s, s, 1f);
                }, Ease.InQuad, i * 0.04f, () => Destroy(rt.gameObject));
            }

            Tw.Delay(0.35f, () =>
            {
                int lvl = Meta.Level(c.U);
                foreach (var card in _cards) RefreshCard(card);
                Tw.Punch(c.Root, 0.08f, 0.4f);
                if (lvl - 1 < c.Pips.Length && lvl > 0) Tw.Punch(c.Pips[lvl - 1].rectTransform, 0.8f, 0.4f);
                Tw.Punch(c.Stat.transform, 0.15f, 0.35f);
                Sfx.Play(Sfx.Pop, 0.5f, 1.3f);
            });
        }
    }
}
