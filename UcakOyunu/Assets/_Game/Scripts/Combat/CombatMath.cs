using UnityEngine;

namespace UcakOyunu.Combat
{
    public static class CombatMath
    {
        /// <summary>
        /// Hareketli hedefi vurmak için nişan noktası (önleme). Mermi, atıcının hızını da taşır; bu yüzden hesap
        /// atıcıya göredir. Yetişemiyorsa false döner ve hedefin kendisini verir.
        /// </summary>
        public static bool TryGetLeadPoint(Vector3 shooter, Vector3 shooterVelocity, Vector3 target, Vector3 targetVelocity,
            float projectileSpeed, out Vector3 point)
        {
            Vector3 d = target - shooter;
            Vector3 v = targetVelocity - shooterVelocity;
            point = target;

            // |d + v t| = s t  →  (v·v - s²) t² + 2 d·v t + d·d = 0
            float a = Vector3.Dot(v, v) - projectileSpeed * projectileSpeed;
            float b = 2f * Vector3.Dot(d, v);
            float c = Vector3.Dot(d, d);
            float t;
            if (Mathf.Abs(a) < 1e-3f)
            {
                if (Mathf.Abs(b) < 1e-3f) return false;
                t = -c / b;
            }
            else
            {
                float discriminant = b * b - 4f * a * c;
                if (discriminant < 0f) return false;
                float root = Mathf.Sqrt(discriminant);
                float t1 = (-b - root) / (2f * a);
                float t2 = (-b + root) / (2f * a);
                t = t1 > 0f && t2 > 0f ? Mathf.Min(t1, t2) : Mathf.Max(t1, t2);
            }
            if (t <= 0f) return false;
            point = target + v * t;
            return true;
        }

        public static bool SegmentHitsSphere(Vector3 from, Vector3 to, Vector3 center, float radius)
        {
            Vector3 segment = to - from;
            float lengthSqr = segment.sqrMagnitude;
            float t = lengthSqr > 0f ? Mathf.Clamp01(Vector3.Dot(center - from, segment) / lengthSqr) : 0f;
            return (from + segment * t - center).sqrMagnitude <= radius * radius;
        }

        /// <summary>Yönü, verilen açıya kadar rastgele saptırır.</summary>
        public static Vector3 Spread(Vector3 direction, float maxDegrees)
        {
            if (maxDegrees <= 0f) return direction;
            Vector2 offset = Random.insideUnitCircle * maxDegrees;
            return Quaternion.LookRotation(direction) * Quaternion.Euler(offset.y, offset.x, 0f) * Vector3.forward;
        }
    }
}
