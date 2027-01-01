namespace AJut.UX.Tests
{
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// FieldLeaveWatch where the focus goes into the field's own menu and back while the window isn't the active one. An open menu makes
    /// its window the active one on X, so a widget inside the field stands in for the menu here.
    /// </summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class FieldLeaveWatchTests
    {
        private ErrorLog m_errors;
        private Gtk.Box m_field;
        private Gtk.Button m_insideField;
        private Gtk.Entry m_other;
        private TestWindow m_window;
        private TestWindow m_secondWindow;
        private FieldLeaveWatch m_watch;
        private int m_leaveCount;

        [TestInitialize]
        public void Setup ()
        {
            m_errors = new ErrorLog();
            GtkTestThread.Run(() =>
            {
                m_insideField = Gtk.Button.New();
                m_field = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
                m_field.SetFocusable(true);
                m_field.Append(m_insideField);
                m_other = Gtk.Entry.New();
                m_watch = new FieldLeaveWatch(m_field, () => ++m_leaveCount);
                m_window = new TestWindow(m_field, m_other);
                m_secondWindow = new TestWindow(Gtk.Entry.New());
            });
        }

        [TestCleanup]
        public void Teardown ()
        {
            GtkTestThread.Run(() =>
            {
                m_window.Dispose();
                m_secondWindow.Dispose();
            });
            m_errors.AssertIsClean();
        }

        [TestMethod]
        [DataRow(true, DisplayName = "The window closed")]
        [DataRow(false, DisplayName = "The focus moved on")]
        public void FocusBackFromInsideTheField_InAWindowNotActive_TheFieldIsLeftOnce (bool isWindowClosed)
        {
            HiddenKeyboard.SwitchTo(m_window.Window);
            GtkTestThread.Run(() => m_window.Window.SetFocus(m_field));
            HiddenKeyboard.SwitchTo(m_secondWindow.Window);
            GtkTestThread.WaitUntil(() => !m_window.Window.GetIsActive(), "the field's window is no longer the active one");
            GtkTestThread.Run(() =>
            {
                m_window.Window.SetFocus(m_insideField);
                m_window.Window.SetFocus(m_field);
                Assert.AreEqual(0, m_leaveCount, "The focus never left the field");
                if (isWindowClosed)
                {
                    m_window.Window.Close();
                }
                else
                {
                    m_window.Window.SetFocus(m_other);
                }

                Assert.AreEqual(1, m_leaveCount);
            });
        }

        [TestMethod]
        [DataRow(true, DisplayName = "In the active window")]
        [DataRow(false, DisplayName = "In a window that isn't the active one")]
        public void Disposed_SaysNothingOfTheFieldBeingLeft (bool isWindowActive)
        {
            HiddenKeyboard.SwitchTo(m_window.Window);
            GtkTestThread.Run(() => m_window.Window.SetFocus(m_field));
            if (!isWindowActive)
            {
                HiddenKeyboard.SwitchTo(m_secondWindow.Window);
                GtkTestThread.WaitUntil(() => !m_window.Window.GetIsActive(), "the field's window is no longer the active one");
            }

            GtkTestThread.Run(() =>
            {
                m_watch.Dispose();
                m_window.Window.SetFocus(m_other);
                m_window.Window.Close();
                Assert.AreEqual(0, m_leaveCount);
            });
        }
    }
}
