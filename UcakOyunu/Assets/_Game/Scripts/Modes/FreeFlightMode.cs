using System;
using System.Collections.Generic;
using UcakOyunu.Core;
using UcakOyunu.Meta;
using UcakOyunu.UI;
using UcakOyunu.World;
using UnityEngine;

namespace UcakOyunu.Modes
{
    /// <summary>
    /// Serbest Uçuş: açık ada haritasında adım adım görevler (balon, fotoğraf, teslimat, halka, iniş).
    /// Gezintide süre yoktur; herhangi bir piste inince biter.
    /// </summary>
    public sealed class FreeFlightMode : RevivableMode
    {
        [Header("Serbest uçuş")]
        [SerializeField] private Runway[] runways = Array.Empty<Runway>();
        [SerializeField] private TaskMarker balloonMarker;
        [SerializeField] private TaskMarker photoMarker;
        [SerializeField] private TaskMarker deliverMarker;
        [SerializeField] private SupplyCrate crateTemplate;
        [SerializeField] private Transform markerRoot;
        [Tooltip("Adım ipucu ekranda bu kadar kalır (sn)")]
        [SerializeField] private float hintDuration = 9f;
        [Tooltip("Yeniden havalanınca araziden yükseklik (m)")]
        [SerializeField] private float safeHeight = 110f;
        [Tooltip("Kaçan halkanın süre cezası (sn)")]
        [SerializeField] private float missedGatePenalty = 4f;

        // Piste yaklaşma halkaları: puan vermez, süzülme yolunu gösterir.
        private const int GuideCount = 3;
        private const float GuideStart = 280f;
        private const float GuideSpacing = 320f;
        private const float GuideRadius = 26f;
        private const float GuideSlope = 0.14f; // ~8°
        private const float StoppedSpeed = 1.5f;
        /// <summary>Halka, yarıçapının bu katı kadar yakından geçilirse kaçmış sayılır.</summary>
        private const float MissRadiusFactor = 4f;
        /// <summary>Başka bir piste yönlendirmek için o pist en az bu oranda daha yakın olmalı.</summary>
        private const float RunwaySwitchRatio = 0.5f;
        // Kalkarken pisti sıyıran uçak "indi" sayılmasın.
        private const float MinAirTime = 4f;

        private static readonly Color Good = new Color(0.45f, 1f, 0.55f);
        private static readonly Color Warn = new Color(1f, 0.6f, 0.3f);

        private readonly List<TaskMarker> _markers = new List<TaskMarker>();
        private readonly List<RingGate> _guides = new List<RingGate>();
        private FreeFlightData _mission;
        private MissionProgress _progress;
        private Vector3 _safePoint;
        private Runway _approach;
        private Vector3 _approachDirection;
        private Runway _landedRunway;
        private LandingGrade _lastLanding = LandingGrade.Soft;
        private int _balloons;
        private float _hintTimer;
        private float _tooHighTimer;
        private float _airTime;
        private bool _timeUp;

        public MissionProgress Progress => _progress;
        public Runway Approach => _approach;
        public Vector3 ApproachDirection => _approachDirection;

        protected override CourseData ResolveCourse() => _mission = SceneFlow.ResolveFreeFlight(Config);

        protected override string CountdownSubtitle
        {
            get
            {
                if (_mission.freeRoam) return "Balonları topla, istediğin piste in";
                string stars = $"3 yıldız: {ArcadeHud.FormatTime(_mission.threeStarTime)}" + (_mission.HasLanding ? " + yumuşak iniş" : "");
                return _mission.timeLimit > 0f ? $"Süre sınırı {ArcadeHud.FormatTime(_mission.timeLimit)}  ·  {stars}" : stars;
            }
        }

        protected override string FinishMessage => _mission.freeRoam ? "HOŞ GELDİN!" : "GÖREV TAMAM!";
        protected override string OffCourseWarning => "ADALARA DÖN!";
        protected override string CrashProgress => $"Hedef {_progress.GoalsDone}/{_progress.GoalsTotal}";
        protected override bool ReviveIsFree => _mission.freeRoam;
        protected override float DisplayTime => _mission.timeLimit > 0f ? Mathf.Max(0f, _mission.timeLimit - Elapsed) : Elapsed;
        protected override bool IsOffCourse(Vector3 position) => false; // harita sınırını taban sınıf denetler

        // ---------------- Kurulum ----------------

        protected override void OnPrepared()
        {
            base.OnPrepared();
            _progress = new MissionProgress(_mission);
            _safePoint = _mission.spawnPosition;

            // Pistler haritanın çevresinden gelir: başka haritada (ör. fiyort) o haritanın prefabındaki pistler kullanılır.
            var environment = MapEnvironment.Environment;
            var mapRunways = environment != null ? environment.GetComponentsInChildren<Runway>() : Array.Empty<Runway>();
            if (mapRunways.Length > 0) runways = mapRunways;

            var start = FindRunway(_mission.startRunwayId);
            if (start != null) Aircraft.PlaceOnGround(start.GroundY);

            var landing = LandingSensor.Attach(Aircraft, runways);
            landing.TouchedDown += OnTouchedDown;
            landing.CrashLanded += () => hud.ShowMessage("ÇOK SERT İNDİN!", Warn, 1.2f);

            hud.SetCoinsVisible(_mission.freeRoam);
            hud.SetCoins(0);
            BeginTask();
        }

        protected override void OnFlyingStarted() => _hintTimer = hintDuration;

        private Runway FindRunway(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var runway in runways)
                if (runway.Id == id) return runway;
            Debug.LogError($"[FreeFlightMode] {_mission.displayName}: '{id}' pisti sahnede yok.", _mission);
            return null;
        }

        // ---------------- Adımlar ----------------

        private void BeginTask()
        {
            foreach (var marker in _markers)
                if (marker != null) Destroy(marker.gameObject);
            _markers.Clear();
            HideGuides();

            var task = _progress.Current;
            if (task == null) return;

            if (task.UsesPoints)
            {
                var template = task.type switch
                {
                    FlightTaskType.Balloon => balloonMarker,
                    FlightTaskType.Photo => photoMarker,
                    _ => deliverMarker
                };
                foreach (var point in task.points) _markers.Add(TaskMarker.Spawn(template, markerRoot, point));
            }
            else if (task.type == FlightTaskType.Gates && Gates.Count > 0)
            {
                Gates[0].SetState(GateState.Next);
            }

            hud.ShowHint(task.hint);
            _hintTimer = hintDuration;
            RefreshLabel();
            UpdateIndicator();
        }

        private void RefreshLabel()
        {
            var task = _progress.Current;
            if (task == null) return;
            hud.SetGateLabel(_progress.Total > 1 ? $"{task.label}  {_progress.Done}/{_progress.Total}" : task.label);
        }

        protected override void TickFlying(Vector3 from, Vector3 to)
        {
            if (_mission.timeLimit > 0f && Elapsed >= _mission.timeLimit)
            {
                _timeUp = true;
                Finish(false);
                return;
            }

            TickHint();
            _airTime = Aircraft.IsGrounded ? 0f : _airTime + Time.deltaTime;
            if (_landedRunway != null)
            {
                if (Aircraft.Speed <= StoppedSpeed) CompleteLanding();
                return;
            }

            var task = _progress.Current;
            if (task == null) return;
            if (task.UsesPoints) TickPoints(task, to);
            else if (task.type == FlightTaskType.Gates) TickGates(from, to);
            else TickApproach(task, to);
            UpdateIndicator();
        }

        private void TickHint()
        {
            if (_hintTimer <= 0f) return;
            _hintTimer -= Time.deltaTime;
            if (_hintTimer <= 0f) hud.ShowHint(null);
        }

        private void TickPoints(FlightTask task, Vector3 position)
        {
            if (!_progress.TryReach(position, out int point))
            {
                if (task.type == FlightTaskType.Deliver) WarnIfTooHigh(task, position);
                return;
            }

            _safePoint = position;
            _markers[point].Complete();
            switch (task.type)
            {
                case FlightTaskType.Balloon:
                    _balloons++;
                    if (_mission.freeRoam) hud.SetCoins(_balloons * Config.economy.freeFlightCoinsPerBalloon);
                    hud.ShowMessage("BALON!", Good, 0.6f);
                    break;
                case FlightTaskType.Photo:
                    hud.ShowMessage("FOTOĞRAF ÇEKİLDİ!", Good, 0.9f);
                    break;
                case FlightTaskType.Deliver:
                    SupplyCrate.Drop(crateTemplate, position + Vector3.down * 3f, Aircraft.transform.forward * Aircraft.Speed);
                    hud.ShowMessage("YARDIM BIRAKILDI!", Good, 0.9f);
                    break;
            }
            AfterGoal(task);
        }

        private void WarnIfTooHigh(FlightTask task, Vector3 position)
        {
            _tooHighTimer -= Time.deltaTime;
            if (_tooHighTimer > 0f) return;
            for (int i = 0; i < task.points.Count; i++)
            {
                if (_progress.IsReached(i) || !task.IsAbove(task.points[i], position)) continue;
                hud.ShowMessage("ÇOK YÜKSEKSİN, ALÇAL!", Warn, 1f);
                _tooHighTimer = 2f;
                return;
            }
        }

        private void TickGates(Vector3 from, Vector3 to)
        {
            int index = _progress.Done;
            if (CrossedPlane(Gates[index], from, to, out float radial))
            {
                if (IsInside(Gates[index], radial)) PassGate(true);
                else if (radial <= Gates[index].Radius * MissRadiusFactor) PassGate(false);
                return;
            }

            // Sıradakini hiç görmeden sonrakinin içinden geçti.
            if (index + 1 >= Gates.Count || !CrossedPlane(Gates[index + 1], from, to, out radial) || !IsInside(Gates[index + 1], radial)) return;
            PassGate(false);
            PassGate(true);
        }

        /// <summary>Kaçan halka görevi kilitlemez (kanyonda geri dönülmez), süre cezası verir.</summary>
        private void PassGate(bool inside)
        {
            Gates[_progress.Done].SetState(inside ? GateState.Passed : GateState.Missed);
            hud.FlashGate(inside);
            if (!inside)
            {
                AddTimePenalty(missedGatePenalty);
                hud.ShowMessage($"HALKA KAÇTI  +{missedGatePenalty:0} sn", Warn, 1f);
            }
            var task = _progress.Current;
            _progress.PassGate();
            if (_progress.Current == task) Gates[_progress.Done].SetState(GateState.Next);
            AfterGoal(task);
        }

        private void AfterGoal(FlightTask task)
        {
            if (_progress.IsComplete) Finish(true);
            else if (_progress.Current != task) BeginTask();
            else RefreshLabel();
        }

        // ---------------- İniş ----------------

        private void TickApproach(FlightTask task, Vector3 position)
        {
            var runway = string.IsNullOrEmpty(task.runwayId) ? NearestRunway(position) : FindRunway(task.runwayId);
            if (runway == null) return;
            // Dönüş için biraz açılınca hedef öbür piste atlamasın.
            if (_approach != null && runway != _approach &&
                Vector3.Distance(position, runway.Center) > Vector3.Distance(position, _approach.Center) * RunwaySwitchRatio)
                runway = _approach;
            Vector3 direction = runway.LandingDirection(position);

            // Pistin yakınında yön değiştirme: uçak üstünden geçerken halkalar zıplamasın.
            bool far = _approach == null || Vector3.Distance(position, _approach.Center) > 700f;
            if (_approach != null && (!far || (runway == _approach && Vector3.Dot(direction, _approachDirection) > 0f))) return;
            _approach = runway;
            _approachDirection = direction;
            ShowGuides();
        }

        private void ShowGuides()
        {
            Vector3 threshold = _approach.Threshold(_approachDirection);
            for (int i = 0; i < GuideCount; i++)
            {
                float distance = GuideStart + i * GuideSpacing;
                Vector3 position = threshold - _approachDirection * distance + Vector3.up * (10f + distance * GuideSlope);
                var pose = new GatePose(position, _approachDirection + Vector3.down * GuideSlope, GuideRadius);
                if (_guides.Count <= i) _guides.Add(CreateGate(100 + i, pose));
                else _guides[i].Setup(100 + i, pose);

                // Arazi yaklaşma yolunu kesiyorsa o halkayı gösterme.
                bool clear = MapEnvironment.Surface(position.x, position.z) < position.y - GuideRadius;
                _guides[i].gameObject.SetActive(clear);
            }
        }

        private void HideGuides()
        {
            _approach = null;
            foreach (var guide in _guides) guide.gameObject.SetActive(false);
        }

        private Runway NearestRunway(Vector3 position)
        {
            Runway best = null;
            float bestDistance = float.MaxValue;
            foreach (var runway in runways)
            {
                float distance = Vector3.Distance(position, runway.Center);
                if (distance >= bestDistance) continue;
                best = runway;
                bestDistance = distance;
            }
            return best;
        }

        private void OnTouchedDown(Runway runway, LandingGrade grade)
        {
            if (State != RunState.Flying) return;
            bool counts = _airTime >= MinAirTime && _progress.CanLandAt(runway.Id);
            Aircraft.TouchDown(runway.GroundY, counts);
            if (!counts) return; // dokun-geç: uçak kendiliğinden yeniden kalkar

            _landedRunway = runway;
            _lastLanding = grade;
            ShakeCamera(grade == LandingGrade.Soft ? 0.25f : 0.9f);
            hud.ShowMessage(grade == LandingGrade.Soft ? "YUMUŞAK İNİŞ!" : "SERT İNİŞ!", grade == LandingGrade.Soft ? Good : Warn, 1.4f);
            hud.Indicator.SetTarget(null, null);
        }

        private void CompleteLanding()
        {
            _safePoint = _landedRunway.Center;
            _landedRunway = null;
            _progress.Land();
            if (_progress.IsComplete)
            {
                Finish(true);
                return;
            }
            Aircraft.BeginTakeoff();
            BeginTask();
        }

        // ---------------- Yön göstergesi ----------------

        private void UpdateIndicator()
        {
            var task = _progress.Current;
            hud.Indicator.SetTarget(task == null || task.hideDirection ? null : IndicatorTarget(task), Aircraft.transform);
        }

        private Transform IndicatorTarget(FlightTask task)
        {
            if (task.UsesPoints)
            {
                int nearest = NearestOpenPoint(task, Aircraft.transform.position);
                return nearest >= 0 ? _markers[nearest].Focus : null;
            }
            if (task.type == FlightTaskType.Gates) return Gates[_progress.Done].transform;
            if (_approach == null) return null;

            // Sıradaki yaklaşma halkası; hepsi geride kaldıysa pistin kendisi.
            float along = Vector3.Dot(Aircraft.transform.position, _approachDirection);
            for (int i = GuideCount - 1; i >= 0; i--)
            {
                var guide = _guides[i];
                if (guide.gameObject.activeSelf && Vector3.Dot(guide.Position, _approachDirection) > along) return guide.transform;
            }
            return _approach.transform;
        }

        private int NearestOpenPoint(FlightTask task, Vector3 position)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < task.points.Count; i++)
            {
                if (_progress.IsReached(i)) continue;
                float distance = Vector3.Distance(task.points[i], position);
                if (distance >= bestDistance) continue;
                best = i;
                bestDistance = distance;
            }
            return best;
        }

        // ---------------- Kaza ve devam ----------------

        protected override void HandleCrash()
        {
            _landedRunway = null;
            base.HandleCrash();
        }

        protected override void OnRevived() => UpdateIndicator();

        protected override void Respawn()
        {
            var task = _progress.Current;
            if (task != null && task.type == FlightTaskType.Gates && _progress.Done > 0)
            {
                // Halkalar kanyonun içinden geçer: yukarıdan değil, son halkadan devam.
                Vector3 last = Gates[_progress.Done - 1].Position;
                Vector3 next = (Gates[_progress.Done].Position - last).normalized;
                RespawnAt(last - next * 20f, next);
                return;
            }

            Vector3 direction = TaskTarget(task) - _safePoint;
            direction.y = 0f;
            direction = direction.sqrMagnitude > 1f ? direction.normalized : Vector3.forward;

            float surface = 0f;
            for (float ahead = 0f; ahead <= 800f; ahead += 80f)
            {
                Vector3 p = _safePoint + direction * ahead;
                surface = Mathf.Max(surface, MapEnvironment.Surface(p.x, p.z));
            }
            RespawnAt(new Vector3(_safePoint.x, surface + safeHeight, _safePoint.z), direction);
        }

        private Vector3 TaskTarget(FlightTask task)
        {
            if (task == null) return _safePoint;
            if (task.UsesPoints)
            {
                int nearest = NearestOpenPoint(task, _safePoint);
                return nearest >= 0 ? task.points[nearest] : _safePoint;
            }
            if (task.type == FlightTaskType.Gates) return Gates[0].Position;
            var runway = string.IsNullOrEmpty(task.runwayId) ? NearestRunway(_safePoint) : FindRunway(task.runwayId);
            return runway != null ? runway.Center : _safePoint;
        }

        // ---------------- Sonuç ----------------

        protected override RunRewards ApplyResult(bool finished)
        {
            bool soft = !_mission.HasLanding || _lastLanding == LandingGrade.Soft;
            int stars = StarRating.ForMission(_mission, finished, Elapsed, soft, BalloonFraction);
            return Progression.ApplyMissionResult(_mission, _progress.GoalsDone, _progress.GoalsTotal, _balloons, Elapsed, finished, stars);
        }

        private float BalloonFraction => _mission.BalloonCount > 0 ? (float)_balloons / _mission.BalloonCount : 1f;

        protected override void ShowResults(bool hasNext, bool canDouble) =>
            resultsPanel.ShowMission(Rewards, _mission, _lastLanding, _timeUp, _balloons, hasNext, canDouble, Progression);
    }
}
