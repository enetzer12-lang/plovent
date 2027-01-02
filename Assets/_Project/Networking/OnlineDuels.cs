using System.Collections.Generic;
using Game.Core;
using Game.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace Game.Networking
{
    /// <summary>
    /// Players hurting one another. Only the server decides. It looks up where the attacker saw the others, and
    /// the victim takes the hit in their own step, so that nothing else ever changes a player. The attacker's
    /// client shows sparks at once, and learns everything else from the states.
    /// </summary>
    public sealed class OnlineDuels
    {
        /// <summary>How long after our own hit a knockout still counts as ours, in seconds.</summary>
        private const float ClaimTime = 1f;

        private readonly PlayerSimulation players;
        private readonly CreatureSimulation creatures;
        private readonly OnlineHerd herd;
        private readonly List<NetworkedPlayer> others = new();
        private readonly List<Vector3> places = new();

        // Only for showing it on a client.
        private uint strikeClaimed;
        private NetworkedPlayer claimed;
        private float claimedAt;

        internal OnlineDuels(PlayerSimulation players, CreatureSimulation creatures, OnlineHerd herd)
        {
            this.players = players;
            this.creatures = creatures;
            this.herd = herd;
        }

        internal void Clear()
        {
            strikeClaimed = 0;
            claimed = null;
        }

        /// <summary>Lets a striking player hit another one. Call it after they had the chance to hit a weak point.</summary>
        /// <returns>True if sparks should fly at the given place.</returns>
        internal bool Strike(NetworkedPlayer self, ref PlayerState player, in PlayerState previous, uint tick, out Vector3 place)
        {
            place = default;
            CreatureTuning own = creatures.TuningOf(player);
            uint swing = (uint)Mathf.CeilToInt(own.StrikeTime / OnlineHerd.TickTime);
            bool alreadyShown = !self.IsServer && strikeClaimed != 0 && tick < strikeClaimed + swing;
            if (alreadyShown || !CreatureCombat.CanHit(player, own) || !Look(self, player, tick))
            {
                return false;
            }

            int struck = PlayerCombat.FindStruck(player, previous, places, own, players.Tuning, players.World);
            if (struck < 0)
            {
                return false;
            }

            place = places[struck] + Vector3.up * players.Tuning.ChestHeight;
            if (self.IsServer)
            {
                player.StrikeSpent = true;
                player.DartsUsed = CreatureCombat.Refill(player.DartsUsed, own);
                others[struck].Blows.Add(new Blow
                {
                    Attacker = self.NetworkId,
                    Damage = PlayerCombat.StrikeDamage(player.Velocity.magnitude, own),
                    Push = PlayerCombat.Push(player.Position, places[struck], own),
                });
            }
            else
            {
                strikeClaimed = tick;
                Claim(self, others[struck], tick, "strike");
            }

            return true;
        }

        /// <summary>Ends a dart at the first player on its way.</summary>
        /// <returns>True if it hit one.</returns>
        internal bool Shoot(NetworkedPlayer self, in PlayerState player, in PlayerState previous, uint tick, ref DartShot shot)
        {
            if (!Look(self, player, tick))
            {
                return false;
            }

            Vector3 from = PlayerMotor.Chest(previous, players.Tuning);
            Vector3 direction = shot.Direction;
            float distance = Vector3.Distance(from, shot.End);
            int struck = -1;
            for (int i = 0; i < places.Count; i++)
            {
                struck = PlayerCombat.IsAhead(from, direction, places[i], creatures.Tuning, players.Tuning, ref distance) ? i : struck;
            }

            if (struck < 0)
            {
                return false;
            }

            shot.End = from + direction * distance;
            shot.Creature = shot.Ember = -1;
            shot.Blocked = false;
            if (self.IsServer)
            {
                others[struck].Blows.Add(new Blow
                {
                    Attacker = self.NetworkId, IsDart = true, Damage = creatures.TuningOf(player).DartDamage,
                });
            }
            else
            {
                Claim(self, others[struck], tick, "dart");
            }

            return true;
        }

        /// <summary>Server only: what others did to this player since their last step.</summary>
        internal void Suffer(NetworkedPlayer self, ref PlayerState player, ref PlayerState previous, uint tick)
        {
            CreatureTuning shared = creatures.Tuning;
            foreach (Blow blow in self.Blows)
            {
                if (PlayerCombat.IsFresh(player, shared) || (!blow.IsDart && CreatureCombat.IsSpared(player, shared)))
                {
                    Log($"{tick} {blow.Attacker} hit {self.NetworkId} with a {(blow.IsDart ? "dart" : "strike")}, spared");
                    continue;
                }

                bool knockedOut = blow.IsDart
                    ? PlayerCombat.Sting(ref player, blow.Damage, creatures.TuningOf(player))
                    : CreatureCombat.Hurt(ref player, blow.Push, blow.Damage, creatures.TuningOf(player));
                Log($"{tick} {blow.Attacker} hit {self.NetworkId} with a {(blow.IsDart ? "dart" : "strike")}, "
                    + $"{player.Damage:0} damage{(knockedOut ? ", knocked out" : "")}");
                if (knockedOut)
                {
                    player = previous = PlayerCombat.Return(self.SpawnPoint, shared);
                    self.Trail.Clear();
                    NetworkSession.Active.Match.KnockedOut(blow.Attacker);
                }
            }

            self.Blows.Clear();
        }

        /// <summary>
        /// Client only: finds the hits that the server decided in the states of the players, so nobody has to
        /// send them. Call it once per frame, before the events are raised.
        /// </summary>
        internal void Show(List<CombatEvent> noted)
        {
            SimulatedPlayer own = null;
            foreach (NetworkedPlayer player in NetworkSession.Active.OnlinePlayers)
            {
                own = player.IsOwn ? player.Shown : own;
            }

            foreach (NetworkedPlayer player in NetworkSession.Active.OnlinePlayers)
            {
                PlayerState state = player.State;
                bool fresh = PlayerCombat.IsFresh(state, creatures.Tuning);

                // The start of a match gives everyone the same truce as a knockout.
                bool knockedOut = fresh && !player.FreshSeen && !NetworkSession.Active.Match.HasJustStarted;
                bool hurt = state.Damage > player.DamageSeen;
                player.FreshSeen = fresh;
                player.DamageSeen = state.Damage;
                if (player.IsOwn && (knockedOut || hurt) && own != null && !Knows(noted, own))
                {
                    noted.Add(new CombatEvent(knockedOut ? CombatEventKind.PlayerKnockedOut : CombatEventKind.PlayerHurt,
                        state.Position, own));
                }
                else if (knockedOut && player == claimed && Time.time - claimedAt < ClaimTime)
                {
                    claimed = null;
                    noted.Add(new CombatEvent(CombatEventKind.PlayerDefeated, state.Position, own));
                }
            }
        }

        /// <summary>Hits by creatures are predicted, so the HUD hears of them from there.</summary>
        private static bool Knows(List<CombatEvent> noted, SimulatedPlayer own)
        {
            return noted.Exists(happened => happened.Player == own
                && happened.Kind is CombatEventKind.PlayerHurt or CombatEventKind.PlayerKnockedOut);
        }

        /// <summary>Finds where this player sees the others in this step.</summary>
        /// <returns>False if there is nobody to hit, or nothing new to show on a client.</returns>
        private bool Look(NetworkedPlayer self, in PlayerState player, uint tick)
        {
            others.Clear();
            places.Clear();
            if (PlayerCombat.IsFresh(player, creatures.Tuning) || (!self.IsServer && !Netcode.Time.IsFirstTimeFullyPredictingTick))
            {
                return false;
            }

            uint seen = self.IsServer ? tick - System.Math.Min(self.ViewDelay, PlayerTrail.Longest) : tick;
            foreach (NetworkedPlayer other in NetworkSession.Active.OnlinePlayers)
            {
                if (other == self || PlayerCombat.IsFresh(other.State, creatures.Tuning))
                {
                    continue;
                }

                if (!self.IsServer && other.Shown != null)
                {
                    others.Add(other);
                    places.Add(other.Shown.Current.Position);
                }
                else if (self.IsServer && other.Trail.TryRecall(seen, out PlayerState then))
                {
                    others.Add(other);
                    places.Add(then.Position + herd.ShiftWithCreature(ref then, then.Position, seen, 1f, tick, 1f));
                }
            }

            return others.Count > 0;
        }

        private void Claim(NetworkedPlayer self, NetworkedPlayer other, uint tick, string weapon)
        {
            claimed = other;
            claimedAt = Time.time;
            Log($"{tick} {self.NetworkId} saw a {weapon} hit {other.NetworkId}");
        }

        /// <summary>For comparing what a client saw with what the server decided.</summary>
        [System.Diagnostics.Conditional("DEVELOPMENT_BUILD"), System.Diagnostics.Conditional("UNITY_EDITOR")]
        private static void Log(string text) => Debug.Log($"[Duel] {text}");
    }

    /// <summary>A hit that waits for the victim's next step.</summary>
    internal struct Blow
    {
        public int Attacker;
        public bool IsDart;
        public float Damage;
        public Vector3 Push;
    }
}
