using UcakOyunu.Flight;
using UnityEngine;

namespace UcakOyunu.Combat
{
    /// <summary>
    /// Savaş efektleri. Her tür için sahnede tek bir (dünya uzayında çalışan) parçacık sistemi vardır; istenen yere
    /// parçacık bırakılır → obje oluşturma/silme yok, füze patlasa da dumanı havada kalır.
    /// Patlama: ışık çakması, ateş topu, kara duman, dumanlı enkaz parçaları, şok halkası ve kısa bir nokta ışığı.
    /// </summary>
    public sealed class CombatEffects : MonoBehaviour
    {
        [SerializeField] private ParticleSystem flash;
        [SerializeField] private ParticleSystem fireball;
        [SerializeField] private ParticleSystem blastSmoke;
        [SerializeField] private ParticleSystem debris;
        [SerializeField] private ParticleSystem shockwave;
        [SerializeField] private ParticleSystem sparks;
        [Tooltip("Füze duman izi: beyaz, genişleyerek dağılır")]
        [SerializeField] private ParticleSystem missileSmoke;
        [SerializeField] private Light blastLight;
        [SerializeField] private float blastLightIntensity = 9f;
        [SerializeField] private int sparkCount = 6;

        private float _lightAge = 1f;
        private const float LightTime = 0.35f;

        public ParticleSystem MissileSmoke => missileSmoke;
        public ParticleSystem Flash => flash;
        public ParticleSystem Fireball => fireball;

        private void Awake()
        {
            if (blastLight != null) blastLight.enabled = false;
        }

        /// <summary>Füze ya da uçak patlaması.</summary>
        public void Explosion(Vector3 position)
        {
            VfxEmit.Burst(flash, position, 1, Vector3.zero, 0f, 32f, 0.18f, new Color(1f, 0.85f, 0.6f, 1f));
            VfxEmit.Burst(fireball, position, 16, Vector3.zero, 11f, 5.5f, 1.15f, new Color(1f, 0.7f, 0.35f, 1f), 1.5f);
            VfxEmit.Burst(blastSmoke, position, 12, Vector3.up * 2.5f, 6f, 6.5f, 3.6f, new Color(0.13f, 0.12f, 0.11f, 0.8f), 2f);
            VfxEmit.Burst(debris, position, 16, Vector3.up * 6f, 38f, 0.55f, 1.2f, new Color(1f, 0.6f, 0.25f, 1f));
            VfxEmit.Burst(shockwave, position, 1, Vector3.zero, 0f, 1f, 0.4f, new Color(1f, 0.95f, 0.85f, 0.55f));
            VfxEmit.Burst(sparks, position, sparkCount * 4, Vector3.zero, 30f, 0.4f, 0.45f, Color.white);
            if (blastLight == null) return;
            blastLight.transform.position = position;
            blastLight.enabled = true;
            _lightAge = 0f;
        }

        /// <summary>Mermi isabeti.</summary>
        public void Sparks(Vector3 position) =>
            VfxEmit.Burst(sparks, position, sparkCount, Vector3.zero, 22f, 0.35f, 0.3f, Color.white, 0.3f);

        /// <summary>Füze atıldı: rampadan kopan beyaz duman bulutu ve motor parlaması.</summary>
        public void Launch(Vector3 position, Vector3 velocity)
        {
            VfxEmit.Burst(missileSmoke, position, 10, velocity * 0.15f, 5f, 2.2f, 2.2f, new Color(0.92f, 0.92f, 0.9f, 0.55f), 1.2f);
            VfxEmit.Burst(flash, position, 1, Vector3.zero, 0f, 7f, 0.12f, new Color(1f, 0.8f, 0.55f, 1f));
        }

        private void Update()
        {
            if (blastLight == null || !blastLight.enabled) return;
            _lightAge += Time.deltaTime;
            float k = _lightAge / LightTime;
            if (k >= 1f)
            {
                blastLight.enabled = false;
                return;
            }
            blastLight.intensity = blastLightIntensity * (1f - k) * (1f - k);
        }
    }
}
