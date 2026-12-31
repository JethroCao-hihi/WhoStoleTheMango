using UnityEngine;

namespace MangoThiefAI
{
    /// <summary>
    /// Thief walks to the cart, unloads all mangoes, then resumes searching.
    /// </summary>
    public sealed class ThiefDeliverState : ThiefState
    {
        private float retryTimer;
        private const float RetryInterval = 2f;

        public override ThiefStateId Id => ThiefStateId.Deliver;
        public ThiefDeliverState(ThiefAI ai) : base(ai) { }

        public override void Enter()
        {
            retryTimer = 0f;
            TryNavigate();
        }

        public override void Tick(float deltaTime)
        {
            if (AI.cartTarget == null)
            {
                // No cart assigned — just unload and go back
                Unload();
                return;
            }

            switch (AI.Motor.Status)
            {
                case ThiefMoveStatus.Arrived:
                    Unload();
                    break;

                case ThiefMoveStatus.Failed:
                case ThiefMoveStatus.None:
                    // Navigation failed or not started — retry periodically
                    retryTimer += deltaTime;
                    if (retryTimer >= RetryInterval)
                    {
                        retryTimer = 0f;
                        if (!TryNavigate())
                        {
                            // Cannot path to cart — give up and search again
                            Debug.LogWarning("[ThiefAI] Cannot navigate to cart, skipping delivery.", AI);
                            Unload();
                        }
                    }
                    break;

                // case ThiefMoveStatus.Moving: keep waiting
            }
        }

        private bool TryNavigate()
        {
            if (AI.cartTarget == null) return false;
            return AI.Navigate(AI.cartTarget.position, false);
        }

        private void Unload()
        {
            AI.Inventory.Clear();
            AI.ResetDeliveryCounters();
            if (AI.logStateChanges)
                Debug.Log("[ThiefAI] Delivered mangoes to cart.", AI);
            AI.EnterState(ThiefStateId.SearchMango);
        }
    }
}

