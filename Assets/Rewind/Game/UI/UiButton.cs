using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Rewind.Game
{
    /// <summary>A framed label that can be pressed. Built by UiKit.</summary>
    public sealed class UiButton : MonoBehaviour, IPointerClickHandler, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public static event Action Clicked; // for the click sound

        public StrokeFrame Frame;
        public StrokeText Label;
        public Action OnClick;

        bool _enabled = true, _down;
        float _press;

        public bool Interactable
        {
            get => _enabled;
            set
            {
                _enabled = value;
                Color c = Frame.color;
                c.a = value ? 1f : 0.35f;
                Frame.color = c;
                c = Label.color;
                c.a = value ? 1f : 0.45f;
                Label.color = c;
            }
        }

        /// <summary>Does what a tap does.</summary>
        public void Click()
        {
            if (!_enabled) return;
            Clicked?.Invoke();
            OnClick?.Invoke();
        }

        public void OnPointerClick(PointerEventData e) => Click();
        public void OnPointerDown(PointerEventData e) => _down = _enabled;
        public void OnPointerUp(PointerEventData e) => _down = false;
        public void OnPointerExit(PointerEventData e) => _down = false;

        void OnDisable()
        {
            _down = false;
            _press = 0f;
            transform.localScale = Vector3.one;
        }

        void Update()
        {
            float press = Mathf.MoveTowards(_press, _down ? 1f : 0f, Time.unscaledDeltaTime / 0.08f);
            if (press == _press) return;
            _press = press;
            transform.localScale = Vector3.one * (1f - 0.05f * _press);
        }
    }
}
