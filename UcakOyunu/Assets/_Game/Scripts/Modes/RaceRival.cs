using UcakOyunu.Data;
using UcakOyunu.Flight;
using UnityEngine;

namespace UcakOyunu.Modes
{
    /// <summary>
    /// Yarış rakibi: rotayı izler, hızını <see cref="RivalMotor"/> belirler. Çarpıştırıcısı yoktur
    /// (rakibe değip düşmek can sıkıcı olurdu); görsel olarak yatar, pervanesi döner, iz bırakır.
    /// </summary>
    public sealed class RaceRival : MonoBehaviour, IAircraftVisualState, IFlightInput
    {
        private const float MaxBank = 62f;
        private const float BankPerTurnRate = 2.2f; // derece yatış / (derece/sn dönüş)
        private const float BankResponse = 3f;
        private const float SideWobble = 4f;
        private const float HeightWobble = 3f;

        private RaceTrackPath _path;
        private RivalMotor _motor;
        private float _lane;
        private float _phase;
        private float _bank;
        private float _steer;

        public string PilotName { get; private set; }
        public Color Color { get; private set; }
        public float Distance => _motor.Distance;
        public float Speed => _motor.Speed;
        public bool IsFinished => FinishTime >= 0f;
        /// <summary>Bitiş çizgisini geçtiği yarış süresi; henüz bitirmediyse -1.</summary>
        public float FinishTime { get; private set; } = -1f;

        public static RaceRival Create(Transform parent, RaceRivalSpec spec, GameObject model, FlightTuning tuning,
            RaceTrackPath path, float startDistance, float lane, Color color)
        {
            var go = new GameObject($"Rival_{spec.pilotName}");
            go.transform.SetParent(parent, false);
            var rival = go.AddComponent<RaceRival>();
            rival.PilotName = spec.pilotName;
            rival.Color = color;
            rival._path = path;
            rival._motor = new RivalMotor(tuning.Evaluate(spec.aircraft.baseStats), tuning, spec.skill, startDistance);
            rival._lane = lane;
            rival._phase = lane * 0.37f;
            if (model != null) AircraftFactory.CreateVisual(model, go.transform);
            rival.Place(0f);
            return rival;
        }

        public void Tick(float dt, float playerDistance)
        {
            _motor.Tick(dt, _path.Curvature(_motor.Distance), playerDistance);
            Place(dt);
        }

        public void MarkFinished(float time)
        {
            if (!IsFinished) FinishTime = time;
        }

        private void Place(float dt)
        {
            float d = _motor.Distance;
            Vector3 forward = _path.Tangent(d);
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

            float side = _lane + Mathf.Sin(d * 0.006f + _phase) * SideWobble;
            float height = Mathf.Sin(d * 0.009f + _phase * 2f) * HeightWobble;

            float turnRate = _path.Curvature(d) * _motor.Speed * Mathf.Rad2Deg; // derece/sn, sağa +
            float targetBank = Mathf.Clamp(turnRate * BankPerTurnRate, -MaxBank, MaxBank);
            float previousBank = _bank;
            _bank = dt > 0f ? Mathf.Lerp(_bank, targetBank, 1f - Mathf.Exp(-BankResponse * dt)) : targetBank;
            _steer = dt > 0f ? Mathf.Clamp((_bank - previousBank) / dt / 60f, -1f, 1f) : 0f;

            transform.SetPositionAndRotation(
                _path.Position(d) + right * side + Vector3.up * height,
                Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(0f, 0f, -_bank));
        }

        // ---------------- Görseller için durum ----------------

        IFlightInput IAircraftVisualState.Input => this;
        bool IAircraftVisualState.IsCrashed => false;
        bool IAircraftVisualState.IsBoosting => _motor.Boosting;
        float IAircraftVisualState.Speed01 => _motor.Speed01;

        Vector2 IFlightInput.Steer => new Vector2(_steer, 0f);
        float IFlightInput.Yaw => 0f;
        float IFlightInput.Throttle => 1f;
        bool IFlightInput.Boost => _motor.Boosting;
        bool IFlightInput.Fire => false;
    }
}
