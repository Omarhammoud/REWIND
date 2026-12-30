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
        WorldRenderer _world;
        RenderTexture _screen;
        Touchscreen _touch;
        string _saveFile;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // Never the player's own progress.
            _saveFile = Path.GetFullPath("Temp/rewind-test-profile.json");
            foreach (string end in new[] { "", ".bak", ".tmp" }) File.Delete(_saveFile + end);
            SaveSystem.UseFile(_saveFile);
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new Profile()), SaveSystem.Profile);
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _touch = InputSystem.AddDevice<Touchscreen>();
            yield return SceneManager.LoadSceneAsync("Game");
            _game = Object.FindFirstObjectByType<GameManager>();
            _camera = Camera.main;
            _world = Object.FindFirstObjectByType<WorldRenderer>();
            UseScreen(540, 1170);
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            SaveSystem.UseFile(null);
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

        static readonly Vector2 Anywhere = new Vector2(200, 480);

        void Touch(bool down) => Touch(down, Anywhere);

        void Touch(bool down, Vector2 position) => InputSystem.QueueStateEvent(_touch, new TouchState
        {
            touchId = 1,
            phase = down ? UnityEngine.InputSystem.TouchPhase.Began : UnityEngine.InputSystem.TouchPhase.Ended,
            position = position
        });

        /// <summary>Presses a button with a real finger, through the whole input and UI stack.</summary>
        IEnumerator Tap(string button)
        {
            yield return null; // let the layout settle
            var item = GameObject.Find(button);
            Assert.IsNotNull(item, button + " is not on screen");
            // Measured on the canvas, because the canvas only catches up with the moving camera when it is drawn.
            var canvas = (RectTransform)item.GetComponentInParent<Canvas>().rootCanvas.transform;
            Vector2 at = Rect.PointToNormalized(canvas.rect, canvas.InverseTransformPoint(item.transform.position)) * new Vector2(_screen.width, _screen.height);
            Assert.IsTrue(new Rect(0, 0, _screen.width, _screen.height).Contains(at), button + " is off the screen");
            Touch(true, at);
            yield return null; yield return null;
            Touch(false, at);
            yield return null; yield return null;
        }

        static string LabelOf(string button) => GameObject.Find(button).GetComponent<UiButton>().Label.Text;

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
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.AreEqual(GamePhase.Menu, _game.Phase);
            yield return Capture("1_ready");
            yield return Tap("PLAY");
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

            yield return Until(() => _game.Phase == GamePhase.Dead, 60f, "crash"); // courses are random; a few runs last a while untouched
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

        [UnityTest]
        public IEnumerator Menus_work_with_real_touches()
        {
            Profile p = SaveSystem.Profile;
            p.Shards = 200;
            yield return Tap("STYLE");
            Assert.AreEqual("IN USE", LabelOf("ORB ACTION"));
            yield return Tap("ORB NEXT");
            Assert.AreEqual(1, _game.Look.Orb, "browsing previews the item");
            Assert.AreEqual("60 SHARDS", LabelOf("ORB ACTION"));
            yield return Tap("ORB ACTION");
            Assert.AreEqual((140, "orb.pearl"), (p.Shards, p.EquippedIn(0)));
            yield return Tap("WORLD PREVIOUS");
            Assert.AreEqual("Sundown", _game.Look.Theme.Name);
            yield return Tap("WORLD ACTION");
            Assert.AreEqual(140, p.Shards, "too expensive, so nothing happens");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Capture("ui_style");
            yield return Tap("BACK");
            Assert.AreEqual(("Abyss", 1), (_game.Look.Theme.Name, _game.Look.Orb), "only bought items stay on");

            yield return Tap("SETTINGS");
            yield return Tap("MUSIC SWITCH");
            yield return Tap("VIBRATION SWITCH");
            Assert.IsTrue(p.MusicOff && p.VibrationOff && !p.SoundOff);
            Assert.IsTrue(GameObject.Find("Music").GetComponent<AudioSource>().mute);
            yield return Capture("ui_settings");
            yield return Tap("BACK");
            SaveSystem.UseFile(_saveFile); // as after closing and reopening the app
            p = SaveSystem.Profile;
            Assert.IsTrue(p.MusicOff && p.Owned.Contains("orb.pearl") && p.Shards == 140);

            Progression.Apply(p, new RunResult { Score = 1234, Metres = 620, Shards = 41, Obstacles = 96, Perfects = 9, Clutches = 11, Rewinds = 150, ObstaclesUndone = 6, BestStreak = 21, BestMultiplier = 5, Seconds = 4000, SecondsRewound = 250 }, new System.Collections.Generic.List<Milestone>());
            yield return Tap("STATS");
            yield return Capture("ui_stats");
            yield return Tap("MILESTONES");
            yield return Capture("ui_milestones");
            UseScreen(540, 1260);
            yield return new WaitForSecondsRealtime(0.1f);
            yield return Capture("ui_milestones_21x9");
            yield return Tap("BACK");
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Capture("ui_menu_21x9");
            UseScreen(768, 1024);
            yield return new WaitForSecondsRealtime(0.1f);
            yield return Capture("ui_menu_tablet");
        }

        [UnityTest]
        public IEnumerator Daily_pause_and_game_over_flow()
        {
            _game.InputOverride = AutoPilot.Expert().Decide;
            yield return Tap("DAILY CHALLENGE");
            yield return Until(() => _game.Phase == GamePhase.Playing, 1f, "start");
            Assert.AreSame(_game.Daily, _game.Mode);
            var expected = new ObstacleCourse(_game.Config.Simulation, DailyMode.SeedOf(DailyMode.DayOf(System.DateTime.UtcNow)), System.Array.ConvertAll(_game.Config.Patterns, a => a.Pattern));
            for (int i = 0; i < 20; i++) Assert.AreEqual((expected.Get(i).Kind, expected.Get(i).Y), (_game.Run.Course.Get(i).Kind, _game.Run.Course.Get(i).Y));

            yield return Until(() => _game.Run.State.ObstaclesPassed >= 3, 15f, "some progress");
            _game.Pause();
            float y = _game.Orb.Y;
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Capture("ui_paused");
            Assert.AreEqual(y, _game.Orb.Y);
            yield return Tap("CONTINUE");
            Assert.AreEqual(GamePhase.Paused, _game.Phase, "there is a moment to get ready");
            yield return Until(() => _game.Phase == GamePhase.Playing && _game.Orb.Y > y, 1.5f, "continuing");

            _game.InputOverride = _ => false;
            yield return Until(() => _game.Phase == GamePhase.Dead, 60f, "crash");
            Assert.AreEqual(_game.LastResult.Score, SaveSystem.Profile.BestOnDay(_game.Daily.Day));
            Assert.AreEqual(0, SaveSystem.Profile.BestScore);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Capture("ui_game_over");
            yield return Tap("MENU");
            Assert.AreEqual(GamePhase.Menu, _game.Phase, "the menu button must not restart the run");

            yield return Tap("PLAY");
            yield return Until(() => _game.Phase == GamePhase.Dead, 60f, "second crash");
            yield return new WaitForSecondsRealtime(_game.Config.DeathLockout);
            yield return Tap("PLAY AGAIN");
            Assert.AreNotEqual(GamePhase.Dead, _game.Phase);
            Assert.AreSame(_game.Classic, _game.Mode);
        }

        [UnityTest]
        public IEnumerator Every_cosmetic_draws()
        {
            _game.InputOverride = AutoPilot.Expert().Decide;
            _game.Restart(7);
            yield return Until(() => _game.Run.State.ObstaclesPassed >= 1, 15f, "first gate");
            for (int style = 1; style < 5; style++)
            {
                foreach (Cosmetic c in _game.Config.Cosmetics) if (c.Style == style) _game.Look.TryOn(c);
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Capture("look_" + style);
                Assert.Less(_world.ShapeCount, 1100);
            }
        }

        [UnityTest]
        public IEnumerator Music_turns_around_without_reverse_playback()
        {
            AudioManager.FullAudio = false; // as in a browser
            try
            {
                yield return SceneManager.LoadSceneAsync("Game");
                _game = Object.FindFirstObjectByType<GameManager>();
                _camera = Camera.main;
                var forward = GameObject.Find("Music").GetComponents<AudioSource>();
                var backward = GameObject.Find("Music Backwards").GetComponents<AudioSource>();
                bool hold = false;
                _game.InputOverride = _ => hold;
                _game.Restart(7);
                yield return Until(() => _game.Phase == GamePhase.Playing && _game.Orb.Y > 5f, 4f, "a run");
                yield return new WaitForSecondsRealtime(0.3f);
                Assert.IsTrue(forward[0].isPlaying && !backward[0].isPlaying);
                float before = forward[0].time;
                hold = true;
                yield return Until(() => backward[0].isPlaying, 0.5f, "backwards music");
                Assert.IsFalse(forward[0].isPlaying);
                Assert.AreEqual(before, backward[0].clip.length - backward[0].time, 0.3f, "carries on from the same moment");
                hold = false;
                yield return Until(() => forward[0].isPlaying && !backward[0].isPlaying, 0.5f, "forward music");
            }
            finally { AudioManager.FullAudio = true; }
        }

        [Test]
        public void A_damaged_save_falls_back_to_the_backup()
        {
            SaveSystem.Profile.BestScore = 10;
            SaveSystem.Save();
            SaveSystem.Profile.BestScore = 20;
            SaveSystem.Save();
            File.WriteAllText(_saveFile, "{\"Version\":1,\"Best");
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Could not read"));
            SaveSystem.UseFile(_saveFile);
            Assert.AreEqual(10, SaveSystem.Profile.BestScore);
        }

        [Test]
        public void All_interface_text_has_glyphs()
        {
            string all = "0123456789+*<>:.,-/%!";
            foreach (Cosmetic c in _game.Config.Cosmetics) all += c.Name;
            foreach (Milestone m in Milestone.All) all += m.Text;
            foreach (var text in Object.FindObjectsByType<StrokeText>(FindObjectsInactive.Include, FindObjectsSortMode.None)) all += text.Text;
            foreach (char c in all) if (c != ' ') Assert.IsNotNull(StrokeFont.Get(c), "no glyph for " + c);
        }

        long _leastAllocated;

        IEnumerator MeasureAllocations(float seconds)
        {
            _leastAllocated = long.MaxValue;
            int frame = 0, shapes = 0;
            float overdraw = 0f;
            using var gc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
            for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end; frame++)
            {
                yield return null;
                if (frame > 5) _leastAllocated = System.Math.Min(_leastAllocated, gc.LastValue);
                shapes = Mathf.Max(shapes, _world.ShapeCount);
                overdraw = Mathf.Max(overdraw, _world.Overdraw);
            }
            TestContext.WriteLine($"most shapes in a frame {shapes}, most overdraw {overdraw:0.0}x");
            Assert.Less(shapes, 1100);
        }

        [UnityTest]
        public IEnumerator Autopilot_plays_the_real_scene()
        {
            var pilot = AutoPilot.Expert();
            var timed = new RunSimulation(_game.Config.Simulation, 5);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 2400 && !timed.IsDead; i++) timed.Tick(pilot.Decide(timed));
            TestContext.WriteLine($"menu demo costs {watch.Elapsed.TotalMilliseconds / timed.State.Time / 60f:0.000} ms per 60 Hz frame");
            _game.InputOverride = pilot.Decide;
            _game.Restart(7);
            yield return Until(() => _game.Run.State.ObstaclesPassed >= 1, 15f, "first gate");
            yield return Capture("3_forward");
            yield return Until(() => _game.Run.IsRewinding && _game.Run.BestY - _game.Orb.Y > 1.2f, 20f, "a long rewind");
            yield return Capture("4_rewind");
            yield return Until(() => _game.Run.IsRewinding && _game.Run.Rate < -1.6f, 20f, "rewinding at speed");
            var layers = GameObject.Find("Music").GetComponents<AudioSource>();
            int before = layers[0].timeSamples;
            yield return new WaitForSecondsRealtime(0.1f);
            int moved = layers[0].timeSamples - before, spread = 0;
            foreach (var layer in layers) spread = Mathf.Max(spread, Mathf.Abs(layer.timeSamples - layers[0].timeSamples));
            TestContext.WriteLine($"music moved {moved} samples while rewinding, layers within {spread} samples of each other");
            yield return MeasureAllocations(6f);
            long playing = _leastAllocated;
            Assert.AreNotEqual(GamePhase.Dead, _game.Phase);
            Assert.Greater(_game.Run.State.ObstaclesPassed, 3);
            // Same scene with every game script off: what remains belongs to the editor and URP.
            var scripts = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            foreach (var script in scripts) if (script.GetType().Namespace == "Rewind.Game") script.enabled = false;
            yield return MeasureAllocations(1.5f);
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
        public IEnumerator Every_kind_of_obstacle_appears_in_the_scene()
        {
            float[] unlock = _game.Config.Simulation.UnlockAt, saved = (float[])unlock.Clone();
            for (int i = 0; i < unlock.Length; i++) unlock[i] = i * 6f;
            _game.InputOverride = AutoPilot.Expert().Decide;
            _game.Restart(12);
            for (int i = 1; i < ObstacleCourse.KindCount; i++)
            {
                int index = i;
                yield return Until(() => _game.Phase == GamePhase.Playing && _game.Run.State.ObstaclesPassed == index
                    && _game.Run.Course.Get(index).Bottom - _game.Orb.Y < 2.2f, 25f, "obstacle " + index);
                yield return Capture("kind_" + index);
            }
            yield return Until(() => _game.Run.State.ObstaclesPassed >= ObstacleCourse.KindCount, 20f, "clearing them all");
            System.Array.Copy(saved, unlock, unlock.Length);
            Assert.Greater(_game.Run.Score, 60);
        }

        [UnityTest]
        public IEnumerator Patterns_from_the_assets_play_in_the_scene()
        {
            var assets = _game.Config.Patterns;
            Assert.GreaterOrEqual(assets.Length, 20);
            float[] unlock = _game.Config.Simulation.UnlockAt, saved = (float[])unlock.Clone();
            try
            {
                foreach (string name in new[] { "Second Thoughts", "Gauntlet", "Trapdoor" })
                {
                    ObstaclePattern pattern = System.Array.Find(assets, a => a.Pattern.Name == name).Pattern;
                    // Know only what the pattern needs, so it comes up as early as possible.
                    for (int i = 0; i < unlock.Length; i++) unlock[i] = float.MaxValue;
                    foreach (var step in pattern.Steps) unlock[(int)step.Kind] = 0f;
                    unlock[0] = 0f;
                    _game.UsePatterns(new[] { new ObstaclePattern { Name = name, Steps = pattern.Steps } });
                    _game.InputOverride = AutoPilot.Expert().Decide;
                    _game.Restart(3);
                    yield return Until(() => _game.Phase == GamePhase.Playing, 2f, "start");
                    ObstacleCourse course = _game.Run.Course;
                    int first = 1;
                    while (course.GetPattern(first) == null) first++;
                    yield return Until(() => _game.Run.State.ObstaclesPassed == first && course.Get(first).Bottom - _game.Orb.Y < 1.6f, 25f, name);
                    yield return Capture("pattern_" + name.Replace(" ", ""));
                }
            }
            finally { System.Array.Copy(saved, unlock, unlock.Length); }
        }

        [UnityTest]
        public IEnumerator Rapid_restarts_leave_nothing_behind()
        {
            int objects = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length, most = 0;
            _game.InputOverride = _ => false;
            for (uint i = 0; i < 40; i++)
            {
                _game.Restart(i + 1);
                for (int f = 0; f < (int)(i % 5) * 4; f++) { yield return null; most = Mathf.Max(most, _world.ShapeCount); }
            }
            yield return Until(() => _game.Phase == GamePhase.Playing, 2f, "play after mashing restart");
            yield return Until(() => _game.Orb.Y > 2f, 3f, "normal movement");
            Assert.AreEqual(objects, Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
            Assert.Less(most, 1200, "shape budget");
            TestContext.WriteLine($"peak shapes {most}");
        }
    }
}
