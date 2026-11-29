namespace AJut.UX.Tests
{
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>The state an AJut button draws from its three facts, through <see cref="ManagedButtonLookState"/></summary>
    [TestClass]
    public class ManagedButtonLookStateTests
    {
        [TestMethod]
        public void New_RestsNormal ()
        {
            Assert.AreEqual(eManagedButtonState.Normal, new ManagedButtonLookState().State);
        }

        [TestMethod]
        public void Refresh_Disabled_WinsOverEverything ()
        {
            var looks = new ManagedButtonLookState();
            looks.Refresh(isEnabled: false, isPointerOver: true, isPressed: true);
            Assert.AreEqual(eManagedButtonState.Disabled, looks.State);
        }

        [TestMethod]
        public void Refresh_Pressed_WinsOverPointerOver ()
        {
            var looks = new ManagedButtonLookState();
            looks.Refresh(isEnabled: true, isPointerOver: true, isPressed: true);
            Assert.AreEqual(eManagedButtonState.Pressed, looks.State);

            looks.Refresh(isEnabled: true, isPointerOver: true, isPressed: false);
            Assert.AreEqual(eManagedButtonState.PointerOver, looks.State);
        }

        [TestMethod]
        public void Refresh_PressedWhileTheEventsInBetweenWereMissed_StillRestsOnceTheFactsClear ()
        {
            var looks = new ManagedButtonLookState();
            looks.Refresh(isEnabled: true, isPointerOver: true, isPressed: true);

            // No release or exit was seen: capture went elsewhere and the next thing heard is a window deactivating
            looks.Refresh(isEnabled: true, isPointerOver: false, isPressed: false);
            Assert.AreEqual(eManagedButtonState.Normal, looks.State, "The state is what the facts give, so a missed event cannot leave it pressed");
        }

        [TestMethod]
        public void Refresh_SaysWhetherTheStateMoved ()
        {
            var looks = new ManagedButtonLookState();
            Assert.IsTrue(looks.Refresh(isEnabled: true, isPointerOver: true, isPressed: false), "Normal to pointer over moved");
            Assert.IsFalse(looks.Refresh(isEnabled: true, isPointerOver: true, isPressed: false), "The same facts again move nothing, so there is nothing to repaint");
            Assert.IsTrue(looks.Refresh(isEnabled: false, isPointerOver: true, isPressed: false), "Disabling moved it");
        }
    }
}
