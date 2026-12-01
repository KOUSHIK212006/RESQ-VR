using UnityEngine;
using UnityEngine.Events;

namespace RESQ
{
    public enum EmergencyState
    {
        Inactive,
        AlarmActive,
        EvacuationActive,
        Completed,
        Failed
    }

    public sealed class EmergencyStateManager : MonoBehaviour
    {
        [SerializeField] private FireAlarmController alarmController;
        [SerializeField] private FireController fireController;
        [SerializeField, Min(1f)] private float emergencyTimeoutSeconds = 120f;
        [SerializeField] private bool completeImmediatelyOnEvacuation;

        [SerializeField] private UnityEvent<EmergencyState> stateChanged;
        [SerializeField] private UnityEvent emergencyStarted;
        [SerializeField] private UnityEvent evacuationStarted;
        [SerializeField] private UnityEvent evacuationCompleted;
        [SerializeField] private UnityEvent evacuationFailed;

        private EmergencyState currentState = EmergencyState.Inactive;
        private float elapsedSeconds;
        private double emergencyStartedAt;
        private string failureReason = "None";

        public EmergencyState CurrentState => currentState;
        public float ElapsedSeconds => elapsedSeconds;
        public float EmergencyTimeoutSeconds => emergencyTimeoutSeconds;
        public bool CompleteImmediatelyOnEvacuation => completeImmediatelyOnEvacuation;
        public float RemainingSeconds => emergencyTimeoutSeconds > 0f
            ? Mathf.Max(0f, emergencyTimeoutSeconds - elapsedSeconds)
            : 0f;
        public bool CanBeginEvacuation =>
            currentState == EmergencyState.AlarmActive &&
            fireController != null &&
            fireController.SelectedTargets.Count > 0 &&
            fireController.ActiveTargetCount == 0;
        public string FailureReason => failureReason;

        public UnityEvent<EmergencyState> StateChanged => stateChanged;
        public UnityEvent EmergencyStarted => emergencyStarted;
        public UnityEvent EvacuationStarted => evacuationStarted;
        public UnityEvent EvacuationCompleted => evacuationCompleted;
        public UnityEvent EvacuationFailed => evacuationFailed;

        private void Update()
        {
            if (currentState is not (EmergencyState.AlarmActive or EmergencyState.EvacuationActive))
            {
                return;
            }

            UpdateElapsedTime();

            if (HasTimedOut())
            {
                FailForTimeout();
            }
        }

        [ContextMenu("Start Emergency")]
        public void StartEmergency()
        {
            if (currentState != EmergencyState.Inactive)
            {
                return;
            }

            elapsedSeconds = 0f;
            emergencyStartedAt = Time.timeAsDouble;
            failureReason = "None";
            if (fireController != null)
            {
                fireController.ResetFire();
            }

            if (alarmController != null)
            {
                alarmController.ActivateAlarm();
            }

            if (fireController != null)
            {
                fireController.ActivateFire();
            }

            SetState(EmergencyState.AlarmActive);
            emergencyStarted?.Invoke();
        }

        [ContextMenu("Begin Evacuation")]
        public void BeginEvacuation()
        {
            if (currentState != EmergencyState.AlarmActive)
            {
                return;
            }

            UpdateElapsedTime();
            if (HasTimedOut())
            {
                FailForTimeout();
                return;
            }

            if (!CanBeginEvacuation)
            {
                Debug.LogWarning("Evacuation denied: all selected fires must be suppressed.");
                return;
            }

            SetState(EmergencyState.EvacuationActive);
            evacuationStarted?.Invoke();
            if (completeImmediatelyOnEvacuation)
            {
                CompleteEvacuation();
            }
        }

        [ContextMenu("Complete Evacuation")]
        public void CompleteEvacuation()
        {
            if (currentState != EmergencyState.EvacuationActive)
            {
                return;
            }

            UpdateElapsedTime();
            if (HasTimedOut())
            {
                FailForTimeout();
                return;
            }

            if (alarmController != null)
            {
                alarmController.DeactivateAlarm();
            }

            SetState(EmergencyState.Completed);
            evacuationCompleted?.Invoke();
        }

        [ContextMenu("Fail Evacuation")]
        public void FailEvacuation()
        {
            if (currentState is not (EmergencyState.AlarmActive or EmergencyState.EvacuationActive))
            {
                return;
            }

            if (failureReason == "None")
            {
                failureReason = "Evacuation failed";
            }

            SetState(EmergencyState.Failed);
            if (alarmController != null)
            {
                alarmController.DeactivateAlarm();
            }
            if (fireController != null)
            {
                fireController.DeactivateFire();
            }
            evacuationFailed?.Invoke();
        }

        [ContextMenu("Reset Emergency")]
        public void ResetEmergency()
        {
            elapsedSeconds = 0f;
            emergencyStartedAt = 0d;
            failureReason = "None";

            if (alarmController != null)
            {
                alarmController.ResetAlarm();
            }

            if (fireController != null)
            {
                fireController.ResetFire();
            }

            SetState(EmergencyState.Inactive);
        }

        private void SetState(EmergencyState newState)
        {
            if (currentState == newState)
            {
                return;
            }

            currentState = newState;
            stateChanged?.Invoke(currentState);
        }

        private void UpdateElapsedTime()
        {
            elapsedSeconds = Mathf.Max(0f, (float)(Time.timeAsDouble - emergencyStartedAt));
        }

        private bool HasTimedOut()
        {
            return emergencyTimeoutSeconds > 0f &&
                   elapsedSeconds >= emergencyTimeoutSeconds;
        }

        private void FailForTimeout()
        {
            failureReason = "Time expired";
            FailEvacuation();
        }
    }
}
