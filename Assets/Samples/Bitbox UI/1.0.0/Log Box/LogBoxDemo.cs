using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace BitboxUI.Samples
{
    /// <summary>
    /// Bitbox UI log box demo: two <see cref="PixelLog"/>s in different styles.
    ///   - Event Log: a framed log with timestamps, fed by a simulated game (coins, doors, quests, the odd
    ///     warning or error) about once a second. It sticks to the bottom until you scroll up; old entries
    ///     are dropped past Max Entries without moving what you're reading. It can mirror the Unity Console.
    ///   - Combat log: a borderless see-through HUD in the corner, a few lines tall, with no scrollbar.
    ///
    /// Controls:
    ///   1-5        add a Debug / Info / Event / Warning / Error entry by hand
    ///   Shift+1-5  show or hide that level (ShowLevels)
    ///   T          timestamps: none, game time, wall clock
    ///   R          collapse repeats on or off
    ///   U          capture the Unity log on or off;  L  call Debug.LogWarning
    ///   P          pause the simulated feed;  C  clear both logs
    ///   Wheel, scrollbar, or click the log then Up/Down, Page Up/Down, Home/End: scroll
    /// </summary>
    public class LogBoxDemo : MonoBehaviour
    {
        [SerializeField] PixelLog eventLog;
        [SerializeField] PixelLog combatLog;
        [Tooltip("Shows the logs' settings. Optional.")]
        [SerializeField] PixelText status;

        [Header("Simulated feed")]
        [Tooltip("Seconds between event log messages (real time), randomised a little.")]
        [SerializeField, Min(0.1f)] float feedInterval = 1.1f;
        [Tooltip("Seconds between combat log lines (real time), randomised a little.")]
        [SerializeField, Min(0.1f)] float combatInterval = 0.8f;
        [Tooltip("Chance that a message repeats the previous one, to show Collapse Repeats.")]
        [SerializeField, Range(0f, 1f)] float repeatChance = 0.2f;

        [SerializeField] string[] events =
        {
            "Picked up 3 coins", "Door unlocked", "Found a rusty key", "Quest updated: The Lighthouse",
            "Picked up 1 coin", "Chest opened: 2 potions", "Reached Hollowmere", "Lever pulled somewhere",
            "Level up! You are now level 4", "Learned a new song",
        };
        [SerializeField] string[] infos =
        {
            "Autosaved", "It starts to rain", "The ferryman waves", "Night falls", "Shop restocked",
            "A bell rings in the distance",
        };
        [SerializeField] string[] warnings =
        {
            "Low health", "Torch is burning out", "Inventory almost full", "You are being followed",
        };
        [SerializeField] string[] errors =
        {
            "Save failed: disk full", "Connection to relay lost", "The bridge collapsed!",
        };
        [SerializeField] string[] debugs =
        {
            "AI: slime path recomputed (14 nodes)", "Spawner: 3 bats at cave_02", "Chunk 7,3 loaded",
            "Tick 120 ms (slow frame)",
        };
        [SerializeField] string[] enemies = { "Slime", "Bat", "Skeleton", "Crab" };

        static readonly LogLevel[] Levels = { LogLevel.Debug, LogLevel.Info, LogLevel.Event, LogLevel.Warning, LogLevel.Error };
        static readonly string[] LevelNames = { "dbg", "info", "event", "warn", "err" };

        float _nextFeed, _nextCombat;
        bool _paused;
        string _lastFeed;
        LogLevel _lastFeedLevel;
        int _hp = 30, _manual;
        bool _statusDirty = true;
        readonly StringBuilder _sb = new StringBuilder(256);

        void Start()
        {
            float now = Time.unscaledTime;
            _nextFeed = now + feedInterval;
            _nextCombat = now + combatInterval;

            if (eventLog)
            {
                eventLog.Info("Welcome back. The feed below is a simulated game.");
                eventLog.Info("Scroll up to read: new entries won't move you.");
                eventLog.onEntryAdded.AddListener(_ => _statusDirty = true);
            }
            if (combatLog) combatLog.Event("Entered the Sunken Cave");
        }

        void Update()
        {
            // The logs keep running in real time, even if a dialog has paused the game.
            float now = Time.unscaledTime;
            if (!_paused && now >= _nextFeed)
            {
                _nextFeed = now + feedInterval * Random.Range(0.6f, 1.4f);
                Feed();
            }
            if (!_paused && now >= _nextCombat)
            {
                _nextCombat = now + combatInterval * Random.Range(0.6f, 1.4f);
                Combat();
            }

            HandleKeys();
            if (_statusDirty) UpdateStatus();
        }

        void Feed()
        {
            if (!eventLog) return;
            if (_lastFeed != null && Random.value < repeatChance)
            {
                eventLog.Log(_lastFeed, _lastFeedLevel);   // the same message again: shown as "(x2)"
                return;
            }
            float r = Random.value;
            LogLevel level = r < 0.45f ? LogLevel.Event
                           : r < 0.72f ? LogLevel.Info
                           : r < 0.84f ? LogLevel.Debug
                           : r < 0.95f ? LogLevel.Warning
                           : LogLevel.Error;
            string[] pool = level == LogLevel.Event ? events
                          : level == LogLevel.Info ? infos
                          : level == LogLevel.Debug ? debugs
                          : level == LogLevel.Warning ? warnings
                          : errors;
            if (pool == null || pool.Length == 0) return;
            _lastFeed = pool[Random.Range(0, pool.Length)];
            _lastFeedLevel = level;
            eventLog.Log(_lastFeed, level);
        }

        void Combat()
        {
            if (!combatLog || enemies.Length == 0) return;
            string enemy = enemies[Random.Range(0, enemies.Length)];
            float r = Random.value;
            if (r < 0.45f) combatLog.Info($"You hit {enemy} for {Random.Range(2, 7)}");
            else if (r < 0.55f) combatLog.Event($"Critical! {enemy} takes {Random.Range(10, 16)}");
            else if (r < 0.65f) combatLog.Event($"{enemy} defeated (+{Random.Range(3, 9)} xp)");
            else if (r < 0.75f) combatLog.Info("You miss");
            else
            {
                int dmg = Random.Range(1, 5);
                _hp -= dmg;
                if (_hp <= 0)
                {
                    combatLog.Error("You were knocked out!");
                    combatLog.Event("You wake up at the inn");
                    _hp = 30;
                }
                else combatLog.Warning($"{enemy} hits you for {dmg}");
            }
        }

        void HandleKeys()
        {
            var kb = Keyboard.current;
            if (kb == null || !eventLog) return;
            // Ignore keys while a dialog is open, and on the frame one was dismissed.
            if (PixelModal.InputBlocked) return;
            bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;

            for (int i = 0; i < Levels.Length; i++)
            {
                if (!Pressed(kb, i)) continue;
                LogLevel level = Levels[i];
                if (shift)
                {
                    eventLog.SetLevelShown(level, !eventLog.IsLevelShown(level));
                    _statusDirty = true;
                }
                else eventLog.Log($"You pressed {i + 1}: {(level == LogLevel.Info || level == LogLevel.Event || level == LogLevel.Error ? "an" : "a")} {level} entry (#{++_manual})", level);
            }

            if (kb.tKey.wasPressedThisFrame)
            {
                eventLog.Timestamps = (LogTimestamp)(((int)eventLog.Timestamps + 1) % 3);
                _statusDirty = true;
            }
            if (kb.rKey.wasPressedThisFrame)
            {
                eventLog.CollapseRepeats = !eventLog.CollapseRepeats;
                _statusDirty = true;
            }
            if (kb.uKey.wasPressedThisFrame)
            {
                eventLog.CaptureUnityLog = !eventLog.CaptureUnityLog;
                eventLog.Info(eventLog.CaptureUnityLog ? "Capturing the Unity log. Press L." : "Stopped capturing the Unity log.");
                _statusDirty = true;
            }
            if (kb.lKey.wasPressedThisFrame)
                Debug.LogWarning($"Debug.LogWarning from LogBoxDemo at frame {Time.frameCount} <b>tags shown literally</b>");
            if (kb.pKey.wasPressedThisFrame)
            {
                _paused = !_paused;
                _statusDirty = true;
            }
            if (kb.cKey.wasPressedThisFrame)
            {
                eventLog.Clear();
                if (combatLog) combatLog.Clear();
                _statusDirty = true;
            }
        }

        static bool Pressed(Keyboard kb, int index)
        {
            KeyControl digit = index switch { 0 => kb.digit1Key, 1 => kb.digit2Key, 2 => kb.digit3Key, 3 => kb.digit4Key, _ => kb.digit5Key };
            KeyControl pad = index switch { 0 => kb.numpad1Key, 1 => kb.numpad2Key, 2 => kb.numpad3Key, 3 => kb.numpad4Key, _ => kb.numpad5Key };
            return digit.wasPressedThisFrame || pad.wasPressedThisFrame;
        }

        /// <summary>Rewrite the status text; only when something changed, not every frame.</summary>
        void UpdateStatus()
        {
            _statusDirty = false;
            if (!status || !eventLog) return;
            _sb.Clear();
            _sb.Append("<color=#9098B8>Shown (Shift+1-5)</color>\n");
            for (int i = 0; i < Levels.Length; i++)
            {
                bool shown = eventLog.IsLevelShown(Levels[i]);
                if (i > 0) _sb.Append(' ');
                if (shown) _sb.Append(LevelNames[i]);
                else _sb.Append("<color=#50566E><s>").Append(LevelNames[i]).Append("</s></color>");
            }
            string time = eventLog.Timestamps == LogTimestamp.GameTime ? "game"
                        : eventLog.Timestamps == LogTimestamp.WallClock ? "clock" : "off";
            _sb.Append("\nTimestamps: ").Append(time);
            _sb.Append("\nCollapse: ").Append(eventLog.CollapseRepeats ? "on" : "off");
            _sb.Append("\nUnity log: ").Append(eventLog.CaptureUnityLog ? "captured" : "off");
            _sb.Append("\nFeed: ").Append(_paused ? "paused" : "running");
            _sb.Append("\nEntries: ").Append(eventLog.Entries.Count).Append('/').Append(eventLog.MaxEntries);
            status.Value = _sb.ToString();
        }
    }
}
