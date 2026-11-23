using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Samples.ARStarterAssets;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace CasinoAR
{
    // Keeps one instance of each available prefab. The AR interactor stays active for moving objects.
    [DisallowMultipleComponent]
    public sealed class SingleMachinePlacement : MonoBehaviour
    {
        [SerializeField] ObjectSpawner m_ObjectSpawner;
        [SerializeField] ARInteractorSpawnTrigger m_SpawnTrigger;

        readonly Dictionary<GameObject, GameObject> m_Placed = new();
        ObjectSpawner m_SubscribedSpawner;

        public ObjectSpawner objectSpawner
        {
            get => m_ObjectSpawner;
            set
            {
                if (value == m_ObjectSpawner)
                    return;
                m_ObjectSpawner = value;
                m_Placed.Clear();
                BindSpawner();
            }
        }

        public ARInteractorSpawnTrigger spawnTrigger
        {
            get => m_SpawnTrigger;
            set => m_SpawnTrigger = value;
        }

        void OnEnable() => BindSpawner();
        void OnDisable() => UnbindSpawner();
        void Update() => RefreshPlacementState();

        void BindSpawner()
        {
            UnbindSpawner();
            if (!isActiveAndEnabled || m_ObjectSpawner == null)
                return;
            m_SubscribedSpawner = m_ObjectSpawner;
            m_SubscribedSpawner.objectSpawned += OnObjectSpawned;
            RefreshPlacementState();
        }

        void UnbindSpawner()
        {
            if (m_SubscribedSpawner != null)
                m_SubscribedSpawner.objectSpawned -= OnObjectSpawned;
            m_SubscribedSpawner = null;
        }

        GameObject GetSelectedPrefab()
        {
            if (m_ObjectSpawner == null || m_ObjectSpawner.objectPrefabs.Count == 0)
                return null;
            int index = Mathf.Clamp(m_ObjectSpawner.spawnOptionIndex, 0, m_ObjectSpawner.objectPrefabs.Count - 1);
            return m_ObjectSpawner.objectPrefabs[index];
        }

        void OnObjectSpawned(GameObject spawned)
        {
            var prefab = GetSelectedPrefab();
            if (prefab == null || spawned == null)
                return;
            m_Placed[prefab] = spawned;
            RefreshPlacementState();
            Debug.Log($"[CasinoAR] Placed {prefab.name}.", spawned);
        }

        void RefreshPlacementState()
        {
            var selected = GetSelectedPrefab();
            if (m_SpawnTrigger != null)
                m_SpawnTrigger.enabled = selected != null && !CasinoWalletHud.IsTopUpOpen
                    && (!m_Placed.TryGetValue(selected, out var placed) || placed == null);
        }
    }
}
