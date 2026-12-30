using UnityEngine;
using UnityEngine.UI;

namespace Rewind.Game
{
    /// <summary>Text only. There are no buttons: the whole screen is the control.</summary>
    public sealed class UIManager : MonoBehaviour
    {
        [SerializeField] GameManager _game;
        [SerializeField] RectTransform _safeArea;
        [SerializeField] Text _score, _best, _title, _message, _hint;

        int _shownMetres = -1;
        bool _hasRewound;
        Rect _appliedSafeArea;

        void OnEnable()
        {
            _game.PhaseChanged += OnPhase;
            _game.RunEventRaised += OnRunEvent;
        }

        void OnDisable()
        {
            _game.PhaseChanged -= OnPhase;
            _game.RunEventRaised -= OnRunEvent;
        }

        void Start() => OnPhase(_game.Phase);

        void OnRunEvent(Core.RunEvents e) => _hasRewound |= (e & Core.RunEvents.RewindStarted) != 0;

        void OnPhase(GamePhase phase)
        {
            _title.enabled = phase == GamePhase.Ready;
            _score.enabled = phase != GamePhase.Ready;
            _message.enabled = phase == GamePhase.Dead;
            _best.text = _game.BestMetres > 0 ? "BEST  " + _game.BestMetres : "";
            if (phase == GamePhase.Dead) _message.text = _game.IsNewBest ? "NEW BEST" : "";
            _hint.text = phase == GamePhase.Ready ? "TAP TO START"
                       : phase == GamePhase.Dead ? "TAP TO TRY AGAIN" : "HOLD TO REWIND";
        }

        void Update()
        {
            if (_game.Metres != _shownMetres)
            {
                _shownMetres = _game.Metres;
                _score.text = _shownMetres.ToString();
            }

            bool show = _game.Phase switch
            {
                GamePhase.Ready => true,
                GamePhase.Playing => !_hasRewound || _game.Run.State.GatesPassed == 0,
                GamePhase.Dead => _game.PhaseTime > _game.Config.DeathLockout,
                _ => false
            };
            Color c = _hint.color;
            c.a = Mathf.MoveTowards(c.a, show ? 0.65f + 0.25f * Mathf.Sin(Time.unscaledTime * 5f) : 0f, Time.unscaledDeltaTime * 6f);
            _hint.color = c;

            if (Screen.safeArea != _appliedSafeArea) ApplySafeArea();
        }

        void ApplySafeArea()
        {
            _appliedSafeArea = Screen.safeArea;
            var size = new Vector2(Screen.width, Screen.height);
            _safeArea.anchorMin = _appliedSafeArea.min / size;
            _safeArea.anchorMax = _appliedSafeArea.max / size;
        }
    }
}
