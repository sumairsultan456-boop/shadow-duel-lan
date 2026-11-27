using ProjectCypher.Combat;

namespace ProjectCypher.Presentation
{
    /// <summary>
    /// Clean animation interface so temporary placeholder views can be swapped
    /// for authorized skeletal rigs/animations in Phase 4 without changing combat logic.
    /// </summary>
    public interface IFighterAnimator
    {
        void SyncFromState(FighterState state);
        void TriggerHitFlash(bool blocked);
    }
}
