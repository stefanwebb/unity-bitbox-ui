using UnityEngine;
using UnityEngine.InputSystem;

namespace BitboxUI.Samples
{
    /// <summary>
    /// Bitbox UI speech demo: a character walks back and forth while LucasArts-style text (a text-only
    /// box with a <see cref="PixelFollow"/>) stays above their head.
    ///   Click or Enter — next line (lines also advance on their own)
    ///   P              — switch between following the character and pinning the text where it appeared
    /// </summary>
    public class SpeechFollowDemo : MonoBehaviour
    {
        [Header("Character")]
        [SerializeField] Transform character;
        [SerializeField] SpriteRenderer sprite;
        [Tooltip("Walking speed in world units per second.")]
        [SerializeField] float speed = 1.5f;
        [Tooltip("The character turns around at these x positions.")]
        [SerializeField] float minX = -10f, maxX = 10f;
        [Tooltip("Sprite pixels per world unit, so the character moves in whole pixels.")]
        [SerializeField] float pixelsPerUnit = 16f;

        [Header("Speech")]
        [SerializeField] PixelFollow speech;
        [SerializeField] PixelText instructions;
        [TextArea(2, 4)]
        [SerializeField] string[] lines =
        {
            "Nice evening for a walk. A little too quiet, maybe.",
            "I'm sure the shop was right here yesterday.",
            "If anyone asks, this was all part of the plan.",
            "Keep up! The text follows me wherever I go.",
        };
        [Tooltip("Seconds a line stays up per character, before the next one.")]
        [SerializeField] float secondsPerCharacter = 0.07f;
        [SerializeField] float minSeconds = 2f;

        PixelText _speechText;
        float _x, _baseY, _dir = 1f, _nextLineAt;
        int _line = -1;

        void Start()
        {
            _x = character.position.x;
            _baseY = character.position.y;
            _speechText = speech.GetComponent<PixelBox>().Content.GetComponentInChildren<PixelText>(true);
            ShowInstructions();
            NextLine();
        }

        void Update()
        {
            Walk();

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            bool next = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) ||
                        (mouse != null && mouse.leftButton.wasPressedThisFrame);
            if (next || Time.time >= _nextLineAt) NextLine();

            if (kb != null && kb.pKey.wasPressedThisFrame)
            {
                speech.Mode = speech.Mode == PixelFollow.FollowMode.Follow ? PixelFollow.FollowMode.PinOnShow
                                                                            : PixelFollow.FollowMode.Follow;
                ShowInstructions();
            }
        }

        void Walk()
        {
            _x += _dir * speed * Time.deltaTime;
            if (_x > maxX) { _x = maxX; _dir = -1f; }
            else if (_x < minX) { _x = minX; _dir = 1f; }
            sprite.flipX = _dir < 0f;

            // A one-pixel bob, four steps a second, for a simple walk.
            float bob = Mathf.FloorToInt(Time.time * 4f) % 2 / pixelsPerUnit;
            character.position = new Vector3(Mathf.Round(_x * pixelsPerUnit) / pixelsPerUnit, _baseY + bob, character.position.z);
        }

        void NextLine()
        {
            if (lines.Length == 0) return;
            _line = (_line + 1) % lines.Length;
            _speechText.Value = lines[_line];
            _nextLineAt = Time.time + Mathf.Max(minSeconds, lines[_line].Length * secondsPerCharacter);
            // Pin On Show places the text again for each new line.
            if (speech.Mode == PixelFollow.FollowMode.PinOnShow) speech.Target = speech.Target;
        }

        void ShowInstructions()
        {
            if (!instructions) return;
            string mode = speech.Mode == PixelFollow.FollowMode.Follow ? "following" : "pinned";
            instructions.Value = "The text stays above the walking character. Click or press Enter for the next line. " +
                                 "Press P to switch between following and pinned (now " + mode + ").";
        }
    }
}
