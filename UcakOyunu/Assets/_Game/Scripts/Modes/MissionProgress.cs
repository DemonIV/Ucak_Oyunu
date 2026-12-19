using UnityEngine;

namespace UcakOyunu.Modes
{
    /// <summary>Serbest Uçuş görevinde hangi adımda olunduğu ve nelerin yapıldığı. Saf C# (birim testine uygun).</summary>
    public sealed class MissionProgress
    {
        private readonly FreeFlightData _mission;
        private int _taskIndex;
        private bool[] _reached;

        public MissionProgress(FreeFlightData mission)
        {
            _mission = mission;
            foreach (var task in mission.tasks) GoalsTotal += mission.GoalCount(task);
            StartTask(0);
        }

        public bool IsComplete => _taskIndex >= _mission.tasks.Count;
        public FlightTask Current => IsComplete ? null : _mission.tasks[_taskIndex];
        /// <summary>Şu anki adımda yapılan / yapılacak hedef sayısı.</summary>
        public int Done { get; private set; }
        public int Total { get; private set; }
        /// <summary>Tüm görevde yapılan / yapılacak hedef sayısı.</summary>
        public int GoalsDone { get; private set; }
        public int GoalsTotal { get; }
        public float Fraction => GoalsTotal > 0 ? (float)GoalsDone / GoalsTotal : 0f;

        public bool IsReached(int point) => _reached[point];

        /// <summary>Uçak bu konumdayken şu anki adımın bir noktasına ulaştıysa işaretler.</summary>
        public bool TryReach(Vector3 position, out int point)
        {
            point = -1;
            var task = Current;
            if (task == null || !task.UsesPoints) return false;
            for (int i = 0; i < task.points.Count; i++)
            {
                if (_reached[i] || !task.IsReached(task.points[i], position)) continue;
                _reached[i] = true;
                point = i;
                CompleteGoal();
                return true;
            }
            return false;
        }

        /// <summary>Sıradaki halkadan geçildi.</summary>
        public void PassGate()
        {
            if (Current != null && Current.type == FlightTaskType.Gates) CompleteGoal();
        }

        /// <summary>Bu piste inmek görevi ilerletir mi.</summary>
        public bool CanLandAt(string runwayId) =>
            !IsComplete && (_mission.freeRoam || Current.AcceptsRunway(runwayId));

        /// <summary>İniş tamamlandı. Gezintide kalan balonlar beklenmez, görev biter.</summary>
        public void Land()
        {
            if (IsComplete) return;
            if (Current.type == FlightTaskType.Land) CompleteGoal();
            else if (_mission.freeRoam) _taskIndex = _mission.tasks.Count;
        }

        private void CompleteGoal()
        {
            Done++;
            GoalsDone++;
            if (Done >= Total) StartTask(_taskIndex + 1);
        }

        private void StartTask(int index)
        {
            _taskIndex = index;
            // Hedefi olmayan adım takılmaya yol açmasın.
            while (!IsComplete && _mission.GoalCount(Current) == 0) _taskIndex++;
            Done = 0;
            Total = IsComplete ? 0 : _mission.GoalCount(Current);
            _reached = IsComplete ? System.Array.Empty<bool>() : new bool[Current.points.Count];
        }
    }
}
