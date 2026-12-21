using System.Linq;
using NUnit.Framework;
using UcakOyunu.Flight;
using UcakOyunu.Meta;
using UnityEngine;

namespace UcakOyunu.Tests
{
    /// <summary>Akrobasi seçimi ve yörüngesi, dönüşte enerji kaybı, tutunma kaybı eşikleri.</summary>
    public sealed class ManeuverTests
    {
        private static GameConfig Config => Resources.Load<GameConfig>(GameConfig.ResourcePath);

        [Test]
        public void Choose_ReadsTheStickDirection()
        {
            Assert.AreEqual(Aerobatic.Roll, FlightManeuvers.Choose(new Vector2(1f, 0f), out int side));
            Assert.AreEqual(1, side);
            Assert.AreEqual(Aerobatic.Roll, FlightManeuvers.Choose(new Vector2(-0.8f, 0.3f), out side));
            Assert.AreEqual(-1, side);
            Assert.AreEqual(Aerobatic.Loop, FlightManeuvers.Choose(new Vector2(0.1f, 1f), out _));
            Assert.AreEqual(Aerobatic.SplitS, FlightManeuvers.Choose(new Vector2(0f, -0.9f), out _));
            Assert.AreEqual(Aerobatic.Immelmann, FlightManeuvers.Choose(Vector2.zero, out _));
            Assert.AreEqual(Aerobatic.Immelmann, FlightManeuvers.Choose(new Vector2(0.3f, 0.3f), out _), "küçük itiş: ortada sayılır");
        }

        [Test]
        public void Aerobatics_EndFacingTheRightWay_Upright()
        {
            var tuning = Config.flightTuning;
            void Check(Aerobatic kind, Vector3 forward)
            {
                var end = FlightManeuvers.Apply(Quaternion.identity, FlightManeuvers.Phases(kind, 1, 90f, 180f, tuning));
                Assert.Greater(Vector3.Dot(end * Vector3.forward, forward), 0.999f, $"{kind}: bitiş yönü");
                Assert.Greater(Vector3.Dot(end * Vector3.up, Vector3.up), 0.999f, $"{kind}: dik bitmeli");
            }
            Check(Aerobatic.Roll, Vector3.forward);
            Check(Aerobatic.Loop, Vector3.forward);
            Check(Aerobatic.Immelmann, Vector3.back);
            Check(Aerobatic.SplitS, Vector3.back);
        }

        [Test]
        public void Immelmann_Climbs_SplitS_Dives()
        {
            var tuning = Config.flightTuning;
            var immelmann = FlightManeuvers.Phases(Aerobatic.Immelmann, 1, 90f, 180f, tuning);
            var halfway = Quaternion.AngleAxis(90f, immelmann[0].axis);
            Assert.Greater((halfway * Vector3.forward).y, 0.99f, "Immelmann önce burnu yukarı kaldırır");

            var split = FlightManeuvers.Phases(Aerobatic.SplitS, 1, 90f, 180f, tuning);
            var inverted = Quaternion.AngleAxis(split[0].angle, split[0].axis);
            var diving = inverted * Quaternion.AngleAxis(90f, split[1].axis);
            Assert.Less((diving * Vector3.forward).y, -0.99f, "Split-S ters dönüp dalar");
        }

        [Test]
        public void Aerobatics_AreQuickerForAgileAircraft_ButHeavyOnesStillFinish()
        {
            var tuning = Config.flightTuning;
            float Duration(float pitch, float roll) =>
                FlightManeuvers.Phases(Aerobatic.Immelmann, 1, pitch, roll, tuning).Sum(p => p.angle / p.rate);
            var slow = tuning.Evaluate(Config.aircraft.OrderBy(a => a.baseStats.maneuver).First().baseStats);
            var fast = tuning.Evaluate(Config.aircraft.OrderBy(a => a.baseStats.maneuver).Last().baseStats);
            float slowTime = Duration(slow.pitchRate, slow.rollRate), fastTime = Duration(fast.pitchRate, fast.rollRate);
            Assert.Less(fastTime, slowTime, "çevik uçak daha çabuk");
            Assert.Less(slowTime, 4.5f, "ağır uçak da hareketi makul sürede bitirmeli");
            Assert.Less(360f / FlightManeuvers.Phases(Aerobatic.Loop, 1, slow.pitchRate, slow.rollRate, tuning)[0].rate, 5f);
        }

        [Test]
        public void HardTurns_CostSpeed_AndStallNeedsMoreThanBraking()
        {
            var tuning = Config.flightTuning;
            Assert.AreEqual(1f, FlightManeuvers.TurnSpeedFactor(0f, tuning.turnSpeedLoss), 1e-5f);
            Assert.Less(FlightManeuvers.TurnSpeedFactor(1f, tuning.turnSpeedLoss), 0.95f, "sert dönüş hız yemeli");
            Assert.AreEqual(FlightManeuvers.TurnSpeedFactor(1f, 0.2f), FlightManeuvers.TurnSpeedFactor(3f, 0.2f), 1e-5f, "yük sınırlı");

            // Fren + sert dönüş tek başına tutunma kaybına sokmamalı (parkurda dar dönüş cezalandırılmasın).
            float brakedHardTurn = tuning.minThrottleSpeedFraction * FlightManeuvers.TurnSpeedFactor(1f, tuning.turnSpeedLoss);
            Assert.Greater(brakedHardTurn, tuning.stallSpeedFraction);
            Assert.Less(tuning.minFlightSpeedFraction, tuning.stallSpeedFraction, "tutunma kaybına girilebilmeli (dik tırmanış)");
        }

        [Test]
        public void SteepClimb_BleedsSpeed_IdleClimbStalls_FullPowerDoesNot()
        {
            var tuning = Config.flightTuning;
            foreach (var data in Config.aircraft)
            {
                var p = tuning.Evaluate(data.baseStats);
                float stall = p.maxSpeed * tuning.stallSpeedFraction;
                float vertical = tuning.ClimbSpeedDeficit(p.maxSpeed, p.acceleration, 1f);
                Assert.Less(p.maxSpeed * tuning.minThrottleSpeedFraction - vertical, stall, $"{data.id}: fren + dik tırmanış tutunma kaybettirmeli");
                Assert.Greater(p.maxSpeed - vertical, stall * 1.25f, $"{data.id}: tam güçte dik tırmanış düşürmemeli");
                Assert.Greater(vertical, p.maxSpeed * 0.1f, $"{data.id}: dik tırmanış hız yemeli");
                Assert.Less(tuning.ClimbSpeedDeficit(p.maxSpeed, p.acceleration, 0f), 1e-3f, $"{data.id}: düz uçuşta kayıp yok");
            }
        }
    }
}
