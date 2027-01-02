using System.Collections.Generic;
using Game.Networking;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>Plays whole matches without a network or a scene.</summary>
    public sealed class MatchRulesTests
    {
        private const int Rate = 50;

        private sealed class World : IMatchWorld
        {
            public readonly List<int> In = new() { 1, 2 };
            public readonly HashSet<int> OnTower = new();
            public readonly HashSet<int> Dead = new();

            public IReadOnlyList<int> Players => In;
            public int TowerCount { get; set; } = 3;
            public int CreatureCount { get; set; } = 5;
            public bool IsOnTower(int player, int tower) => OnTower.Contains(player);
            public bool IsAlive(int creature) => !Dead.Contains(creature);
        }

        private MatchTuning tuning;
        private World world;
        private MatchRules rules;
        private uint tick;

        [SetUp]
        public void Prepare()
        {
            tuning = new MatchTuning();
            world = new World();
            rules = new MatchRules(tuning, world, Rate, 7);
            tick = 1000;
        }

        [Test]
        public void OnePlayerAlone_WaitsForAnother()
        {
            world.In.Remove(2);
            Run(60f);
            Assert.That(rules.State.Phase, Is.EqualTo(MatchPhase.Waiting));

            world.In.Add(2);
            Run(1f);
            Assert.That(rules.State.Phase, Is.EqualTo(MatchPhase.Starting));
            Run(tuning.FirstStartSeconds);
            Assert.That(rules.State.Phase, Is.EqualTo(MatchPhase.Playing));
        }

        [Test]
        public void TheStart_IsKnownInAdvance()
        {
            Run(1f);
            uint announced = rules.State.Starts;
            Assert.That(announced, Is.GreaterThan(tick));
            RunUntil(MatchPhase.Playing);
            Assert.That(rules.State.Starts, Is.EqualTo(announced));
            Assert.That(tick, Is.EqualTo(announced));
        }

        [Test]
        public void HoldingATowerAlone_PaysForEverySecond()
        {
            RunUntil(ObjectiveKind.Tower);
            world.OnTower.Add(1);
            Run(10f);
            Assert.That(rules.PointsOf(1), Is.EqualTo(10 * tuning.TowerPointsPerSecond));
            Assert.That(rules.State.Holder, Is.EqualTo(1));

            RunWhile(ObjectiveKind.Tower);
            Assert.That(rules.PointsOf(1), Is.EqualTo(Mathf.RoundToInt(tuning.ObjectiveSeconds) * tuning.TowerPointsPerSecond));
            Run(5f);
            Assert.That(rules.PointsOf(1), Is.EqualTo(Mathf.RoundToInt(tuning.ObjectiveSeconds) * tuning.TowerPointsPerSecond),
                "A tower that is not lit pays nothing.");
        }

        [Test]
        public void CatchingUp_PaysTheSame()
        {
            RunUntil(ObjectiveKind.Tower);
            world.OnTower.Add(1);
            for (int i = 0; i < 10 * Rate / 4; i++)
            {
                tick += 4;
                rules.Step(tick, 4);
            }

            Assert.That(rules.PointsOf(1), Is.EqualTo(10 * tuning.TowerPointsPerSecond));
        }

        [Test]
        public void AContestedTower_PaysNobody()
        {
            RunUntil(ObjectiveKind.Tower);
            world.OnTower.UnionWith(new[] { 1, 2 });
            Run(10f);
            Assert.That(rules.State.Holder, Is.EqualTo(MatchState.Contested));
            Assert.That(rules.PointsOf(1) + rules.PointsOf(2), Is.Zero);

            world.OnTower.Remove(1);
            Run(2f);
            Assert.That(rules.PointsOf(2), Is.EqualTo(2 * tuning.TowerPointsPerSecond));
        }

        [Test]
        public void ObjectivesTakeTurns_WithBreaksBetweenThem()
        {
            RunUntil(ObjectiveKind.Tower);
            int first = rules.State.Target;
            RunUntil(ObjectiveKind.None);
            RunUntil(ObjectiveKind.Creature);
            RunUntil(ObjectiveKind.None);
            RunUntil(ObjectiveKind.Tower);
            Assert.That(rules.State.Target, Is.Not.EqualTo(first), "The same tower must not be lit twice in a row.");
        }

        [Test]
        public void TheLastHit_PaysMoreForTheMarkedCreature()
        {
            RunUntil(ObjectiveKind.Creature);
            int marked = rules.State.Target;
            rules.CreatureKilled(1, (marked + 1) % world.CreatureCount);
            Assert.That(rules.PointsOf(1), Is.EqualTo(tuning.CreaturePoints));
            Assert.That(rules.State.Objective, Is.EqualTo(ObjectiveKind.Creature));

            rules.CreatureKilled(2, marked);
            Assert.That(rules.PointsOf(2), Is.EqualTo(tuning.MarkedCreaturePoints));
            Assert.That(rules.State.Objective, Is.EqualTo(ObjectiveKind.None));
        }

        [Test]
        public void AKnockout_PaysTheAttacker_OnlyDuringAMatch()
        {
            Run(1f);
            rules.KnockedOut(1);
            Assert.That(rules.PointsOf(1), Is.Zero);

            RunUntil(MatchPhase.Playing);
            rules.KnockedOut(1);
            Assert.That(rules.PointsOf(1), Is.EqualTo(tuning.KnockoutPoints));

            rules.KnockedOut(9);
            Assert.That(rules.PointsOf(9), Is.Zero, "Someone who left gets nothing.");
        }

        [Test]
        public void WithoutLivingCreatures_AnotherTowerIsLit()
        {
            RunUntil(ObjectiveKind.Tower);
            world.Dead.UnionWith(new[] { 0, 1, 2, 3, 4 });
            RunUntil(ObjectiveKind.None);
            Run(tuning.BreakSeconds + 1f);
            Assert.That(rules.State.Objective, Is.EqualTo(ObjectiveKind.Tower));
        }

        [Test]
        public void ReachingTheTarget_EndsTheMatchAtOnce()
        {
            RunUntil(MatchPhase.Playing);
            while (rules.State.Phase == MatchPhase.Playing)
            {
                Assert.That(rules.PointsOf(2), Is.LessThan(tuning.TargetPoints));
                rules.CreatureKilled(2, 0);
            }

            Assert.That(rules.State.Winner, Is.EqualTo(2));
            Assert.That(rules.State.HasResult, Is.True);
            int final = rules.PointsOf(2);
            rules.CreatureKilled(1, 0);
            Assert.That(rules.PointsOf(1), Is.Zero, "After the end nobody scores.");
            Assert.That(final, Is.GreaterThanOrEqualTo(tuning.TargetPoints), "The result still shows the points.");

            RunUntil(MatchPhase.Playing);
            Assert.That(rules.PointsOf(2), Is.Zero);
            Assert.That(rules.State.Winner, Is.Zero);
        }

        [Test]
        public void WhenTheTimeIsUp_TheFirstToReachTheBestScoreWins()
        {
            RunUntil(MatchPhase.Playing);
            Assert.That(rules.State.Ends - rules.State.Starts, Is.EqualTo(tuning.MatchSeconds * Rate));
            rules.CreatureKilled(2, 0);
            Run(1f);
            rules.CreatureKilled(1, 0);
            RunUntil(MatchPhase.Starting);
            Assert.That(tick, Is.EqualTo(rules.State.Starts - tuning.ResultSeconds * Rate));
            Assert.That(rules.PointsOf(1), Is.EqualTo(rules.PointsOf(2)));
            Assert.That(rules.State.Winner, Is.EqualTo(2));
        }

        [Test]
        public void WithoutAnyPoints_NobodyWins()
        {
            RunUntil(MatchPhase.Playing);
            RunUntil(MatchPhase.Starting);
            Assert.That(rules.State.HasResult, Is.True);
            Assert.That(rules.State.Winner, Is.Zero);
        }

        [Test]
        public void LeavingAndComingBack_StartsFromZero()
        {
            world.In.Add(3);
            RunUntil(MatchPhase.Playing);
            rules.CreatureKilled(3, 0);
            world.In.Remove(3);
            Run(1f);
            world.In.Add(3);
            Run(1f);
            Assert.That(rules.State.Phase, Is.EqualTo(MatchPhase.Playing));
            Assert.That(rules.PointsOf(3), Is.Zero);
        }

        [Test]
        public void WhenOnlyOnePlayerIsLeft_TheMatchIsCalledOff()
        {
            RunUntil(MatchPhase.Playing);
            rules.CreatureKilled(1, 0);
            world.In.Remove(2);
            Run(1f);
            Assert.That(rules.State.Phase, Is.EqualTo(MatchPhase.Waiting));
            Assert.That(rules.PointsOf(1), Is.Zero);
        }

        [Test]
        public void ATower_IncludesWhoeverHangsBesideIt_ButNotTheStreet()
        {
            var tower = new TowerSite { Floor = new Vector3(10f, 20f, 30f), Radius = 5f, Height = 6f };
            Assert.That(tower.Contains(new Vector3(10f, 20f, 30f)), Is.True);
            Assert.That(tower.Contains(new Vector3(14.9f, 25f, 30f)), Is.True);
            Assert.That(tower.Contains(new Vector3(10f, 17.5f, 26f)), Is.True, "Hanging on the edge counts.");
            Assert.That(tower.Contains(new Vector3(15.1f, 20f, 30f)), Is.False);
            Assert.That(tower.Contains(new Vector3(10f, 0f, 30f)), Is.False);
            Assert.That(tower.Contains(new Vector3(10f, 27f, 30f)), Is.False);
        }

        private void Step()
        {
            tick++;
            rules.Step(tick, 1);
        }

        private void Run(float seconds)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds * Rate); i++)
            {
                Step();
            }
        }

        private void RunUntil(MatchPhase phase) => RunUntil(() => rules.State.Phase == phase, phase.ToString());

        private void RunUntil(ObjectiveKind objective)
        {
            RunUntil(() => rules.State.Phase == MatchPhase.Playing && rules.State.Objective == objective, objective.ToString());
        }

        private void RunWhile(ObjectiveKind objective) => RunUntil(() => rules.State.Objective != objective, $"the end of {objective}");

        private void RunUntil(System.Func<bool> reached, string what)
        {
            for (int i = 0; i < 1000 * Rate; i++)
            {
                if (reached())
                {
                    return;
                }

                Step();
            }

            Assert.Fail($"Waited in vain for {what}.");
        }
    }
}
