using UnityEngine;

namespace UcakOyunu.World
{
    /// <summary>Teslimatta uçaktan bırakılan paraşütlü yardım kutusu (yalnızca görsel).</summary>
    public sealed class SupplyCrate : MonoBehaviour
    {
        [SerializeField] private float fallSpeed = 16f;
        [SerializeField] private float lingerTime = 4f;

        private Vector3 _velocity;
        private float _landedTime = -1f;

        /// <summary>Kapalı duran şablondan bir kutu bırakır.</summary>
        public static void Drop(SupplyCrate template, Vector3 position, Vector3 velocity)
        {
            var crate = Instantiate(template, position, Quaternion.identity);
            crate._velocity = velocity;
            crate.gameObject.SetActive(true);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_landedTime >= 0f)
            {
                _landedTime += dt;
                if (_landedTime > lingerTime) Destroy(gameObject);
                return;
            }

            // Paraşüt yatay hızı söndürür, düşüş sabitlenir.
            _velocity = Vector3.Lerp(_velocity, Vector3.down * fallSpeed, 1f - Mathf.Exp(-2.5f * dt));
            Vector3 position = transform.position + _velocity * dt;
            float surface = MapEnvironment.Surface(position.x, position.z) + 1f;
            if (position.y <= surface)
            {
                position.y = surface;
                _landedTime = 0f;
            }
            transform.position = position;
        }
    }
}
