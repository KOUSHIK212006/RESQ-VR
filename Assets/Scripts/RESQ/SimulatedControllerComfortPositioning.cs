using UnityEngine;
#if UNITY_EDITOR
using UnityEngine.InputSystem;
#endif

namespace RESQ
{
    [DefaultExecutionOrder(10000)]
    [DisallowMultipleComponent]
    public sealed class SimulatedControllerComfortPositioning : MonoBehaviour
    {
        [SerializeField] private Transform playerCamera;
        [SerializeField] private Transform leftController;
        [SerializeField] private Transform rightController;
        [SerializeField] private Vector3 leftLocalOffset = new Vector3(-0.25f, -0.18f, 0.58f);
        [SerializeField] private Vector3 rightLocalOffset = new Vector3(0.25f, -0.18f, 0.58f);
        [SerializeField, Min(0.1f)] private float minimumSideSeparation = 0.24f;

        public bool IsPositioningActive { get; private set; }

        private void LateUpdate()
        {
#if UNITY_EDITOR
            if (GetComponent("XRDeviceSimulator") == null ||
                !HasSimulatedControllerDevice())
            {
                IsPositioningActive = false;
                return;
            }

            ResolveTransforms();
            if (playerCamera == null || leftController == null || rightController == null)
            {
                IsPositioningActive = false;
                return;
            }

            IsPositioningActive = true;
            if (Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame)
            {
                RecenterControllers();
            }

            ApplyComfortPositions();
#else
            IsPositioningActive = false;
#endif
        }

#if UNITY_EDITOR
        private void ResolveTransforms()
        {
            if (playerCamera == null && Camera.main != null)
            {
                playerCamera = Camera.main.transform;
            }

            if (leftController == null)
            {
                GameObject left = GameObject.Find("Left Controller");
                if (left != null)
                {
                    leftController = left.transform;
                }
            }

            if (rightController == null)
            {
                GameObject right = GameObject.Find("Right Controller");
                if (right != null)
                {
                    rightController = right.transform;
                }
            }
        }

        private void RecenterControllers()
        {
            ApplyComfortPositions();
        }

        private void ApplyComfortPositions()
        {
            Vector3 leftOffset = ClampOffset(leftLocalOffset);
            Vector3 rightOffset = ClampOffset(rightLocalOffset);
            float minimumSideOffset = minimumSideSeparation * 0.5f;
            leftOffset.x = Mathf.Min(leftOffset.x, -minimumSideOffset);
            rightOffset.x = Mathf.Max(rightOffset.x, minimumSideOffset);

            leftController.position = playerCamera.TransformPoint(leftOffset);
            rightController.position = playerCamera.TransformPoint(rightOffset);
        }

        private static Vector3 ClampOffset(Vector3 offset)
        {
            offset.x = Mathf.Clamp(offset.x, -0.55f, 0.55f);
            offset.y = Mathf.Clamp(offset.y, -0.45f, 0.2f);
            offset.z = Mathf.Clamp(offset.z, 0.35f, 1f);
            return offset;
        }

        private static bool HasSimulatedControllerDevice()
        {
            for (int index = 0; index < InputSystem.devices.Count; index++)
            {
                if (InputSystem.devices[index].GetType().Name == "XRSimulatedController")
                {
                    return true;
                }
            }

            return false;
        }
#endif
    }
}
