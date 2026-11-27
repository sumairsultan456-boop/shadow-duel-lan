using System;
using ProjectCypher.Core;

namespace ProjectCypher.Combat
{
    public class RoundManager
    {
        public MatchPhase Phase { get; set; } = MatchPhase.WaitingForPlayers;
        public int CurrentRound { get; private set; } = 1;
        public float RoundTimer { get; private set; } = MatchConfig.RoundDurationSeconds;
        public float PhaseTimer { get; private set; }
        public int LastRoundWinner { get; private set; } = -1;
        public int MatchWinner { get; private set; } = -1;

        public event Action<int> OnRoundStarted;
        public event Action<int> OnRoundEnded;
        public event Action<int> OnMatchEnded;

        public void StartNewMatch(CombatSimulation sim)
        {
            CurrentRound = 1;
            MatchWinner = -1;
            LastRoundWinner = -1;
            sim.Fighters[0].RoundsWon = 0;
            sim.Fighters[1].RoundsWon = 0;
            BeginRoundIntro(sim);
        }

        public void BeginRoundIntro(CombatSimulation sim)
        {
            sim.ResetRound();
            RoundTimer = MatchConfig.RoundDurationSeconds;
            Phase = MatchPhase.RoundIntro;
            PhaseTimer = MatchConfig.RoundIntroSeconds;
            OnRoundStarted?.Invoke(CurrentRound);
        }

        public void SetFromSnapshot(byte round, float timer, MatchPhase phase, sbyte lastWin, sbyte matchWin)
        {
            int prevRound = CurrentRound;
            MatchPhase prevPhase = Phase;

            CurrentRound = round;
            RoundTimer = timer;
            Phase = phase;
            LastRoundWinner = lastWin;
            MatchWinner = matchWin;

            if ((prevPhase != MatchPhase.RoundIntro && phase == MatchPhase.RoundIntro) ||
                (prevRound != round && (phase == MatchPhase.RoundIntro || phase == MatchPhase.Fighting)))
            {
                OnRoundStarted?.Invoke(CurrentRound);
            }

            if (prevPhase != MatchPhase.RoundEnd && phase == MatchPhase.RoundEnd)
            {
                OnRoundEnded?.Invoke(LastRoundWinner);
            }

            if (prevPhase != MatchPhase.MatchEnd && phase == MatchPhase.MatchEnd)
            {
                OnMatchEnded?.Invoke(MatchWinner);
            }
        }

        public void Tick(CombatSimulation sim, float dt)
        {
            switch (Phase)
            {
                case MatchPhase.RoundIntro:
                    PhaseTimer -= dt;
                    if (PhaseTimer <= 0f)
                        Phase = MatchPhase.Fighting;
                    break;

                case MatchPhase.Fighting:
                    RoundTimer -= dt;
                    var f0 = sim.Fighters[0];
                    var f1 = sim.Fighters[1];

                    if (!f0.IsAlive || !f1.IsAlive || RoundTimer <= 0f)
                    {
                        RoundTimer = Math.Max(0f, RoundTimer);
                        ResolveRound(sim);
                    }
                    break;

                case MatchPhase.RoundEnd:
                    PhaseTimer -= dt;
                    if (PhaseTimer <= 0f)
                    {
                        if (MatchWinner >= 0)
                        {
                            Phase = MatchPhase.MatchEnd;
                            OnMatchEnded?.Invoke(MatchWinner);
                        }
                        else
                        {
                            CurrentRound++;
                            BeginRoundIntro(sim);
                        }
                    }
                    break;
            }
        }

        private void ResolveRound(CombatSimulation sim)
        {
            var f0 = sim.Fighters[0];
            var f1 = sim.Fighters[1];

            if (f0.Health > f1.Health)
            {
                LastRoundWinner = 0;
                f0.RoundsWon++;
                f0.ActionState = FighterActionState.Victory;
                f1.ActionState = FighterActionState.Defeat;
            }
            else if (f1.Health > f0.Health)
            {
                LastRoundWinner = 1;
                f1.RoundsWon++;
                f1.ActionState = FighterActionState.Victory;
                f0.ActionState = FighterActionState.Defeat;
            }
            else
            {
                LastRoundWinner = -1;
            }

            if (f0.RoundsWon >= MatchConfig.RoundsToWinMatch) MatchWinner = 0;
            else if (f1.RoundsWon >= MatchConfig.RoundsToWinMatch) MatchWinner = 1;

            Phase = MatchPhase.RoundEnd;
            PhaseTimer = MatchConfig.RoundEndSeconds;
            OnRoundEnded?.Invoke(LastRoundWinner);
        }
    }
}
