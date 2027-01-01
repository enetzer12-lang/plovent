using Game.Presentation;
using NUnit.Framework;

namespace Game.Tests.PlayMode
{
    public sealed class OpposingKeysTests
    {
        [Test]
        public void TheNewestKeyWins_WhileBothAreHeld()
        {
            var keys = new OpposingKeys();
            Assert.That(keys.Resolve(true, false, -1f), Is.EqualTo(-1f));
            Assert.That(keys.Resolve(true, true, 0f), Is.EqualTo(1f));
            Assert.That(keys.Resolve(true, true, 0f), Is.EqualTo(1f), "Holding both must not change the result.");
            Assert.That(keys.Resolve(false, true, 1f), Is.EqualTo(1f));
            Assert.That(keys.Resolve(true, true, 0f), Is.EqualTo(-1f));
        }

        [Test]
        public void WithoutAConflict_TheDeviceValueIsKept()
        {
            var keys = new OpposingKeys();
            Assert.That(keys.Resolve(false, false, 0.4f), Is.EqualTo(0.4f));
            Assert.That(keys.Resolve(false, true, 0.7f), Is.EqualTo(0.7f));
        }
    }
}
