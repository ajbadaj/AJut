namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using AJut.UX.Docking;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using AJutShowRoomGtk.UI.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>ColorEditIngressControl clicked, and a color picked or not in GTK's real dialog</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class ColorEditIngressControlTests
    {
        // Farther across and down the hidden display than the test window reaches
        private const int kClearOfTheWindow = 560;

        private static readonly ColorArgb kStart = new ColorArgb(0xFF, 0x12, 0x34, 0x56);
        private static readonly ColorArgb kOther = new ColorArgb(0x80, 0x65, 0x43, 0x21);

        private readonly List<string> m_events = new List<string>();
        private ErrorLog m_errors;
        private TestWindow m_window;
        private ColorEditIngressControl m_swatch;
        private UserEditAppliedEventArgs m_edit;

        [TestInitialize]
        public void Setup () => m_errors = new ErrorLog();

        [TestCleanup]
        public void Teardown ()
        {
            GtkTestThread.Run(() =>
            {
                m_window?.Dispose();
                ThemedColors.UnloadTheme();
            });
            GtkTestThread.WaitUntil(() => FindDialog() == null, "no dialog is left open");
            m_errors.AssertIsClean();
        }

        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed")]
        [DataRow(true, DisplayName = "Themed")]
        public void ClickedAndAColorAccepted_ChangesOnceAndSaysTheEditIsDone (bool isThemed)
        {
            this.Show(isThemed);

            HiddenPointer.Click(m_swatch);
            Gtk.Widget dialog = WaitForDialog();
            Assert.IsTrue(GtkTestThread.Run(() => m_swatch.ShowEditDisplay));
            HiddenPointer.Click(GtkTestThread.Run(() => FindAnyColor(dialog)));
            ClickInDialog(dialog, "Select");

            GtkTestThread.WaitUntil(() => m_events.Contains("Done"), "the edit was done");
            CollectionAssert.AreEqual(new[] { "Changed", "Done" }, m_events);
            GtkTestThread.Run(() =>
            {
                Assert.AreNotEqual(kStart, m_swatch.EditColor);
                Assert.AreEqual(kStart, m_edit.OldValue);
                Assert.AreEqual(m_swatch.EditColor, m_edit.NewValue);
                Assert.IsFalse(m_swatch.ShowEditDisplay);
            });
        }

        [TestMethod]
        public void OpenedAndAcceptedAsItWas_KeepsTheSameColorAndSaysNothing ()
        {
            this.Show(false);
            GtkTestThread.Run(() => m_swatch.EditColor = kOther);
            m_events.Clear();

            HiddenPointer.Click(m_swatch);
            ClickInDialog(WaitForDialog(), "Select");

            GtkTestThread.WaitUntil(() => !m_swatch.ShowEditDisplay, "the dialog closed");
            Assert.AreEqual(kOther, GtkTestThread.Run(() => m_swatch.EditColor), "It came back from the dialog as it went in, alpha included");
            Assert.AreEqual(0, m_events.Count);
        }

        [TestMethod]
        public void OpenedAndCanceled_ChangesNothingAndOpensAgain ()
        {
            this.Show(false);

            HiddenPointer.Click(m_swatch);
            Gtk.Widget dialog = WaitForDialog();
            HiddenPointer.Click(GtkTestThread.Run(() => FindAnyColor(dialog)));
            ClickInDialog(dialog, "Cancel");
            GtkTestThread.WaitUntil(() => !m_swatch.ShowEditDisplay && FindDialog() == null, "the dialog closed");
            Assert.AreEqual(kStart, GtkTestThread.Run(() => m_swatch.EditColor));
            Assert.AreEqual(0, m_events.Count);

            HiddenKeyboard.Focus(m_swatch);
            HiddenKeyboard.Tap("space");
            ClickInDialog(WaitForDialog(), "Cancel");
            GtkTestThread.WaitUntil(() => !m_swatch.ShowEditDisplay, "Space opened it, and it closed again");
        }

        [TestMethod]
        public void DialogOpen_TheWindowBehindStillTakesClicks_AndAClickOnTheSwatchOpensItAgain ()
        {
            int clicks = 0;
            this.Show(false);
            AJutButton other = GtkTestThread.Run(() =>
            {
                AJutButton other = AJutButton.New();
                other.Title = "Other";
                other.Clicked += (sender, e) => ++clicks;
                m_window.Add(other);
                return other;
            });
            HiddenPointer.Click(m_swatch);
            Gtk.Window first = (Gtk.Window)WaitForDialog();

            // A desktop can put the window in front of its dialog, as WSL's does, and the dialog is then out of sight
            GtkTestThread.Run(() => WindowPlacement.Current.Move(first, new DockPoint(kClearOfTheWindow, kClearOfTheWindow)));
            HiddenPointer.Click(other);
            GtkTestThread.WaitUntil(() => clicks == 1, "the button behind the dialog was clicked");

            HiddenPointer.Click(m_swatch);
            GtkTestThread.WaitUntil(() => (FindDialog() is Gtk.Window dialog) && (dialog != first) && dialog.GetMapped() && !first.GetMapped(), "a dialog in front took the place of the first");
            Assert.IsTrue(GtkTestThread.Run(() => m_swatch.ShowEditDisplay));
            ClickInDialog(GtkTestThread.Run(FindDialog), "Cancel");
            GtkTestThread.WaitUntil(() => !m_swatch.ShowEditDisplay, "the dialog closed");
            Assert.AreEqual(0, m_events.Count);
        }

        [TestMethod]
        public void IsReadOnly_DoesNotOpenAndClosesWhatIsOpen ()
        {
            this.Show(false);
            HiddenPointer.Click(m_swatch);
            WaitForDialog();
            GtkTestThread.Run(() =>
            {
                m_swatch.IsReadOnly = true;
                Assert.IsFalse(m_swatch.ShowEditDisplay);
            });
            GtkTestThread.WaitUntil(() => FindDialog() == null, "the dialog closed");

            GtkTestThread.Run(() =>
            {
                m_swatch.PerformClick();
                Assert.IsFalse(m_swatch.ShowEditDisplay);
                m_swatch.EditColor = kOther;
                Assert.AreEqual(kOther, m_swatch.EditColor, "Code can still set it");
            });
            CollectionAssert.AreEqual(new[] { "Changed" }, m_events);
        }

        [TestMethod]
        public void BindEditColor_GoesBothWays ()
        {
            var model = new ColorSampleModel { Tint = kOther };
            BindingSet bindings = GtkTestThread.Run(() => new BindingSet());
            this.Show(false);
            GtkTestThread.Run(() =>
            {
                bindings.BindEditColor(m_swatch, model, nameof(model.Tint), () => model.Tint, value => model.Tint = value);
                Assert.AreEqual(kOther, m_swatch.EditColor);
                model.Tint = kStart;
                Assert.AreEqual(kStart, m_swatch.EditColor);
                m_swatch.EditColor = kOther;
                Assert.AreEqual(kOther, model.Tint);
                bindings.Dispose();
                m_swatch.EditColor = kStart;
                Assert.AreEqual(kOther, model.Tint, "Let go of");
            });
        }

        [TestMethod]
        public void AccessibleName_IsTheColor ()
        {
            this.Show(false);
            GtkTestThread.Run(() =>
            {
                Assert.IsNull(GtkAccessibleNative.CheckName(m_swatch, "Color #123456"));
                m_swatch.EditColor = new ColorArgb(0xFF, 0xFE, 0xDC, 0xBA);
                Assert.IsNull(GtkAccessibleNative.CheckName(m_swatch, "Color #FEDCBA"));
            });
        }

        [TestMethod]
        public void ColorEditIngressControl_TakenOutWithItsDialogOpen_ClosesItAndIsLetGo ()
        {
            CollectionCheck.IsLetGo(ColorEditIngressControl.New, swatch =>
            {
                HiddenPointer.Click(swatch);
                WaitForDialog();
            });
        }

        // ===========[ Helper Methods ]===================================
        private void Show (bool isThemed)
        {
            GtkTestThread.Run(() =>
            {
                if (isThemed)
                {
                    ThemedColors.LoadTheme();
                }

                m_swatch = ColorEditIngressControl.New();
                m_swatch.EditColor = kStart;
                m_swatch.EditColorChanged += (sender, e) => m_events.Add("Changed");
                m_swatch.UserEditComplete += (sender, e) =>
                {
                    m_events.Add("Done");
                    m_edit = e;
                };
                m_window = new TestWindow(m_swatch);
            });
            GtkTestThread.WaitUntil(() => m_swatch.GetMapped() && (m_swatch.GetWidth() > 0), "the swatch is showing");
        }

        internal static Gtk.Widget WaitForDialog ()
        {
            GtkTestThread.WaitUntil(() => FindDialog()?.GetMapped() == true, "the color dialog opened");
            return GtkTestThread.Run(FindDialog);
        }

        // The one window that belongs to another
        private static Gtk.Window FindDialog ()
        {
            Gio.ListModel windows = Gtk.Window.GetToplevels();
            for (uint index = 0; index < windows.GetNItems(); ++index)
            {
                if (windows.GetObject(index) is Gtk.Window window && window.GetTransientFor() != null)
                {
                    return window;
                }
            }

            return null;
        }

        internal static void ClickInDialog (Gtk.Widget dialog, string button)
        {
            HiddenPointer.Click(GtkTestThread.Run(() => Find(dialog, widget => (widget as Gtk.Button)?.GetLabel()?.Replace("_", "") == button)));
        }

        // One of the ready made colors the dialog opens with
        internal static Gtk.Widget FindAnyColor (Gtk.Widget dialog) => Find(dialog, widget => widget.GetCssName() == "colorswatch" && widget.GetMapped());

        private static Gtk.Widget Find (Gtk.Widget widget, Predicate<Gtk.Widget> isMatch)
        {
            for (Gtk.Widget child = widget.GetFirstChild(); child != null; child = child.GetNextSibling())
            {
                Gtk.Widget found = isMatch(child) ? child : Find(child, isMatch);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
