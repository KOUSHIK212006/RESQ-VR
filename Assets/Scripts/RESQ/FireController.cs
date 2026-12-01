using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace RESQ
{
    public sealed class FireController : MonoBehaviour
    {
        [SerializeField] private FireSuppressionTarget[] targets;
        [SerializeField, Min(1)] private int minimumActiveFires = 1;
        [SerializeField, Min(1)] private int maximumActiveFires = 2;
        [SerializeField] private int deterministicScenarioSeed = -1;

        [SerializeField] private UnityEvent fireActivated;
        [SerializeField] private UnityEvent fireReset;
        [SerializeField] private UnityEvent<float> suppressionProgressChanged;
        [SerializeField] private UnityEvent allFiresSuppressed;

        private readonly List<FireSuppressionTarget> registeredTargets =
            new List<FireSuppressionTarget>();

        private bool fireIsActive;
        private bool allFiresSuppressedRaised;
        private readonly List<FireSuppressionTarget> selectedTargets =
            new List<FireSuppressionTarget>();

        public bool FireIsActive => fireIsActive;
        public IReadOnlyList<FireSuppressionTarget> Targets => registeredTargets;
        public int ActiveTargetCount
        {
            get
            {
                IReadOnlyList<FireSuppressionTarget> countTargets =
                    selectedTargets.Count > 0 ? selectedTargets : registeredTargets;
                int activeCount = 0;

                for (int index = 0; index < countTargets.Count; index++)
                {
                    if (countTargets[index] != null &&
                        !countTargets[index].IsSuppressed)
                    {
                        activeCount++;
                    }
                }

                return activeCount;
            }
        }

        public UnityEvent FireActivated => fireActivated;
        public UnityEvent FireReset => fireReset;
        public UnityEvent<float> SuppressionProgressChanged => suppressionProgressChanged;
        public UnityEvent AllFiresSuppressed => allFiresSuppressed;

        private void Awake()
        {
            if (targets != null)
            {
                for (int index = 0; index < targets.Length; index++)
                {
                    RegisterTarget(targets[index]);
                }
            }

            ResetFire();
        }

        [ContextMenu("Activate Fire")]
        public void ActivateFire()
        {
            if (fireIsActive)
            {
                return;
            }

            fireIsActive = true;
            allFiresSuppressedRaised = false;
            SelectActiveTargets();

            for (int index = 0; index < selectedTargets.Count; index++)
            {
                FireSuppressionTarget target = selectedTargets[index];
                if (target != null)
                {
                    target.ActivateTarget();
                }
            }

            fireActivated?.Invoke();
        }

        [ContextMenu("Reset Fire")]
        public void ResetFire()
        {
            fireIsActive = false;
            allFiresSuppressedRaised = false;
            selectedTargets.Clear();

            for (int index = 0; index < registeredTargets.Count; index++)
            {
                FireSuppressionTarget target = registeredTargets[index];
                if (target != null)
                {
                    target.ResetTarget();
                }
            }

            suppressionProgressChanged?.Invoke(0f);
            fireReset?.Invoke();
        }

        public void ConfigureActiveTargetSelection(int minimum, int maximum)
        {
            minimumActiveFires = Mathf.Max(1, minimum);
            maximumActiveFires = Mathf.Clamp(
                Mathf.Max(minimumActiveFires, maximum),
                minimumActiveFires,
                Mathf.Max(minimumActiveFires, registeredTargets.Count));
        }

        public void SetDeterministicScenarioSeed(int seed)
        {
            deterministicScenarioSeed = seed;
        }

        public IReadOnlyList<FireSuppressionTarget> SelectedTargets => selectedTargets;

        private void SelectActiveTargets()
        {
            selectedTargets.Clear();

            for (int index = 0; index < registeredTargets.Count; index++)
            {
                if (registeredTargets[index] != null)
                {
                    registeredTargets[index].ResetTarget();
                }
            }

            if (registeredTargets.Count == 0)
            {
                return;
            }

            System.Random random;
            if (deterministicScenarioSeed >= 0)
            {
                random = new System.Random(deterministicScenarioSeed);
            }
            else
            {
                random = new System.Random();
            }

            int minimum = Mathf.Clamp(minimumActiveFires, 1, registeredTargets.Count);
            int maximum = Mathf.Clamp(maximumActiveFires, minimum, registeredTargets.Count);
            int desiredCount = random.Next(minimum, maximum + 1);
            List<FireSuppressionTarget> candidates =
                new List<FireSuppressionTarget>(registeredTargets);

            for (int index = 0; index < desiredCount && candidates.Count > 0; index++)
            {
                int candidateIndex = random.Next(candidates.Count);
                selectedTargets.Add(candidates[candidateIndex]);
                candidates.RemoveAt(candidateIndex);
            }
        }

        [ContextMenu("Deactivate Fire")]
        public void DeactivateFire()
        {
            fireIsActive = false;

            for (int index = 0; index < registeredTargets.Count; index++)
            {
                FireSuppressionTarget target = registeredTargets[index];
                if (target != null)
                {
                    target.DeactivateTarget();
                }
            }
        }

        public void RegisterTarget(FireSuppressionTarget target)
        {
            if (target == null || registeredTargets.Contains(target))
            {
                return;
            }

            registeredTargets.Add(target);
            target.SetOwner(this);
            target.SuppressionProgressChanged.AddListener(OnTargetProgressChanged);
            target.FireSuppressed.AddListener(OnTargetSuppressed);

            if (fireIsActive)
            {
                target.ActivateTarget();
            }
        }

        public void UnregisterTarget(FireSuppressionTarget target)
        {
            if (target == null || !registeredTargets.Contains(target))
            {
                return;
            }

            target.SuppressionProgressChanged.RemoveListener(OnTargetProgressChanged);
            target.FireSuppressed.RemoveListener(OnTargetSuppressed);
            target.ClearOwner();
            registeredTargets.Remove(target);
        }

        public float GetOverallSuppressionProgress()
        {
            IReadOnlyList<FireSuppressionTarget> progressTargets =
                selectedTargets.Count > 0 ? selectedTargets : registeredTargets;

            if (progressTargets.Count == 0)
            {
                return 0f;
            }

            float total = 0f;
            int validTargets = 0;

            for (int index = 0; index < progressTargets.Count; index++)
            {
                FireSuppressionTarget target = progressTargets[index];
                if (target != null)
                {
                    total += target.NormalizedSuppression;
                    validTargets++;
                }
            }

            return validTargets == 0 ? 0f : total / validTargets;
        }

        private void OnTargetProgressChanged(float _)
        {
            suppressionProgressChanged?.Invoke(GetOverallSuppressionProgress());
        }

        private void OnTargetSuppressed()
        {
            suppressionProgressChanged?.Invoke(GetOverallSuppressionProgress());

            if (allFiresSuppressedRaised || selectedTargets.Count == 0)
            {
                return;
            }

            for (int index = 0; index < selectedTargets.Count; index++)
            {
                FireSuppressionTarget target = selectedTargets[index];
                if (target != null && !target.IsSuppressed)
                {
                    return;
                }
            }

            allFiresSuppressedRaised = true;
            allFiresSuppressed?.Invoke();
        }

        private void OnDestroy()
        {
            for (int index = registeredTargets.Count - 1; index >= 0; index--)
            {
                FireSuppressionTarget target = registeredTargets[index];
                if (target != null)
                {
                    target.SuppressionProgressChanged.RemoveListener(OnTargetProgressChanged);
                    target.FireSuppressed.RemoveListener(OnTargetSuppressed);
                    target.ClearOwner();
                }
            }

            registeredTargets.Clear();
        }
    }
}
