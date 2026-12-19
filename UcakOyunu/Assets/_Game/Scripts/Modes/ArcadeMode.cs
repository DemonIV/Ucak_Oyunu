using UcakOyunu.Core;
using UcakOyunu.Meta;
using UcakOyunu.UI;
using UnityEngine;

namespace UcakOyunu.Modes
{
    /// <summary>
    /// Arcade halka parkuru: halkalardan sırayla geç, süreyi kısalt. Kaçırılan halka geri gelmez (yıldız düşer);
    /// kazada reklamla devam edilebilir. Parkur <see cref="CourseData"/>'dan kurulur; tüm bölümler aynı sahneyi kullanır.
    /// </summary>
    public sealed class ArcadeMode : RevivableMode
    {
        [Header("Arcade")]
        [Tooltip("Halkayı yarıçapın bu katı kadar ıskalamak 'kaçırdı' sayılır; daha uzağı yok sayılır")]
        [SerializeField] private float missRadiusFactor = 5f;
        [Tooltip("Sıradaki halkaya bu kadar (m) uzaklaşınca 'parkura dön' uyarısı")]
        [SerializeField] private float lostDistance = 1100f;

        private int _nextGate;
        private int _lastPassedGate = -1;
        private int _passed;

        public int NextGateIndex => _nextGate;
        public int GatesPassed => _passed;

        protected override CourseData ResolveCourse() => SceneFlow.ResolveCourse(Config, Progression);

        protected override string CountdownSubtitle =>
            $"{Gates.Count} halka  ·  3 yıldız: {ArcadeHud.FormatTime(Course.threeStarTime)}";

        protected override string FinishMessage => "PARKUR TAMAM!";
        protected override string CrashProgress => $"Halka {_passed}/{Gates.Count}";
        /// <summary>Eğitimde ceza yok: kısa bir moral mesajı ve kaldığı yerden devam.</summary>
        protected override bool ReviveIsFree => Course.isTutorial;

        protected override bool IsOffCourse(Vector3 position) =>
            _nextGate < Gates.Count && Vector3.Distance(position, Gates[_nextGate].Position) > lostDistance;

        protected override void OnPrepared()
        {
            base.OnPrepared();
            hud.SetGates(0, Gates.Count);
            hud.SetCoins(0);
            if (Course.isTutorial) hud.ShowHint(TutorialHint(-1));
        }

        protected override void OnFlyingStarted() => HighlightNextGate();

        // ---------------- Halkalar ----------------

        protected override void TickFlying(Vector3 from, Vector3 to)
        {
            // Eğitimde halka "kaçırılamaz": oyuncu sıradaki halkadan geçene kadar hedef değişmez,
            // böylece düz uçarak bitirmek yerine yönlendirmeyi öğrenir.
            bool strict = Course.isTutorial;
            int last = Mathf.Min(_nextGate + (strict ? 1 : 2), Gates.Count);
            for (int k = _nextGate; k < last; k++)
            {
                var gate = Gates[k];
                if (!CrossedPlane(gate, from, to, out float radial)) continue;

                if (IsInside(gate, radial))
                {
                    PassGate(k);
                    return;
                }
                if (!strict && k == _nextGate && radial <= gate.Radius * missRadiusFactor)
                {
                    MissGate(k);
                    return;
                }
            }
        }

        private void PassGate(int index)
        {
            for (int i = _nextGate; i < index; i++) Gates[i].SetState(GateState.Missed);

            Gates[index].SetState(GateState.Passed);
            _passed++;
            _nextGate = index + 1;
            _lastPassedGate = index;

            hud.SetCoins(_passed * Config.economy.coinsPerGate);
            hud.FlashGate(true);
            if (Course.isTutorial) hud.ShowHint(TutorialHint(index));
            AfterGateChange();
        }

        private void MissGate(int index)
        {
            Gates[index].SetState(GateState.Missed);
            _nextGate = index + 1;
            hud.FlashGate(false);
            AfterGateChange();
        }

        private void AfterGateChange()
        {
            hud.SetGates(_passed, Gates.Count);
            if (_nextGate >= Gates.Count) Finish(true);
            else HighlightNextGate();
        }

        private void HighlightNextGate()
        {
            if (_nextGate >= Gates.Count) return;
            Gates[_nextGate].SetState(GateState.Next);
            hud.Indicator.SetTarget(Gates[_nextGate].transform, Aircraft.transform);
        }

        protected override void Respawn()
        {
            Vector3 from = _lastPassedGate >= 0 ? Gates[_lastPassedGate].Position : Course.spawnPosition;
            Vector3 to = _nextGate < Gates.Count ? Gates[_nextGate].Position : from + Vector3.forward * 100f;
            Vector3 direction = (to - from).sqrMagnitude > 1f ? (to - from).normalized : Vector3.forward;
            RespawnAt(from - direction * 40f, direction);
        }

        /// <summary>Kontroller gizlenirken gösterge de kapanmıştı.</summary>
        protected override void OnRevived() => HighlightNextGate();

        // ---------------- Sonuç ----------------

        protected override RunRewards ApplyResult(bool finished)
        {
            int stars = StarRating.Evaluate(Course, _passed, Gates.Count, Elapsed, finished);
            return Progression.ApplyRunResult(Course, new RunResult(_passed, Gates.Count, Elapsed, finished, stars));
        }

        protected override void ShowResults(bool hasNext, bool canDouble) =>
            resultsPanel.Show(Rewards, Course, hasNext, canDouble, Progression);

        // ---------------- Eğitim ----------------

        private static string TutorialHint(int passedIndex) => passedIndex switch
        {
            -1 => "Sol alttaki joystick (klavyede WASD) ile yönlendir.\nTuruncu halkanın içinden geç!",
            0 => "Harika! Joystick'i yana itince uçak yatar ve o yöne döner.",
            1 => "BOOST düğmesi (Shift) ile kısa süre hızlan. Depo kendini doldurur.",
            2 => "Son halka! Halka ekranda değilse kenardaki ok yönünü gösterir.",
            _ => null
        };
    }
}
