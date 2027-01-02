using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>A bolt as the herd fired it. It flies straight, so its whole path is known from the start.</summary>
    public sealed class EmberShot
    {
        internal EmberShot(uint tick, in EmberBolt bolt)
        {
            Tick = tick;
            Bolt = bolt;
        }

        /// <summary>The step in which it left the creature's head.</summary>
        public uint Tick { get; }
        public EmberBolt Bolt { get; }
    }

    /// <summary>
    /// What every creature does in every step, from the recent past to a little ahead of now. The server
    /// decides ahead and sends the newest step, so everyone can look up the same creature for the same step.
    /// </summary>
    public sealed class HerdTimeline
    {
        public const int Kept = 256;

        /// <summary>Lost messages leave holes of a few steps. After a longer one, the track starts again.</summary>
        private const uint LongestGap = 50;

        /// <summary>How far to continue a creature's walk when its next steps have not arrived yet.</summary>
        private const uint LongestGuess = 25;

        private sealed class Track
        {
            public readonly CreatureState[] States = new CreatureState[Kept];
            public readonly int[] Herds = new int[Kept];
            public uint First;
            public uint Newest;
        }

        private readonly Track[] tracks;
        private readonly CreatureTuning tuning;
        private readonly float deltaTime;
        private readonly List<EmberShot> shots = new();

        public HerdTimeline(int creatures, CreatureTuning tuning, float deltaTime)
        {
            tracks = new Track[creatures];
            this.tuning = tuning;
            this.deltaTime = deltaTime;
            Clear();
        }

        public int Count => tracks.Length;
        public IReadOnlyList<EmberShot> Shots => shots;

        /// <summary>The newest step that is known for every creature, or 0 while one is still missing.</summary>
        public uint Newest
        {
            get
            {
                uint newest = tracks.Length > 0 ? uint.MaxValue : 0;
                foreach (Track track in tracks)
                {
                    newest = track.Newest < newest ? track.Newest : newest;
                }

                return newest;
            }
        }

        /// <summary>The first step that is known for every creature.</summary>
        public uint First
        {
            get
            {
                uint first = 0;
                foreach (Track track in tracks)
                {
                    first = track.First > first ? track.First : first;
                }

                return first;
            }
        }

        public void Clear()
        {
            for (int i = 0; i < tracks.Length; i++)
            {
                tracks[i] = new Track();
            }

            shots.Clear();
        }

        /// <summary>Adds the newest step of one creature and fills a hole before it. Older steps are ignored.</summary>
        /// <param name="herd">Counts the herds, because a new one starts somewhere else.</param>
        public void Record(int creature, uint tick, int herd, in CreatureState state)
        {
            Track track = tracks[creature];
            if (track.Newest != 0 && tick <= track.Newest)
            {
                return;
            }

            if (track.Newest == 0 || tick - track.Newest > LongestGap)
            {
                track.First = tick;
            }
            else
            {
                uint before = track.Newest;
                CreatureState from = track.States[before % Kept];
                bool sameHerd = track.Herds[before % Kept] == herd;
                for (uint missing = before + 1; missing < tick; missing++)
                {
                    Write(track, missing, track.Herds[before % Kept],
                        sameHerd ? Between(from, before, state, tick, missing) : from);
                    NoteShot(creature, missing);
                }
            }

            Write(track, tick, herd, state);
            NoteShot(creature, tick);
        }

        /// <summary>A creature in any step. Steps that have not arrived yet are a guess.</summary>
        public CreatureState At(int creature, uint tick)
        {
            Track track = tracks[creature];
            if (track.Newest == 0)
            {
                return new CreatureState { Mode = CreatureMode.Dead };
            }

            if (tick > track.Newest)
            {
                return Guess(track.States[track.Newest % Kept], tick - track.Newest);
            }

            return track.States[(tick < Oldest(track) ? Oldest(track) : tick) % Kept];
        }

        /// <summary>Which herd the creature belongs to in this step.</summary>
        public int HerdAt(int creature, uint tick)
        {
            Track track = tracks[creature];
            uint known = tick > track.Newest ? track.Newest : tick < Oldest(track) ? Oldest(track) : tick;
            return track.Herds[known % Kept];
        }

        public void CopyTo(CreatureState[] herd, uint tick)
        {
            for (int i = 0; i < tracks.Length; i++)
            {
                herd[i] = At(i, tick);
            }
        }

        private static uint Oldest(Track track)
        {
            return track.Newest - track.First < Kept ? track.First : track.Newest - Kept + 1;
        }

        private static void Write(Track track, uint tick, int herd, in CreatureState state)
        {
            track.States[tick % Kept] = state;
            track.Herds[tick % Kept] = herd;
            track.Newest = tick;
        }

        /// <summary>Everyone finds the same shots in the same steps, so nobody has to send them.</summary>
        private void NoteShot(int creature, uint tick)
        {
            Track track = tracks[creature];
            shots.RemoveAll(shot => shot.Tick + Kept < tick);
            if (tick == track.First)
            {
                return;
            }

            CreatureState state = track.States[tick % Kept];
            if (state.Mode is CreatureMode.Spit or CreatureMode.Spiral
                && CreatureMotor.Lands(track.States[(tick - 1) % Kept], state, tuning))
            {
                int id = unchecked((int)(tick * (uint)tracks.Length) + creature);
                shots.Add(new EmberShot(tick, CreatureCombat.Fire(state, id, tuning)));
            }
        }

        private CreatureState Guess(CreatureState state, uint steps)
        {
            var onwards = new CreatureCommand { Move = state.Velocity / tuning.GaitOf(state.Kind).HuntSpeed, Target = state.Target };
            if (state.Mode == CreatureMode.Charge && state.Velocity == Vector3.zero)
            {
                // It still winds up. Without a direction, the charge would end before it began.
                onwards.Move = state.Rotation * Vector3.forward;
            }

            for (uint i = 0; i < steps && i < LongestGuess; i++)
            {
                state = CreatureMotor.Step(state, onwards, tuning, deltaTime);
            }

            return state;
        }

        /// <summary>
        /// A step that got lost, from the known ones around it. The mode and its time come out exactly as on
        /// the server, because they decide when an attack lands.
        /// </summary>
        private CreatureState Between(in CreatureState from, uint fromTick, in CreatureState to, uint toTick, uint tick)
        {
            uint modeTicks = (uint)Mathf.RoundToInt(to.ModeTime / deltaTime);
            bool sameMode = from.Mode == to.Mode && modeTicks >= toTick - fromTick;
            bool started = !sameMode && modeTicks >= toTick - tick;
            CreatureState state = started ? to : from;
            uint counted = started ? tick - (toTick - modeTicks) : tick - fromTick;
            state.ModeTime = started ? 0f : from.ModeTime;
            for (uint i = 0; i < counted; i++)
            {
                // Adding up step by step rounds in the same way as the simulation does.
                state.ModeTime += deltaTime;
            }

            float part = (tick - fromTick) / (float)(toTick - fromTick);
            state.Position = Vector3.Lerp(from.Position, to.Position, part);
            state.Velocity = Vector3.Lerp(from.Velocity, to.Velocity, part);
            state.Yaw = Mathf.Repeat(Mathf.LerpAngle(from.Yaw, to.Yaw, part), 360f);
            state.Stride = Mathf.Lerp(from.Stride, to.Stride, part);
            state.Target = Vector3.Lerp(from.Target, to.Target, part);
            state.Drop = Mathf.Lerp(from.Drop, to.Drop, part);
            return state;
        }
    }
}
