using System;

namespace GameProgrammingI_FinalProject
{
    public enum MissionResult
    {
        InProgress,
        Failure,
        Partial,
        Success,
        FullSuccess
    }

    public enum PlayerFate
    {
        Escaped,
        LeftBehind,
        Died
    }

    /// <summary>
    /// The mission rules: the evac countdown, calling the evac early, triggering the final holdout,
    /// and scoring the result. It reads the world's state but doesn't draw or spawn anything:
    /// when the holdout starts it just raises HoldoutBegan and lets whoever cares react.
    /// </summary>
    public class MissionManager
    {

        private readonly GameWorld world;
        private float evacAt;

        public event Action HoldoutBegan;

        public MissionResult Result { get; private set; } = MissionResult.InProgress;
        public PlayerFate Fate { get; private set; }
        public float ElapsedTime { get; private set; }
        public bool HoldoutStarted { get; private set; }
        public bool HasStarted { get; private set; }
        public bool EvacCalledEarly { get; private set; }

        public bool IsOver => (this.Result != MissionResult.InProgress);
        public bool HoldoutActive => (this.HoldoutStarted && !this.IsOver);
        public float TimeLeft => Math.Max(0f, (this.evacAt - this.ElapsedTime));

        public MissionManager(GameWorld world)
        {
            this.world = world ?? throw new ArgumentNullException(nameof(world));
        }

        public void Reset()
        {
            this.Result = MissionResult.InProgress;
            this.Fate = PlayerFate.Escaped;
            this.ElapsedTime = 0f;
            this.evacAt = this.world.Settings.TimeLimit;
            this.EvacCalledEarly = false;
            this.HoldoutStarted = false;
            this.HasStarted = false;
        }

        public void Update(float dt)
        {
            if (this.IsOver || !this.HasStarted)
            {
                return;
            }

            this.ElapsedTime += dt;

            // dying ends the mission right away
            if (this.world.Player.IsDeadStatus)
            {
                this.End(PlayerFate.Died);
                return;
            }

            // Every survivor found and safely in camp: skip ahead to the final holdout window.
            if
            (
                (!this.EvacCalledEarly)
                && (this.world.TotalSurvivors > 0)
                && (this.world.SurvivorsFound >= this.world.TotalSurvivors)
                && (this.world.SurvivorsFollowing == 0)
            )
            {
                this.EvacCalledEarly = true;

                if (this.TimeLeft > this.world.Settings.HoldoutTime)
                {
                    this.evacAt = (this.ElapsedTime + this.world.Settings.HoldoutTime);
                }
            }

            // The final holdout window: the horde comes.
            if ((!this.HoldoutStarted) && (this.TimeLeft <= this.world.Settings.HoldoutTime))
            {
                this.HoldoutStarted = true;
                this.HoldoutBegan?.Invoke();
            }

            // the helicopter leaves
            if (this.TimeLeft <= 0f)
            {
                this.End(this.world.Camp.Contains(this.world.Player.Location) ? PlayerFate.Escaped : PlayerFate.LeftBehind);
            }
        }

        public void StartClock()
        {
            if (!this.HasStarted && !this.IsOver)
            {
                this.HasStarted = true;
                this.world.StartMissionThreats();
            }
        }

        private void End(PlayerFate fate)
        {
            this.Fate = fate;

            bool escaped = (fate == PlayerFate.Escaped);
            int rescued = this.world.SurvivorsRescued;
            int total = this.world.TotalSurvivors;

            if ((escaped) && (total > 0) && (rescued == total))
            {
                this.Result = MissionResult.FullSuccess;
            }
            else if ((escaped) && (rescued > 0) && ((rescued * 2) >= total))
            {
                this.Result = MissionResult.Success;
            }
            else if (rescued > 0)
            {
                this.Result = MissionResult.Partial;
            }
            else
            {
                this.Result = MissionResult.Failure;
            }
        }
    }
}