using System.Collections.Generic;
using UnityEngine;

namespace BitboxUI
{
    /// <summary>
    /// Shared bookkeeping for modal UI (dialogs, text input): which are open, suspending the game
    /// (<c>Time.timeScale = 0</c>) while any of them asks for it, and restoring the previous time scale
    /// when the last one closes. Gameplay input should check <see cref="InputBlocked"/>.
    /// </summary>
    public static class PixelModal
    {
        static readonly HashSet<object> Open = new HashSet<object>();
        static readonly HashSet<object> Suspending = new HashSet<object>();
        static float _savedTimeScale = 1f;

        /// <summary>True while any modal UI is open.</summary>
        public static bool AnyOpen => Open.Count > 0;

        /// <summary>How many modal UIs are open.</summary>
        public static int OpenCount => Open.Count;

        /// <summary>Frame on which a modal last consumed a dismiss click/key.</summary>
        public static int DismissFrame { get; private set; } = -1;

        /// <summary>True when gameplay should ignore input: a modal is open, or one was just dismissed by
        /// this frame's click/key (so that input doesn't also act on the game).</summary>
        public static bool InputBlocked => AnyOpen || DismissFrame == Time.frameCount;

        /// <summary>
        /// Like <see cref="InputBlocked"/>, but for UI at <paramref name="target"/>: false when no modal is
        /// open, or when <paramref name="target"/> is inside an open modal's own hierarchy (the owner
        /// passed to <see cref="Begin"/> is a Component or GameObject that <paramref name="target"/> is
        /// under), so widgets in the modal UI the player is looking at keep working. Always true on the
        /// frame a modal was dismissed.
        /// </summary>
        public static bool InputBlockedFor(Transform target)
        {
            if (DismissFrame == Time.frameCount) return true;
            if (Open.Count == 0) return false;
            if (!target) return true;
            foreach (object owner in Open)
            {
                Transform t = owner is Component c && c ? c.transform : owner is GameObject g && g ? g.transform : null;
                if (t && target.IsChildOf(t)) return false;
            }
            return true;
        }

        /// <summary>Register <paramref name="owner"/> as open; with <paramref name="suspend"/>, pause the game.</summary>
        public static void Begin(object owner, bool suspend)
        {
            if (!Open.Add(owner)) return;
            if (!suspend) return;
            if (Suspending.Count == 0)
            {
                _savedTimeScale = Time.timeScale;
                Time.timeScale = 0f;
            }
            Suspending.Add(owner);
        }

        /// <summary>
        /// Change whether open modal <paramref name="owner"/> pauses the game, e.g. when its Suspend Game
        /// setting is toggled while it's showing.
        /// </summary>
        public static void SetSuspending(object owner, bool suspend)
        {
            if (!Open.Contains(owner)) return;
            if (suspend)
            {
                if (Suspending.Contains(owner)) return;
                if (Suspending.Count == 0)
                {
                    _savedTimeScale = Time.timeScale;
                    Time.timeScale = 0f;
                }
                Suspending.Add(owner);
            }
            else if (Suspending.Remove(owner) && Suspending.Count == 0) Time.timeScale = _savedTimeScale;
        }

        /// <summary>Unregister <paramref name="owner"/>; the game resumes when no suspending modal remains.</summary>
        public static void End(object owner)
        {
            if (!Open.Remove(owner)) return;
            if (Suspending.Remove(owner) && Suspending.Count == 0) Time.timeScale = _savedTimeScale;
        }

        /// <summary>
        /// True if <paramref name="t"/> is part of open modal UI: it is the object of an open modal owner
        /// (a component, e.g. a <see cref="PixelDialog"/>) or under it. Widgets inside a modal use this to
        /// keep handling input while <see cref="InputBlocked"/> blocks everything else.
        /// </summary>
        public static bool IsInOpenModal(Transform t)
        {
            if (!t) return false;
            foreach (object owner in Open)
                if (owner is Component c && c && t.IsChildOf(c.transform)) return true;
            return false;
        }

        /// <summary>Note that this frame's click/key dismissed a modal.</summary>
        public static void MarkDismissed() => DismissFrame = Time.frameCount;

        // Statics survive entering Play mode when domain reload is disabled; start each session clean.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Open.Clear();
            Suspending.Clear();
            _savedTimeScale = 1f;
            DismissFrame = -1;
        }
    }
}
