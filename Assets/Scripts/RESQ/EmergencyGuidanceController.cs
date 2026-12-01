using UnityEngine;

namespace RESQ
{
    public sealed class EmergencyGuidanceController : MonoBehaviour
    {
        [SerializeField] private EmergencyStateManager emergencyStateManager;
        [SerializeField] private FireController fireController;
        [SerializeField] private EvacuationManager evacuationManager;
        [SerializeField] private Transform assemblyPoint;
        [SerializeField] private Transform playerHead;
        [SerializeField, Min(0.1f)] private float arrowDistance = 1.5f;

        private GameObject arrow;

        private void Awake()
        {
            CreateArrow();
        }

        private void OnDisable()
        {
            if (arrow != null)
            {
                arrow.SetActive(false);
            }
        }

        private void Update()
        {
            if (arrow == null)
            {
                return;
            }

            EmergencyState state = emergencyStateManager != null
                ? emergencyStateManager.CurrentState
                : EmergencyState.Inactive;
            if (state is not (EmergencyState.AlarmActive or EmergencyState.EvacuationActive))
            {
                arrow.SetActive(false);
                return;
            }

            if (state == EmergencyState.EvacuationActive &&
                emergencyStateManager != null &&
                emergencyStateManager.CompleteImmediatelyOnEvacuation)
            {
                arrow.SetActive(false);
                return;
            }

            Transform destination = state == EmergencyState.EvacuationActive
                ? evacuationManager != null
                    ? evacuationManager.CurrentDestinationTransform ?? assemblyPoint
                    : assemblyPoint
                : GetNearestActiveFire();
            if (destination == null)
            {
                arrow.SetActive(false);
                return;
            }

            Transform head = playerHead != null
                ? playerHead
                : Camera.main != null
                    ? Camera.main.transform
                    : transform;
            arrow.SetActive(true);
            Renderer[] arrowRenderers = arrow.GetComponentsInChildren<Renderer>(true);
            Color guidanceColor = state == EmergencyState.EvacuationActive
                ? Color.green
                : Color.yellow;
            for (int index = 0; index < arrowRenderers.Length; index++)
            {
                if (arrowRenderers[index] != null &&
                    arrowRenderers[index].sharedMaterial != null)
                {
                    arrowRenderers[index].sharedMaterial.color = guidanceColor;
                }
            }
            arrow.transform.position = head.position +
                                        head.forward * arrowDistance +
                                        Vector3.up * 0.15f;
            Vector3 toDestination = destination.position - head.position;
            if (toDestination.sqrMagnitude > 0.001f)
            {
                arrow.transform.rotation = Quaternion.LookRotation(
                    toDestination.normalized,
                    Vector3.up);
            }
        }

        private Transform GetNearestActiveFire()
        {
            if (fireController == null)
            {
                return null;
            }

            Transform nearest = null;
            float nearestDistance = float.MaxValue;
            Transform head = playerHead != null
                ? playerHead
                : Camera.main != null
                    ? Camera.main.transform
                    : transform;

            for (int index = 0; index < fireController.SelectedTargets.Count; index++)
            {
                FireSuppressionTarget target =
                    fireController.SelectedTargets[index];
                if (target == null || target.IsSuppressed)
                {
                    continue;
                }

                float distance =
                    (target.transform.position - head.position).sqrMagnitude;
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = target.transform;
                }
            }

            return nearest;
        }

        private void CreateArrow()
        {
            arrow = new GameObject("RESQ Emergency Direction Arrow");
            arrow.name = "RESQ Emergency Direction Arrow";
            GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shaft.name = "Arrow Shaft";
            shaft.transform.SetParent(arrow.transform, false);
            shaft.transform.localScale = new Vector3(0.045f, 0.16f, 0.045f);
            shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Object.Destroy(shaft.GetComponent<Collider>());

            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            head.name = "Arrow Head";
            head.transform.SetParent(arrow.transform, false);
            head.transform.localPosition = new Vector3(0f, 0f, 0.19f);
            head.transform.localScale = new Vector3(0.12f, 0.035f, 0.12f);
            head.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Object.Destroy(head.GetComponent<Collider>());

            Material arrowMaterial = new Material(Shader.Find("Sprites/Default"));
            arrowMaterial.color = Color.yellow;
            Renderer shaftRenderer = shaft.GetComponent<Renderer>();
            Renderer headRenderer = head.GetComponent<Renderer>();
            if (shaftRenderer != null) shaftRenderer.material = arrowMaterial;
            if (headRenderer != null) headRenderer.material = arrowMaterial;

            arrow.SetActive(false);
        }
    }
}
