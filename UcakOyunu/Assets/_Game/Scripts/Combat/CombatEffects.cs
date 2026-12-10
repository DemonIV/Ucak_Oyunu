using UnityEngine;

namespace UcakOyunu.Combat
{
    /// <summary>
    /// Patlama, kıvılcım ve duman. Her efekt için sahnede tek bir (dünya uzayında çalışan) parçacık sistemi vardır;
    /// istenen yere taşınıp parçacık bırakır → obje oluşturma/silme yok.
    /// </summary>
    public sealed class CombatEffects : MonoBehaviour
    {
        [SerializeField] private ParticleSystem explosion;
        [SerializeField] private ParticleSystem sparks;
        [SerializeField] private ParticleSystem smoke;
        [SerializeField] private int explosionCount = 45;
        [SerializeField] private int sparkCount = 6;

        public void Explosion(Vector3 position)
        {
            Emit(explosion, position, explosionCount);
            Emit(sparks, position, sparkCount * 4);
        }

        public void Sparks(Vector3 position) => Emit(sparks, position, sparkCount);
        public void Smoke(Vector3 position) => Emit(smoke, position, 1);

        private static void Emit(ParticleSystem system, Vector3 position, int count)
        {
            if (system == null) return;
            system.transform.position = position;
            system.Emit(count);
        }
    }
}
