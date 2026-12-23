using System.Collections;
using System.Collections.Generic;
using UcakOyunu.Core;
using UcakOyunu.Flight;
using UcakOyunu.Meta;
using UcakOyunu.Monetization;
using UcakOyunu.UI;
using UcakOyunu.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UcakOyunu.Modes
{
    /// <summary>
    /// Uçuş modlarının ortak akışı: kurulum → geri sayım → uçuş → bitiş → sonuç,
    /// artı duraklatma, parkurdan çıkma uyarısı ve x2 coin. Kurallar alt sınıflarda.
    /// </summary>
    public abstract class CourseModeBase : MonoBehaviour
    {
        protected enum RunState { Countdown, Flying, Crashed, Finishing, Results }

        [Header("Sahne bağlantıları")]
        [SerializeField] private PlayerFlightInput playerInput;
        [SerializeField] private FlightCameraEffects cameraEffects;
        [SerializeField] private FlightHud flightHud;
        [SerializeField] protected ArcadeHud hud;
        [SerializeField] private PauseMenu pauseMenu;
        [SerializeField] protected ResultsPanel resultsPanel;
        [SerializeField] private Transform courseRoot;

        [Header("Halka malzemeleri")]
        [SerializeField] private Material gateUpcoming;
        [SerializeField] private Material gateNext;
        [SerializeField] private Material gatePassed;
        [SerializeField] private Material gateMissed;

        [Header("Akış")]
        [SerializeField] private float countdownStep = 0.65f;
        [SerializeField] private float finishDelay = 1.2f;

        [Header("Parkurdan çıkma")]
        [Tooltip("Uyarıdan bu kadar sn sonra uçak parkura geri konur")]
        [SerializeField] private float lostTimeout = 5f;
        [SerializeField] private float worldHalfSize = 2900f;
        [SerializeField] private float ceiling = 1200f;

        private readonly List<RingGate> _gates = new List<RingGate>();
        private float _lostTimer;
        private Vector3 _previousPosition;
        private bool _paused;

        protected PlayerFlightInput PlayerInput => playerInput;
        protected static ProgressionService Progression => GameServices.Progression;
        protected static GameConfig Config => GameServices.Config;

        public CourseData Course { get; private set; }
        public AircraftController Aircraft { get; private set; }
        public bool IsFlying => State == RunState.Flying;
        public float Elapsed { get; private set; }
        public IReadOnlyList<RingGate> Gates => _gates;

        protected RunState State { get; set; }
        protected RunRewards Rewards { get; private set; }

        // ---------------- Alt sınıfların kuralları ----------------

        protected abstract CourseData ResolveCourse();
        protected abstract string CountdownSubtitle { get; }
        /// <summary>Uçak parkurdan fazla uzaklaştı mı (uyarı → süre dolunca <see cref="Respawn"/>).</summary>
        protected abstract bool IsOffCourse(Vector3 position);
        protected virtual string OffCourseWarning => "PARKURA DÖN!";
        /// <summary>Uçak ve HUD hazır; geri sayım başlamadan önce.</summary>
        protected abstract void OnPrepared();
        protected abstract void OnFlyingStarted();
        /// <summary>Her karede, uçak uçarken: geçiş algılama.</summary>
        protected abstract void TickFlying(Vector3 from, Vector3 to);
        /// <summary>Uçak düştü; durum Crashed. Alt sınıf devam ettirir ya da <see cref="Finish"/> çağırır.</summary>
        protected abstract void HandleCrash();
        /// <summary>Uçağı son geçerli noktaya geri koyar (<see cref="RespawnAt"/> ile).</summary>
        protected abstract void Respawn();
        /// <summary>Koşunun ödülünü profile işler.</summary>
        protected abstract RunRewards ApplyResult(bool finished);
        protected abstract string FinishMessage { get; }
        protected abstract void ShowResults(bool hasNext, bool canDouble);

        /// <summary>Geri sayım sonrası her karede, uçak düşmüş olsa bile (ör. yarış rakipleri).</summary>
        protected virtual void TickWorld(float dt) { }
        /// <summary>HUD'da görünen süre (süre sınırlı görevde geri sayar).</summary>
        protected virtual float DisplayTime => Elapsed;
        /// <summary>Uçak düşükken süre işlesin mi.</summary>
        protected virtual bool ClockRunsWhileCrashed => false;

        // ---------------- Kurulum ----------------

        private void Start()
        {
            GameServices.EnsureInitialized();
            Course = ResolveCourse();
            if (Course == null || !Course.IsPlayable)
            {
                Debug.LogError($"[{GetType().Name}] Oynanacak bölüm yok (GameConfig'teki bölüm listesi boş).", this);
                enabled = false;
                return;
            }

            BuildGates();
            SpawnAircraft();
            BindUi();
            OnPrepared();
            StartCoroutine(CountdownRoutine());
        }

        private void OnEnable() => GameSettings.Changed += ApplySettings;
        private void OnDisable() => GameSettings.Changed -= ApplySettings;

        private void ApplySettings()
        {
            if (Aircraft != null) Aircraft.AutoLevelAssist = GameSettings.AutoLevel;
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            if (Aircraft != null) Aircraft.Crashed -= OnCrashed;
        }

        private void BuildGates()
        {
            if (courseRoot == null) courseRoot = new GameObject("Course").transform;
            for (int i = 0; i < Course.gates.Count; i++)
                _gates.Add(CreateGate(i, Course.gates[i]));
        }

        protected RingGate CreateGate(int index, GatePose pose) =>
            RingGate.Create(courseRoot, index, pose, gateUpcoming, gateNext, gatePassed, gateMissed);

        private void SpawnAircraft()
        {
            var data = Progression.SelectedAircraft;
            Aircraft = AircraftFactory.Create(data, Config.ModelFor(data), Progression.GetStats(data), Config.flightTuning,
                playerInput, Course.spawnPosition, Course.SpawnRotation, gameObject.layer);
            Aircraft.AutoLevelAssist = GameSettings.AutoLevel;
            Aircraft.Crashed += OnCrashed;
            Aircraft.AerobaticStarted += OnAerobatic;
            Aircraft.AerobaticRefused += OnAerobaticRefused;
            _previousPosition = Aircraft.transform.position;

            if (cameraEffects != null) cameraEffects.SetTarget(Aircraft);
            if (flightHud != null) flightHud.SetTarget(Aircraft);
        }

        private void BindUi()
        {
            hud.PauseClicked += Pause;
            hud.SetTime(DisplayTime);
            hud.Indicator.SetTarget(null, Aircraft.transform);

            pauseMenu.ResumeClicked += Resume;
            pauseMenu.RestartClicked += Restart;
            pauseMenu.HangarClicked += SceneFlow.GoToHangar;

            resultsPanel.RetryClicked += Restart;
            resultsPanel.NextClicked += PlayNextCourse;
            resultsPanel.HangarClicked += SceneFlow.GoToHangar;
            resultsPanel.DoubleClicked += OnDoubleClicked;
        }

        private IEnumerator CountdownRoutine()
        {
            State = RunState.Countdown;
            Time.timeScale = 0f;
            hud.ShowTitle(Course.displayName, CountdownSubtitle);

            for (int i = 3; i >= 1; i--)
            {
                hud.ShowCountdown(i.ToString());
                yield return new WaitForSecondsRealtime(countdownStep);
            }

            hud.ShowCountdown("BAŞLA!");
            hud.HideTitle();
            State = RunState.Flying;
            if (!_paused) Time.timeScale = 1f;
            if (playerInput != null) playerInput.Calibrate();
            OnFlyingStarted();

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
                else if (State == RunState.Flying || State == RunState.Countdown) Pause();
            }

            if (State == RunState.Countdown || Aircraft == null || _paused) return;

            float dt = Time.deltaTime;
            if (State == RunState.Flying || (State == RunState.Crashed && ClockRunsWhileCrashed))
            {
                Elapsed += dt;
                hud.SetTime(DisplayTime);
            }
            TickWorld(dt);

            if (State != RunState.Flying) return;
            Vector3 from = _previousPosition;
            _previousPosition = Aircraft.transform.position;
            TickFlying(from, _previousPosition);
            if (State == RunState.Flying) CheckLost(Aircraft.transform.position);
        }

        /// <summary>from→to hareketi halkanın düzlemini önden arkaya geçti mi; geçtiyse merkeze uzaklığı verir.</summary>
        private void OnAerobaticRefused(Aerobatic kind)
        {
            if (hud != null) hud.ShowMessage("ÇOK ALÇAK!", new Color(1f, 0.4f, 0.3f), 0.9f);
        }

        private void OnAerobatic(Aerobatic kind)
        {
            if (hud != null) hud.ShowMessage(FlightManeuvers.DisplayName(kind), new Color(0.55f, 0.85f, 1f), 0.9f);
        }
        protected static bool CrossedPlane(RingGate gate, Vector3 from, Vector3 to, out float radialDistance)
        {
            radialDistance = 0f;
            float before = gate.SignedDistance(from);
            float after = gate.SignedDistance(to);
            if (before >= 0f || after < 0f) return false;

            Vector3 crossing = Vector3.Lerp(from, to, before / (before - after));
            radialDistance = Vector3.Distance(crossing, gate.Position);
            return true;
        }

        protected static bool IsInside(RingGate gate, float radialDistance) => radialDistance <= gate.Radius * 1.05f;

        private void CheckLost(Vector3 position)
        {
            float half = MapEnvironment.WorldHalfSize(worldHalfSize);
            bool outside = Mathf.Abs(position.x) > half || Mathf.Abs(position.z) > half || position.y > ceiling;
            if (!outside && !IsOffCourse(position))
            {
                if (_lostTimer > 0f) hud.HideWarning();
                _lostTimer = 0f;
                return;
            }

            _lostTimer += Time.deltaTime;
            int secondsLeft = Mathf.CeilToInt(lostTimeout - _lostTimer);
            hud.ShowWarning($"{OffCourseWarning}  {Mathf.Max(0, secondsLeft)}");
            if (_lostTimer >= lostTimeout) Respawn();
        }

        protected void RespawnAt(Vector3 position, Vector3 direction)
        {
            position.y = Mathf.Max(position.y, 45f, MapEnvironment.GroundHeight(position.x, position.z) + 60f);
            Aircraft.Revive(position, Quaternion.LookRotation(direction, Vector3.up));
            _previousPosition = position;
            _lostTimer = 0f;
            hud.HideWarning();
            if (cameraEffects != null) cameraEffects.SetTarget(Aircraft);
        }

        /// <summary>Süreye ceza ekler (ör. kaçan halka).</summary>
        protected void AddTimePenalty(float seconds)
        {
            Elapsed += seconds;
            hud.SetTime(DisplayTime);
        }

        protected void ShakeCamera(float force)
        {
            if (cameraEffects != null) cameraEffects.Shake(force);
        }

        private void OnCrashed(Collision _)
        {
            if (State != RunState.Flying) return;
            State = RunState.Crashed;
            _lostTimer = 0f;
            hud.HideWarning();
            HandleCrash();
        }

        // ---------------- Bitiş ve sonuç ----------------

        protected void Finish(bool finished)
        {
            if (State == RunState.Finishing || State == RunState.Results) return;
            State = RunState.Finishing;
            hud.HideWarning();
            hud.Indicator.SetTarget(null, Aircraft.transform);

            Rewards = ApplyResult(finished);
            SceneFlow.LastRewards = Rewards;
            GameServices.Save();

            StartCoroutine(ShowResultsRoutine(finished));
        }

        private IEnumerator ShowResultsRoutine(bool finished)
        {
            Aircraft.SetInput(NullFlightInput.Instance); // düz uçmaya devam etsin
            if (finished)
            {
                hud.ShowMessage(FinishMessage, new Color(0.45f, 1f, 0.55f), finishDelay);
                yield return new WaitForSeconds(finishDelay);
            }

            State = RunState.Results;
            hud.SetControlsVisible(false);
            hud.ShowHint(null);
            var next = Config.NextCourse(Course);
            ShowResults(next != null && Progression.IsCourseUnlocked(next), CanDouble());
        }

        private bool CanDouble() =>
            Rewards != null && !Rewards.doubled && Rewards.TotalCoins > 0 &&
            GameServices.Ads.IsRewardedReady(AdPlacements.DoubleCoins);

        private void OnDoubleClicked()
        {
            GameServices.Ads.ShowRewarded(AdPlacements.DoubleCoins, rewarded =>
            {
                if (rewarded) Progression.DoubleRunCoins(Rewards);
                resultsPanel.Refresh(Rewards, CanDouble(), Progression);
            });
        }

        private void PlayNextCourse()
        {
            var next = Config.NextCourse(Course);
            if (next != null) SceneFlow.PlayCourse(next);
            else SceneFlow.GoToHangar();
        }

        protected void Restart() => SceneFlow.PlayCourse(Course);

        // ---------------- Duraklatma ----------------

        private void Pause()
        {
            if (_paused || State == RunState.Results || State == RunState.Finishing) return;
            _paused = true;
            Time.timeScale = 0f;
            pauseMenu.Show();
        }

        private void Resume()
        {
            if (!_paused) return;
            _paused = false;
            pauseMenu.Hide();
            Time.timeScale = State == RunState.Countdown ? 0f : 1f;
            if (playerInput != null) playerInput.Calibrate();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && (State == RunState.Flying || State == RunState.Countdown)) Pause();
        }
    }
}
