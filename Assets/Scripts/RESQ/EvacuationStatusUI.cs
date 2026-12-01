using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RESQ
{
    public sealed class EvacuationStatusUI : MonoBehaviour
    {
        [SerializeField] private EmergencyStateManager emergencyStateManager;
        [SerializeField] private EvacuationManager evacuationManager;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private FireController fireController;
        [SerializeField] private FireExtinguisherController extinguisherController;

        private readonly StringBuilder statusBuilder = new StringBuilder(512);
        private RectTransform panelTransform;
        private Image panelBackground;
        private Vector2 normalAnchorMin;
        private Vector2 normalAnchorMax;
        private Vector2 normalPivot;
        private Vector2 normalSizeDelta;
        private Vector2 normalAnchoredPosition;
        private Color normalBackgroundColor;
        private float nextRefreshTime;

        private void Awake()
        {
            if (fireController == null && emergencyStateManager != null)
            {
                fireController = emergencyStateManager.GetComponent<FireController>();
            }

            if (extinguisherController == null)
            {
                extinguisherController = FindAnyObjectByType<FireExtinguisherController>();
            }

            if (statusText == null)
            {
                statusText = GetComponentInChildren<TMP_Text>();
            }

            panelTransform = GetComponent<RectTransform>();
            panelBackground = GetComponent<Image>();
            if (panelTransform != null)
            {
                normalAnchorMin = panelTransform.anchorMin;
                normalAnchorMax = panelTransform.anchorMax;
                normalPivot = panelTransform.pivot;
                normalSizeDelta = panelTransform.sizeDelta;
                normalAnchoredPosition = panelTransform.anchoredPosition;
            }

            if (panelBackground != null)
            {
                normalBackgroundColor = panelBackground.color;
            }
        }

        private void OnEnable()
        {
            if (emergencyStateManager != null)
            {
                emergencyStateManager.StateChanged.AddListener(OnStateChanged);
            }

            if (evacuationManager != null)
            {
                evacuationManager.ProgressChanged.AddListener(OnProgressChanged);
                evacuationManager.WaypointReached.AddListener(OnWaypointReached);
                evacuationManager.AssemblyPointReached.AddListener(OnAssemblyPointReached);
            }

            Refresh();
        }

        private void OnDisable()
        {
            if (emergencyStateManager != null)
            {
                emergencyStateManager.StateChanged.RemoveListener(OnStateChanged);
            }

            if (evacuationManager != null)
            {
                evacuationManager.ProgressChanged.RemoveListener(OnProgressChanged);
                evacuationManager.WaypointReached.RemoveListener(OnWaypointReached);
                evacuationManager.AssemblyPointReached.RemoveListener(OnAssemblyPointReached);
            }
        }

        private void Update()
        {
            if (Time.unscaledTime < nextRefreshTime)
            {
                return;
            }

            nextRefreshTime = Time.unscaledTime + 0.1f;
            Refresh();
        }

        private void OnStateChanged(EmergencyState _)
        {
            Refresh();
        }

        private void OnProgressChanged(float _)
        {
            Refresh();
        }

        private void OnWaypointReached(int _)
        {
            Refresh();
        }

        private void OnAssemblyPointReached()
        {
            Refresh();
        }

        private void Refresh()
        {
            if (statusText == null)
            {
                return;
            }

            EmergencyState state = emergencyStateManager != null
                ? emergencyStateManager.CurrentState
                : EmergencyState.Inactive;
            bool isOutcome = state is EmergencyState.Completed or EmergencyState.Failed;
            SetPresentation(isOutcome, state == EmergencyState.Completed);

            if (state == EmergencyState.Completed)
            {
                int remaining = GetRemainingFireCount();
                int extinguished = Mathf.Max(0, GetSelectedFireCount() - remaining);
                statusBuilder.Clear();
                statusBuilder.Append("<size=145%><b><color=#C7FFD5>BRAVO, YOU SAVED LIFE!</color></b></size>\n\n");
                statusBuilder.Append("All fires extinguished. Emergency successfully handled.\n\n");
                statusBuilder.Append("Time remaining: ");
                AppendTime(emergencyStateManager != null ? emergencyStateManager.RemainingSeconds : 0f);
                statusBuilder.Append("\nFires extinguished: ").Append(extinguished);
                statusText.text = statusBuilder.ToString();
                return;
            }

            if (state == EmergencyState.Failed)
            {
                int remaining = GetRemainingFireCount();
                int extinguished = Mathf.Max(0, GetSelectedFireCount() - remaining);
                statusBuilder.Clear();
                statusBuilder.Append("<size=145%><b><color=#FFD1D1>MISSION WASTED</color></b></size>\n\n");
                statusBuilder.Append("Time expired. You failed to complete the emergency mission.\n\n");
                statusBuilder.Append("Fires extinguished: ").Append(extinguished);
                statusBuilder.Append("\nFires remaining: ").Append(remaining);
                statusText.text = statusBuilder.ToString();
                return;
            }

            statusBuilder.Clear();
            statusBuilder.Append("<size=120%><b>RESQ-VR EMERGENCY</b></size>\n");
            statusBuilder.Append("Status: ").Append(FormatState(state)).Append('\n');

            if (state == EmergencyState.AlarmActive)
            {
                statusBuilder.Append("<b>Emergency detected.</b>\n");
                AppendFireLocations();
                if (GetRemainingFireCount() == 0 && GetSelectedFireCount() > 0)
                {
                    statusBuilder.Append("<color=#8CFF9B><b>FIRE EXTINGUISHED</b></color>\n");
                    statusBuilder.Append("Return to the hallway interaction area and activate EVAC.\n");
                }
                else
                {
                    statusBuilder.Append("EVAC: LOCKED — extinguish all active fires.\n");
                }
            }
            else if (state == EmergencyState.EvacuationActive)
            {
                if (emergencyStateManager != null &&
                    emergencyStateManager.CompleteImmediatelyOnEvacuation)
                {
                    statusBuilder.Append("Completing emergency.\n");
                }
                else
                {
                    float progress = evacuationManager != null
                        ? evacuationManager.Progress
                        : 0f;
                    string destination = evacuationManager != null
                        ? evacuationManager.CurrentDestination
                        : "Route unavailable";
                    statusBuilder.Append("Objective: Follow the evacuation route.\n");
                    statusBuilder.Append("Destination: ").Append(destination).Append('\n');
                    statusBuilder.Append("Evacuation progress: ")
                        .Append(Mathf.RoundToInt(progress * 100f)).Append("%\n");
                }
            }
            else
            {
                statusBuilder.Append("Awaiting emergency activation.\n");
            }

            AppendSprayFeedback();
            statusBuilder.Append("Timer: ");
            AppendTime(emergencyStateManager != null
                ? emergencyStateManager.RemainingSeconds
                : 120f);
            statusBuilder.Append('\n');
            statusBuilder.Append("Fires extinguished: ")
                .Append(Mathf.Max(0, GetSelectedFireCount() - GetRemainingFireCount()))
                .Append("  Fires remaining: ").Append(GetRemainingFireCount()).Append('\n');
            statusBuilder.Append("<size=85%>Aim the nozzle at the flames and hold spray until the fire is extinguished.</size>\n");
            statusBuilder.Append("<size=75%>PC: F equip/holster, hold LMB to spray, N recenter. VR: A equip/holster, hold trigger to spray.</size>");
            statusText.text = statusBuilder.ToString();
        }

        private void AppendSprayFeedback()
        {
            if (extinguisherController == null)
            {
                return;
            }

            statusBuilder.Append("Extinguisher: ")
                .Append(extinguisherController.InteractionState);
            if (!extinguisherController.IsSpraying)
            {
                statusBuilder.Append('\n');
                return;
            }

            FireSuppressionTarget target = extinguisherController.LastSprayedTarget;
            if (target == null)
            {
                statusBuilder.Append("\n<color=#FFD27F>SPRAY NOT HITTING A FIRE — aim at flames within 5 m.</color>\n");
                return;
            }

            statusBuilder.Append("\n<color=#8CFF9B><b>SPRAY HITTING: ")
                .Append(GetLocationName(target)).Append("</b></color>\n");
            if (target.IsSuppressed)
            {
                statusBuilder.Append("<color=#8CFF9B><b>FIRE EXTINGUISHED</b></color>\n");
                return;
            }

            int percent = Mathf.RoundToInt(target.NormalizedSuppression * 100f);
            int filledSegments = Mathf.Clamp(Mathf.RoundToInt(percent / 10f), 0, 10);
            statusBuilder.Append("Suppression: ").Append(percent).Append("% [");
            statusBuilder.Append(new string('#', filledSegments));
            statusBuilder.Append(new string('-', 10 - filledSegments));
            statusBuilder.Append("]\n");
        }

        private void AppendFireLocations()
        {
            if (fireController == null)
            {
                statusBuilder.Append("Fire locations: unavailable\n");
                return;
            }

            IReadOnlyList<FireSuppressionTarget> selectedTargets =
                fireController.SelectedTargets;
            statusBuilder.Append("Selected fires: ");
            AppendTargetNames(selectedTargets, false, false);
            statusBuilder.Append('\n');

            statusBuilder.Append("Still active: ");
            AppendTargetNames(selectedTargets, true, false);
            statusBuilder.Append('\n');

            if (GetSelectedFireCount() > GetRemainingFireCount())
            {
                statusBuilder.Append("Extinguished: ");
                AppendTargetNames(selectedTargets, true, true);
                statusBuilder.Append('\n');
            }
        }

        private void AppendTargetNames(
            IReadOnlyList<FireSuppressionTarget> selectedTargets,
            bool filterSuppressed,
            bool suppressedValue)
        {
            bool hasName = false;
            for (int index = 0; index < selectedTargets.Count; index++)
            {
                FireSuppressionTarget target = selectedTargets[index];
                if (target == null ||
                    (filterSuppressed && target.IsSuppressed != suppressedValue))
                {
                    continue;
                }

                if (hasName)
                {
                    statusBuilder.Append(", ");
                }

                statusBuilder.Append(GetLocationName(target));
                hasName = true;
            }

            if (!hasName)
            {
                statusBuilder.Append("None");
            }
        }

        private int GetSelectedFireCount()
        {
            return fireController != null ? fireController.SelectedTargets.Count : 0;
        }

        private int GetRemainingFireCount()
        {
            return fireController != null ? fireController.ActiveTargetCount : 0;
        }

        private void SetPresentation(bool outcome, bool success)
        {
            if (panelTransform != null)
            {
                if (outcome)
                {
                    panelTransform.anchorMin = new Vector2(0.1f, 0.28f);
                    panelTransform.anchorMax = new Vector2(0.9f, 0.72f);
                    panelTransform.pivot = new Vector2(0.5f, 0.5f);
                    panelTransform.sizeDelta = Vector2.zero;
                    panelTransform.anchoredPosition = Vector2.zero;
                }
                else
                {
                    panelTransform.anchorMin = normalAnchorMin;
                    panelTransform.anchorMax = normalAnchorMax;
                    panelTransform.pivot = normalPivot;
                    panelTransform.sizeDelta = normalSizeDelta;
                    panelTransform.anchoredPosition = normalAnchoredPosition;
                }
            }

            if (panelBackground != null)
            {
                panelBackground.enabled = true;
                panelBackground.color = outcome
                    ? success
                        ? new Color(0.02f, 0.24f, 0.1f, 0.96f)
                        : new Color(0.28f, 0.025f, 0.035f, 0.96f)
                    : normalBackgroundColor;
            }

            statusText.fontSize = outcome ? 42f : 28f;
            statusText.alignment = outcome
                ? TextAlignmentOptions.Center
                : TextAlignmentOptions.TopLeft;
        }

        private static string GetLocationName(FireSuppressionTarget target)
        {
            const string apartmentFirePrefix = "Apartment Fire - ";
            string objectName = target.gameObject.name;
            return objectName.StartsWith(
                    apartmentFirePrefix,
                    StringComparison.OrdinalIgnoreCase)
                ? objectName.Substring(apartmentFirePrefix.Length)
                : objectName;
        }

        private void AppendTime(float seconds)
        {
            int totalSeconds = Mathf.Max(0, Mathf.CeilToInt(seconds));
            statusBuilder.Append((totalSeconds / 60).ToString("00"))
                .Append(':')
                .Append((totalSeconds % 60).ToString("00"));
        }

        private static string FormatState(EmergencyState state)
        {
            switch (state)
            {
                case EmergencyState.AlarmActive:
                    return "ALARM ACTIVE";
                case EmergencyState.EvacuationActive:
                    return "EVACUATION ACTIVE";
                case EmergencyState.Completed:
                    return "COMPLETED";
                case EmergencyState.Failed:
                    return "FAILED";
                default:
                    return "INACTIVE";
            }
        }
    }
}
