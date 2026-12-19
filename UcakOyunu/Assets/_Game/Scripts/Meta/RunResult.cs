using System.Collections.Generic;
using UcakOyunu.Data;
using UcakOyunu.Modes;
using UnityEngine;

namespace UcakOyunu.Meta
{
    /// <summary>Bir koşunun ham sonucu (ödül hesaplanmadan önce).</summary>
    public readonly struct RunResult
    {
        public readonly int gatesPassed;
        public readonly int totalGates;
        public readonly float time;
        /// <summary>Parkur sonuna ulaşıldı mı (düşüp bırakınca false).</summary>
        public readonly bool finished;
        public readonly int stars;

        public RunResult(int gatesPassed, int totalGates, float time, bool finished, int stars)
        {
            this.gatesPassed = gatesPassed;
            this.totalGates = totalGates;
            this.time = time;
            this.finished = finished;
            this.stars = stars;
        }

        public float GateRatio => totalGates > 0 ? (float)gatesPassed / totalGates : 0f;
    }

    /// <summary>Koşu sonunda verilen ödüllerin dökümü (sonuç ekranı bunu gösterir).</summary>
    public sealed class RunRewards
    {
        public string courseId;
        public RunResult result;
        public int gateCoins;
        public int starCoins;
        public int firstClearCoins;
        /// <summary>Yarışta sıralama ödülü.</summary>
        public int positionCoins;
        /// <summary>Yarıştaki sıra (1'den başlar); yarış değilse 0.</summary>
        public int racePosition;
        /// <summary>Dogfight'ta düşürülen uçakların ödülü.</summary>
        public int killCoins;
        /// <summary>Serbest Uçuş görevinin ödülü.</summary>
        public int missionCoins;
        /// <summary>Gezintide toplanan balonların ödülü.</summary>
        public int balloonCoins;
        public int TotalCoins => gateCoins + starCoins + firstClearCoins + positionCoins + killCoins + missionCoins + balloonCoins;
        public int xp;
        public bool firstClear;
        public bool newBestTime;
        public int previousBestStars;
        public int levelBefore;
        public int levelAfter;
        public bool doubled;
        public readonly List<GameModeType> unlockedModes = new List<GameModeType>();
        public readonly List<AircraftData> unlockedAircraft = new List<AircraftData>();

        public bool LeveledUp => levelAfter > levelBefore;
    }

    public static class StarRating
    {
        public const float TwoStarGateRatio = 0.9f;
        public const float OneStarGateRatio = 0.5f;

        /// <summary>Yarış: 1. = 3 yıldız, 2. = 2, 3. = 1, diğerleri 0.</summary>
        public static int ForRacePosition(int position) => position >= 1 ? Mathf.Clamp(4 - position, 0, 3) : 0;

        public const float DogfightThreeStarHealth = 0.6f;
        public const float DogfightTwoStarHealth = 0.3f;

        /// <summary>Dogfight: kazandı = 1 yıldız; kalan can ≥ %30 = 2, ≥ %60 = 3. Reklamla devam ettiyse en çok 1.</summary>
        public static int ForDogfight(bool won, float healthFraction, int revives)
        {
            if (!won) return 0;
            if (revives > 0) return 1;
            return healthFraction >= DogfightThreeStarHealth ? 3 : healthFraction >= DogfightTwoStarHealth ? 2 : 1;
        }

        /// <summary>
        /// Serbest Uçuş: bitirdi = 1; iki yıldız süresi = 2; üç yıldız süresi + (varsa) yumuşak iniş = 3.
        /// Gezintide süre yok: en az bir balon = 1, yarısı = 2, hepsi = 3.
        /// </summary>
        public static int ForMission(FreeFlightData mission, bool finished, float time, bool softLanding, float balloonFraction)
        {
            if (!finished) return 0;
            if (mission.freeRoam) return balloonFraction >= 1f ? 3 : balloonFraction >= 0.5f ? 2 : balloonFraction > 0f ? 1 : 0;
            if (time <= mission.threeStarTime && softLanding) return 3;
            return time <= mission.twoStarTime ? 2 : 1;
        }

        /// <summary>
        /// 0 = bitirilemedi ya da halkaların yarısından azı; 1 = bitirdi; 2 = %90 halka + iki yıldız süresi;
        /// 3 = tüm halkalar + üç yıldız süresi.
        /// </summary>
        public static int Evaluate(CourseData course, int gatesPassed, int totalGates, float time, bool finished)
        {
            if (!finished || totalGates <= 0) return 0;
            float ratio = (float)gatesPassed / totalGates;
            if (ratio < OneStarGateRatio) return 0;

            int stars = 1;
            if (ratio >= TwoStarGateRatio && time <= course.twoStarTime) stars = 2;
            if (gatesPassed >= totalGates && time <= course.threeStarTime) stars = 3;
            return stars;
        }
    }
}
