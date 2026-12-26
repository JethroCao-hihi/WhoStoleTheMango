namespace GardenOwnerAI
{
    public enum OwnerStateId
    {
        Idle = 0,
        Patrol = 1,
        Investigate = 2,
        Chase = 3,
        Attack = 4,
        ReturnToPatrol = 5,
        CaptureThief = 6,
        CarryToTree = 7,
        Stunned = 8
    }

    public abstract class OwnerState
    {
        protected readonly OwnerAI AI;
        public abstract OwnerStateId Id { get; }

        protected OwnerState(OwnerAI ai) => AI = ai;

        public virtual void Enter() { }
        public abstract void Tick(float deltaTime);
        public virtual void Exit() { }
    }
}
