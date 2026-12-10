using System.Collections;
using System.Collections.Generic;
using UcakOyunu.Combat;
using UcakOyunu.Core;
using UcakOyunu.Flight;
using UcakOyunu.Meta;
using UcakOyunu.Monetization;
using UcakOyunu.UI;
using UnityEngine;

namespace UcakOyunu.Modes
{
    /// <summary>
    /// Dogfight: düşman dalgalarını temizle. Dalga arası biraz onarım; düşünce reklamla bir kez devam.
    /// Yıldızlar kalan cana göre (bkz. <see cref="StarRating.ForDogfight"/>).
    /// </summary>
    public sealed class DogfightMode : CourseModeBase
    {
        [Header("Dogfight")]
        [SerializeField] private CombatField field;
        [SerializeField] private DogfightHud dogfightHud;
        [SerializeField] private CrashPanel crashPanel;
        [SerializeField] private float crashPanelDelay = 1.4f;
        [Tooltip("Dalga temizlenince sonraki dalgaya kadar (sn)")]
        [SerializeField] private float wavePause = 2.5f;
        [Tooltip("Dalga arası onarım (azami canın oranı)")]
        [Range(0f, 1f)] [SerializeField] private float waveRepair = 0.15f;
        [Tooltip("Reklamla devam edince can")]
        [Range(0.1f, 1f)] [SerializeField] private float reviveHealth = 0.7f;
        [SerializeField] private float reviveProtection = 3f;
        [Tooltip("Düşmanlar oyuncudan bu kadar uzakta belirir (m)")]
        [SerializeField] private float spawnDistance = 850f;
        [SerializeField] private float wreckLifetime = 3f;
        [SerializeField] private Color enemyTint = new Color(0.75f, 0.12f, 0.1f);

        private const float PlayerHitRadius = 4.5f;
        private const float EnemyHitRadius = 6f;
        private const float EnemySpread = 2.2f;

        private readonly List<CombatUnit> _enemies = new List<CombatUnit>();
        private readonly System.Random _random = new System.Random();
        private DogfightData _mission;
        private CombatUnit _player;
        private PlayerWeapons _weapons;
        private AttackSlots _slots;
        private int _wave = -1;
        private int _kills;
        private int _revivesUsed;
        private float _waveTimer = 0.4f;
        private bool _waveCleared;

        public CombatUnit Player => _player;
        public PlayerWeapons Weapons => _weapons;
        public IReadOnlyList<CombatUnit> Enemies => _enemies;
        public int Wave => _wave;
        public int Kills => _kills;

        protected override CourseData ResolveCourse() => _mission = SceneFlow.ResolveDogfight(Config);

        protected override string CountdownSubtitle =>
            $"{_mission.waves.Count} dalga  ·  {_mission.EnemyCount} düşman  ·  3 yıldız: canın %60 üstünde bitir";

        protected override string FinishMessage => "ZAFER!";
        protected override string OffCourseWarning => "SAVAŞ ALANINA DÖN!";

        protected override bool IsOffCourse(Vector3 position)
        {
            Vector3 offset = position - _mission.arenaCenter;
            return new Vector2(offset.x, offset.z).magnitude > _mission.arenaRadius || position.y > _mission.ceiling;
        }

        // ---------------- Kurulum ----------------

        protected override void OnPrepared()
        {
            _slots = new AttackSlots(_mission.maxAttackers);
            _player = CombatUnit.Attach(Aircraft, CombatTeam.Player, Aircraft.Params.maxHealth, PlayerHitRadius, field.Effects);
            _player.Hit += OnPlayerHit;
            field.Add(_player);
            field.HitLanded += OnHitLanded;
            _weapons = PlayerWeapons.Attach(_player, field, _enemies);
            dogfightHud.Bind(_player, _weapons, _enemies);

            crashPanel.ReviveClicked += OnReviveClicked;
            crashPanel.GiveUpClicked += OnGiveUpClicked;
            crashPanel.RetryClicked += Restart;
            RefreshHud();
        }

        protected override void OnFlyingStarted()
        {
            var progress = Progression.GetCourseProgress(_mission.id);
            if (_mission.order == 0 && (progress == null || !progress.completed))
                hud.ShowHint(GameSettings.AutoFire
                    ? "Hedefi ortala: makineli kendiliğinden ateş eder. Kilitlenince FÜZE'ye bas!"
                    : "Hedefi ortala ve ATEŞ'e bas. Kilitlenince FÜZE'ye bas!");
        }

        // ---------------- Dalgalar ----------------

        protected override void TickWorld(float dt)
        {
            if (State != RunState.Flying || _enemies.Count > 0) return;

            if (_wave == _mission.waves.Count - 1)
            {
                _player.SetInvulnerable(float.MaxValue); // havada kalan mermi zaferi bozmasın
                Finish(true);
                return;
            }

            if (_wave >= 0 && !_waveCleared)
            {
                _waveCleared = true;
                _waveTimer = wavePause;
                _player.Health.Repair(waveRepair);
                hud.ShowMessage($"DALGA TAMAM!  +%{Mathf.RoundToInt(waveRepair * 100f)} CAN", new Color(0.45f, 1f, 0.55f), 1.6f);
            }

            _waveTimer -= dt;
            if (_waveTimer <= 0f) SpawnWave(_wave + 1);
        }

        protected override void TickFlying(Vector3 from, Vector3 to)
        {
            _weapons.Tick(Time.deltaTime, GameSettings.AutoFire);
            if (PlayerInput != null && PlayerInput.MissilePressed) _weapons.TryLaunchMissile();
        }

        private void SpawnWave(int index)
        {
            _wave = index;
            _waveCleared = false;

            // Oyuncunun önünde, ama arena merkezine doğru: hem görünür hem sınır dışına taşmaz.
            Vector3 position = Aircraft.transform.position;
            Vector3 toCenter = _mission.arenaCenter - position;
            toCenter.y = 0f;
            Vector3 ahead = Aircraft.transform.forward;
            ahead.y = 0f;
            bool nearCenter = toCenter.magnitude < _mission.arenaRadius * 0.5f;
            Vector3 direction = (nearCenter ? ahead : toCenter).normalized;
            if (direction.sqrMagnitude < 0.5f) direction = Vector3.forward;

            int total = _mission.waves[index].Count;
            int slot = 0;
            foreach (var spec in _mission.waves[index].enemies)
                for (int i = 0; i < spec.count; i++)
                    SpawnEnemy(spec, position, direction, slot++, total);

            hud.ShowMessage(index == _mission.waves.Count - 1 ? "SON DALGA!" : $"DALGA {index + 1}", new Color(1f, 0.85f, 0.4f), 1.4f);
            RefreshHud();
        }

        private void SpawnEnemy(DogfightEnemySpec spec, Vector3 origin, Vector3 direction, int slot, int total)
        {
            if (spec.aircraft == null)
            {
                Debug.LogError($"[DogfightMode] {_mission.displayName}: düşman uçağı atanmamış.", _mission);
                return;
            }

            float angle = (slot - (total - 1) * 0.5f) * 14f + Range(-4f, 4f);
            Vector3 position = origin + Quaternion.AngleAxis(angle, Vector3.up) * direction * spawnDistance;
            position.y = Mathf.Clamp(origin.y + Range(-30f, 70f), 180f, 420f);
            Vector3 facing = origin - position;
            facing.y = 0f;

            var aircraft = AircraftFactory.Create(spec.aircraft, Config.ModelFor(spec.aircraft), spec.aircraft.baseStats,
                Config.flightTuning, NullFlightInput.Instance, position, Quaternion.LookRotation(facing), gameObject.layer);
            aircraft.name = $"Enemy_{spec.aircraft.id}_{slot}";
            Tint(aircraft.gameObject);
            IgnoreAircraftCollisions(aircraft);

            var p = aircraft.Params;
            var unit = CombatUnit.Attach(aircraft, CombatTeam.Enemy, p.maxHealth * _mission.enemyHealthScale, EnemyHitRadius, field.Effects);
            var gun = AircraftGun.Attach(unit, field, p.fireRate, p.damage * _mission.enemyDamageScale, EnemySpread);
            EnemyPilot.Attach(unit, _player, gun, _slots, spec.skill, _mission.arenaCenter, _mission.arenaRadius * 0.9f, _random.Next());
            unit.Died += OnEnemyDied;
            field.Add(unit);
            _enemies.Add(unit);
        }

        /// <summary>Uçaklar birbirine çarpmaz: kafa kafaya dalışta iki tarafın da düşmesi sinir bozucu olurdu.</summary>
        private void IgnoreAircraftCollisions(AircraftController aircraft)
        {
            var collider = aircraft.GetComponent<Collider>();
            Physics.IgnoreCollision(collider, Aircraft.GetComponent<Collider>());
            foreach (var other in _enemies) Physics.IgnoreCollision(collider, other.GetComponent<Collider>());
        }

        private void Tint(GameObject aircraft)
        {
            var block = new MaterialPropertyBlock();
            foreach (var r in aircraft.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.sharedMaterial == null || !r.sharedMaterial.HasColor("_BaseColor")) continue;
                block.SetColor("_BaseColor", Color.Lerp(r.sharedMaterial.GetColor("_BaseColor"), enemyTint, 0.65f));
                r.SetPropertyBlock(block);
            }
        }

        private void OnEnemyDied(CombatUnit enemy)
        {
            _enemies.Remove(enemy);
            field.Remove(enemy);
            Destroy(enemy.gameObject, wreckLifetime);
            if (State == RunState.Finishing || State == RunState.Results) return;

            _kills++;
            hud.ShowHint(null);
            hud.ShowMessage("DÜŞÜRDÜN!", new Color(1f, 0.75f, 0.3f), 0.9f);
            RefreshHud();
        }

        private void RefreshHud()
        {
            hud.SetGateLabel($"DALGA {Mathf.Max(1, _wave + 1)}/{_mission.waves.Count}  ·  DÜŞMAN {_mission.EnemyCount - _kills}");
            hud.SetCoins(_kills * Config.economy.dogfightCoinsPerKill);
        }

        private void OnHitLanded(CombatUnit attacker, CombatUnit target)
        {
            if (attacker == _player) dogfightHud.FlashHit();
        }

        private void OnPlayerHit(CombatUnit attacker, float damage)
        {
            float fraction = damage / _player.Health.Max;
            dogfightHud.FlashDamage(fraction);
            ShakeCamera(Mathf.Clamp(fraction * 8f, 0.1f, 0.8f));
        }

        // ---------------- Düşme ve devam ----------------

        protected override void HandleCrash()
        {
            _weapons.ClearTarget();
            StartCoroutine(CrashRoutine());
        }

        private IEnumerator CrashRoutine()
        {
            yield return new WaitForSeconds(crashPanelDelay);
            bool canRevive = _revivesUsed < Config.economy.revivesPerRun &&
                             GameServices.Ads.IsRewardedReady(AdPlacements.Revive);
            hud.SetControlsVisible(false);
            crashPanel.Show(canRevive, $"Düşürülen {_kills}/{_mission.EnemyCount}");
        }

        private void OnReviveClicked()
        {
            GameServices.Ads.ShowRewarded(AdPlacements.Revive, rewarded =>
            {
                if (!rewarded || State != RunState.Crashed) return;
                _revivesUsed++;
                crashPanel.Hide();
                _player.Health.Revive(reviveHealth);
                Respawn();
                _player.SetInvulnerable(reviveProtection);
                hud.SetControlsVisible(true);
                State = RunState.Flying;
            });
        }

        private void OnGiveUpClicked()
        {
            crashPanel.Hide();
            Finish(false);
        }

        protected override void Respawn()
        {
            Vector3 direction = _mission.arenaCenter - _mission.spawnPosition;
            direction.y = 0f;
            RespawnAt(_mission.spawnPosition, direction.sqrMagnitude > 1f ? direction.normalized : Vector3.forward);
        }

        // ---------------- Sonuç ----------------

        protected override RunRewards ApplyResult(bool finished)
        {
            int stars = StarRating.ForDogfight(finished, _player.Health.Fraction, _revivesUsed);
            return Progression.ApplyDogfightResult(_mission, _kills, Elapsed, finished, stars);
        }

        protected override void ShowResults(bool hasNext, bool canDouble)
        {
            dogfightHud.Hide();
            resultsPanel.ShowDogfight(Rewards, _mission, _player.Health.Fraction, hasNext, canDouble, Progression);
        }

        private float Range(float min, float max) => min + (float)_random.NextDouble() * (max - min);
    }
}
