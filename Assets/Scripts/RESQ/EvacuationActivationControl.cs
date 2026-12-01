using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace RESQ
{
    public sealed class EvacuationActivationControl : MonoBehaviour
    {
        [SerializeField] private EmergencyStateManager emergencyStateManager;
        [SerializeField] private FireController fireController;
        [SerializeField] private XRSimpleInteractable interactable;
        [SerializeField] private Collider hallwayInteractionArea;
        [SerializeField] private Collider expectedPlayerCollider;

        private void Awake()
        {
            if (fireController == null && emergencyStateManager != null)
            {
                fireController = emergencyStateManager.GetComponent<FireController>();
            }
        }

        private void OnEnable()
        {
            if (emergencyStateManager != null)
            {
                emergencyStateManager.StateChanged.AddListener(OnStateChanged);
            }

            if (fireController != null)
            {
                fireController.AllFiresSuppressed.AddListener(RefreshInteractable);
                fireController.FireReset.AddListener(RefreshInteractable);
                fireController.FireActivated.AddListener(RefreshInteractable);
            }

            if (interactable != null)
            {
                interactable.selectEntered.AddListener(OnSelectEntered);
            }

            RefreshInteractable();
        }

        private void OnDisable()
        {
            if (emergencyStateManager != null)
            {
                emergencyStateManager.StateChanged.RemoveListener(OnStateChanged);
            }

            if (fireController != null)
            {
                fireController.AllFiresSuppressed.RemoveListener(RefreshInteractable);
                fireController.FireReset.RemoveListener(RefreshInteractable);
                fireController.FireActivated.RemoveListener(RefreshInteractable);
            }

            if (interactable != null)
            {
                interactable.selectEntered.RemoveListener(OnSelectEntered);
            }
        }

        private void Update()
        {
            RefreshInteractable();
        }

        private void OnStateChanged(EmergencyState _)
        {
            RefreshInteractable();
        }

        private void RefreshInteractable()
        {
            if (interactable != null)
            {
                interactable.enabled =
                    emergencyStateManager != null &&
                    emergencyStateManager.CanBeginEvacuation &&
                    IsPlayerInHallwayArea();
            }
        }

        private bool IsPlayerInHallwayArea()
        {
            return hallwayInteractionArea != null &&
                   hallwayInteractionArea.enabled &&
                   expectedPlayerCollider != null &&
                   expectedPlayerCollider.enabled &&
                   hallwayInteractionArea.bounds.Intersects(expectedPlayerCollider.bounds);
        }

        private void OnSelectEntered(SelectEnterEventArgs _)
        {
            if (emergencyStateManager != null &&
                emergencyStateManager.CanBeginEvacuation &&
                IsPlayerInHallwayArea())
            {
                emergencyStateManager.BeginEvacuation();
            }
        }
    }
}
