using UnityEngine;

namespace RESQ
{
    [RequireComponent(typeof(Collider))]
    public sealed class AssemblyPointTrigger : MonoBehaviour
    {
        [SerializeField] private EmergencyStateManager emergencyStateManager;
        [SerializeField] private EvacuationManager evacuationManager;
        [SerializeField] private Collider expectedPlayerCollider;

        private bool completed;
        private bool earlyEntryRecorded;

        private void OnEnable()
        {
            if (emergencyStateManager != null)
            {
                emergencyStateManager.StateChanged.AddListener(OnEmergencyStateChanged);
                OnEmergencyStateChanged(emergencyStateManager.CurrentState);
            }
        }

        private void OnDisable()
        {
            if (emergencyStateManager != null)
            {
                emergencyStateManager.StateChanged.RemoveListener(OnEmergencyStateChanged);
            }
        }

        private void Awake()
        {
            if (emergencyStateManager != null)
            {
                gameObject.SetActive(
                    emergencyStateManager.CurrentState == EmergencyState.EvacuationActive);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (completed ||
                other == null ||
                other != expectedPlayerCollider ||
                evacuationManager == null)
            {
                return;
            }

            if (emergencyStateManager != null &&
                emergencyStateManager.CurrentState != EmergencyState.EvacuationActive)
            {
                if (!earlyEntryRecorded)
                {
                    earlyEntryRecorded = true;
                    SessionDataManager recorder =
                        Object.FindAnyObjectByType<SessionDataManager>();
                    if (recorder != null)
                    {
                        recorder.RecordMistake();
                    }
                }
                Debug.LogWarning(
                    "Lobby entry denied until all selected fires are extinguished.");
                return;
            }

            completed = evacuationManager.TryCompleteAtAssembly(other);
        }

        private void OnEmergencyStateChanged(EmergencyState state)
        {
            if (state == EmergencyState.Inactive)
            {
                completed = false;
                earlyEntryRecorded = false;
            }

            if (state == EmergencyState.EvacuationActive)
            {
                completed = false;
                gameObject.SetActive(true);
            }
            else if (state is EmergencyState.Completed or EmergencyState.Failed)
            {
                gameObject.SetActive(false);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }
    }
}
