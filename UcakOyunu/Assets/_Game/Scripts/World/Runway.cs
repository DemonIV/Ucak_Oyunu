using UnityEngine;

namespace UcakOyunu.World
{
    /// <summary>
    /// İnilebilir pist. Obje pist yüzeyinin merkezinde durur, ileri yönü pist boyuncadır.
    /// Çarpıştırıcısı yoktur: teması <see cref="LandingSensor"/> yükseklikten anlar.
    /// </summary>
    public sealed class Runway : MonoBehaviour
    {
        /// <summary>Uçağın merkezi pistten bu kadar yüksekteyken tekerlekler değer (m).</summary>
        public const float GearHeight = 2.6f;
        private const float SideTolerance = 4f;

        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private float length = 500f;
        [SerializeField] private float width = 34f;

        public string Id => id;
        public string DisplayName => displayName;
        public Vector3 Center => transform.position;
        /// <summary>Yerdeki uçağın merkez yüksekliği.</summary>
        public float GroundY => transform.position.y + GearHeight;

        public void Configure(RunwaySite site)
        {
            id = site.id;
            displayName = site.displayName;
            length = site.length;
            width = site.width;
            transform.SetPositionAndRotation(site.Center, site.Rotation);
        }

        /// <summary>Nokta pistin üstünde mi; yüzeyden yüksekliğini de verir.</summary>
        public bool IsOver(Vector3 point, out float height)
        {
            Vector3 local = transform.InverseTransformPoint(point);
            height = local.y;
            return Mathf.Abs(local.x) <= width * 0.5f + SideTolerance && Mathf.Abs(local.z) <= length * 0.5f;
        }

        /// <summary>Verilen noktadan gelen uçak için en doğal iniş yönü (pistin iki yönünden biri).</summary>
        public Vector3 LandingDirection(Vector3 from) =>
            Vector3.Dot(transform.forward, transform.position - from) >= 0f ? transform.forward : -transform.forward;

        /// <summary>O yönde inerken pistin başı.</summary>
        public Vector3 Threshold(Vector3 landingDirection) => transform.position - landingDirection * (length * 0.5f);
    }
}
