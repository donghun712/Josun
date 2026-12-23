using UnityEngine;
using UnityEngine.InputSystem;

namespace Joseon.Gameplay.Player
{
    public sealed class PlayerInputReader : MonoBehaviour
    {
        public Vector2 Move { get; private set; }

        private void Update()
        {
#if JOSEON_RELEASE_DIAGNOSTICS
            if (Joseon.Gameplay.Prototype.EntryRoundTripProbe.Natural || Joseon.Gameplay.Prototype.EntryRoundTripProbe.FixedRoster || Joseon.Gameplay.Prototype.EntryRoundTripProbe.FieldTrial)
            { Move = Joseon.Gameplay.Prototype.EntryRoundTripProbe.NaturalMovement; return; }
#endif
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (Joseon.Gameplay.Prototype.CampaignQaSession.Active)
            { Move = Joseon.Gameplay.Prototype.CampaignQaSession.Movement; return; }
#endif
            if (Joseon.Gameplay.Prototype.QualityStressSession.Active)
            { Move = Joseon.Gameplay.Prototype.QualityStressSession.Movement; return; }
            var move = Vector2.zero;
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                move = ComposeDigitalMove(
                    keyboard[Joseon.Gameplay.Prototype.LocalOptions.Move[0]].isPressed || keyboard.leftArrowKey.isPressed,
                    keyboard[Joseon.Gameplay.Prototype.LocalOptions.Move[1]].isPressed || keyboard.rightArrowKey.isPressed,
                    keyboard[Joseon.Gameplay.Prototype.LocalOptions.Move[2]].isPressed || keyboard.downArrowKey.isPressed,
                    keyboard[Joseon.Gameplay.Prototype.LocalOptions.Move[3]].isPressed || keyboard.upArrowKey.isPressed);
            }

            var gamepad = Gamepad.current;
            if (gamepad != null && gamepad.leftStick.ReadValue().sqrMagnitude > move.sqrMagnitude)
            {
                move = gamepad.leftStick.ReadValue();
            }

            Move = Vector2.ClampMagnitude(move, 1f);
        }

        private static float ReadAxis(bool negative, bool positive)
        {
            return (positive ? 1f : 0f) - (negative ? 1f : 0f);
        }

        public static Vector2 ComposeDigitalMove(bool left, bool right, bool down, bool up)
        {
            return Vector2.ClampMagnitude(new Vector2(ReadAxis(left, right), ReadAxis(down, up)), 1f);
        }
    }
}
