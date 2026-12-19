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
        public const string Dogfight = "Dogfight";
        public const string FreeFlight = "FreeFlight";

        /// <summary>Uçuş sahnesinin oynatacağı bölüm (Hangar seçer).</summary>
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
            GameServices.Host.LoadScene(LastMode switch
            {
                GameModeType.Race => Race,
                GameModeType.Dogfight => Dogfight,
                GameModeType.FreeFlight => FreeFlight,
                _ => Arcade
            });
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

        /// <summary>Oynanacak Dogfight görevini çözer: seçili → ilk görev.</summary>
        public static DogfightData ResolveDogfight(GameConfig config) =>
            config.FindCourse(PendingCourseId) as DogfightData ??
            (config.dogfightMissions.Count > 0 ? config.dogfightMissions[0] : null);

        /// <summary>Oynanacak Serbest Uçuş görevini çözer: seçili → ilk görev.</summary>
        public static FreeFlightData ResolveFreeFlight(GameConfig config) =>
            config.FindCourse(PendingCourseId) as FreeFlightData ??
            (config.freeFlightMissions.Count > 0 ? config.freeFlightMissions[0] : null);
    }
}
