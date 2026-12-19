using UnityEngine;

namespace UcakOyunu.UI
{
    /// <summary>Dünyadaki bir noktayı ekranda işaretlemek için ortak hesaplar (halka göstergesi, düşman işaretleri).</summary>
    public static class ScreenMarker
    {
        /// <summary>
        /// Nokta ekrandaysa true ve ekran konumu. Değilse false, ekran kenarındaki konum ve okun açısı.
        /// </summary>
        /// <param name="margin">Kenardan içeri pay (piksel).</param>
        public static bool Project(Camera camera, Vector3 world, float margin, out Vector2 point, out float arrowAngle)
        {
            arrowAngle = 0f;
            Vector3 screen = camera.WorldToScreenPoint(world);
            bool behind = screen.z < 0f;
            point = screen;
            // Çentiğin / Dynamic Island'ın altına işaret koyma.
            Rect area = Screen.safeArea;
            if (!behind && screen.x > area.xMin + margin && screen.x < area.xMax - margin &&
                screen.y > area.yMin + margin && screen.y < area.yMax - margin) return true;

            Vector2 center = area.center;
            Vector2 direction;
            if (behind)
            {
                // Hedef arkada: oku sol/sağ kenara koy ki oyuncu hangi yöne döneceğini görsün
                // (alt kenar hem anlamsız hem de ipucu paneliyle çakışıyordu).
                Vector3 local = camera.transform.InverseTransformPoint(world);
                float side = local.x >= 0f ? 1f : -1f;
                float vertical = Mathf.Clamp(local.y / Mathf.Max(1f, Mathf.Abs(local.z)), -0.4f, 0.4f);
                direction = new Vector2(side * Screen.width, vertical * Screen.height);
            }
            else
            {
                direction = (Vector2)screen - center;
            }
            if (direction.sqrMagnitude < 1f) direction = Vector2.right;

            float halfWidth = area.width * 0.5f - margin;
            float halfHeight = area.height * 0.5f - margin;
            float scale = Mathf.Min(halfWidth / Mathf.Max(0.001f, Mathf.Abs(direction.x)),
                halfHeight / Mathf.Max(0.001f, Mathf.Abs(direction.y)));
            point = center + direction * scale;
            arrowAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
            return false;
        }

        /// <summary>Öğeyi, tam ekran <paramref name="root"/> içinde ekran noktasına koyar (Screen Space Overlay).</summary>
        public static void Place(RectTransform root, RectTransform element, Vector2 screenPoint)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screenPoint, null, out var local))
                element.anchoredPosition = local;
        }

        public static void SetVisible(Component element, bool visible)
        {
            if (element != null && element.gameObject.activeSelf != visible) element.gameObject.SetActive(visible);
        }
    }
}
