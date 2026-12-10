using UcakOyunu.Flight;
using UnityEngine;

namespace UcakOyunu.Combat
{
    /// <summary>Yapay zekâ pilotu: istenen yöne dönmek için joystick girdisi üretir (yat → çek).</summary>
    public static class PilotSteering
    {
        private const float MaxElevation = 45f;
        private const float FineHeading = 15f;
        private const float FineMaxBank = 60f;
        private const float MinTurnBank = 35f;
        private const float MaxTurnBank = 120f; // 90'ın üstü: dönerken burun alçalır

        public static Vector2 Toward(AircraftController aircraft, Vector3 desired) =>
            Compute(aircraft.transform.forward, -aircraft.CurrentBankAngle(), desired);

        /// <param name="bankRight">Yatış açısı (derece), sağa +.</param>
        /// <returns>x: yatış (sağ +), y: burun (yukarı +).</returns>
        public static Vector2 Compute(Vector3 forward, float bankRight, Vector3 desired)
        {
            desired.Normalize();
            var flatForward = new Vector3(forward.x, 0f, forward.z);
            var flatDesired = new Vector3(desired.x, 0f, desired.z);
            float heading = flatForward.sqrMagnitude > 1e-4f && flatDesired.sqrMagnitude > 1e-4f
                ? Vector3.SignedAngle(flatForward, flatDesired, Vector3.up)
                : 0f;

            float climb = Mathf.Clamp(Elevation(desired), -MaxElevation, MaxElevation) - Elevation(forward);
            float turn = Mathf.Abs(heading);

            float bankWanted, pitch;
            if (turn < FineHeading)
            {
                // Hedef önümüzde: hafif yat, burnu yukarı/aşağı ayarla.
                bankWanted = Mathf.Clamp(heading * 3f, -FineMaxBank, FineMaxBank);
                pitch = climb / 12f * Mathf.Cos(bankRight * Mathf.Deg2Rad);
            }
            else
            {
                // Keskin dönüş: burnun gitmesi gereken yöne doğru yat ve çek. Tırmanma/alçalma farkı yatışı belirler;
                // yoksa her dönüşte irtifa kazanılır.
                bankWanted = Mathf.Sign(heading) * Mathf.Clamp(Mathf.Atan2(turn, climb * 2f) * Mathf.Rad2Deg, MinTurnBank, MaxTurnBank);
                bool banked = Mathf.Abs(Mathf.DeltaAngle(bankRight, bankWanted)) < 45f;
                pitch = banked ? Mathf.Sqrt(turn * turn + climb * climb) / 30f : 0f;
            }

            float roll = Mathf.Clamp(Mathf.DeltaAngle(bankRight, bankWanted) / 30f, -1f, 1f);
            return new Vector2(roll, Mathf.Clamp(pitch, -1f, 1f));
        }

        private static float Elevation(Vector3 direction) => Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg;
    }
}
