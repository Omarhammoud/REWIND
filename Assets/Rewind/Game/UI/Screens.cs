using System;
using System.Collections.Generic;
using Rewind.Core;
using UnityEngine;

namespace Rewind.Game
{
    /// <summary>A full-screen page. Built once, refreshed each time it is shown.</summary>
    public abstract class Page
    {
        public readonly RectTransform Root;
        protected readonly GameManager Game;
        protected readonly UIManager Ui;
        protected static Profile Profile => SaveSystem.Profile;

        protected Page(UIManager ui, GameManager game, string name)
        {
            Ui = ui;
            Game = game;
            Root = UiKit.Rect(ui.SafeArea, name);
            Root.gameObject.SetActive(false);
        }

        public void Show(bool on)
        {
            if (on == Root.gameObject.activeSelf) return;
            Root.gameObject.SetActive(on);
            if (on) OnShow(); else OnHide();
        }

        protected virtual void OnShow() { }
        protected virtual void OnHide() { }

        protected void Header(string title) =>
            UiKit.Place(UiKit.Text(Root, title, 62f, UiKit.Ink), 1f, 0f, -130f, 900f, 80f);

        protected void BackButton() =>
            UiKit.Place(UiKit.Button(Root, "BACK", 34f, UiKit.Mint, Ui.ShowMenu), 0f, 0f, 120f, 360f, 110f);
    }

    public sealed class MenuPage : Page
    {
        readonly StrokeText _best, _shards;
        readonly UiButton _daily;

        public MenuPage(UIManager ui, GameManager game) : base(ui, game, "Menu")
        {
            _shards = UiKit.Place(UiKit.Text(Root, "", 34f, UiKit.Shard, TextAnchor.MiddleRight), 1f, 235f, -70f, 440f, 50f);
            _best = UiKit.Place(UiKit.Text(Root, "", 58f, UiKit.Ink), 0.685f, 0f, 0f, 900f, 70f);

            UiButton play = UiKit.Place(UiKit.Button(Root, "PLAY", 74f, UiKit.Mint, () => Game.Play(Game.Classic)), 0.5f, 0f, 150f, 640f, 190f);
            play.Frame.Style(34f, 1f, 0.1f);
            _daily = UiKit.Place(UiKit.Button(Root, "DAILY CHALLENGE", 36f, UiKit.Amber, () => Game.Play(Game.Daily)), 0.5f, 0f, -20f, 640f, 116f);

            UiKit.Place(UiKit.Button(Root, "STYLE", 30f, UiKit.Ink, () => Ui.Show(Ui.Style)), 0f, -315f, 130f, 295f, 110f);
            UiKit.Place(UiKit.Button(Root, "STATS", 30f, UiKit.Ink, () => Ui.Show(Ui.Stats)), 0f, 0f, 130f, 295f, 110f);
            UiKit.Place(UiKit.Button(Root, "SETTINGS", 30f, UiKit.Ink, () => Ui.Show(Ui.Settings)), 0f, 315f, 130f, 295f, 110f);
        }

        protected override void OnShow()
        {
            _best.Text = Profile.BestScore > 0 ? "BEST " + Profile.BestScore : "";
            _shards.Text = Profile.Shards + " SHARDS";
            int today = Profile.BestOnDay(DailyMode.DayOf(DateTime.UtcNow));
            _daily.Label.Text = today > 0 ? "DAILY CHALLENGE  " + today : "DAILY CHALLENGE";
        }
    }

    public sealed class GameOverPage : Page
    {
        readonly StrokeText _headline, _score, _best, _details, _milestone;
        readonly UiButton _again;
        public readonly UiButton Menu;

        public GameOverPage(UIManager ui, GameManager game) : base(ui, game, "Game Over")
        {
            UiKit.Shade(Root, 0.7f, false);
            _headline = UiKit.Place(UiKit.Text(Root, "", 44f, UiKit.Amber), 1f, 0f, -190f, 960f, 60f);
            _score = UiKit.Place(UiKit.Text(Root, "", 170f, UiKit.Ink, TextAnchor.MiddleCenter, 0.1f), 1f, 0f, -350f, 960f, 190f);
            _best = UiKit.Place(UiKit.Text(Root, "", 38f, UiKit.Mint), 1f, 0f, -495f, 900f, 50f);
            _details = UiKit.Place(UiKit.Text(Root, "", 32f, UiKit.Ink), 1f, 0f, -580f, 960f, 46f);
            _milestone = UiKit.Place(UiKit.Text(Root, "", 32f, UiKit.Shard), 1f, 0f, -665f, 960f, 46f);

            // Any tap restarts; this button is there to say so.
            _again = UiKit.Place(UiKit.Button(Root, "PLAY AGAIN", 54f, UiKit.Mint, null), 0f, 0f, 330f, 700f, 160f);
            _again.Frame.Style(30f, 1f, 0.1f);
            Menu = UiKit.Place(UiKit.Button(Root, "MENU", 34f, UiKit.Ink, Game.OpenMenu), 0f, 0f, 150f, 360f, 110f);
        }

        protected override void OnShow()
        {
            RunResult r = Game.LastResult;
            bool daily = r.Day != 0;
            _headline.Text = Game.IsNewBest ? (daily ? "BEST OF THE DAY" : "NEW BEST") : daily ? "DAILY CHALLENGE" : "";
            _score.Text = r.Score.ToString();
            _best.Text = (daily ? "TODAY'S BEST " : "BEST ") + Game.Mode.Best(Profile);
            _details.Text = $"{r.Metres} M   {r.Shards} {(r.Shards == 1 ? "SHARD" : "SHARDS")}   STREAK {r.BestStreak}";
            var reached = Game.ReachedMilestones;
            _milestone.Text = reached.Count == 0 ? "" : reached.Count == 1
                ? $"{reached[0].Text}  +{reached[0].Reward}" : $"{reached.Count} MILESTONES  +{Total(reached)} SHARDS";
        }

        static int Total(IReadOnlyList<Milestone> reached)
        {
            int sum = 0;
            for (int i = 0; i < reached.Count; i++) sum += reached[i].Reward;
            return sum;
        }
    }

    public sealed class PausedPage : Page
    {
        public PausedPage(UIManager ui, GameManager game) : base(ui, game, "Paused")
        {
            UiKit.Shade(Root, 0.75f, true);
            UiKit.Place(UiKit.Text(Root, "PAUSED", 80f, UiKit.Ink), 0.65f, 0f, 0f, 900f, 100f);
            UiKit.Place(UiKit.Button(Root, "CONTINUE", 54f, UiKit.Mint, Ui.Resume), 0.5f, 0f, 0f, 700f, 160f);
            UiKit.Place(UiKit.Button(Root, "MENU", 34f, UiKit.Ink, Game.OpenMenu), 0.5f, 0f, -170f, 360f, 110f);
        }
    }

    public sealed class SettingsPage : Page
    {
        readonly List<Action> _refresh = new List<Action>();

        public SettingsPage(UIManager ui, GameManager game) : base(ui, game, "Settings")
        {
            UiKit.Shade(Root, 0.92f, true);
            Header("SETTINGS");
            Toggle(0, "MUSIC", p => !p.MusicOff, (p, on) => p.MusicOff = !on);
            Toggle(1, "SOUND", p => !p.SoundOff, (p, on) => p.SoundOff = !on);
            Toggle(2, "VIBRATION", p => !p.VibrationOff, (p, on) => { p.VibrationOff = !on; if (on) HapticManager.Sample(); });
            Toggle(3, "REDUCE MOTION", p => p.ReduceMotion, (p, on) => p.ReduceMotion = on);
            UiKit.Place(UiKit.Text(Root, "LESS SHAKE, TILT AND SCREEN DISTORTION", 22f, new Color(1f, 1f, 1f, 0.55f)), 1f, 0f, -905f, 840f, 40f);
            BackButton();
        }

        void Toggle(int row, string name, Func<Profile, bool> get, Action<Profile, bool> set)
        {
            float y = -330f - row * 160f;
            UiKit.Place(UiKit.Text(Root, name, 42f, UiKit.Ink, TextAnchor.MiddleLeft), 1f, -130f, y, 580f, 60f);
            UiButton button = null;
            button = UiKit.Place(UiKit.Button(Root, name + " SWITCH", 36f, UiKit.Mint, () =>
            {
                set(Profile, !get(Profile));
                SaveSystem.Save();
                Refresh();
            }), 1f, 320f, y, 200f, 104f);

            void Refresh()
            {
                bool on = get(Profile);
                button.Label.Text = on ? "ON" : "OFF";
                button.Frame.Fill = on ? 1f : 0f;
                button.Label.color = on ? UiKit.Mint : new Color(1f, 1f, 1f, 0.55f);
            }
            _refresh.Add(Refresh);
        }

        protected override void OnShow()
        {
            foreach (Action refresh in _refresh) refresh();
        }
    }

    public sealed class StatsPage : Page
    {
        readonly RectTransform _numbers, _goals;
        readonly List<(StrokeText value, Func<Profile, string> read)> _rows = new List<(StrokeText, Func<Profile, string>)>();
        readonly List<(Milestone goal, StrokeFrame bar, StrokeText name, StrokeText state)> _bars = new List<(Milestone, StrokeFrame, StrokeText, StrokeText)>();
        readonly UiButton _switch;

        public StatsPage(UIManager ui, GameManager game) : base(ui, game, "Stats")
        {
            UiKit.Shade(Root, 0.92f, true);
            Header("STATISTICS");
            _switch = UiKit.Place(UiKit.Button(Root, "MILESTONES", 32f, UiKit.Shard, () => ShowGoals(!_goals.gameObject.activeSelf)), 1f, 0f, -270f, 560f, 100f);

            _numbers = UiKit.Rect(Root, "Numbers");
            Row("BEST SCORE", p => p.BestScore.ToString());
            Row("LONGEST RUN", p => p.BestMetres + " M");
            Row("BEST STREAK", p => p.BestStreak.ToString());
            Row("RUNS", p => p.Runs.ToString());
            Row("DISTANCE", p => p.Metres + " M");
            Row("OBSTACLES CLEARED", p => p.Obstacles.ToString());
            Row("PERFECT PASSES", p => p.Perfects.ToString());
            Row("CLUTCH SAVES", p => p.Clutches.ToString());
            Row("REWINDS", p => p.Rewinds.ToString());
            Row("TIME REWOUND", p => Clock(p.SecondsRewound));
            Row("TIME PLAYED", p => Clock(p.SecondsPlayed));

            _goals = UiKit.Rect(Root, "Goals");
            for (int i = 0; i < Milestone.All.Length; i++)
            {
                float y = -405f - i * 112f;
                StrokeFrame bar = UiKit.Place(new GameObject("Bar", typeof(StrokeFrame)).GetComponent<StrokeFrame>(), 1f, 0f, 0f, 0f, 0f);
                bar.transform.SetParent(_goals, false);
                UiKit.Place(bar, 1f, 0f, y, 940f, 92f);
                bar.color = UiKit.Shard;
                bar.raycastTarget = false;
                bar.Style(18f, 0.35f, 0.1f);
                StrokeText name = UiKit.Place(UiKit.Text(_goals, Milestone.All[i].Text, 28f, UiKit.Ink, TextAnchor.MiddleLeft), 1f, -100f, y, 670f, 40f);
                StrokeText state = UiKit.Place(UiKit.Text(_goals, "", 26f, UiKit.Shard, TextAnchor.MiddleRight), 1f, 345f, y, 200f, 40f);
                _bars.Add((Milestone.All[i], bar, name, state));
            }
            BackButton();
        }

        void Row(string name, Func<Profile, string> read)
        {
            float y = -410f - _rows.Count * 88f;
            UiKit.Place(UiKit.Text(_numbers, name, 32f, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleLeft), 1f, -150f, y, 600f, 46f);
            _rows.Add((UiKit.Place(UiKit.Text(_numbers, "", 34f, UiKit.Mint, TextAnchor.MiddleRight), 1f, 310f, y, 300f, 46f), read));
        }

        static string Clock(float seconds)
        {
            int s = (int)seconds;
            return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
        }

        public void ShowGoals(bool on)
        {
            _goals.gameObject.SetActive(on);
            _numbers.gameObject.SetActive(!on);
            _switch.Label.Text = on ? "NUMBERS" : "MILESTONES";
        }

        protected override void OnShow()
        {
            ShowGoals(false);
            foreach (var (value, read) in _rows) value.Text = read(Profile);
            foreach (var (goal, bar, name, state) in _bars)
            {
                bool done = Profile.Milestones.Contains(goal.Id);
                bar.Fill = done ? 1f : goal.Progress(Profile) / (float)goal.Target;
                name.color = UiKit.Ink;
                state.Text = done ? "DONE" : "+" + goal.Reward;
            }
        }
    }

    /// <summary>Browse, try on, buy and equip. The self-playing game behind the page is the preview.</summary>
    public sealed class StylePage : Page
    {
        sealed class Row
        {
            public Cosmetic[] Items;
            public int Index;
            public StrokeText Name;
            public UiButton Action;
        }

        static readonly string[] Titles = { "ORB", "TRAIL", "SPARKS", "WORLD" };
        readonly Row[] _rows = new Row[4];
        readonly StrokeText _shards;

        public StylePage(UIManager ui, GameManager game) : base(ui, game, "Style")
        {
            UiKit.Shade(Root, 0.25f, true);
            Header("STYLE");
            _shards = UiKit.Place(UiKit.Text(Root, "", 36f, UiKit.Shard), 1f, 0f, -215f, 800f, 50f);
            for (int i = 0; i < _rows.Length; i++)
            {
                int slot = i;
                float y = -345f - i * 176f;
                var row = _rows[i] = new Row { Items = Array.FindAll(game.Config.Cosmetics, c => (int)c.Slot == slot) };
                UiKit.Place(UiKit.Text(Root, Titles[i], 24f, new Color(1f, 1f, 1f, 0.6f)), 1f, -170f, y + 62f, 400f, 34f);
                UiKit.Place(UiKit.Button(Root, "<", 40f, UiKit.Ink, () => Step(row, -1)), 1f, -430f, y, 100f, 104f).name = Titles[i] + " PREVIOUS";
                row.Name = UiKit.Place(UiKit.Text(Root, "", 38f, UiKit.Ink), 1f, -170f, y, 390f, 56f);
                UiKit.Place(UiKit.Button(Root, ">", 40f, UiKit.Ink, () => Step(row, 1)), 1f, 90f, y, 100f, 104f).name = Titles[i] + " NEXT";
                row.Action = UiKit.Place(UiKit.Button(Root, Titles[i] + " ACTION", 30f, UiKit.Mint, () => Act(row)), 1f, 325f, y, 330f, 104f);
            }
            BackButton();
        }

        protected override void OnShow()
        {
            for (int i = 0; i < _rows.Length; i++)
            {
                string equipped = Profile.EquippedIn(i);
                _rows[i].Index = Mathf.Max(0, Array.FindIndex(_rows[i].Items, c => c.Id == equipped));
            }
            Refresh();
        }

        protected override void OnHide() => Game.Look.Refresh(); // take off whatever was only tried on

        void Step(Row row, int by)
        {
            row.Index = (row.Index + by + row.Items.Length) % row.Items.Length;
            Game.Look.TryOn(row.Items[row.Index]);
            Refresh();
        }

        void Act(Row row)
        {
            Cosmetic item = row.Items[row.Index];
            if (!Profile.Owns(item.Id, item.Price) && !Profile.TryBuy(item.Id, item.Price)) return;
            Profile.Equip((int)item.Slot, item.Id);
            SaveSystem.Save();
            Refresh();
        }

        void Refresh()
        {
            _shards.Text = Profile.Shards + " SHARDS";
            foreach (Row row in _rows)
            {
                Cosmetic item = row.Items[row.Index];
                row.Name.Text = item.Name;
                string equipped = Profile.EquippedIn((int)item.Slot);
                bool on = equipped == item.Id || (equipped == "" && item.Price == 0), owned = Profile.Owns(item.Id, item.Price);
                row.Action.Label.Text = on ? "IN USE" : owned ? "USE" : item.Price + " SHARDS";
                row.Action.Frame.color = row.Action.Label.color = owned ? UiKit.Mint : UiKit.Shard;
                row.Action.Interactable = !on && (owned || Profile.Shards >= item.Price);
            }
        }
    }
}
