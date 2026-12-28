using NUnit.Framework;
using ScrapCircuit.UI;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class MenuFocusUtilityTests
    {
        [Test]
        public void ShouldAutoFocusForGamepad_ReturnsTrueOnlyWhenGamepadConnectedAndActive()
        {
            Assert.IsFalse(MenuFocusUtility.ShouldAutoFocusForGamepad(false, false));
            Assert.IsFalse(MenuFocusUtility.ShouldAutoFocusForGamepad(false, true));
            Assert.IsFalse(MenuFocusUtility.ShouldAutoFocusForGamepad(true, false));
            Assert.IsTrue(MenuFocusUtility.ShouldAutoFocusForGamepad(true, true));
        }
    }
}
