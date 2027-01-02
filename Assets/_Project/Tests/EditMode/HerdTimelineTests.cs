using System.Collections.Generic;
using System.Linq;
using Game.Core;
using Game.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>A client has to see the server's creatures exactly, also when messages get lost.</summary>
    public sealed class HerdTimelineTests
    {
        private const float DeltaTime = 0.02f;
        private const uint Start = 1000;

        private CreatureTuning tuning;
        private List<CreatureState> walked;

        /// <summary>A creature that walks around a bend, shoots a volley, stomps and staggers.</summary>
        [SetUp]
        public void Walk()
        {
            tuning = new CreatureTuning();
            walked = new List<CreatureState>();
            CreatureState state = CreatureState.At(new Vector3(3f, 0f, 5f), 350f, tuning);
            for (int i = 0; i < 500; i++)
            {
                walked.Add(state);
                Vector3 way = Quaternion.Euler(0f, 350f + i * 0.4f, 0f) * Vector3.forward;
                var command = new CreatureCommand { Move = way, Facing = way, Target = new Vector3(i * 0.1f, 1f, 40f) };
                command.Attack = i == 60 ? CreatureAttack.Spit : i == 260 ? CreatureAttack.Stomp : CreatureAttack.None;
                if (i == 400)
                {
                    CreatureMotor.Damage(ref state, 1, tuning.EmberHealth, tuning);
                }

                state = CreatureMotor.Step(state, command, tuning, DeltaTime);
            }
        }

        [Test]
        public void EveryRecordedStep_ComesBackUnchanged()
        {
            HerdTimeline timeline = Record(_ => true, 250);
            for (int i = 0; i < 250; i++)
            {
                Assert.That(timeline.At(0, Start + (uint)i), Is.EqualTo(walked[i]));
            }
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(5)]
        public void LostSteps_KeepEveryLandingInItsStepAndThePlaceWithinTwoCentimetres(int every)
        {
            for (int offset = 0; offset < every; offset++)
            {
                HerdTimeline timeline = Record(i => i % every == offset, 500);
                for (int i = 500 - 250; i < 495; i++)
                {
                    CreatureState expected = walked[i];
                    CreatureState found = timeline.At(0, Start + (uint)i);
                    string where = $"step {i}, every {every}, offset {offset}";
                    Assert.That(Vector3.Distance(found.Position, expected.Position), Is.LessThan(0.02f), where);
                    Assert.That(Lands(timeline.At(0, Start + (uint)i - 1), found), Is.EqualTo(Lands(walked[i - 1], expected)), where);
                }
            }
        }

        [Test]
        public void EveryoneFindsTheSameShots()
        {
            EmberShot[] complete = Record(_ => true, 250).Shots.ToArray();
            EmberShot[] withLosses = Record(i => i % 4 == 1, 250).Shots.ToArray();
            Assert.That(complete.Length, Is.EqualTo(tuning.SpitShots));
            Assert.That(withLosses.Select(shot => shot.Tick), Is.EqualTo(complete.Select(shot => shot.Tick)));
            Assert.That(withLosses.Select(shot => shot.Bolt.Id), Is.EqualTo(complete.Select(shot => shot.Bolt.Id)));
            for (int i = 0; i < complete.Length; i++)
            {
                Assert.That(Vector3.Angle(withLosses[i].Bolt.Velocity, complete[i].Bolt.Velocity), Is.LessThan(0.2f));
            }
        }

        [Test]
        public void StepsThatHaveNotArrived_ContinueTheWalk()
        {
            HerdTimeline timeline = Record(_ => true, 50);
            Assert.That(timeline.Newest, Is.EqualTo(Start + 49));
            Vector3 guessed = timeline.At(0, Start + 54).Position;
            Assert.That(Vector3.Distance(guessed, walked[54].Position), Is.LessThan(0.1f));
            Assert.That(Vector3.Distance(walked[49].Position, walked[54].Position), Is.GreaterThan(0.3f), "It should have walked on.");
        }

        [Test]
        public void ANewHerd_IsNotBlendedWithTheOldOne()
        {
            var timeline = new HerdTimeline(1, tuning, DeltaTime);
            CreatureState dead = CreatureState.At(Vector3.zero, 0f, tuning);
            dead.Mode = CreatureMode.Dead;
            timeline.Record(0, Start, 1, dead);
            timeline.Record(0, Start + 4, 2, CreatureState.At(Vector3.right * 200f, 0f, tuning));
            Assert.That(timeline.At(0, Start + 3).Position, Is.EqualTo(Vector3.zero));
            Assert.That(timeline.At(0, Start + 3).Alive, Is.False);
            Assert.That(timeline.HerdAt(0, Start + 3), Is.EqualTo(1));
            Assert.That(timeline.At(0, Start + 4).Alive, Is.True);
        }

        [Test]
        public void AfterALongSilence_NothingIsMadeUp()
        {
            var timeline = new HerdTimeline(1, tuning, DeltaTime);
            timeline.Record(0, Start, 1, CreatureState.At(Vector3.zero, 0f, tuning));
            timeline.Record(0, Start + 5000, 1, CreatureState.At(Vector3.right * 200f, 0f, tuning));
            Assert.That(timeline.First, Is.EqualTo(Start + 5000));
            Assert.That(timeline.At(0, Start + 4000).Position, Is.EqualTo(Vector3.right * 200f));
        }

        private HerdTimeline Record(System.Func<int, bool> arrives, int steps)
        {
            var timeline = new HerdTimeline(1, tuning, DeltaTime);
            for (int i = 0; i < steps; i++)
            {
                if (arrives(i))
                {
                    timeline.Record(0, Start + (uint)i, 1, walked[i]);
                }
            }

            return timeline;
        }

        private bool Lands(CreatureState previous, CreatureState current)
        {
            return CreatureMotor.Lands(previous, current, tuning);
        }
    }
}
