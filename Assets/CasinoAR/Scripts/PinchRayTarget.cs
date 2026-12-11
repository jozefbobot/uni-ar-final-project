using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.AR.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace CasinoAR
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ScreenSpaceRayPoseDriver), typeof(XRRayInteractor))]
    [DefaultExecutionOrder(XRInteractionUpdateOrder.k_ScreenSpaceRayPoseDriver + 1)]
    public sealed class PinchRayTarget : MonoBehaviour
    {
        ScreenSpaceRayPoseDriver m_PoseDriver;
        XRRayInteractor m_RayInteractor;
        bool m_HasTouchPair;

        void Awake()
        {
            m_PoseDriver = GetComponent<ScreenSpaceRayPoseDriver>();
            m_RayInteractor = GetComponent<XRRayInteractor>();
        }

        void OnDisable() => m_HasTouchPair = false;

        void Update()
        {
            if (!TryGetTouchMidpoint(out var midpoint))
            {
                m_HasTouchPair = false;
                return;
            }

            if (m_HasTouchPair)
                return;
            m_HasTouchPair = true;

            // The template pose driver freezes at two touches. Aim before XRI selects a target.
            var camera = m_PoseDriver.controllerCamera;
            if (!camera || m_RayInteractor.hasSelection)
                return;

            var ray = camera.ScreenPointToRay(midpoint);
            transform.SetPositionAndRotation(ray.origin, Quaternion.LookRotation(ray.direction, camera.transform.up));
        }

        static bool TryGetTouchMidpoint(out Vector2 midpoint)
        {
            midpoint = Vector2.zero;
            var screen = Touchscreen.current;
            if (screen == null)
                return false;

            int count = 0;
            foreach (var touch in screen.touches)
            {
                if (!touch.press.isPressed)
                    continue;
                if (++count > 2)
                    return false;
                midpoint += touch.position.ReadValue();
            }

            midpoint *= .5f;
            return count == 2;
        }
    }
}
