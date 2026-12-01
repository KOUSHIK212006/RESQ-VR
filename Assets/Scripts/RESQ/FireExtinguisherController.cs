using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace RESQ
{
    [RequireComponent(typeof(XRGrabInteractable))]
    public sealed class FireExtinguisherController : MonoBehaviour
    {
        [SerializeField] private XRGrabInteractable grabInteractable;
        [SerializeField] private Transform nozzle;
        [SerializeField] private ParticleSystem suppressionEffect;
        [SerializeField] private EmergencyStateManager emergencyStateManager;
        [SerializeField] private FireController fireController;
        [SerializeField] private FireSuppressionTarget[] targets;
        [SerializeField] private Transform playerCamera;
        [SerializeField] private Transform dominantController;
        [SerializeField] private Vector3 equippedViewOffset = new Vector3(0.25f, -0.22f, 0.65f);
        [SerializeField, Range(0.1f, 1f)] private float triggerThreshold = 0.5f;
        [SerializeField, Min(0f)] private float suppressionPerSecond = 25f;
        [SerializeField, Min(0.1f)] private float suppressionRange = 5f;

        private readonly RaycastHit[] raycastHits = new RaycastHit[16];
        private InputAction equipAction;
        private InputAction sprayAction;
        private Vector3 holsteredPosition;
        private Quaternion holsteredRotation;
        private Quaternion nozzleLocalRotation;
        private FireSuppressionTarget lastSprayedTarget;
        private bool isEquipped;
        private bool isSpraying;

        public bool IsEquipped => isEquipped;
        public bool IsSpraying => isSpraying;
        public string InteractionState => isSpraying ? "Spraying" : isEquipped ? "Equipped" : "Holstered";
        public FireSuppressionTarget LastSprayedTarget => lastSprayedTarget;

        private void Awake()
        {
            if (grabInteractable == null)
            {
                grabInteractable = GetComponent<XRGrabInteractable>();
            }

            if (grabInteractable != null)
            {
                grabInteractable.enabled = false;
            }

            holsteredPosition = transform.position;
            holsteredRotation = transform.rotation;

            if (playerCamera == null && Camera.main != null)
            {
                playerCamera = Camera.main.transform;
            }

            if (dominantController == null)
            {
                GameObject rightController = GameObject.Find("Right Controller");
                if (rightController != null)
                {
                    dominantController = rightController.transform;
                }
            }

            if (nozzle != null)
            {
                nozzleLocalRotation = Quaternion.Inverse(transform.rotation) * nozzle.rotation;
            }
            else
            {
                Debug.LogWarning(
                    $"{nameof(FireExtinguisherController)} on '{name}' has no nozzle assigned.",
                    this);
            }

            if (suppressionEffect == null)
            {
                Debug.LogWarning(
                    $"{nameof(FireExtinguisherController)} on '{name}' has no suppression particle system assigned.",
                    this);
                return;
            }

            if (nozzle != null)
            {
                suppressionEffect.transform.SetParent(nozzle, false);
                suppressionEffect.transform.localPosition = Vector3.zero;
                suppressionEffect.transform.localRotation = Quaternion.identity;
            }

            ParticleSystem.MainModule main = suppressionEffect.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            suppressionEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void OnEnable()
        {
            equipAction = new InputAction("RESQ Equip Extinguisher", InputActionType.Button);
            equipAction.AddBinding("<Keyboard>/f");
            equipAction.AddBinding("<XRController>{RightHand}/{PrimaryButton}");
            equipAction.Enable();

            sprayAction = new InputAction("RESQ Extinguisher Trigger", InputActionType.Value);
            sprayAction.AddBinding("<XRController>{RightHand}/trigger");
            sprayAction.Enable();

            if (emergencyStateManager != null)
            {
                emergencyStateManager.StateChanged.AddListener(OnEmergencyStateChanged);
            }
        }

        private void OnDisable()
        {
            if (emergencyStateManager != null)
            {
                emergencyStateManager.StateChanged.RemoveListener(OnEmergencyStateChanged);
            }

            equipAction?.Disable();
            sprayAction?.Disable();
            StopSpraying();
        }

        private void OnDestroy()
        {
            equipAction?.Dispose();
            sprayAction?.Dispose();
        }

        private void Update()
        {
            bool keyboardEquipPressed =
                Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame;
            if (keyboardEquipPressed || (equipAction != null && equipAction.WasPressedThisFrame()))
            {
                ToggleEquipped();
            }

            if (isEquipped)
            {
                UpdateEquippedPose();
            }

            bool keyboardSprayHeld =
                Mouse.current != null && Mouse.current.leftButton.isPressed;
            bool controllerSprayHeld =
                sprayAction != null && sprayAction.ReadValue<float>() >= triggerThreshold;
            if (!isEquipped || !CanOperate() || (!keyboardSprayHeld && !controllerSprayHeld))
            {
                StopSpraying();
                return;
            }

            StartSpraying();
            ApplySuppressionAlongNozzle();
        }

        private void ToggleEquipped()
        {
            if (!isEquipped)
            {
                if (playerCamera == null && Camera.main != null)
                {
                    playerCamera = Camera.main.transform;
                }

                if (dominantController == null)
                {
                    GameObject rightController = GameObject.Find("Right Controller");
                    if (rightController != null)
                    {
                        dominantController = rightController.transform;
                    }
                }

                if (playerCamera == null || dominantController == null || nozzle == null)
                {
                    Debug.LogWarning(
                        $"{nameof(FireExtinguisherController)} cannot equip because the camera, right controller, or nozzle is missing.",
                        this);
                    return;
                }

                isEquipped = true;
                UpdateEquippedPose();
                return;
            }

            Holster();
        }

        private void UpdateEquippedPose()
        {
            if (playerCamera == null || dominantController == null)
            {
                return;
            }

            transform.position = playerCamera.TransformPoint(equippedViewOffset);
            transform.rotation = dominantController.rotation * Quaternion.Inverse(nozzleLocalRotation);
        }

        private void StartSpraying()
        {
            if (isSpraying)
            {
                return;
            }

            isSpraying = true;
            if (suppressionEffect != null)
            {
                suppressionEffect.Play(true);
            }
        }

        private void ApplySuppressionAlongNozzle()
        {
            lastSprayedTarget = null;
            if (nozzle == null || targets == null || targets.Length == 0)
            {
                return;
            }

            int hitCount = Physics.RaycastNonAlloc(
                nozzle.position + nozzle.forward * 0.02f,
                nozzle.forward,
                raycastHits,
                suppressionRange,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Collide);

            int closestHitIndex = -1;
            float closestDistance = float.MaxValue;
            for (int index = 0; index < hitCount; index++)
            {
                Collider hitCollider = raycastHits[index].collider;
                if (hitCollider == null ||
                    hitCollider.transform == transform ||
                    hitCollider.transform.IsChildOf(transform))
                {
                    continue;
                }

                if (raycastHits[index].distance < closestDistance)
                {
                    closestDistance = raycastHits[index].distance;
                    closestHitIndex = index;
                }
            }

            if (closestHitIndex < 0)
            {
                return;
            }

            FireSuppressionTarget target =
                raycastHits[closestHitIndex].collider.GetComponentInParent<FireSuppressionTarget>();
            if (!IsConfiguredTarget(target) || !target.IsActive || target.IsSuppressed)
            {
                return;
            }

            lastSprayedTarget = target;
            target.ApplySuppression(suppressionPerSecond * Time.deltaTime);
        }

        private bool CanOperate()
        {
            return emergencyStateManager != null &&
                   fireController != null &&
                   fireController.FireIsActive &&
                   fireController.ActiveTargetCount > 0 &&
                   emergencyStateManager.CurrentState is
                       EmergencyState.AlarmActive or EmergencyState.EvacuationActive;
        }

        private bool IsConfiguredTarget(FireSuppressionTarget target)
        {
            if (target == null || targets == null)
            {
                return false;
            }

            for (int index = 0; index < targets.Length; index++)
            {
                if (targets[index] == target)
                {
                    return true;
                }
            }

            return false;
        }

        private void OnEmergencyStateChanged(EmergencyState state)
        {
            if (state is not (EmergencyState.AlarmActive or EmergencyState.EvacuationActive))
            {
                StopSpraying();
                Holster();
            }
        }

        private void Holster()
        {
            StopSpraying();
            isEquipped = false;
            transform.SetPositionAndRotation(holsteredPosition, holsteredRotation);
        }

        private void StopSpraying()
        {
            isSpraying = false;
            lastSprayedTarget = null;

            if (suppressionEffect != null)
            {
                suppressionEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }
}
