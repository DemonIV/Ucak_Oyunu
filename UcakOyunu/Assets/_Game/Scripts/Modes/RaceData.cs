using System;
using System.Collections.Generic;
using UcakOyunu.Data;
using UcakOyunu.Meta;
using UnityEngine;

namespace UcakOyunu.Modes
{
    [Serializable]
    public struct RaceRivalSpec
    {
        public string pilotName;
        public AircraftData aircraft;
        [Tooltip("Uçağın azami hızını ne kadar kullanabildiği (1 = tamamı)")]
        [Range(0.5f, 1.2f)] public float skill;
    }

    /// <summary>
    /// Hava yarışı: kapalı bir tur (halkalar = kontrol noktaları, ilk halka başlangıç/bitiş çizgisi) + tur sayısı + rakipler.
    /// </summary>
    [CreateAssetMenu(fileName = "Race_", menuName = "UcakOyunu/Race Data", order = 4)]
    public sealed class RaceData : CourseData
    {
        [Header("Yarış")]
        [Min(1)] public int laps = 2;
        [Tooltip("Uçaklar başlangıç çizgisinin bu kadar gerisinde (m) başlar")]
        [Min(20f)] public float startDistance = 160f;
        public List<RaceRivalSpec> rivals = new List<RaceRivalSpec>();

        public override GameModeType Mode => GameModeType.Race;

        public int RacerCount => (rivals?.Count ?? 0) + 1;

        /// <summary>Başlangıç çizgisi + her turdaki tüm halkalar (son geçiş = bitiş çizgisi).</summary>
        public int CheckpointCount => GateCount > 0 ? GateCount * laps + 1 : 0;

        public RaceTrackPath BuildPath()
        {
            var points = new List<Vector3>(gates.Count);
            foreach (var gate in gates) points.Add(gate.position);
            return new RaceTrackPath(points);
        }
    }
}
