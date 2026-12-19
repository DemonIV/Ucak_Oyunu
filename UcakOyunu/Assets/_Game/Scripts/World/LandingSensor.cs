using System;
using System.Collections.Generic;
using UcakOyunu.Flight;
using UnityEngine;

namespace UcakOyunu.World
{
    /// <summary>Uçağın piste değdiğini anlar ve inişi değerlendirir. Uçak objesine eklenir.</summary>
    public sealed class LandingSensor : MonoBehaviour
    {
        private AircraftController _aircraft;
        private IReadOnlyList<Runway> _runways = Array.Empty<Runway>();

        /// <summary>Piste başarıyla değdi (Soft/Hard). Uçağı yere oturtmak dinleyenin işi.</summary>
        public event Action<Runway, LandingGrade> TouchedDown;
        /// <summary>Piste çok sert ya da yatık vurdu; uçak düşürüldü.</summary>
        public event Action CrashLanded;

        public static LandingSensor Attach(AircraftController aircraft, IReadOnlyList<Runway> runways)
        {
            var sensor = aircraft.gameObject.AddComponent<LandingSensor>();
            sensor._aircraft = aircraft;
            sensor._runways = runways;
            return sensor;
        }

        private void FixedUpdate()
        {
            if (_aircraft == null || _aircraft.IsCrashed || _aircraft.IsGrounded) return;
            float sinkRate = -_aircraft.VerticalSpeed;
            if (sinkRate <= 0f) return; // kalkan ya da düz uçan uçak inmiyor

            foreach (var runway in _runways)
            {
                if (!runway.IsOver(transform.position, out float height) || height > Runway.GearHeight) continue;

                float noseDown = -Mathf.Asin(Mathf.Clamp(transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
                var grade = LandingRules.Evaluate(sinkRate, _aircraft.CurrentBankAngle(), noseDown, _aircraft.Params.maxSpeed);
                if (grade == LandingGrade.Crash)
                {
                    CrashLanded?.Invoke();
                    _aircraft.Crash();
                }
                else
                {
                    TouchedDown?.Invoke(runway, grade);
                }
                return;
            }
        }
    }
}
