using Game.Networking;
using NUnit.Framework;
using Unity.Collections;

namespace Game.Tests.EditMode
{
    public sealed class SessionPasswordTests
    {
        [Test]
        public void OnlyTheRightPasswordProvesItself()
        {
            string challenge = SessionPassword.NewChallenge();
            string proof = SessionPassword.Prove("right", challenge);
            Assert.That(SessionPassword.IsProof(proof, "right", challenge));
            foreach (string wrong in new[] { "", "Right", "right ", "wrong" })
            {
                Assert.That(SessionPassword.IsProof(SessionPassword.Prove(wrong, challenge), "right", challenge), Is.False, wrong);
            }

            Assert.That(SessionPassword.IsProof("", "right", challenge), Is.False);
        }

        [Test]
        public void AnOldProofIsWorthlessForANewChallenge()
        {
            string first = SessionPassword.NewChallenge();
            string second = SessionPassword.NewChallenge();
            Assert.That(second, Is.Not.EqualTo(first));
            Assert.That(SessionPassword.IsProof(SessionPassword.Prove("right", first), "right", second), Is.False);
        }

        [Test]
        public void ChallengeAndProofFitTheirMessages()
        {
            string challenge = SessionPassword.NewChallenge();
            Assert.That(new FixedString64Bytes(challenge).ToString(), Is.EqualTo(challenge));
            string proof = SessionPassword.Prove("right", challenge);
            Assert.That(new FixedString64Bytes(proof).ToString(), Is.EqualTo(proof));
        }
    }
}
