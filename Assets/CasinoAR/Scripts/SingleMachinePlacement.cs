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
        Quaternion? m_WallRotation;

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
            if (m_WallRotation is Quaternion rotation)
                spawned.transform.rotation = rotation;
            m_Placed[prefab] = spawned;
            RefreshPlacementState();
            Debug.Log($"[CasinoAR] Placed {prefab.name}.", spawned);
        }

        void RefreshPlacementState()
        {
            if (m_SpawnTrigger == null)
                return;

            var selected = GetSelectedPrefab();
            m_SpawnTrigger.requireHorizontalUpSurface = !IsWallObject(selected);
            m_SpawnTrigger.enabled = CanPlace(selected);
        }

        public void PlaceSelectedObject(Vector3 point, Vector3 normal)
        {
            var prefab = GetSelectedPrefab();
            if (!CanPlace(prefab))
                return;

            if (!IsWallObject(prefab))
            {
                if (normal.y > .70f)
                    m_ObjectSpawner.TrySpawnObject(point, normal);
                return;
            }

            var camera = m_ObjectSpawner.cameraToFace;
            if (!camera || Mathf.Abs(normal.y) > .25f || normal.sqrMagnitude < .01f)
                return;

            var front = Vector3.ProjectOnPlane(normal, Vector3.up);
            if (Vector3.Dot(front, camera.transform.position - point) < 0f)
                front = -front;
            m_WallRotation = Quaternion.LookRotation(front, Vector3.up);
            try
            {
                // Preserve the stock spawner's parenting and visibility checks. The spawn event sets the wall pose.
                m_ObjectSpawner.TrySpawnObject(point, Vector3.up);
            }
            finally
            {
                m_WallRotation = null;
            }
        }

        bool CanPlace(GameObject prefab) => prefab != null && !CasinoWalletHud.IsTopUpOpen && !Dartboard.IsPlaying
            && (!m_Placed.TryGetValue(prefab, out var placed) || placed == null);

        static bool IsWallObject(GameObject prefab) => prefab && prefab.TryGetComponent<Dartboard>(out _);
    }
}
