using NUnit.Framework;

namespace Wagenheimer.RewiredHelper.Tests
{
    public class InputDeviceSwitchTests
    {
        [TestCase(0f, 0.9f, true)]
        [TestCase(0f, -0.9f, true)]
        [TestCase(0f, 0.2f, false)]   // drift
        [TestCase(0.9f, 0.9f, false)] // held, or a trigger resting off-center
        [TestCase(0.9f, 0f, false)]   // released
        public void StickPush_CountsOnlyWhenItCrossesTheThreshold(float previous, float current, bool expected)
        {
            Assert.AreEqual(expected, RewiredInputManager.IsFreshStickPush(previous, current));
        }

        [Test]
        public void MouseRightAfterTouch_IsTreatedAsEmulated()
        {
            Assert.IsTrue(RewiredInputManager.IsMouseEmulatedByTouch(10.1, 10.0));
            Assert.IsFalse(RewiredInputManager.IsMouseEmulatedByTouch(11.0, 10.0));
        }

        [Test]
        public void MouseWithoutAnyTouch_IsReal()
        {
            Assert.IsFalse(RewiredInputManager.IsMouseEmulatedByTouch(0.0, double.NegativeInfinity));
        }
    }
}
