using System.Collections;
using System.Collections.Generic;
using System.Text;
using UcakOyunu.Core;
using UcakOyunu.Meta;
using UcakOyunu.UI;
using UnityEngine;

namespace UcakOyunu.Modes
{
    /// <summary>
    /// Hava yarışı: kapalı tur, kontrol noktaları sırayla geçilir, rakipler aynı rotada uçar.
    /// Kaza ve kaçırılan kontrol noktası yarışı bitirmez, zaman kaybettirir (otomatik geri dönüş) → akış kesilmez.
    /// </summary>
    public sealed class RaceMode : CourseModeBase
    {
        [Header("Yarış")]
        [SerializeField] private RaceHud raceHud;
        [Tooltip("Kazadan sonra yeniden havalanma süresi (sn)")]
        [SerializeField] private float crashRespawnDelay = 1.4f;
        [Tooltip("Kontrol noktası kaçırılınca bu kadar geriden (m) devam edilir")]
        [SerializeField] private float missRespawnBack = 170f;
        [Tooltip("Rotadan bu kadar (m) sapınca 'parkura dön' uyarısı")]
        [SerializeField] private float offTrackDistance = 180f;

        private static readonly Color[] RivalColors =
        {
            new Color(0.45f, 0.85f, 1f), new Color(1f, 0.6f, 0.85f), new Color(0.7f, 1f, 0.55f),
            new Color(1f, 0.8f, 0.4f), new Color(0.8f, 0.7f, 1f)
        };

        private readonly List<RaceRival> _rivals = new List<RaceRival>();
        private RaceData _race;
        private RaceTrackPath _path;
        private int _nextCheckpoint;
        private float _playerDistance;
        private int _finalPosition;
        private string _finalStandings;
        private float _standingsTimer;

        public int NextCheckpoint => _nextCheckpoint;
        public RingGate NextGate => Gates[_nextCheckpoint % Gates.Count];
        public IReadOnlyList<RaceRival> Rivals => _rivals;
        public float PlayerDistance => _playerDistance;

        protected override CourseData ResolveCourse() => _race = SceneFlow.ResolveRace(Config);

        protected override string CountdownSubtitle =>
            $"{_race.laps} tur  ·  {_race.RacerCount} uçak  ·  İlk 3'e gir!";

        protected override string FinishMessage => _finalPosition == 1 ? "KAZANDIN!" : $"{_finalPosition}. OLDUN!";

        protected override bool ClockRunsWhileCrashed => true;

        private bool IsRacing => State == RunState.Flying || State == RunState.Crashed;
        private int CurrentLap => Mathf.Clamp((_nextCheckpoint - 1) / Gates.Count + 1, 1, _race.laps);

        // ---------------- Kurulum ----------------

        protected override void OnPrepared()
        {
            _path = _race.BuildPath();
            _playerDistance = -_race.startDistance;

            var root = new GameObject("Rivals").transform;
            for (int i = 0; i < _race.rivals.Count; i++)
            {
                var spec = _race.rivals[i];
                if (spec.aircraft == null)
                {
                    Debug.LogError($"[RaceMode] {_race.displayName}: {i + 1}. rakibin uçağı atanmamış.", _race);
                    continue;
                }
                // Çift: sağ, tek: sol; her sıra bir öncekinden biraz ileride → oyuncu arkadan başlar, rakipleri görür.
                float lane = (i % 2 == 0 ? 1f : -1f) * (8f + 4f * (i / 2));
                float start = -_race.startDistance + 18f + 14f * i;
                _rivals.Add(RaceRival.Create(root, spec, Config.ModelFor(spec.aircraft), Config.flightTuning, _path,
                    start, lane, RivalColors[i % RivalColors.Length]));
            }

            hud.SetCoinsVisible(false);
            raceHud.SetRivals(_rivals, Aircraft.transform);
            RefreshHud();
        }

        protected override void OnFlyingStarted() => HighlightNextGate();

        // ---------------- Yarış döngüsü ----------------

        protected override void TickWorld(float dt)
        {
            float finish = _path.CheckpointDistance(_race.CheckpointCount - 1);
            foreach (var rival in _rivals)
            {
                rival.Tick(dt, _playerDistance);
                if (IsRacing && rival.Distance >= finish) rival.MarkFinished(Elapsed);
            }

            if (!IsRacing) return;
            _standingsTimer -= dt;
            if (_standingsTimer > 0f) return;
            _standingsTimer = 0.2f;
            RefreshHud();
        }

        protected override void TickFlying(Vector3 from, Vector3 to)
        {
            UpdatePlayerDistance(to);

            var gate = NextGate;
            if (!CrossedPlane(gate, from, to, out float radial)) return;
            if (IsInside(gate, radial)) PassCheckpoint();
            else MissCheckpoint();
        }

        private float DistanceOfPrevious => _nextCheckpoint > 0
            ? _path.CheckpointDistance(_nextCheckpoint - 1)
            : -_race.startDistance;

        private void UpdatePlayerDistance(Vector3 position)
        {
            float previous = DistanceOfPrevious;
            float next = _path.CheckpointDistance(_nextCheckpoint);
            Vector3 previousPoint = _path.Position(previous);
            Vector3 nextPoint = NextGate.Position;
            float straight = Vector3.Distance(previousPoint, nextPoint);
            float remaining = Vector3.Distance(position, nextPoint);
            _playerDistance = Mathf.Lerp(previous, next, 1f - remaining / Mathf.Max(1f, straight));
        }

        private void PassCheckpoint()
        {
            int passed = _nextCheckpoint;
            Gates[passed % Gates.Count].SetState(GateState.Passed);

            // Bir önceki halka sonraki turda yine lazımsa geri getir.
            int behind = passed - 1;
            if (behind >= 0 && behind + Gates.Count < _race.CheckpointCount)
                Gates[behind % Gates.Count].SetState(GateState.Upcoming, false);

            _playerDistance = _path.CheckpointDistance(passed);
            if (passed == _race.CheckpointCount - 1)
            {
                Finish(true);
                return;
            }

            _nextCheckpoint++;
            if (passed > 0 && passed % Gates.Count == 0)
                hud.ShowMessage(CurrentLap == _race.laps ? "SON TUR!" : $"{CurrentLap}. TUR", new Color(1f, 0.85f, 0.4f), 1.2f);
            HighlightNextGate();
            RefreshHud();
        }

        private void MissCheckpoint()
        {
            hud.ShowMessage("KAÇIRDIN!", new Color(1f, 0.35f, 0.3f), 0.9f);
            RespawnOnTrack(_path.CheckpointDistance(_nextCheckpoint) - missRespawnBack);
        }

        private void HighlightNextGate()
        {
            NextGate.SetState(GateState.Next);
            hud.Indicator.SetTarget(NextGate.transform, Aircraft.transform);
        }

        protected override bool IsOffCourse(Vector3 position) =>
            _path.DistanceTo(position, DistanceOfPrevious, _path.CheckpointDistance(_nextCheckpoint)) > offTrackDistance;

        // ---------------- Kaza ----------------

        protected override void HandleCrash() => StartCoroutine(CrashRoutine());

        private IEnumerator CrashRoutine()
        {
            hud.ShowMessage("KAZA!", new Color(1f, 0.35f, 0.3f), crashRespawnDelay);
            yield return new WaitForSeconds(crashRespawnDelay);
            Respawn();
            State = RunState.Flying;
        }

        protected override void Respawn() => RespawnOnTrack(_playerDistance - 30f);

        /// <summary>Rota üzerinde yeniden doğar; son geçilen kontrol noktasının gerisine düşmez.</summary>
        private void RespawnOnTrack(float distance)
        {
            distance = Mathf.Max(distance, DistanceOfPrevious);
            RespawnAt(_path.Position(distance), _path.Tangent(distance));
        }

        // ---------------- Sıralama ----------------

        private int CurrentPosition()
        {
            int position = 1;
            foreach (var rival in _rivals)
                if (rival.IsFinished || rival.Distance > _playerDistance) position++;
            return position;
        }

        private void RefreshHud()
        {
            hud.SetGateLabel($"TUR {CurrentLap}/{_race.laps}");
            raceHud.SetPosition(CurrentPosition(), _rivals.Count + 1);
            raceHud.SetStandings(BuildStandings("\n"));
        }

        /// <summary>Önce bitirenler (süreye göre), sonra kalan yola göre herkes.</summary>
        private string BuildStandings(string separator)
        {
            var order = new List<RaceRival>(_rivals);
            order.Sort((a, b) =>
            {
                if (a.IsFinished != b.IsFinished) return a.IsFinished ? -1 : 1;
                return a.IsFinished ? a.FinishTime.CompareTo(b.FinishTime) : b.Distance.CompareTo(a.Distance);
            });
            order.Insert(CurrentPosition() - 1, null); // null = oyuncu

            var sb = new StringBuilder();
            for (int i = 0; i < order.Count; i++)
            {
                if (i > 0) sb.Append(separator);
                string color = order[i] == null ? "FFFFFF" : ColorUtility.ToHtmlStringRGB(order[i].Color);
                string pilot = order[i] == null ? "<b>SEN</b>" : order[i].PilotName;
                sb.Append("<color=#").Append(color).Append('>').Append(i + 1).Append(". ").Append(pilot).Append("</color>");
            }
            return sb.ToString();
        }

        // ---------------- Sonuç ----------------

        protected override RunRewards ApplyResult(bool finished)
        {
            _finalPosition = CurrentPosition();
            _finalStandings = BuildStandings("   ");
            raceHud.SetPosition(_finalPosition, _rivals.Count + 1);
            raceHud.SetStandings(BuildStandings("\n"));
            return Progression.ApplyRaceResult(_race, _finalPosition, Elapsed);
        }

        protected override void ShowResults(bool hasNext, bool canDouble)
        {
            raceHud.Hide();
            resultsPanel.ShowRace(Rewards, _race, _finalStandings, hasNext, canDouble, Progression);
        }
    }
}
