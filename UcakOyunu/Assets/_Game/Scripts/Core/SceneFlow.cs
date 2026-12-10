using UcakOyunu.Meta;
using UcakOyunu.Modes;
using UnityEngine;

namespace UcakOyunu.Core
{
    /// <summary>Sahne adları ve sahneler arası taşınan oturum bilgisi.</summary>
    public static class SceneFlow
    {
        public const string Boot = "Boot";
        public const string Hangar = "Hangar";
        public const string Arcade = "Arcade";
        public const string Race = "Race";

        /// <summary>Arcade/Race sahnesinin oynatacağı parkur (Hangar seçer).</summary>
        public static string PendingCourseId { get; set; }

        /// <summary>En son oynanan mod (bölüm seçimi o sekmeyle açılır).</summary>
        public static GameModeType LastMode { get; private set; }

        /// <summary>Son koşunun ödülleri (Hangar'a dönünce kutlama için).</summary>
        public static RunRewards LastRewards { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            PendingCourseId = null;
            LastRewards = null;
            LastMode = GameModeType.Arcade;
        }

        public static void GoToHangar()
        {
            GameServices.EnsureInitialized();
            GameServices.Host.LoadScene(Hangar);
        }

        public static void PlayCourse(CourseData course)
        {
            GameServices.EnsureInitialized();
            PendingCourseId = course != null ? course.id : null;
            LastMode = course != null ? course.Mode : GameModeType.Arcade;
            GameServices.Host.LoadScene(LastMode == GameModeType.Race ? Race : Arcade);
        }

        /// <summary>Oynanacak parkuru çözer: seçili → eğitim bitmediyse eğitim → ilk bölüm.</summary>
        public static CourseData ResolveCourse(GameConfig config, ProgressionService progression)
        {
            var course = config.FindCourse(PendingCourseId);
            if (course != null && course.Mode == GameModeType.Arcade) return course;
            if (!progression.Profile.tutorialCompleted && config.tutorialCourse != null) return config.tutorialCourse;
            return config.arcadeCourses.Count > 0 ? config.arcadeCourses[0] : config.tutorialCourse;
        }

        /// <summary>Oynanacak yarışı çözer: seçili → ilk yarış.</summary>
        public static RaceData ResolveRace(GameConfig config) =>
            config.FindCourse(PendingCourseId) as RaceData ??
            (config.raceCourses.Count > 0 ? config.raceCourses[0] : null);
    }
}
