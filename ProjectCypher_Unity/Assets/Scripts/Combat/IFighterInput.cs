namespace ProjectCypher.Combat
{
    /// <summary>
    /// Abstraction layer decoupling fighter control from combat simulation.
    /// Local touch, keyboard debug, AI, or remote LAN inputs all implement this interface.
    /// </summary>
    public interface IFighterInput
    {
        FighterInputFrame SampleInput(uint currentTick);
        void ResetBuffer();
    }
}
