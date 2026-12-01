using UnityEngine;
using UnityEngine.Events;

namespace RESQ
{
    public sealed class FireSuppressionTarget : MonoBehaviour
    {
        [SerializeField] private GameObject[] fireVisualRoots;
        [SerializeField] private ParticleSystem[] fireParticleSystems;
        [SerializeField, Min(0.01f)] private float maxSuppression = 100f;
        [SerializeField] private bool activateVisualsOnEnable = false;
        [SerializeField] private FireController configuredOwner;
        [SerializeField, Min(0.1f)] private float fireGrowthDuration = 45f;
        [SerializeField, Range(0.1f, 1f)] private float minimumFireIntensity = 0.35f;
        [SerializeField, Range(1f, 3f)] private float maximumFireIntensity = 1.5f;
        [SerializeField] private ParticleSystem[] smokeParticleSystems;
        [SerializeField] private bool scaleVisualsWithSuppression;

        [SerializeField] private UnityEvent suppressionStarted;
        [SerializeField] private UnityEvent<float> suppressionProgressChanged;
        [SerializeField] private UnityEvent fireSuppressed;

        private FireController owner;
        private float currentSuppression;
        private bool isSuppressed;
        private bool isActive;
        private float activeElapsed;
        private float[] originalEmissionRates;
        private float[] originalFireSizeMultipliers;
        private float[] originalSmokeEmissionRates;
        private float[] originalSmokeSizeMultipliers;

        private void Awake()
        {
            CacheParticleSystemValues(
                fireParticleSystems,
                out originalEmissionRates,
                out originalFireSizeMultipliers);
            CacheParticleSystemValues(
                smokeParticleSystems,
                out originalSmokeEmissionRates,
                out originalSmokeSizeMultipliers);
        }

        private void Update()
        {
            if (!isActive || isSuppressed)
            {
                return;
            }

            activeElapsed += Time.deltaTime;
            float growth = Mathf.Clamp01(activeElapsed / Mathf.Max(0.1f, fireGrowthDuration));
            float suppressionScale =
                1f - (NormalizedSuppression * 0.9f);
            float intensity =
                Mathf.Lerp(minimumFireIntensity, maximumFireIntensity, growth) *
                Mathf.Max(0.1f, suppressionScale);
            ApplyFireIntensity(intensity);
            if (scaleVisualsWithSuppression)
            {
                ApplySmokeIntensity(1f - NormalizedSuppression);
            }
        }

        public bool IsSuppressed => isSuppressed;
        public float CurrentSuppression => currentSuppression;
        public float MaxSuppression => maxSuppression;
        public float NormalizedSuppression =>
            maxSuppression <= 0f
                ? 0f
                : Mathf.Clamp01(currentSuppression / maxSuppression);

        public UnityEvent SuppressionStarted => suppressionStarted;
        public UnityEvent<float> SuppressionProgressChanged => suppressionProgressChanged;
        public UnityEvent FireSuppressed => fireSuppressed;
        public bool IsActive => isActive;

        private void OnEnable()
        {
            FindOwnerInParent();

            if (owner != null)
            {
                owner.RegisterTarget(this);
            }
        }

        private void OnDisable()
        {
            if (owner != null)
            {
                owner.UnregisterTarget(this);
            }
        }

        [ContextMenu("Apply 10 Suppression")]
        private void ApplyTestSuppression()
        {
            ApplySuppression(10f);
        }

        public void SetOwner(FireController targetOwner)
        {
            owner = targetOwner;

            if (targetOwner != null)
            {
                configuredOwner = targetOwner;
            }
        }

        public void ClearOwner(bool clearConfiguredOwner = false)
        {
            owner = null;

            if (clearConfiguredOwner)
            {
                configuredOwner = null;
            }
        }

        public void ApplySuppression(float amount)
        {
            if (isSuppressed || amount <= 0f)
            {
                return;
            }

            if (currentSuppression <= 0f)
            {
                suppressionStarted?.Invoke();
            }

            currentSuppression = Mathf.Min(maxSuppression, currentSuppression + amount);
            suppressionProgressChanged?.Invoke(NormalizedSuppression);
            if (scaleVisualsWithSuppression)
            {
                float growth = Mathf.Clamp01(
                    activeElapsed / Mathf.Max(0.1f, fireGrowthDuration));
                ApplyFireIntensity(
                    Mathf.Lerp(minimumFireIntensity, maximumFireIntensity, growth));
                ApplySmokeIntensity(1f - NormalizedSuppression);
            }
            else
            {
                float reducedIntensity =
                    Mathf.Lerp(maximumFireIntensity, minimumFireIntensity,
                        NormalizedSuppression);
                ApplyFireIntensity(reducedIntensity);
            }

            if (currentSuppression >= maxSuppression)
            {
                isSuppressed = true;
                DeactivateTarget();
                fireSuppressed?.Invoke();
            }
        }

        public void ActivateTarget()
        {
            if (isSuppressed)
            {
                return;
            }

            isActive = true;
            activeElapsed = 0f;
            SetVisualRootsActive(true);
            ApplyFireIntensity(minimumFireIntensity);
            if (scaleVisualsWithSuppression)
            {
                ApplySmokeIntensity(1f);
            }

            if (fireParticleSystems != null)
            {
                foreach (ParticleSystem particleSystem in fireParticleSystems)
                {
                    if (particleSystem != null)
                    {
                        particleSystem.Play(true);
                    }
                }
            }

            ActivateSmoke();
        }

        public void DeactivateTarget()
        {
            isActive = false;
            activeElapsed = 0f;
            if (fireParticleSystems != null)
            {
                foreach (ParticleSystem particleSystem in fireParticleSystems)
                {
                    if (particleSystem != null)
                    {
                        particleSystem.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    }
                }
            }

            DeactivateSmoke();
            SetVisualRootsActive(false);
        }

        public void ResetTarget()
        {
            isActive = false;
            activeElapsed = 0f;
            currentSuppression = 0f;
            isSuppressed = false;
            suppressionProgressChanged?.Invoke(0f);
            SetVisualRootsActive(false);

            if (fireParticleSystems != null)
            {
                foreach (ParticleSystem particleSystem in fireParticleSystems)
                {
                    if (particleSystem != null)
                    {
                        particleSystem.Stop(
                            true,
                            ParticleSystemStopBehavior.StopEmittingAndClear);
                    }
                }
            }

            DeactivateSmoke();
            if (scaleVisualsWithSuppression)
            {
                ApplySmokeIntensity(1f);
            }

            ApplyFireIntensity(minimumFireIntensity);
        }

        private static void CacheParticleSystemValues(
            ParticleSystem[] particleSystems,
            out float[] emissionRates,
            out float[] sizeMultipliers)
        {
            if (particleSystems == null)
            {
                emissionRates = null;
                sizeMultipliers = null;
                return;
            }

            emissionRates = new float[particleSystems.Length];
            sizeMultipliers = new float[particleSystems.Length];
            for (int index = 0; index < particleSystems.Length; index++)
            {
                ParticleSystem particleSystem = particleSystems[index];
                if (particleSystem != null)
                {
                    emissionRates[index] = particleSystem.emission.rateOverTime.constant;
                    sizeMultipliers[index] = particleSystem.main.startSizeMultiplier;
                }
            }
        }

        private void ApplyFireIntensity(float intensity)
        {
            if (fireParticleSystems == null)
            {
                return;
            }

            float safeIntensity = Mathf.Clamp(intensity, minimumFireIntensity, maximumFireIntensity);
            for (int index = 0; index < fireParticleSystems.Length; index++)
            {
                ParticleSystem particleSystem = fireParticleSystems[index];
                if (particleSystem == null)
                {
                    continue;
                }

                ParticleSystem.EmissionModule emission = particleSystem.emission;
                float originalRate = originalEmissionRates != null &&
                                     index < originalEmissionRates.Length
                    ? originalEmissionRates[index]
                    : emission.rateOverTime.constant;
                float suppressionScale = scaleVisualsWithSuppression
                    ? 1f - NormalizedSuppression
                    : 1f;
                emission.rateOverTime = originalRate * safeIntensity * suppressionScale;
                if (scaleVisualsWithSuppression &&
                    originalFireSizeMultipliers != null &&
                    index < originalFireSizeMultipliers.Length)
                {
                    ParticleSystem.MainModule main = particleSystem.main;
                    main.startSizeMultiplier = originalFireSizeMultipliers[index] *
                                               Mathf.Lerp(0.2f, 1f, suppressionScale);
                }
            }
        }

        private void ApplySmokeIntensity(float suppressionScale)
        {
            if (smokeParticleSystems == null)
            {
                return;
            }

            float scale = Mathf.Clamp01(suppressionScale);
            for (int index = 0; index < smokeParticleSystems.Length; index++)
            {
                ParticleSystem smoke = smokeParticleSystems[index];
                if (smoke == null)
                {
                    continue;
                }

                ParticleSystem.EmissionModule emission = smoke.emission;
                float originalRate = originalSmokeEmissionRates != null &&
                                     index < originalSmokeEmissionRates.Length
                    ? originalSmokeEmissionRates[index]
                    : emission.rateOverTime.constant;
                emission.rateOverTime = originalRate * scale;
                if (originalSmokeSizeMultipliers != null &&
                    index < originalSmokeSizeMultipliers.Length)
                {
                    ParticleSystem.MainModule main = smoke.main;
                    main.startSizeMultiplier = originalSmokeSizeMultipliers[index] *
                                               Mathf.Lerp(0.2f, 1f, scale);
                }
            }
        }

        private void ActivateSmoke()
        {
            if (smokeParticleSystems == null)
            {
                return;
            }

            foreach (ParticleSystem smoke in smokeParticleSystems)
            {
                if (smoke != null)
                {
                    smoke.Play(true);
                }
            }
        }

        private void DeactivateSmoke()
        {
            if (smokeParticleSystems == null)
            {
                return;
            }

            foreach (ParticleSystem smoke in smokeParticleSystems)
            {
                if (smoke != null)
                {
                    smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
        }

        private void FindOwnerInParent()
        {
            owner = configuredOwner != null
                ? configuredOwner
                : GetComponentInParent<FireController>();
        }

        private void SetVisualRootsActive(bool active)
        {
            if (fireVisualRoots == null)
            {
                return;
            }

            foreach (GameObject visualRoot in fireVisualRoots)
            {
                if (visualRoot != null)
                {
                    visualRoot.SetActive(active);
                }
            }
        }
    }
}
