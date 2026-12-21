using UcakOyunu.Data;
using UnityEngine;

namespace UcakOyunu.Flight
{
    public enum Aerobatic
    {
        None,
        /// <summary>Tonoz: burun ileri bakarken 360° yatış (kaçış).</summary>
        Roll,
        /// <summary>Looping: 360° yunuslama, aynı yöne aynı irtifaya döner.</summary>
        Loop,
        /// <summary>Immelmann: yarım looping + yarım tonoz → ters yöne, daha yüksekte, dik.</summary>
        Immelmann,
        /// <summary>Split-S: yarım tonoz + yarım looping → ters yöne, daha alçakta, dik.</summary>
        SplitS,
    }

    /// <summary>Akrobasinin bir adımı: yerel eksende (x: yunuslama, + burun aşağı; z: yatış, + sola) açı ve hız.</summary>
    public readonly struct AerobaticPhase
    {
        public readonly Vector3 axis;
        public readonly float angle;
        public readonly float rate;

        public AerobaticPhase(Vector3 axis, float angle, float rate)
        {
            this.axis = axis;
            this.angle = angle;
            this.rate = rate;
        }
    }

    /// <summary>Manevra kuralları (saf hesap: birim testine uygun).</summary>
    public static class FlightManeuvers
    {
        private const float StickThreshold = 0.45f;

        /// <summary>
        /// AKROBASİ düğmesine basıldığı andaki joystick yönü hareketi seçer: sağ/sol → tonoz, geri (çek) → looping,
        /// ileri (it) → Split-S, ortada → Immelmann. <paramref name="side"/>: tonozda sağ +1, sol -1.
        /// </summary>
        public static Aerobatic Choose(Vector2 steer, out int side)
        {
            side = steer.x >= 0f ? 1 : -1;
            if (Mathf.Abs(steer.x) >= StickThreshold && Mathf.Abs(steer.x) >= Mathf.Abs(steer.y)) return Aerobatic.Roll;
            if (steer.y >= StickThreshold) return Aerobatic.Loop;
            if (steer.y <= -StickThreshold) return Aerobatic.SplitS;
            return Aerobatic.Immelmann;
        }

        /// <summary>Hareketin adımları; hızlar uçağın yunuslama/yatış hızından (çevik uçak daha çabuk bitirir).</summary>
        public static AerobaticPhase[] Phases(Aerobatic kind, int side, float pitchRate, float rollRate, FlightTuning tuning)
        {
            float multiplier = tuning != null ? tuning.aerobaticRateMultiplier : 1.15f;
            float minPitch = tuning != null ? tuning.aerobaticMinPitchRate : 75f;
            float pitch = Mathf.Max(minPitch, pitchRate * multiplier);
            float roll = Mathf.Max(minPitch * 1.5f, rollRate * multiplier);
            var up = new Vector3(-1f, 0f, 0f);                          // burun yukarı
            var rollSide = new Vector3(0f, 0f, side >= 0 ? -1f : 1f);    // sağa yatış: -z
            var rollRight = new Vector3(0f, 0f, -1f);
            switch (kind)
            {
                case Aerobatic.Roll: return new[] { new AerobaticPhase(rollSide, 360f, roll) };
                case Aerobatic.Loop: return new[] { new AerobaticPhase(up, 360f, pitch) };
                case Aerobatic.Immelmann: return new[] { new AerobaticPhase(up, 180f, pitch), new AerobaticPhase(rollRight, 180f, roll) };
                case Aerobatic.SplitS: return new[] { new AerobaticPhase(rollRight, 180f, roll), new AerobaticPhase(up, 180f, pitch) };
                default: return System.Array.Empty<AerobaticPhase>();
            }
        }

        /// <summary>Adımları uygular (test ve önizleme için): başlangıç dönüşünden bitiş dönüşü.</summary>
        public static Quaternion Apply(Quaternion start, AerobaticPhase[] phases)
        {
            var q = start;
            foreach (var p in phases) q *= Quaternion.AngleAxis(p.angle, p.axis);
            return q;
        }

        /// <summary>Çekişin hız bedeli: tam çekişte seyir hızı bu oran kadar düşer.</summary>
        public static float TurnSpeedFactor(float load01, float loss) => 1f - Mathf.Clamp01(loss) * Mathf.Clamp01(load01);

        public static string DisplayName(Aerobatic kind) => kind switch
        {
            Aerobatic.Roll => "TONOZ!",
            Aerobatic.Loop => "LOOPING!",
            Aerobatic.Immelmann => "IMMELMANN!",
            Aerobatic.SplitS => "SPLIT-S!",
            _ => string.Empty,
        };
    }
}
