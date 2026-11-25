using UnityEngine;
using UnityEngine.UI;

namespace CasinoAR
{
    [DisallowMultipleComponent]
    public sealed class DrainGateCelebration : MonoBehaviour
    {
        const float Duration = 3.6f;
        static readonly Vector3 RevealPosition = new(0f, 2.02f, .54f);

        [SerializeField] Sprite m_Zeus;

        CanvasGroup m_Portrait;
        float m_StartedAt;

        public void Configure(Sprite zeus) => m_Zeus = zeus;

        public void Show()
        {
            if (!isActiveAndEnabled || !m_Zeus)
                return;

            if (!m_Portrait)
                CreatePortrait();

            m_StartedAt = Time.unscaledTime;
            Animate(0f);
            m_Portrait.gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (m_Portrait)
                m_Portrait.gameObject.SetActive(false);
        }

        void OnDisable() => Hide();

        void Update()
        {
            if (!m_Portrait || !m_Portrait.gameObject.activeSelf)
                return;

            float elapsed = Time.unscaledTime - m_StartedAt;
            if (elapsed >= Duration)
                Hide();
            else
                Animate(elapsed);
        }

        void Animate(float elapsed)
        {
            float entrance = Mathf.SmoothStep(0f, 1f, elapsed / .38f);
            float exit = Mathf.SmoothStep(0f, 1f, (Duration - elapsed) / .70f);
            m_Portrait.alpha = entrance * exit;
            var panel = m_Portrait.transform;
            panel.localPosition = RevealPosition + Vector3.up * (entrance * .11f);
            panel.localScale = Vector3.one * Mathf.Lerp(.00086f, .001f, entrance);
        }

        void CreatePortrait()
        {
            var root = new GameObject("ZeusCelebration", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            var panel = (RectTransform)root.transform;
            panel.SetParent(transform, false);
            panel.localRotation = Quaternion.Euler(0f, 180f, 0f);
            panel.sizeDelta = new Vector2(850f, 900f);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 3;
            m_Portrait = root.GetComponent<CanvasGroup>();
            m_Portrait.interactable = false;
            m_Portrait.blocksRaycasts = false;

            var art = new GameObject("Zeus", typeof(RectTransform), typeof(Image));
            var image = art.GetComponent<Image>();
            image.rectTransform.SetParent(panel, false);
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
            image.sprite = m_Zeus;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }
    }
}
