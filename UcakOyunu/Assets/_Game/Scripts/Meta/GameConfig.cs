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
            return null;
        }

        /// <summary>Bölüm listesinde sonraki parkur (yoksa null).</summary>
        public CourseData NextCourse(CourseData course)
        {
            if (course == null) return null;
            if (course.isTutorial) return arcadeCourses.Count > 0 ? arcadeCourses[0] : null;
            int index = arcadeCourses.IndexOf(course);
            return index >= 0 && index + 1 < arcadeCourses.Count ? arcadeCourses[index + 1] : null;
        }

        public GameObject ModelFor(AircraftData data) =>
            data != null && data.modelPrefab != null ? data.modelPrefab : placeholderModel;
    }
}
