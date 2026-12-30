using Rewind.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Rewind.Game
{
    /// <summary>
    /// Builds the pages, decides which one shows, and runs the small in-game display. During play
    /// there are no buttons: the whole screen is the control. Logo and live score are drawn by HudLayer.
    /// </summary>
    public sealed class UIManager : MonoBehaviour
    {
        [SerializeField] GameManager _game;

        Page[] _pages;
        Page _menu, _paused;
        GameOverPage _gameOver;
        RectTransform _hud, _energy;
        StrokeText _multiplier, _popup, _hint, _modeName;
        Canvas _canvas;

        int _shownMultiplier = 1;
        float _popupAge = 99f, _multiplierPunch;
        bool _hasRewound;
        Rect _appliedSafeArea;
        float _fit = 1f;

        public RectTransform SafeArea { get; private set; }
        public Page Current { get; private set; }
        public Page Style { get; private set; }
        public StatsPage Stats { get; private set; }
        public Page Settings { get; private set; }

        /// <summary>The logo shows on the main menu only, not behind its sub-pages.</summary>
        public bool ShowsLogo => _game.Phase == GamePhase.Menu && Current == _menu;

        void Awake()
        {
            _canvas = GetComponent<Canvas>();
            if (EventSystem.current == null)
            {
                var events = new GameObject("Event System", typeof(EventSystem));
                events.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            SafeArea = UiKit.Rect(transform, "Safe Area");
            BuildHud();
            _menu = new MenuPage(this, _game);
            Style = new StylePage(this, _game);
            Stats = new StatsPage(this, _game);
            Settings = new SettingsPage(this, _game);
            _gameOver = new GameOverPage(this, _game);
            _paused = new PausedPage(this, _game);
            _pages = new[] { _menu, Style, Stats, Settings, _gameOver, _paused };
            _hasRewound = SaveSystem.Profile.Rewinds > 5;
        }

        void OnEnable()
        {
            _game.PhaseChanged += OnPhase;
            _game.RunEventRaised += OnRunEvent;
            _game.IsButtonAt = position => RectTransformUtility.RectangleContainsScreenPoint(
                (RectTransform)_gameOver.Menu.transform, position, _canvas.worldCamera);
        }

        void OnDisable()
        {
            _game.PhaseChanged -= OnPhase;
            _game.RunEventRaised -= OnRunEvent;
        }

        void Start() => OnPhase(_game.Phase);

        public void ShowMenu() => Show(_menu);

        public void Resume()
        {
            Show(null);
            _game.Resume();
        }

        public void Show(Page page)
        {
            Current = page;
            foreach (Page p in _pages) p.Show(p == page);
        }

        void OnPhase(GamePhase phase)
        {
            Show(phase == GamePhase.Menu ? _menu : phase == GamePhase.Dead ? _gameOver : phase == GamePhase.Paused ? _paused : null);
            _hud.gameObject.SetActive(phase == GamePhase.Playing || phase == GamePhase.Returning || phase == GamePhase.Paused);
            if (phase == GamePhase.Returning)
            {
                _popupAge = 99f;
                _shownMultiplier = 1;
                _multiplier.Text = "";
                _modeName.Text = _game.Mode == _game.Daily ? "DAILY CHALLENGE" : "";
            }
        }

        void OnRunEvent(RunEvents e)
        {
            if (_game.IsDemo) return;
            _hasRewound |= (e & RunEvents.RewindStarted) != 0;
            RunSimulation run = _game.Run;
            if ((e & RunEvents.Clutch) != 0) Popup("CLUTCH +" + run.LastAward, UiKit.Amber);
            else if ((e & RunEvents.Perfect) != 0) Popup("PERFECT +" + run.LastAward, UiKit.Ink);
            else if ((e & RunEvents.EnergyEmpty) != 0) Popup(_shownMultiplier > 1 ? "EMPTY - STREAK LOST" : "EMPTY", _game.Config.Hazard);
        }

        void Popup(string text, Color color)
        {
            _popup.Text = text;
            _popup.color = color;
            _popupAge = 0f;
        }

        void BuildHud()
        {
            _hud = UiKit.Rect(SafeArea, "HUD");
            _modeName = UiKit.Place(UiKit.Text(_hud, "", 22f, new Color(1f, 0.78f, 0.35f, 0.8f)), 1f, 0f, -52f, 700f, 32f);
            Image track = Bar(_hud, 0.15f);
            UiKit.Place(track, 1f, 0f, -285f, 360f, 8f);
            _energy = Bar(track.transform, 0.9f).rectTransform;
            _multiplier = UiKit.Place(UiKit.Text(_hud, "", 52f, UiKit.Ink), 1f, 0f, -345f, 300f, 60f);
            _popup = UiKit.Place(UiKit.Text(_hud, "", 38f, UiKit.Ink), 1f, 0f, -430f, 900f, 50f);
            _hint = UiKit.Place(UiKit.Text(_hud, "HOLD TO REWIND", 40f, new Color(1f, 1f, 1f, 0f)), 0f, 0f, 170f, 900f, 60f);
        }

        static Image Bar(Transform parent, float alpha)
        {
            var image = new GameObject("Bar", typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = new Color(1f, 1f, 1f, alpha);
            image.raycastTarget = false;
            UiKit.Stretch(image.rectTransform);
            return image;
        }

        void Update()
        {
            if (Keyboard.current != null) Keys(Keyboard.current); // Android's back button arrives as Escape
            if (Screen.safeArea != _appliedSafeArea) ApplySafeArea();
            // Pages are laid out for a width of 1010; very tall screens are narrower than that.
            float fit = Mathf.Min(1f, SafeArea.rect.width / 1010f);
            if (fit != _fit)
            {
                _fit = fit;
                foreach (Page p in _pages) p.Root.localScale = Vector3.one * fit;
            }
            if (!_hud.gameObject.activeSelf) return;

            RunSimulation run = _game.Run;
            float dt = Time.unscaledDeltaTime;
            if (run.Multiplier != _shownMultiplier)
            {
                if (run.Multiplier > _shownMultiplier) _multiplierPunch = 1f;
                _shownMultiplier = run.Multiplier;
                _multiplier.Text = _shownMultiplier > 1 ? "*" + _shownMultiplier : "";
            }
            _multiplierPunch = Mathf.MoveTowards(_multiplierPunch, 0f, dt / 0.3f);
            _multiplier.rectTransform.localScale = Vector3.one * (1f + 0.6f * _multiplierPunch * _multiplierPunch);

            // The bar shrinks towards its centre.
            _energy.anchorMin = new Vector2(0.5f - 0.5f * run.Energy, 0f);
            _energy.anchorMax = new Vector2(0.5f + 0.5f * run.Energy, 1f);

            _popupAge += dt;
            float appear = Mathf.Clamp01(_popupAge / 0.12f);
            _popup.rectTransform.localScale = Vector3.one * (1.5f - 0.5f * appear);
            _popup.canvasRenderer.SetAlpha(appear * Mathf.Clamp01((1.1f - _popupAge) / 0.3f));

            bool hint = _game.Phase == GamePhase.Playing && !_hasRewound;
            float target = hint ? 0.7f + 0.25f * Mathf.Sin(Time.unscaledTime * 5f) : 0f, alpha = _hint.color.a;
            if (alpha != target) _hint.color = new Color(1f, 1f, 1f, Mathf.MoveTowards(alpha, target, dt * 6f));
        }

        void Keys(Keyboard keys)
        {
            if (keys.escapeKey.wasPressedThisFrame)
            {
                if (_game.Phase == GamePhase.Playing) _game.Pause();
                else if (_game.Phase == GamePhase.Paused || _game.Phase == GamePhase.Dead) _game.OpenMenu();
                else if (_game.Phase == GamePhase.Menu && Current != _menu) ShowMenu();
                else if (Current == _menu && Application.platform == RuntimePlatform.Android) Application.Quit();
            }
            else if (keys.spaceKey.wasPressedThisFrame && Current == _menu) _game.Play(_game.Classic);
            else if (keys.spaceKey.wasPressedThisFrame && _game.Phase == GamePhase.Paused) Resume();
        }

        void ApplySafeArea()
        {
            _appliedSafeArea = Screen.safeArea;
            var size = new Vector2(Screen.width, Screen.height);
            SafeArea.anchorMin = _appliedSafeArea.min / size;
            SafeArea.anchorMax = _appliedSafeArea.max / size;
        }
    }
}
