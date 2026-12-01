using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace RESQ
{
    [Serializable]
    public sealed class SessionRecord
    {
        public string sessionId;
        public string scenarioId;
        public string[] fireLocations;
        public string emergencyStartTimestamp;
        public string fireSuppressionCompletionTimestamp = "N/A";
        public string lobbyArrivalTimestamp = "N/A";
        public float totalEscapeTime = -1f;
        public int numberOfFires;
        public int firesExtinguished;
        public int mistakes;
        public float safetyScore = -1f;
        public bool success;
        public string failureReason = "N/A";
        public float averageFps = -1f;
    }

    [Serializable]
    public sealed class SessionExport
    {
        public List<SessionRecord> runs = new List<SessionRecord>();
    }

    [Serializable]
    public sealed class AggregateMetrics
    {
        public int totalRuns;
        public int successfulRuns;
        public float successRatePercent;
        public float meanEscapeTimeSeconds = -1f;
        public float meanMistakesPerRun;
        public float meanSafetyScore = -1f;
        public float meanFps = -1f;
    }

    public sealed class SessionDataManager : MonoBehaviour
    {
        [SerializeField] private EmergencyStateManager emergencyStateManager;
        [SerializeField] private FireController fireController;
        [SerializeField] private EvacuationManager evacuationManager;
        [SerializeField, Min(0.1f)] private float fpsSampleInterval = 1f;

        private SessionRecord current;
        private readonly List<float> fpsSamples = new List<float>();
        private float fpsElapsed;
        private string exportDirectory;

        private void Awake()
        {
            exportDirectory = Path.Combine(
                Application.persistentDataPath,
                "RESQ_Reports");
            Directory.CreateDirectory(exportDirectory);
        }

        private void OnEnable()
        {
            if (emergencyStateManager != null)
            {
                emergencyStateManager.StateChanged.AddListener(OnStateChanged);
            }

            if (evacuationManager != null)
            {
                evacuationManager.AssemblyPointReached.AddListener(OnLobbyReached);
            }

            if (fireController != null)
            {
                fireController.AllFiresSuppressed.AddListener(OnFiresSuppressed);
            }
        }

        private void OnDisable()
        {
            if (emergencyStateManager != null)
            {
                emergencyStateManager.StateChanged.RemoveListener(OnStateChanged);
            }
            if (evacuationManager != null)
            {
                evacuationManager.AssemblyPointReached.RemoveListener(OnLobbyReached);
            }
            if (fireController != null)
            {
                fireController.AllFiresSuppressed.RemoveListener(OnFiresSuppressed);
            }
        }

        private void Update()
        {
            if (emergencyStateManager == null ||
                emergencyStateManager.CurrentState is not
                    (EmergencyState.AlarmActive or EmergencyState.EvacuationActive))
            {
                return;
            }

            fpsElapsed += Time.deltaTime;
            if (fpsElapsed >= fpsSampleInterval)
            {
                fpsElapsed = 0f;
                fpsSamples.Add(Time.deltaTime > 0f ? 1f / Time.deltaTime : 0f);
            }
        }

        [ContextMenu("Export Session Results")]
        public void ExportSessionResults()
        {
            string sessionPath = Path.Combine(
                exportDirectory,
                "session_records.json");
            SessionExport export = LoadExport(sessionPath);

            AggregateMetrics aggregate = CalculateAggregate(export);
            string aggregatePath = Path.Combine(
                exportDirectory,
                "aggregate_metrics.json");

            File.WriteAllText(
                sessionPath,
                JsonUtility.ToJson(export, true));
            File.WriteAllText(
                aggregatePath,
                JsonUtility.ToJson(aggregate, true));

            Debug.Log(
                $"RESQ session export saved to {exportDirectory}",
                this);
        }

        public void RecordMistake()
        {
            if (current != null)
            {
                current.mistakes++;
            }
        }

        private void OnStateChanged(EmergencyState state)
        {
            if (state == EmergencyState.AlarmActive)
            {
                BeginRun();
            }
            else if (state == EmergencyState.Completed)
            {
                CompleteRun();
            }
            else if (state == EmergencyState.Failed)
            {
                FailRun(emergencyStateManager != null
                    ? emergencyStateManager.FailureReason
                    : "Evacuation failed");
            }
            else if (state == EmergencyState.Inactive && current != null)
            {
                if (!current.success &&
                    current.fireSuppressionCompletionTimestamp == "N/A")
                {
                    current = null;
                }
            }
        }

        private void BeginRun()
        {
            fpsSamples.Clear();
            fpsElapsed = 0f;
            current = new SessionRecord
            {
                sessionId = Guid.NewGuid().ToString("N"),
                scenarioId = "Apartment_" +
                            (fireController != null
                                ? fireController.SelectedTargets.Count.ToString()
                                : "0"),
                emergencyStartTimestamp = DateTimeOffset.UtcNow.ToString("O"),
                numberOfFires = fireController != null
                    ? fireController.SelectedTargets.Count
                    : 0,
                mistakes = 0,
                success = false
            };

            if (fireController != null)
            {
                var locations = new List<string>();
                for (int index = 0; index < fireController.SelectedTargets.Count; index++)
                {
                    FireSuppressionTarget target =
                        fireController.SelectedTargets[index];
                    locations.Add(target != null ? target.name : "Unknown");
                }
                current.fireLocations = locations.ToArray();
            }
        }

        private void OnFiresSuppressed()
        {
            if (current == null)
            {
                return;
            }

            current.fireSuppressionCompletionTimestamp =
                DateTimeOffset.UtcNow.ToString("O");
            current.firesExtinguished = fireController != null
                ? fireController.SelectedTargets.Count
                : 0;
        }

        private void OnLobbyReached()
        {
            if (current == null)
            {
                return;
            }

            current.lobbyArrivalTimestamp =
                DateTimeOffset.UtcNow.ToString("O");
        }

        private void CompleteRun()
        {
            if (current == null)
            {
                return;
            }

            current.success = true;
            current.failureReason = "None";
            current.totalEscapeTime = emergencyStateManager != null
                ? emergencyStateManager.ElapsedSeconds
                : -1f;
            current.safetyScore = CalculateSafetyScore(current);
            current.averageFps = CalculateAverageFps();
            PersistRecord(current);
        }

        private void FailRun(string reason)
        {
            if (current == null)
            {
                return;
            }

            current.success = false;
            current.failureReason = reason;
            current.firesExtinguished = fireController != null
                ? fireController.SelectedTargets.Count -
                  fireController.ActiveTargetCount
                : 0;
            current.totalEscapeTime = emergencyStateManager != null
                ? emergencyStateManager.ElapsedSeconds
                : -1f;
            current.safetyScore = CalculateSafetyScore(current);
            current.averageFps = CalculateAverageFps();
            PersistRecord(current);
        }

        private float CalculateSafetyScore(SessionRecord record)
        {
            float score = record.success ? 100f : 0f;
            score -= record.mistakes * 10f;
            if (record.success && record.totalEscapeTime >= 0f)
            {
                score -= Mathf.Max(
                    0f,
                    record.totalEscapeTime -
                    60f) * 0.25f;
            }
            return Mathf.Clamp(score, 0f, 100f);
        }

        private float CalculateAverageFps()
        {
            if (fpsSamples.Count == 0)
            {
                return -1f;
            }

            float total = 0f;
            foreach (float sample in fpsSamples)
            {
                total += sample;
            }
            return total / fpsSamples.Count;
        }

        private void PersistRecord(SessionRecord record)
        {
            string sessionPath = Path.Combine(
                exportDirectory,
                "session_records.json");
            SessionExport export = LoadExport(sessionPath);
            export.runs.Add(record);
            File.WriteAllText(
                sessionPath,
                JsonUtility.ToJson(export, true));
            current = null;
        }

        private static SessionExport LoadExport(string path)
        {
            if (!File.Exists(path))
            {
                return new SessionExport();
            }

            try
            {
                return JsonUtility.FromJson<SessionExport>(
                           File.ReadAllText(path)) ??
                       new SessionExport();
            }
            catch
            {
                return new SessionExport();
            }
        }

        public static AggregateMetrics CalculateAggregate(SessionExport export)
        {
            AggregateMetrics aggregate = new AggregateMetrics
            {
                totalRuns = export != null ? export.runs.Count : 0
            };

            if (export == null || export.runs.Count == 0)
            {
                aggregate.meanMistakesPerRun = 0f;
                return aggregate;
            }

            float escapeTotal = 0f;
            int escapeCount = 0;
            float scoreTotal = 0f;
            int scoreCount = 0;
            float fpsTotal = 0f;
            int fpsCount = 0;
            int mistakeTotal = 0;

            foreach (SessionRecord record in export.runs)
            {
                mistakeTotal += record.mistakes;
                if (record.success)
                {
                    aggregate.successfulRuns++;
                }
                if (record.success && record.totalEscapeTime >= 0f)
                {
                    escapeTotal += record.totalEscapeTime;
                    escapeCount++;
                }
                if (record.safetyScore >= 0f)
                {
                    scoreTotal += record.safetyScore;
                    scoreCount++;
                }
                if (record.averageFps >= 0f)
                {
                    fpsTotal += record.averageFps;
                    fpsCount++;
                }
            }

            aggregate.successRatePercent =
                aggregate.totalRuns == 0
                    ? 0f
                    : 100f * aggregate.successfulRuns /
                      aggregate.totalRuns;
            aggregate.meanMistakesPerRun =
                (float)mistakeTotal / aggregate.totalRuns;
            aggregate.meanEscapeTimeSeconds =
                escapeCount > 0 ? escapeTotal / escapeCount : -1f;
            aggregate.meanSafetyScore =
                scoreCount > 0 ? scoreTotal / scoreCount : -1f;
            aggregate.meanFps =
                fpsCount > 0 ? fpsTotal / fpsCount : -1f;
            return aggregate;
        }
    }
}
