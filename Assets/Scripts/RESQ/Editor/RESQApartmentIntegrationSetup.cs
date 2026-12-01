#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RESQ.EditorTools
{
    internal static class RESQApartmentIntegrationSetup
    {
        private const string ScenePath = "Assets/Scenes/Apartment_Test.unity";
        private const string SmokePrefabPath =
            "Assets/_RESQ/Prefabs/RESQ_SmokeEmitter.prefab";

        [MenuItem("RESQ/Apartment/1. Integrate Emergency System")]
        public static void IntegrateApartment()
        {
            Scene scene = EditorSceneManager.OpenScene(
                ScenePath,
                OpenSceneMode.Single);

            EmergencyStateManager stateManager =
                Object.FindAnyObjectByType<EmergencyStateManager>();
            FireController fireController =
                Object.FindAnyObjectByType<FireController>();
            EvacuationManager evacuationManager =
                Object.FindAnyObjectByType<EvacuationManager>();
            if (stateManager == null || fireController == null)
            {
                Debug.LogError(
                    "Apartment integration stopped: emergency state or fire controller is missing.");
                return;
            }

            SerializedObject stateObject =
                new SerializedObject(stateManager);
            stateObject.FindProperty("emergencyTimeoutSeconds").floatValue = 120f;
            stateObject.ApplyModifiedProperties();

            fireController.ConfigureActiveTargetSelection(
                1,
                Mathf.Min(2, fireController.Targets.Count));

            GameObject smokePrefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(SmokePrefabPath);
            for (int index = 0;
                 index < fireController.Targets.Count;
                 index++)
            {
                FireSuppressionTarget target =
                    fireController.Targets[index];
                if (target == null)
                {
                    continue;
                }

                Transform existingSmoke =
                    target.transform.Find("RESQ_SmokeEmitter");
                GameObject smokeObject = existingSmoke != null
                    ? existingSmoke.gameObject
                    : smokePrefab != null
                        ? PrefabUtility.InstantiatePrefab(
                            smokePrefab,
                            target.gameObject.scene) as GameObject
                        : null;
                if (smokeObject == null)
                {
                    continue;
                }

                smokeObject.name = "RESQ_SmokeEmitter";
                Undo.SetTransformParent(
                    smokeObject.transform,
                    target.transform,
                    "Attach apartment smoke emitter");
                smokeObject.transform.localPosition = Vector3.zero;

                SmokeController smokeController =
                    smokeObject.GetComponent<SmokeController>();
                if (smokeController == null)
                {
                    continue;
                }

                SerializedObject smokeObjectState =
                    new SerializedObject(smokeController);
                smokeObjectState.FindProperty("emergencyStateManager")
                    .objectReferenceValue = stateManager;
                smokeObjectState.ApplyModifiedProperties();

                SerializedObject smokeParticles =
                    new SerializedObject(smokeController);
                SerializedProperty smokeArray =
                    smokeParticles.FindProperty("smokeParticleSystems");
                UnityEngine.Object[] particles =
                    new UnityEngine.Object[
                        smokeArray != null ? smokeArray.arraySize : 0];
                for (int particleIndex = 0;
                     particleIndex < particles.Length;
                     particleIndex++)
                {
                    particles[particleIndex] =
                        smokeArray.GetArrayElementAtIndex(particleIndex)
                            .objectReferenceValue;
                }

                SerializedObject targetObject =
                    new SerializedObject(target);
                SerializedProperty targetSmoke =
                    targetObject.FindProperty("smokeParticleSystems");
                if (targetSmoke != null)
                {
                    targetSmoke.arraySize = particles.Length;
                    for (int particleIndex = 0;
                         particleIndex < particles.Length;
                         particleIndex++)
                    {
                        targetSmoke
                            .GetArrayElementAtIndex(particleIndex)
                            .objectReferenceValue =
                            particles[particleIndex];
                    }
                    targetObject.ApplyModifiedProperties();
                }
            }

            GameObject emergencyRoot = stateManager.gameObject;
            EmergencyGuidanceController guidance =
                emergencyRoot.GetComponent<EmergencyGuidanceController>() ??
                Undo.AddComponent<EmergencyGuidanceController>(emergencyRoot);
            SessionDataManager recorder =
                emergencyRoot.GetComponent<SessionDataManager>() ??
                Undo.AddComponent<SessionDataManager>(emergencyRoot);
            EvaluationDataManager evaluation =
                emergencyRoot.GetComponent<EvaluationDataManager>() ??
                Undo.AddComponent<EvaluationDataManager>(emergencyRoot);

            SerializedObject guidanceObject =
                new SerializedObject(guidance);
            guidanceObject.FindProperty("emergencyStateManager")
                .objectReferenceValue = stateManager;
            guidanceObject.FindProperty("fireController")
                .objectReferenceValue = fireController;
            guidanceObject.FindProperty("evacuationManager")
                .objectReferenceValue = evacuationManager;
            Transform assemblyPoint =
                GameObject.Find("Assembly Point - Outside Entrance")?.transform;
            guidanceObject.FindProperty("assemblyPoint")
                .objectReferenceValue = assemblyPoint;
            guidanceObject.ApplyModifiedProperties();

            SerializedObject recorderObject =
                new SerializedObject(recorder);
            recorderObject.FindProperty("emergencyStateManager")
                .objectReferenceValue = stateManager;
            recorderObject.FindProperty("fireController")
                .objectReferenceValue = fireController;
            recorderObject.FindProperty("evacuationManager")
                .objectReferenceValue = evacuationManager;
            recorderObject.ApplyModifiedProperties();

            EditorSceneManager.SaveScene(scene);

            Debug.Log(
                "RESQ apartment emergency integration configured. " +
                "Bedroom target remains missing until a valid bedroom fire target is added.");
        }
    }
}
#endif
