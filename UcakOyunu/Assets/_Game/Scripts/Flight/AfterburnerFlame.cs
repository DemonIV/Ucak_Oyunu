using UnityEngine;

namespace UcakOyunu.Flight
{
    /// <summary>
    /// Jet lülesindeki alev: gaza göre hafif mavi-turuncu egzoz parıltısı, boost'ta uzun afterburner alevi.
    /// Mesh birim yarıçaplı, lüle çıkışından -Z'ye birim boyda uzanır; X/Y ölçeği lüle yarıçapıdır, Z ölçeğini bu bileşen sürer.
    /// Renk ve parlaklık shader'da (UcakOyunu/AfterburnerFlame); yoğunluk MaterialPropertyBlock ile verilir.
    /// </summary>
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class AfterburnerFlame : MonoBehaviour
    {
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private static readonly int DiamondsId = Shader.PropertyToID("_Diamonds");

        [Tooltip("Alev boyu, lüle yarıçapının katı: rölanti / tam gaz / boost")]
        [SerializeField] private float idleLength = 1.2f;
        [SerializeField] private float fullThrottleLength = 3f;
        [SerializeField] private float boostLength = 9f;
        [SerializeField] private float idleIntensity = 0.35f;
        [SerializeField] private float fullThrottleIntensity = 0.6f;
        [SerializeField] private float boostIntensity = 1.6f;
        [Tooltip("Alevin hedefe yaklaşma hızı (1/sn)")]
        [SerializeField] private float response = 7f;
        [Tooltip("Boost'ta alev boyundaki titreşim payı")]
        [Range(0f, 0.3f)] [SerializeField] private float flicker = 0.08f;

        private MeshRenderer _renderer;
        private MaterialPropertyBlock _block;
        private float _radius = -1f;
        private float _length;
        private float _intensity;
        private float _boost;
        private float _kick;
        private bool _wasBoosting;

        /// <summary>0: sönük, 1: tam afterburner. Test ve ses için.</summary>
        public float BoostLevel => _boost;
        public float Intensity => _intensity;

        private void Awake() => Init();

        private void Init()
        {
            if (_radius > 0f) return;
            _renderer = GetComponent<MeshRenderer>();
            _block = new MaterialPropertyBlock();
            _radius = Mathf.Max(0.01f, transform.localScale.x);
            _renderer.enabled = false;
        }

        /// <param name="throttle">0..1 gaz</param>
        /// <param name="boosting">Boost (afterburner) açık mı</param>
        /// <param name="alive">Düşmüş/hangar uçağında alev söner</param>
        public void Tick(float dt, float throttle, bool boosting, bool alive)
        {
            Init();
            throttle = Mathf.Clamp01(throttle);
            float targetBoost = alive && boosting ? 1f : 0f;
            float targetLength = alive ? Mathf.Lerp(idleLength, fullThrottleLength, throttle) : 0f;
            float targetIntensity = alive ? Mathf.Lerp(idleIntensity, fullThrottleIntensity, throttle) : 0f;

            // Tutuşma: afterburner yandığı an alev kısa bir süre parlayıp uzar, sonra oturur.
            bool boostingNow = targetBoost > 0.5f;
            if (boostingNow && !_wasBoosting) _kick = 1f;
            _wasBoosting = boostingNow;
            _kick *= Mathf.Exp(-7f * Mathf.Max(0f, dt));

            float k = 1f - Mathf.Exp(-response * Mathf.Max(0f, dt));
            _boost = Mathf.Lerp(_boost, targetBoost, k);
            _length = Mathf.Lerp(_length, Mathf.Lerp(targetLength, boostLength, _boost), k);
            _intensity = Mathf.Lerp(_intensity, Mathf.Lerp(targetIntensity, boostIntensity, _boost), k);
            float kick = 1f + _kick;

            bool visible = _intensity > 0.02f && _length > 0.05f;
            if (_renderer.enabled != visible) _renderer.enabled = visible;
            if (!visible) return;

            float jitter = 1f + flicker * _boost * (Mathf.PerlinNoise(Time.time * 18f, _radius * 7f) - 0.5f) * 2f;
            transform.localScale = new Vector3(_radius * (1f + 0.15f * _kick), _radius * (1f + 0.15f * _kick), _radius * _length * jitter * (1f + 0.35f * _kick));
            _block.SetFloat(IntensityId, _intensity * kick);
            _block.SetFloat(DiamondsId, _boost);
            _renderer.SetPropertyBlock(_block);
        }
    }
}
