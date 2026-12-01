using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace RESQ
{
    [RequireComponent(typeof(DynamicMoveProvider))]
    public sealed class ApartmentTestKeyboardMoveInput : MonoBehaviour
    {
        private DynamicMoveProvider moveProvider;
        private XRInputValueReader<Vector2> moveInput;
        private XRInputValueReader.InputSourceMode originalInputSourceMode;
        private InputAction originalMoveAction;

        private void Awake()
        {
            moveProvider = GetComponent<DynamicMoveProvider>();
            moveInput = moveProvider.leftHandMoveInput;
            originalInputSourceMode = moveInput.inputSourceMode;

            if (originalInputSourceMode == XRInputValueReader.InputSourceMode.InputAction)
            {
                originalMoveAction = moveInput.inputAction;
            }
            else if (originalInputSourceMode ==
                     XRInputValueReader.InputSourceMode.InputActionReference &&
                     moveInput.inputActionReference != null)
            {
                originalMoveAction = moveInput.inputActionReference.action;
            }
        }

        private void OnEnable()
        {
            if (moveInput != null)
            {
                moveInput.inputSourceMode = XRInputValueReader.InputSourceMode.ManualValue;
            }
        }

        private void Update()
        {
            if (moveInput == null)
            {
                return;
            }

            Vector2 movement = originalMoveAction != null && originalMoveAction.enabled
                ? originalMoveAction.ReadValue<Vector2>()
                : Vector2.zero;
            movement += ReadKeyboardMovement();
            moveInput.manualValue = Vector2.ClampMagnitude(movement, 1f);
        }

        private void OnDisable()
        {
            if (moveInput == null)
            {
                return;
            }

            moveInput.manualValue = Vector2.zero;
            moveInput.inputSourceMode = originalInputSourceMode;
        }

        private static Vector2 ReadKeyboardMovement()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return Vector2.zero;
            }

            bool forward = keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed;
            bool backward = keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed;
            bool left = keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed;
            bool right = keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed;

            return new Vector2(
                (right ? 1f : 0f) - (left ? 1f : 0f),
                (forward ? 1f : 0f) - (backward ? 1f : 0f));
        }
    }
}
