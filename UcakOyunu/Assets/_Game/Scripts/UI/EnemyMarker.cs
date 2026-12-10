using TMPro;
using UcakOyunu.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace UcakOyunu.UI
{
    /// <summary>
    /// Tek bir düşmanın ekran işareti: ekrandaysa çerçeve + can + mesafe (kilitlenirken halka dolar),
    /// değilse ekran kenarında ok. Tam ekran kökün altında durur.
    /// </summary>
    public sealed class EnemyMarker : MonoBehaviour
    {
        [SerializeField] private RectTransform frame;
        [SerializeField] private Image frameImage;
        [SerializeField] private Image healthFill;
        [SerializeField] private TMP_Text distanceText;
        [Tooltip("Kilitlenme ilerlemesi (radyal dolgu)")]
        [SerializeField] private Image lockRing;
        [SerializeField] private RectTransform edgeArrow;
        [SerializeField] private Image edgeArrowImage;
        [SerializeField] private float edgeMargin = 90f;
        [SerializeField] private Color idleColor = new Color(1f, 0.45f, 0.35f, 0.85f);
        [SerializeField] private Color targetColor = new Color(1f, 0.85f, 0.3f, 1f);
        [SerializeField] private Color lockedColor = new Color(1f, 0.15f, 0.1f, 1f);

        private int _lastDistance = -1;

        public void Hide()
        {
            ScreenMarker.SetVisible(frame, false);
            ScreenMarker.SetVisible(edgeArrow, false);
        }

        /// <param name="lock01">Bu düşmana kilitlenme oranı; kilitlenilmiyorsa 0.</param>
        public void Show(Camera camera, RectTransform root, float canvasScale, CombatUnit enemy, float distance, bool isTarget, float lock01)
        {
            bool locked = lock01 >= 1f;
            Color color = locked ? lockedColor : isTarget ? targetColor : idleColor;

            bool onScreen = ScreenMarker.Project(camera, enemy.Position, edgeMargin * canvasScale, out Vector2 point, out float angle);
            ScreenMarker.SetVisible(frame, onScreen);
            ScreenMarker.SetVisible(edgeArrow, !onScreen);
            if (!onScreen)
            {
                ScreenMarker.Place(root, edgeArrow, point);
                edgeArrow.localRotation = Quaternion.Euler(0f, 0f, angle);
                edgeArrowImage.color = color;
                return;
            }

            ScreenMarker.Place(root, frame, point);
            frameImage.color = color;
            healthFill.fillAmount = enemy.Health.Fraction;

            int rounded = Mathf.RoundToInt(distance / 10f) * 10;
            if (rounded != _lastDistance)
            {
                _lastDistance = rounded;
                distanceText.SetText("{0} m", rounded);
            }

            ScreenMarker.SetVisible(lockRing, lock01 > 0f);
            lockRing.fillAmount = lock01;
            lockRing.color = color;
        }
    }
}
