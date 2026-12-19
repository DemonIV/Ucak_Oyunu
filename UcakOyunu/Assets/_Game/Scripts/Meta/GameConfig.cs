using System;
using System.Collections.Generic;
using UcakOyunu.Data;
using UcakOyunu.Modes;
using UnityEngine;

namespace UcakOyunu.Meta
{
    /// <summary>
    /// Oyunun tüm veri asset'lerine tek giriş noktası. Resources/GameConfig.asset olarak durur;
    /// böylece her sahne (Arcade dahil) editörde doğrudan Play ile çalışabilir.
    /// </summary>
    [CreateAssetMenu(fileName = "GameConfig", menuName = "UcakOyunu/Game Config", order = 1)]
    public sealed class GameConfig : ScriptableObject
    {
        public const string ResourcePath = "GameConfig";

        public FlightTuning flightTuning;
        public EconomyConfig economy;
        [Tooltip("Hangar sırasına göre")]
        public List<AircraftData> aircraft = new List<AircraftData>();
        [Tooltip("Model prefabı olmayan uçaklar için")]
        public GameObject placeholderModel;

        [Header("Arcade")]
        public CourseData tutorialCourse;
        [Tooltip("Açılış sırasına göre; her bölüm bir öncekini bitirince açılır")]
        public List<CourseData> arcadeCourses = new List<CourseData>();

        [Header("Hava yarışı")]
        [Tooltip("Açılış sırasına göre; her yarış bir öncekinde ilk 3'e girince açılır")]
        public List<RaceData> raceCourses = new List<RaceData>();

        [Header("Dogfight")]
        [Tooltip("Açılış sırasına göre; her görev bir önceki tamamlanınca açılır")]
        public List<DogfightData> dogfightMissions = new List<DogfightData>();

        [Header("Serbest uçuş")]
        [Tooltip("Açılış sırasına göre; her görev bir önceki tamamlanınca açılır")]
        public List<FreeFlightData> freeFlightMissions = new List<FreeFlightData>();

        /// <summary>Moddaki bölümler, açılış sırasıyla (eğitim hariç).</summary>
        public IReadOnlyList<CourseData> CoursesFor(GameModeType mode) => mode switch
        {
            GameModeType.Arcade => arcadeCourses,
            GameModeType.Race => raceCourses,
            GameModeType.Dogfight => dogfightMissions,
            GameModeType.FreeFlight => freeFlightMissions,
            _ => Array.Empty<CourseData>()
        };

        public AircraftData FindAircraft(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var a in aircraft)
                if (a != null && string.Equals(a.id, id, StringComparison.Ordinal)) return a;
            return null;
        }

        public CourseData FindCourse(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (tutorialCourse != null && tutorialCourse.id == id) return tutorialCourse;
            foreach (var c in arcadeCourses)
                if (c != null && string.Equals(c.id, id, StringComparison.Ordinal)) return c;
            foreach (var r in raceCourses)
                if (r != null && string.Equals(r.id, id, StringComparison.Ordinal)) return r;
            foreach (var d in dogfightMissions)
                if (d != null && string.Equals(d.id, id, StringComparison.Ordinal)) return d;
            foreach (var f in freeFlightMissions)
                if (f != null && string.Equals(f.id, id, StringComparison.Ordinal)) return f;
            return null;
        }

        /// <summary>Bölümün kendi modundaki sırası (yoksa -1).</summary>
        public int CourseIndex(CourseData course)
        {
            if (course == null) return -1;
            var list = CoursesFor(course.Mode);
            for (int i = 0; i < list.Count; i++)
                if (list[i] == course) return i;
            return -1;
        }

        /// <summary>Bölüm listesinde sonraki parkur (yoksa null).</summary>
        public CourseData NextCourse(CourseData course)
        {
            if (course == null) return null;
            if (course.isTutorial) return arcadeCourses.Count > 0 ? arcadeCourses[0] : null;
            var list = CoursesFor(course.Mode);
            int index = CourseIndex(course);
            return index >= 0 && index + 1 < list.Count ? list[index + 1] : null;
        }

        public GameObject ModelFor(AircraftData data) =>
            data != null && data.modelPrefab != null ? data.modelPrefab : placeholderModel;
    }
}
