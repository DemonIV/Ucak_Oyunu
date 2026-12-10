using System;
using UnityEngine;

namespace UcakOyunu.Data
{
    public enum StatType
    {
        Speed,
        Acceleration,
        Maneuver,
        Durability,
        Firepower
    }

    /// <summary>
    /// Bir uçağın 1-100 ölçeğindeki statları. Fiziğe dönüşümü <see cref="FlightTuning"/> yapar.
    /// </summary>
    [Serializable]
    public struct AircraftStats
    {
        public const int Min = 1;
        public const int Max = 100;

        [Range(Min, Max)] public int speed;
        [Range(Min, Max)] public int acceleration;
        [Range(Min, Max)] public int maneuver;
        [Range(Min, Max)] public int durability;
        [Range(Min, Max)] public int firepower;

        public AircraftStats(int speed, int acceleration, int maneuver, int durability, int firepower)
        {
            this.speed = speed;
            this.acceleration = acceleration;
            this.maneuver = maneuver;
            this.durability = durability;
            this.firepower = firepower;
        }

        public static readonly StatType[] All =
        {
            StatType.Speed, StatType.Acceleration, StatType.Maneuver, StatType.Durability, StatType.Firepower
        };

        public int Get(StatType type) => type switch
        {
            StatType.Speed => speed,
            StatType.Acceleration => acceleration,
            StatType.Maneuver => maneuver,
            StatType.Durability => durability,
            StatType.Firepower => firepower,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
        };

        public AircraftStats With(StatType type, int value)
        {
            var copy = this;
            switch (type)
            {
                case StatType.Speed: copy.speed = value; break;
                case StatType.Acceleration: copy.acceleration = value; break;
                case StatType.Maneuver: copy.maneuver = value; break;
                case StatType.Durability: copy.durability = value; break;
                case StatType.Firepower: copy.firepower = value; break;
                default: throw new ArgumentOutOfRangeException(nameof(type), type, null);
            }
            return copy;
        }

        public AircraftStats Clamped()
        {
            var result = this;
            foreach (var t in All)
                result = result.With(t, Mathf.Clamp(Get(t), Min, Max));
            return result;
        }

        /// <summary>0-1 aralığına normalize edilmiş değer.</summary>
        public float Normalized(StatType type) => Mathf.InverseLerp(Min, Max, Get(type));

        public override string ToString() =>
            $"Hız {speed} / İvme {acceleration} / Manevra {maneuver} / Dayanıklılık {durability} / Ateş {firepower}";
    }

    /// <summary>Her stat için yükseltme seviyesi (0..maxUpgradeLevel).</summary>
    [Serializable]
    public struct UpgradeLevels
    {
        public int speed;
        public int acceleration;
        public int maneuver;
        public int durability;
        public int firepower;

        public int Get(StatType type) => type switch
        {
            StatType.Speed => speed,
            StatType.Acceleration => acceleration,
            StatType.Maneuver => maneuver,
            StatType.Durability => durability,
            StatType.Firepower => firepower,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
        };

        public UpgradeLevels With(StatType type, int level)
        {
            var copy = this;
            switch (type)
            {
                case StatType.Speed: copy.speed = level; break;
                case StatType.Acceleration: copy.acceleration = level; break;
                case StatType.Maneuver: copy.maneuver = level; break;
                case StatType.Durability: copy.durability = level; break;
                case StatType.Firepower: copy.firepower = level; break;
                default: throw new ArgumentOutOfRangeException(nameof(type), type, null);
            }
            return copy;
        }
    }
}
