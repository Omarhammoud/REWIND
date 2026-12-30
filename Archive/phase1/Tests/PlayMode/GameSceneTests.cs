using System.Collections;
using System.IO;
using NUnit.Framework;
using Rewind.Core;
using Rewind.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Rewind.Tests
{
    /// <summary>Plays the real scene. Frames are written to the Captures folder.</summary>
    public class GameSceneTests
    {
        GameManager _game;
        Camera _camera;
        RenderTexture _screen;
        Touchscreen _touch;
        int _savedBest;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savedBest = SaveSystem.BestMetres;
            SaveSystem.BestMetres = 0;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _touch = InputSystem.AddDevice<Touchscreen>();
            yield return SceneManager.LoadSceneAsync("Game");
            _game = Object.FindFirstObjectByType<GameManager>();
            _camera = Camera.main;
            UseScreen(540, 1170);
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            SaveSystem.BestMetres = _savedBest;
            InputSystem.RemoveDevice(_touch);
            if (_camera != null) _camera.targetTexture = null;
            Object.Destroy(_screen);
        }

        void UseScreen(int width, int height)
        {
            if (_screen != null) { _camera.targetTexture = null; Object.Destroy(_screen); }
            _screen = new RenderTexture(width, height, 24);
            _camera.targetTexture = _screen;
        }

        IEnumerator Capture(string name)
        {
            yield return new WaitForSecondsRealtime(0.02f);
            yield return null;
            var active = RenderTexture.active;
            RenderTexture.active = _screen;
            var image = new Texture2D(_screen.width, _screen.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, _screen.width, _screen.height), 0, 0);
            RenderTexture.active = active;
            Directory.CreateDirectory("Captures");
            File.WriteAllBytes($"Captures/{name}.png", image.EncodeToPNG());
            Object.Destroy(image);
        }

        void Touch(bool down) => InputSystem.QueueStateEvent(_touch, new TouchState
        {
            touchId = 1,
            phase = down ? UnityEngine.InputSystem.TouchPhase.Began : UnityEngine.InputSystem.TouchPhase.Ended,
            position = new Vector2(200, 300)
        });

        IEnumerator Until(System.Func<bool> condition, float timeout, string what)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                Assert.Less(Time.realtimeSinceStartup, end, "timed out waiting for: " + what);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator One_finger_starts_rewinds_and_restarts()
        {
            yield return Capture("1_ready");
            Touch(true);
            yield return Until(() => _game.Phase == GamePhase.Playing, 1f, "start");
            yield return Until(() => _game.Orb.Y > 1.5f, 2f, "launch with the finger still down");
            Assert.IsFalse(_game.Run.IsRewinding, "the starting tap must not rewind");
            Touch(false);
            yield return Until(() => _game.Orb.Y > 4f, 3f, "launch");
            yield return Capture("2_hint");

            float y = _game.Orb.Y;
            Touch(true);
            yield return Until(() => _game.Run.IsRewinding, 0.5f, "rewind");
            yield return Until(() => _game.Orb.Y < y - 1f, 1f, "moving back");
            Touch(false);
            yield return Until(() => !_game.Run.IsRewinding, 0.5f, "resume");

            yield return Until(() => _game.Phase == GamePhase.Dead, 10f, "crash");
            yield return new WaitForSecondsRealtime(0.1f);
            yield return Capture("5_crash");
            yield return new WaitForSecondsRealtime(_game.Config.DeathLockout);
            yield return Capture("6_dead");
            float tapped = Time.realtimeSinceStartup;
            Touch(true);
            yield return Until(() => _game.Phase == GamePhase.Returning, 0.5f, "restart");
            yield return new WaitForSecondsRealtime(0.15f);
            yield return Capture("7_returning");
            yield return Until(() => _game.Phase == GamePhase.Playing, 2f, "new run");
            float took = Time.realtimeSinceStartup - tapped;
            TestContext.WriteLine($"restart took {took:0.00}s");
            Assert.Less(took, 1f);
            Touch(false);
        }

        long _leastAllocated;

        IEnumerator MeasureAllocations(float seconds)
        {
            _leastAllocated = long.MaxValue;
            int frame = 0;
            using var gc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
            for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end; frame++)
            {
                yield return null;
                if (frame > 5) _leastAllocated = System.Math.Min(_leastAllocated, gc.LastValue);
            }
        }

        [UnityTest]
        public IEnumerator Autopilot_plays_the_real_scene()
        {
            var pilot = new AutoPilot(0.05f, 4);
            _game.InputOverride = pilot.Decide;
            _game.Restart(7);
            yield return Until(() => _game.Run.State.GatesPassed >= 1, 15f, "first gate");
            yield return Capture("3_forward");
            yield return Until(() => _game.Run.IsRewinding && _game.Run.BestY - _game.Orb.Y > 1.2f, 20f, "a long rewind");
            yield return Capture("4_rewind");
            yield return MeasureAllocations(12f);
            long playing = _leastAllocated;
            Assert.AreNotEqual(GamePhase.Dead, _game.Phase);
            Assert.Greater(_game.Run.State.GatesPassed, 3);
            // Same scene with every game script off: what remains belongs to the editor and URP.
            var scripts = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            foreach (var script in scripts) if (script.GetType().Namespace == "Rewind.Game") script.enabled = false;
            yield return MeasureAllocations(2f);
            foreach (var script in scripts) if (script.GetType().Namespace == "Rewind.Game") script.enabled = true;
            TestContext.WriteLine($"allocated per frame: {playing} bytes playing, {_leastAllocated} with the game off");
            Assert.LessOrEqual(playing, _leastAllocated, "the game must not allocate while playing");

            foreach (var (w, h, name) in new[] { (540, 960, "phone_16x9"), (540, 1260, "phone_21x9"), (768, 1024, "tablet") })
            {
                UseScreen(w, h);
                yield return new WaitForSecondsRealtime(0.1f);
                yield return Capture("screen_" + name);
            }
        }

        [UnityTest]
        public IEnumerator Rapid_restarts_leave_nothing_behind()
        {
            var world = Object.FindFirstObjectByType<WorldRenderer>();
            int objects = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length, most = 0;
            _game.InputOverride = _ => false;
            for (uint i = 0; i < 40; i++)
            {
                _game.Restart(i + 1);
                for (int f = 0; f < (int)(i % 5) * 4; f++) { yield return null; most = Mathf.Max(most, world.ShapeCount); }
            }
            yield return Until(() => _game.Phase == GamePhase.Playing, 2f, "play after mashing restart");
            yield return Until(() => _game.Orb.Y > 2f, 3f, "normal movement");
            Assert.AreEqual(objects, Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length);
            Assert.Less(most, 1200, "shape budget");
            TestContext.WriteLine($"peak shapes {most}");
        }
    }
}
