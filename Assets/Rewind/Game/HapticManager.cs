using System.Collections;
using Rewind.Core;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Rewind.Game
{
    /// <summary>Touch feedback. Each kind of moment has its own feel; silent where unsupported or switched off.</summary>
    public sealed class HapticManager : MonoBehaviour
    {
        enum Touch { Light, Medium, Heavy, Tick }

        [SerializeField] GameManager _game;
        static readonly WaitForSecondsRealtime Pause = new WaitForSecondsRealtime(0.09f);

        void OnEnable() => _game.RunEventRaised += OnRunEvent;
        void OnDisable() => _game.RunEventRaised -= OnRunEvent;

        void OnRunEvent(RunEvents e)
        {
            if (_game.IsDemo || SaveSystem.Profile.VibrationOff) return;
            if ((e & RunEvents.Died) != 0) Play(Touch.Heavy);
            else if ((e & RunEvents.Clutch) != 0) StartCoroutine(Double());
            else if ((e & RunEvents.Perfect) != 0) Play(Touch.Medium);
            else if ((e & RunEvents.ShardCollected) != 0) Play(Touch.Light);
            else if ((e & (RunEvents.RewindStarted | RunEvents.RewindEnded)) != 0) Play(Touch.Tick);
        }

        static IEnumerator Double()
        {
            Play(Touch.Medium);
            yield return Pause;
            Play(Touch.Medium);
        }

        /// <summary>Lets the player feel the setting they just switched on.</summary>
        public static void Sample() => Play(Touch.Medium);

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject s_vibrator;
        static AndroidJavaClass s_effects;
        static bool s_ready;

        static void Play(Touch touch)
        {
            if (!s_ready)
            {
                s_ready = true;
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                s_vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                using var version = new AndroidJavaClass("android.os.Build$VERSION");
                if (version.GetStatic<int>("SDK_INT") >= 26) s_effects = new AndroidJavaClass("android.os.VibrationEffect");
            }
            if (s_vibrator == null) return;
            (long ms, int strength) = touch switch
            {
                Touch.Tick => (8L, 60),
                Touch.Light => (12L, 90),
                Touch.Medium => (22L, 170),
                _ => (55L, 255)
            };
            if (s_effects == null) { s_vibrator.Call("vibrate", ms); return; }
            using var effect = s_effects.CallStatic<AndroidJavaObject>("createOneShot", ms, strength);
            s_vibrator.Call("vibrate", effect);
        }

        /// <summary>Never called. Unity adds the VIBRATE permission because this reference exists.</summary>
        static void RequestPermission() => Handheld.Vibrate();
#elif UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void RewindHaptic(int kind);
        static void Play(Touch touch) => RewindHaptic((int)touch);
#else
        static void Play(Touch touch) { }
#endif
    }
}
