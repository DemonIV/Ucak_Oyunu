using System.Collections;
using UcakOyunu.Core;
using UcakOyunu.Meta;
using UcakOyunu.Monetization;
using UcakOyunu.UI;
using UnityEngine;

namespace UcakOyunu.Modes
{
    /// <summary>
    /// Arcade halka parkuru: halkalardan sırayla geç, süreyi kısalt. Kaçırılan halka geri gelmez (yıldız düşer);
    /// kazada reklamla devam edilebilir. Parkur <see cref="CourseData"/>'dan kurulur; tüm bölümler aynı sahneyi kullanır.
    /// </summary>
    public sealed class ArcadeMode : CourseModeBase
    {
        [Header("Arcade")]
        [SerializeField] private CrashPanel crashPanel;
        [SerializeField] private float crashPanelDelay = 1.1f;
        [Tooltip("Halkayı yarıçapın bu katı kadar ıskalamak 'kaçırdı' sayılır; daha uzağı yok sayılır")]
        [SerializeField] private float missRadiusFactor = 5f;
        [Tooltip("Sıradaki halkaya bu kadar (m) uzaklaşınca 'parkura dön' uyarısı")]
        [SerializeField] private float lostDistance = 1100f;

        private int _nextGate;
        private int _lastPassedGate = -1;
        private int _passed;
        private int _revivesUsed;

        public int NextGateIndex => _nextGate;
        public int GatesPassed => _passed;

        protected override CourseData ResolveCourse() => SceneFlow.ResolveCourse(Config, Progression);

        protected override string CountdownSubtitle =>
            $"{Gates.Count} halka  ·  3 yıldız: {ArcadeHud.FormatTime(Course.threeStarTime)}";

        protected override string FinishMessage => "PARKUR TAMAM!";

        protected override bool IsOffCourse(Vector3 position) =>
            _nextGate < Gates.Count && Vector3.Distance(position, Gates[_nextGate].Position) > lostDistance;

        protected override void OnPrepared()
        {
            hud.SetGates(0, Gates.Count);
            hud.SetCoins(0);
            if (Course.isTutorial) hud.ShowHint(TutorialHint(-1));

            crashPanel.ReviveClicked += OnReviveClicked;
            crashPanel.GiveUpClicked += OnGiveUpClicked;
            crashPanel.RetryClicked += Restart;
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

        // ---------------- Kaza ve devam ----------------

        protected override void HandleCrash() => StartCoroutine(CrashRoutine());

        private IEnumerator CrashRoutine()
        {
            yield return new WaitForSeconds(crashPanelDelay);

            if (Course.isTutorial)
            {
                // Eğitimde ceza yok: kısa bir moral mesajı ve kaldığı yerden devam.
                hud.ShowMessage("Sorun değil, tekrar dene!", new Color(1f, 0.85f, 0.4f), 1.2f);
                yield return new WaitForSeconds(0.5f);
                ReviveNow();
                yield break;
            }

            bool canRevive = _revivesUsed < Config.economy.revivesPerRun &&
                             GameServices.Ads.IsRewardedReady(AdPlacements.Revive);
            hud.SetControlsVisible(false);
            crashPanel.Show(canRevive, $"Halka {_passed}/{Gates.Count}");
        }

        private void OnReviveClicked()
        {
            GameServices.Ads.ShowRewarded(AdPlacements.Revive, rewarded =>
            {
                if (!rewarded || State != RunState.Crashed) return;
                _revivesUsed++;
                crashPanel.Hide();
                ReviveNow();
            });
        }

        private void ReviveNow()
        {
            Respawn();
            hud.SetControlsVisible(true);
            State = RunState.Flying;
            HighlightNextGate(); // kontroller gizlenirken gösterge de kapanmıştı
        }

        private void OnGiveUpClicked()
        {
            crashPanel.Hide();
            Finish(false);
        }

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
