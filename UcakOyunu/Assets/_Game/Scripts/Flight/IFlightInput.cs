using UnityEngine;

namespace UcakOyunu.Flight
{
    /// <summary>
    /// Uçağı süren her şeyin (oyuncu joystick/tilt, yapay zeka, tekrar oynatma) ortak arayüzü.
    /// </summary>
    public interface IFlightInput
    {
        /// <summary>x: yatış (sağ +), y: burun (yukarı +). -1..1</summary>
        Vector2 Steer { get; }

        /// <summary>Dümen (sağ +). -1..1</summary>
        float Yaw { get; }

        /// <summary>Gaz 0..1 (1 = seyir, 0 = fren).</summary>
        float Throttle { get; }

        bool Boost { get; }

        bool Fire { get; }
    }

    /// <summary>Akrobasi düğmesi olan girdi (oyuncu). Basış bir kez tüketilir: FixedUpdate kaçırmasın.</summary>
    public interface IManeuverInput
    {
        bool ConsumeManeuver();
    }

    /// <summary>Girdi yokken kullanılan nötr kaynak.</summary>
    public sealed class NullFlightInput : IFlightInput
    {
        public static readonly NullFlightInput Instance = new NullFlightInput();
        public Vector2 Steer => Vector2.zero;
        public float Yaw => 0f;
        public float Throttle => 1f;
        public bool Boost => false;
        public bool Fire => false;
    }
}
