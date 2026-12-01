using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace RESQ
{
    [Serializable]
    public sealed class EvaluationRecord
    {
        public string participantId;
        public string timestamp;
        public int phase;
        public int[] quizAnswers;
        public int quizScoreOutOfTen = -1;
        public int[] susAnswers;
        public float susScore = -1f;
        public int[] ipqAnswers;
        public float ipqScore = -1f;
        public float safetyScore = -1f;
    }

    [Serializable]
    public sealed class EvaluationExport
    {
        public List<EvaluationRecord> records = new List<EvaluationRecord>();
    }

    public sealed class EvaluationDataManager : MonoBehaviour
    {
        private string exportDirectory;

        private void Awake()
        {
            exportDirectory = Path.Combine(
                Application.persistentDataPath,
                "RESQ_Reports");
            Directory.CreateDirectory(exportDirectory);
        }

        [ContextMenu("Export Evaluation Results")]
        public void ExportEvaluationResults()
        {
            string path = Path.Combine(exportDirectory, "evaluation_records.json");
            EvaluationExport export = Load(path);
            File.WriteAllText(path, JsonUtility.ToJson(export, true));
            Debug.Log($"RESQ evaluation export saved to {path}", this);
        }

        public void RecordBeforeTraining(
            string participantId,
            int[] quizAnswers,
            float safetyScore)
        {
            Record(participantId, 1, quizAnswers, null, null, -1f, safetyScore);
        }

        public void RecordAfterTraining(
            string participantId,
            int[] quizAnswers,
            int[] susAnswers,
            int[] ipqAnswers,
            float safetyScore)
        {
            Record(
                participantId,
                2,
                quizAnswers,
                susAnswers,
                ipqAnswers,
                -1f,
                safetyScore);
        }

        private void Record(
            string participantId,
            int phase,
            int[] quizAnswers,
            int[] susAnswers,
            int[] ipqAnswers,
            float susOverride,
            float safetyScore)
        {
            EvaluationExport export = Load(Path.Combine(
                exportDirectory,
                "evaluation_records.json"));
            EvaluationRecord record = new EvaluationRecord
            {
                participantId = participantId,
                timestamp = DateTimeOffset.UtcNow.ToString("O"),
                phase = phase,
                quizAnswers = quizAnswers,
                quizScoreOutOfTen = quizAnswers != null
                    ? CountKnowledgeAnswers(quizAnswers)
                    : -1,
                susAnswers = susAnswers,
                susScore = susAnswers != null
                    ? CalculateSusScore(susAnswers)
                    : susOverride,
                ipqAnswers = ipqAnswers,
                ipqScore = ipqAnswers != null
                    ? CalculateIpqMean(ipqAnswers)
                    : -1f,
                safetyScore = safetyScore
            };

            export.records.Add(record);
            string path = Path.Combine(exportDirectory, "evaluation_records.json");
            File.WriteAllText(path, JsonUtility.ToJson(export, true));
        }

        public static float CalculateSusScore(int[] answers)
        {
            if (answers == null || answers.Length != 10)
            {
                return 0f;
            }

            int score = 0;
            for (int index = 0; index < answers.Length; index++)
            {
                int response = Mathf.Clamp(answers[index], 1, 5);
                score += index % 2 == 0
                    ? response - 1
                    : 5 - response;
            }
            return score * 2.5f;
        }

        public static float CalculateIpqMean(int[] answers)
        {
            if (answers == null || answers.Length == 0)
            {
                return 0f;
            }

            float total = 0f;
            foreach (int answer in answers)
            {
                total += Mathf.Clamp(answer, 1, 7);
            }
            return total / answers.Length;
        }

        public static int CountKnowledgeAnswers(int[] answerIndices)
        {
            if (answerIndices == null)
            {
                return 0;
            }

            int count = 0;
            foreach (int answer in answerIndices)
            {
                if (answer >= 0)
                {
                    count++;
                }
            }
            return Mathf.Min(count, 10);
        }

        public static int ScoreKnowledgeQuiz(
            int[] selectedAnswers,
            int[] correctAnswers)
        {
            if (selectedAnswers == null || correctAnswers == null)
            {
                return 0;
            }

            int score = 0;
            int length = Mathf.Min(
                selectedAnswers.Length,
                correctAnswers.Length);
            for (int index = 0; index < length; index++)
            {
                if (selectedAnswers[index] == correctAnswers[index])
                {
                    score++;
                }
            }
            return Mathf.Min(score, 10);
        }

        private static EvaluationExport Load(string path)
        {
            if (!File.Exists(path))
            {
                return new EvaluationExport();
            }

            try
            {
                return JsonUtility.FromJson<EvaluationExport>(
                           File.ReadAllText(path)) ??
                       new EvaluationExport();
            }
            catch
            {
                return new EvaluationExport();
            }
        }
    }
}
