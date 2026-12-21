using UnityEngine;

namespace UcakOyunu.Flight
{
    /// <summary>
    /// Motorun dışarıya yansıyan halleri:
    /// - Pervaneli: egzoz borularından ince gri duman, boost'ta (tam güç) koyulaşır.
    /// - Jet: afterburner tutuşunda lülede parlama ve alev topu.
    /// - Hasar (Dogfight): önce bir motordan gri duman, sonra kara duman, en sonda alev.
    /// - Kaza: uçak yanarak düşer; yere çarpınca ateş topu, sonra enkazdan yükselen duman sütunu.
    /// Parçacık sistemleri uçuş başlayınca uçaktan ayrılır: uçak silinse de duman izi doğal ömrünü tamamlar.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EngineEffects : MonoBehaviour
    {
        [Tooltip("Egzoz çıkışları: jette lüle ağzı, pervanelide egzoz boruları")]
        [SerializeField] private Transform[] exhausts = System.Array.Empty<Transform>();
        [SerializeField] private bool jet;
        [Tooltip("Duman (örten): egzoz, hasar, enkaz")]
        [SerializeField] private ParticleSystem smoke;
        [Tooltip("Ateş: yangın, tutuşma, çarpma ateş topu")]
        [SerializeField] private ParticleSystem fire;
        [Tooltip("Parlama (ışık ekler): tutuşma ve çarpma anı")]
        [SerializeField] private ParticleSystem glow;
        [Tooltip("Kanat uçları: yoğuşma buharı kökten uca bu çizgide oluşur")]
        [SerializeField] private Transform[] wingtips = System.Array.Empty<Transform>();
        [Tooltip("Sert çekişte kanat üstü yoğuşma buharı")]
        [SerializeField] private ParticleSystem vapor;

        private const float WreckSeconds = 14f;
        private const float TeleportDistance = 150f;
        // Buhar: hız (m/s) x dönüş hızı (rad/s) bu aralıkta belirir ve tam yoğunluğa ulaşır.
        private const float VaporStart = 70f;
        private const float VaporFull = 165f;
        private const float VaporRate = 600f;
        private const float VaporSample = 0.05f; // dönüş hızı bu pencerede ölçülür (kare başı açı çok küçük, hassasiyet kaybolur)

        private IAircraftVisualState _state;
        private Rigidbody _body;
        private Vector3[] _last;
        private float[] _smokeCarry;
        private float[] _fireCarry;
        private bool _started;
        private bool _wasBoosting;
        private bool _wasCrashed;
        private float _crashTime;
        private bool _landed;
        private float _wreckUntil;
        private float _wreckTimer;
        private Vector3 _sampleForward;
        private Vector3 _samplePosition;
        private float _sampleTime;
        private float _vaporTarget;
        private float _vaporCarry;

        /// <summary>0 sağlam … 1 yok olmak üzere (Dogfight canından).</summary>
        public float Damage { get; private set; }
        /// <summary>Kazada patlamayı başka sistem gösteriyorsa (Dogfight) çarpma anındaki ateş topu atlanır.</summary>
        public bool SuppressCrashBurst { get; set; }
        public bool IsJet => jet;
        public Transform[] Exhausts => exhausts;
        public ParticleSystem Smoke => smoke;
        public ParticleSystem Fire => fire;
        public ParticleSystem Glow => glow;
        public ParticleSystem Vapor => vapor;
        public Transform[] Wingtips => wingtips;
        /// <summary>0..1 kanat buharı yoğunluğu (yükten).</summary>
        public float VaporLevel { get; private set; }

        public void SetDamage(float damage01) => Damage = Mathf.Clamp01(damage01);

        private void Start()
        {
            _state = GetComponentInParent<IAircraftVisualState>();
            if (_state == null) return; // Hangar: model sergileniyor, motor çalışmıyor
            _body = GetComponentInParent<Rigidbody>();
            _last = new Vector3[exhausts.Length];
            _smokeCarry = new float[exhausts.Length];
            _fireCarry = new float[exhausts.Length];
            for (int i = 0; i < exhausts.Length; i++) _last[i] = exhausts[i] != null ? exhausts[i].position : transform.position;
            Detach(smoke);
            Detach(fire);
            Detach(glow);
            Detach(vapor);
            _sampleForward = transform.forward;
            _samplePosition = transform.position;
            _started = true;
        }

        private static void Detach(ParticleSystem system)
        {
            if (system == null) return;
            system.transform.SetParent(null, false);
            system.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        }

        private void OnDestroy()
        {
            if (!_started) return;
            Release(smoke, 8f);
            Release(fire, 2f);
            Release(glow, 1f);
            Release(vapor, 1f);
        }

        /// <summary>Uçak gitti: ayrılmış sistem son parçacıkları sönünce silinir.</summary>
        private static void Release(ParticleSystem system, float seconds)
        {
            if (system != null) Destroy(system.gameObject, seconds);
        }

        private void LateUpdate()
        {
            if (!_started) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            bool crashed = _state.IsCrashed;
            bool boosting = !crashed && _state.IsBoosting;
            float throttle = _state.Input != null ? Mathf.Clamp01(_state.Input.Throttle) : 1f;

            if (crashed && !_wasCrashed) OnCrash();
            if (!crashed && _wasCrashed) _landed = false; // reklamla devam
            _wasCrashed = crashed;

            if (jet && boosting && !_wasBoosting) Ignite();
            _wasBoosting = boosting;

            if (crashed && !_landed && Time.time - _crashTime > 0.4f && _body != null && _body.linearVelocity.sqrMagnitude < 36f)
                OnLanded();

            for (int i = 0; i < exhausts.Length; i++)
            {
                var t = exhausts[i];
                if (t == null) continue;
                Vector3 now = t.position;
                Vector3 from = (now - _last[i]).sqrMagnitude > TeleportDistance * TeleportDistance ? now : _last[i];
                Vector3 velocity = (now - from) / dt;
                Trail(i, from, now, velocity, crashed, boosting, throttle);
                _last[i] = now;
            }

            if (_landed && Time.time < _wreckUntil) Wreck(dt);
            UpdateVapor(dt, crashed);
        }

        /// <summary>
        /// Yoğuşma buharı: sert dönüşte kanadın üstünde beyaz bulut. Yük = hız x dönüş hızı (oyuncu, yapay zekâ ve
        /// akrobasi aynı kuralla). Parçacıklar uçakla gider, birkaç metre geride söner.
        /// </summary>
        private void UpdateVapor(float dt, bool crashed)
        {
            Vector3 forward = transform.forward, position = transform.position;
            _sampleTime += dt;
            if (_sampleTime >= VaporSample)
            {
                Vector3 moved = position - _samplePosition;
                float turn = Vector3.Angle(_sampleForward, forward) * Mathf.Deg2Rad / _sampleTime;
                bool teleported = moved.sqrMagnitude > TeleportDistance * TeleportDistance;
                _vaporTarget = crashed || teleported ? 0f : Mathf.InverseLerp(VaporStart, VaporFull, moved.magnitude / _sampleTime * turn);
                _sampleForward = forward;
                _samplePosition = position;
                _sampleTime = 0f;
            }
            VaporLevel = Mathf.MoveTowards(VaporLevel, crashed ? 0f : _vaporTarget, dt * 6f);
            Vector3 velocity = _body != null ? _body.linearVelocity : Vector3.zero;
            if (VaporLevel <= 0.01f || vapor == null || wingtips.Length < 2 || wingtips[0] == null || wingtips[1] == null) return;

            _vaporCarry += VaporLevel * VaporRate * dt;
            int count = Mathf.Min(24, (int)_vaporCarry);
            _vaporCarry -= count;
            Vector3 up = transform.up;
            float span = Vector3.Distance(wingtips[0].position, wingtips[1].position);
            for (int n = 0; n < count; n++)
            {
                Vector3 tip = wingtips[n % 2].position;
                Vector3 offset = tip - position;
                Vector3 root = position + forward * Vector3.Dot(offset, forward) + up * Vector3.Dot(offset, up);
                // Kanadın üstüne yapışık ince sis: hız neredeyse uçağınki, ömür kısa (kopup baloncuk dizisi olmasın).
                Vector3 p = Vector3.Lerp(root, tip, Random.Range(0.18f, 0.95f)) + up * (span * 0.025f) + forward * Random.Range(-0.07f, 0.05f) * span;
                VfxEmit.Burst(vapor, p, 1, velocity * 0.985f, 0.3f, span * Random.Range(0.12f, 0.18f) * Mathf.Lerp(0.8f, 1.15f, VaporLevel),
                    Random.Range(0.1f, 0.16f), new Color(1f, 1f, 1f, Mathf.Lerp(0.35f, 0.85f, VaporLevel)));
            }
        }

        private void Trail(int i, Vector3 from, Vector3 to, Vector3 velocity, bool crashed, bool boosting, float throttle)
        {
            bool burning = crashed && !_landed;
            float damage = crashed ? 1f : Damage;
            bool primary = i == 0;

            // Hasar ve yangın dumanı: önce tek motordan, ağır hasarda hepsinden.
            if (damage > 0.3f && (primary || damage > 0.7f))
            {
                float k = Mathf.InverseLerp(0.3f, 0.9f, damage);
                float shade = Mathf.Lerp(0.55f, 0.08f, k);
                var color = new Color(shade, shade * 0.98f, shade * 0.96f, Mathf.Lerp(0.35f, 0.8f, k));
                VfxEmit.Along(smoke, from, to, Mathf.Lerp(2.2f, 0.9f, k), ref _smokeCarry[i], Vector3.up * 1.2f, 0.8f,
                    Mathf.Lerp(1.7f, 2.9f, k), Mathf.Lerp(2f, 3.2f, k), color);
            }
            else if (!jet && !crashed && boosting)
            {
                // Tam güç: egzoz borularından sarı-turuncu alev dilleri (uçakla gider, kısa) ve çok hafif açık duman.
                // Egzoz borusundan yana-aşağı fışkırıp geriye akan ince alev dili (iki yana açılır, burunda top olmaz).
                Vector3 side = transform.right * (Vector3.Dot(to - transform.position, transform.right) >= 0f ? 1f : -1f);
                var flame = new Color(1f, Random.Range(0.62f, 0.85f), 0.32f, 0.9f);
                VfxEmit.Along(fire, from, to, 0.2f, ref _fireCarry[i], velocity * 0.8f + side * 2.5f - transform.up * 0.8f, 0.4f, 0.75f,
                    Random.Range(0.1f, 0.17f), flame);
                VfxEmit.Along(smoke, from, to, 2.4f, ref _smokeCarry[i], Vector3.up * 0.4f, 0.4f, 0.8f, 0.9f, new Color(0.78f, 0.78f, 0.78f, 0.14f));
            }
            else if (!jet && !crashed)
            {
                // Pervaneli egzoz: zor seçilen ince açık duman.
                float power = Mathf.Lerp(0.2f, 0.5f, throttle);
                float shade = Mathf.Lerp(0.85f, 0.7f, power);
                var color = new Color(shade, shade, shade, Mathf.Lerp(0.1f, 0.2f, power));
                VfxEmit.Along(smoke, from, to, 2.8f, ref _smokeCarry[i], Vector3.up * 0.4f, 0.4f, 0.75f, 0.8f, color);
            }

            if (burning || damage > 0.82f)
            {
                // Alev uçakla birlikte gider, yavaşça geride kalır: motorun arkasında kısa, dolgun bir alev dili.
                var flame = new Color(1f, Random.Range(0.55f, 0.8f), 0.3f, 0.95f);
                VfxEmit.Along(fire, from, to, 0.8f, ref _fireCarry[i], velocity * 0.92f, 1.2f, burning ? 2.2f : 1.5f,
                    Random.Range(0.2f, 0.3f), flame);
            }
        }

        /// <summary>Afterburner tutuştu: lülede parlama + arkada kalan küçük alev topu.</summary>
        private void Ignite()
        {
            foreach (var t in exhausts)
            {
                if (t == null) continue;
                float radius = Mathf.Max(0.3f, t.lossyScale.x);
                VfxEmit.Burst(glow, t.position, 1, Vector3.zero, 0f, radius * 9f, 0.16f, new Color(1f, 0.75f, 0.45f, 1f));
                VfxEmit.Burst(fire, t.position - t.forward * radius, 5, Vector3.zero, 3f, radius * 2.6f, 0.3f,
                    new Color(1f, 0.6f, 0.3f, 0.9f), radius);
            }
        }

        private void OnCrash()
        {
            _crashTime = Time.time;
            _landed = false;
            if (SuppressCrashBurst || exhausts.Length == 0) return;
            Vector3 center = transform.position;
            VfxEmit.Burst(glow, center, 1, Vector3.zero, 0f, 26f, 0.22f, new Color(1f, 0.8f, 0.5f, 1f));
            VfxEmit.Burst(fire, center, 12, Vector3.zero, 9f, 4.5f, 0.9f, new Color(1f, 0.65f, 0.3f, 1f), 2f);
            VfxEmit.Burst(smoke, center, 8, Vector3.up * 3f, 5f, 5f, 3.5f, new Color(0.14f, 0.13f, 0.12f, 0.75f), 2f);
        }

        /// <summary>Düşen uçak durdu (yere oturdu): ateş topu, sonra enkaz dumanı.</summary>
        private void OnLanded()
        {
            _landed = true;
            _wreckUntil = Time.time + WreckSeconds;
            Vector3 center = transform.position;
            VfxEmit.Burst(glow, center, 1, Vector3.zero, 0f, 22f, 0.2f, new Color(1f, 0.8f, 0.5f, 1f));
            VfxEmit.Burst(fire, center + Vector3.up, 14, Vector3.up * 4f, 8f, 5f, 1f, new Color(1f, 0.65f, 0.3f, 1f), 2.5f);
            VfxEmit.Burst(smoke, center + Vector3.up * 2f, 10, Vector3.up * 5f, 4f, 6f, 4.5f, new Color(0.12f, 0.11f, 0.1f, 0.8f), 3f);
        }

        /// <summary>Enkazdan yükselen, rüzgârla hafif sürüklenen kara duman sütunu; ilk saniyelerde alev de var.</summary>
        private void Wreck(float dt)
        {
            _wreckTimer -= dt;
            if (_wreckTimer > 0f) return;
            _wreckTimer = 0.14f;
            float left = (_wreckUntil - Time.time) / WreckSeconds;
            Vector3 c = transform.position + Vector3.up * 1.5f;
            VfxEmit.Burst(smoke, c, 1, new Vector3(1.5f, Random.Range(5f, 8f), 0.8f), 1.2f, Mathf.Lerp(2.5f, 4.5f, left), 6f,
                new Color(0.1f, 0.1f, 0.1f, Mathf.Lerp(0.25f, 0.65f, left)), 1.5f);
            if (left > 0.65f)
                VfxEmit.Burst(fire, c, 1, Vector3.up * 2.5f, 1f, 2.2f, 0.5f, new Color(1f, 0.6f, 0.3f, 0.9f), 1.5f);
        }
    }
}
