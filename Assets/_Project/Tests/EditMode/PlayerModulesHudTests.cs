using NUnit.Framework;
using ScrapCircuit.UI;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class PlayerModulesHudTests
    {
        [Test]
        public void FormatSocketShortLabel_MapsLeftRightBackAndFeetSockets()
        {
            Assert.AreEqual("LEFT", PlayerModulesHudController.FormatSocketShortLabel("Left Socket", 0));
            Assert.AreEqual("RIGHT", PlayerModulesHudController.FormatSocketShortLabel("Right Socket", 1));
            Assert.AreEqual("LEFT", PlayerModulesHudController.FormatSocketShortLabel("WeaponSocket_Left", 0));
            Assert.AreEqual("BACK", PlayerModulesHudController.FormatSocketShortLabel("Back Socket", 2));
            Assert.AreEqual("FEET", PlayerModulesHudController.FormatSocketShortLabel("Feet Socket", 3));
        }

        [Test]
        public void FormatSocketShortLabel_FallsBackToSlotNumberOrUpperCustomName()
        {
            Assert.AreEqual("SLOT 3", PlayerModulesHudController.FormatSocketShortLabel("", 2));
            Assert.AreEqual("SLOT 1", PlayerModulesHudController.FormatSocketShortLabel(null, 0));
            Assert.AreEqual("TOP MOUNT", PlayerModulesHudController.FormatSocketShortLabel("  Top Mount  ", 1));
        }

        [Test]
        public void FormatCountText_ClampsBounds()
        {
            Assert.AreEqual("0 / 2", PlayerModulesHudController.FormatCountText(0, 2));
            Assert.AreEqual("2 / 2", PlayerModulesHudController.FormatCountText(2, 2));
            Assert.AreEqual("2 / 2", PlayerModulesHudController.FormatCountText(5, 2));
            Assert.AreEqual("0 / 2", PlayerModulesHudController.FormatCountText(-1, 2));
            Assert.AreEqual("0 / 0", PlayerModulesHudController.FormatCountText(1, -3));
        }
    }
}
