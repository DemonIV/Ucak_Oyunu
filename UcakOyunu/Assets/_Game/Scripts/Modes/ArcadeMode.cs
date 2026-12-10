using System.Collections;
using System.Collections.Generic;
using UcakOyunu.Core;
using UcakOyunu.Data;
using UcakOyunu.Flight;
using UcakOyunu.Meta;
using UcakOyunu.Monetization;
using UcakOyunu.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UcakOyunu.Modes
{
    /// <summary>
    /// Arcade halka parkuru: geri sayım → uçuş → halkalar → (kaza → reklamla devam) → sonuç ve ödül.
    /// Parkur <see cref="CourseData"/>'dan kurulur; tüm bölümler aynı sahneyi kullanır.
    /// </summary>
    public sealed class ArcadeMode : MonoBehaviour
    {
        private enum RunState { Countdown, Flying, Crashed, Finishing, Results }

        [Header("Sahne bağlantıları")]
        [SerializeField] private PlayerFlightInput playerInput;
        [SerializeField] private FlightCameraEffects cameraEffects;
        [SerializeField] private FlightHud flightHud;
        [SerializeField] private ArcadeHud hud;
        [SerializeField] private PauseMenu pauseMenu;
        [SerializeField] private CrashPanel crashPanel;
        [SerializeField] private ResultsPanel resultsPanel;
        [SerializeField] private Transform courseRoot;

        [Header("Halka malzemeleri")]
        [SerializeField] private Material gateUpcoming;
        [SerializeField] private Material gateNext;
        [SerializeField] private Material gatePassed;
        [SerializeField] private Material gateMissed;

        [Header("Akış")]
        [SerializeField] private float countdownStep = 0.65f;
        [SerializeField] private float crashPanelDelay = 1.1f;
        [SerializeField] private float finishDelay = 1.2f;
        [Tooltip("Halkayı yarıçapın bu katı kadar ıskalamak 'kaçırdı' sayılır; daha uzağı yok sayılır")]
        [SerializeField] private float missRadiusFactor = 5f;

        [Header("Parkurdan çıkma")]
        [SerializeField] private float lostDistance = 1100f;
        [SerializeField] private float lostTimeout = 5f;
        [SerializeField] private float worldHalfSize = 2900f;
        [SerializeField] private float ceiling = 1200f;

        private readonly List<RingGate> _gates = new List<RingGate>();
        private RunState _state;
        private CourseData _course;
        private AircraftData _aircraftData;
        private AircraftController _aircraft;
        private int _nextGate;
        private int _lastPassedGate = -1;
        private int _passed;
        private int _missed;
        private float _time;
        private int _revivesUsed;
        private float _lostTimer;
        private Vector3 _previousPosition;
        private bool _paused;
        private RunRewards _rewards;

        private static ProgressionService Progression => GameServices.Progression;
        private static GameConfig Config => GameServices.Config;

        public CourseData Course => _course;
        public AircraftController Aircraft => _aircraft;
        public int NextGateIndex => _nextGate;
        public int GatesPassed => _passed;
        public bool IsFlying => _state == RunState.Flying;

        private void Start()
        {
            GameServices.EnsureInitialized();
            _course = SceneFlow.ResolveCourse(Config, Progression);
            if (_course == null || _course.GateCount == 0)
            {
                Debug.LogError("[ArcadeMode] Oynanacak parkur yok (GameConfig.arcadeCourses boş).", this);
                enabled = false;
                return;
            }

            BuildGates();
            SpawnAircraft();
            BindUi();
            StartCoroutine(CountdownRoutine());
        }

        private void OnEnable() => GameSettings.Changed += ApplySettings;
        private void OnDisable() => GameSettings.Changed -= ApplySettings;

        private void ApplySettings()
        {
            if (_aircraft != null) _aircraft.AutoLevelAssist = GameSettings.AutoLevel;
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            if (_aircraft != null) _aircraft.Crashed -= OnCrashed;
        }

        // ---------------- Kurulum ----------------

        private void BuildGates()
        {
            if (courseRoot == null) courseRoot = new GameObject("Course").transform;
            for (int i = 0; i < _course.gates.Count; i++)
                _gates.Add(RingGate.Create(courseRoot, i, _course.gates[i], gateUpcoming, gateNext, gatePassed, gateMissed));
        }

        private void SpawnAircraft()
        {
            _aircraftData = Progression.SelectedAircraft;
            var stats = Progression.GetStats(_aircraftData);
            _aircraft = AircraftFactory.Create(_aircraftData, Config.ModelFor(_aircraftData), stats, Config.flightTuning,
                playerInput, _course.spawnPosition, _course.SpawnRotation, gameObject.layer);
            _aircraft.AutoLevelAssist = GameSettings.AutoLevel;
            _aircraft.Crashed += OnCrashed;
            _previousPosition = _aircraft.transform.position;

            if (cameraEffects != null) cameraEffects.SetTarget(_aircraft);
            if (flightHud != null) flightHud.SetTarget(_aircraft);
        }

        private void BindUi()
        {
            hud.PauseClicked += Pause;
            hud.SetGates(0, _gates.Count);
            hud.SetCoins(0);
            hud.SetTime(0f);
            hud.Indicator.SetTarget(null, _aircraft.transform);

            pauseMenu.ResumeClicked += Resume;
            pauseMenu.RestartClicked += Restart;
            pauseMenu.HangarClicked += SceneFlow.GoToHangar;

            crashPanel.ReviveClicked += OnReviveClicked;
            crashPanel.GiveUpClicked += OnGiveUpClicked;
            crashPanel.RetryClicked += Restart;

            resultsPanel.RetryClicked += Restart;
            resultsPanel.NextClicked += PlayNextCourse;
            resultsPanel.HangarClicked += SceneFlow.GoToHangar;
            resultsPanel.DoubleClicked += OnDoubleClicked;
        }

        private IEnumerator CountdownRoutine()
        {
            _state = RunState.Countdown;
            Time.timeScale = 0f;

            string subtitle = $"{_gates.Count} halka  ·  3 yıldız: {ArcadeHud.FormatTime(_course.threeStarTime)}";
            hud.ShowTitle(_course.displayName, subtitle);
            if (_course.isTutorial) hud.ShowHint(TutorialHint(-1));

            for (int i = 3; i >= 1; i--)
            {
                hud.ShowCountdown(i.ToString());
                yield return new WaitForSecondsRealtime(countdownStep);
            }

            hud.ShowCountdown("BAŞLA!");
            hud.HideTitle();
            _state = RunState.Flying;
            if (!_paused) Time.timeScale = 1f;
            if (playerInput != null) playerInput.Calibrate();
            HighlightNextGate();

            yield return new WaitForSecondsRealtime(0.6f);
            hud.ShowCountdown(null);
        }

        // ---------------- Uçuş döngüsü ----------------

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                if (_paused) Resume();
                else if (_state == RunState.Flying || _state == RunState.Countdown) Pause();
            }

            if (_state != RunState.Flying || _aircraft == null || _paused) return;

            _time += Time.deltaTime;
            hud.SetTime(_time);

            Vector3 position = _aircraft.transform.position;
            CheckGates(_previousPosition, position);
            _previousPosition = position;
            if (_state == RunState.Flying) CheckLost(position);
        }

        private void CheckGates(Vector3 from, Vector3 to)
        {
            // Eğitimde halka "kaçırılamaz": oyuncu sıradaki halkadan geçene kadar hedef değişmez,
            // böylece düz uçarak bitirmek yerine yönlendirmeyi öğrenir.
            bool strict = _course.isTutorial;
            int last = Mathf.Min(_nextGate + (strict ? 1 : 2), _gates.Count);
            for (int k = _nextGate; k < last; k++)
            {
                var gate = _gates[k];
                float before = gate.SignedDistance(from);
                float after = gate.SignedDistance(to);
                if (before >= 0f || after < 0f) continue;

                float t = before / (before - after);
                Vector3 crossing = Vector3.Lerp(from, to, t);
                float radial = Vector3.Distance(crossing, gate.Position);

                if (radial <= gate.Radius * 1.05f)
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
            for (int i = _nextGate; i < index; i++)
            {
                _gates[i].SetState(GateState.Missed);
                _missed++;
            }

            _gates[index].SetState(GateState.Passed);
            _passed++;
            _nextGate = index + 1;
            _lastPassedGate = index;

            hud.SetCoins(_passed * Config.economy.coinsPerGate);
            hud.FlashGate(true);
            if (_course.isTutorial) hud.ShowHint(TutorialHint(index));
            AfterGateChange();
        }

        private void MissGate(int index)
        {
            _gates[index].SetState(GateState.Missed);
            _missed++;
            _nextGate = index + 1;
            hud.FlashGate(false);
            AfterGateChange();
        }

        private void AfterGateChange()
        {
            hud.SetGates(_passed, _gates.Count);
            if (_nextGate >= _gates.Count)
            {
                hud.Indicator.SetTarget(null, _aircraft.transform);
                Finish(true);
                return;
            }
            HighlightNextGate();
        }

        private void HighlightNextGate()
        {
            if (_nextGate >= _gates.Count) return;
            _gates[_nextGate].SetState(GateState.Next);
            hud.Indicator.SetTarget(_gates[_nextGate].transform, _aircraft.transform);
        }

        private void CheckLost(Vector3 position)
        {
            bool outside = Mathf.Abs(position.x) > worldHalfSize || Mathf.Abs(position.z) > worldHalfSize ||
                           position.y > ceiling;
            bool far = _nextGate < _gates.Count &&
                       Vector3.Distance(position, _gates[_nextGate].Position) > lostDistance;

            if (!outside && !far)
            {
                if (_lostTimer > 0f) hud.HideWarning();
                _lostTimer = 0f;
                return;
            }

            _lostTimer += Time.deltaTime;
            int secondsLeft = Mathf.CeilToInt(lostTimeout - _lostTimer);
            hud.ShowWarning($"PARKURA DÖN!  {Mathf.Max(0, secondsLeft)}");
            if (_lostTimer >= lostTimeout) RespawnAtCheckpoint();
        }

        private void RespawnAtCheckpoint()
        {
            Vector3 from = _lastPassedGate >= 0 ? _gates[_lastPassedGate].Position : _course.spawnPosition;
            Vector3 to = _nextGate < _gates.Count ? _gates[_nextGate].Position : from + Vector3.forward * 100f;
            Vector3 direction = (to - from).sqrMagnitude > 1f ? (to - from).normalized : Vector3.forward;

            Vector3 spawn = from - direction * 40f;
            spawn.y = Mathf.Max(spawn.y, 45f);
            _aircraft.Revive(spawn, Quaternion.LookRotation(direction, Vector3.up));
            _previousPosition = spawn;
            _lostTimer = 0f;
            hud.HideWarning();
            if (cameraEffects != null) cameraEffects.SetTarget(_aircraft);
        }

        // ---------------- Kaza ve devam ----------------

        private void OnCrashed(Collision _)
        {
            if (_state != RunState.Flying) return;
            _state = RunState.Crashed;
            hud.HideWarning();
            StartCoroutine(CrashRoutine());
        }

        private IEnumerator CrashRoutine()
        {
            yield return new WaitForSeconds(crashPanelDelay);

            if (_course.isTutorial)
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
            crashPanel.Show(canRevive, _passed, _gates.Count);
        }

        private void OnReviveClicked()
        {
            GameServices.Ads.ShowRewarded(AdPlacements.Revive, rewarded =>
            {
                if (!rewarded || _state != RunState.Crashed) return;
                _revivesUsed++;
                crashPanel.Hide();
                ReviveNow();
            });
        }

        private void ReviveNow()
        {
            RespawnAtCheckpoint();
            hud.SetControlsVisible(true);
            _state = RunState.Flying;
        }

        private void OnGiveUpClicked()
        {
            crashPanel.Hide();
            Finish(false);
        }

        // ---------------- Bitiş ve sonuç ----------------

        private void Finish(bool finished)
        {
            if (_state == RunState.Finishing || _state == RunState.Results) return;
            _state = RunState.Finishing;

            int stars = StarRating.Evaluate(_course, _passed, _gates.Count, _time, finished);
            var result = new RunResult(_passed, _gates.Count, _time, finished, stars);
            _rewards = Progression.ApplyRunResult(_course, result);
            SceneFlow.LastRewards = _rewards;
            GameServices.Save();

            StartCoroutine(ShowResultsRoutine(finished));
        }

        private IEnumerator ShowResultsRoutine(bool finished)
        {
            if (finished)
            {
                hud.ShowMessage("PARKUR TAMAM!", new Color(0.45f, 1f, 0.55f), finishDelay);
                _aircraft.SetInput(NullFlightInput.Instance); // düz uçmaya devam etsin
                yield return new WaitForSeconds(finishDelay);
            }

            _state = RunState.Results;
            hud.SetControlsVisible(false);
            hud.ShowHint(null);
            var next = Config.NextCourse(_course);
            bool hasNext = next != null && Progression.IsCourseUnlocked(next);
            resultsPanel.Show(_rewards, _course, hasNext, CanDouble(), Progression);
        }

        private bool CanDouble() =>
            _rewards != null && !_rewards.doubled && _rewards.TotalCoins > 0 &&
            GameServices.Ads.IsRewardedReady(AdPlacements.DoubleCoins);

        private void OnDoubleClicked()
        {
            GameServices.Ads.ShowRewarded(AdPlacements.DoubleCoins, rewarded =>
            {
                if (rewarded) Progression.DoubleRunCoins(_rewards);
                resultsPanel.Refresh(_rewards, CanDouble(), Progression);
            });
        }

        private void PlayNextCourse()
        {
            var next = Config.NextCourse(_course);
            if (next != null) SceneFlow.PlayCourse(next);
            else SceneFlow.GoToHangar();
        }

        private void Restart() => SceneFlow.PlayCourse(_course);

        // ---------------- Duraklatma ----------------

        private void Pause()
        {
            if (_paused || _state == RunState.Results || _state == RunState.Finishing) return;
            _paused = true;
            Time.timeScale = 0f;
            pauseMenu.Show();
        }

        private void Resume()
        {
            if (!_paused) return;
            _paused = false;
            pauseMenu.Hide();
            Time.timeScale = _state == RunState.Countdown ? 0f : 1f;
            if (playerInput != null) playerInput.Calibrate();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && (_state == RunState.Flying || _state == RunState.Countdown)) Pause();
        }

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
