namespace AJut.UX.Tests
{
    using System;
    using System.Linq;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using AJut.UX.Theming;
    using AJutShowRoomGtk.UI.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>EnumToggleStrip clicked for real: what each kind of enum makes of the click</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class EnumToggleStripTests
    {
        private ErrorLog m_errors;
        private TestWindow m_window;
        private EnumToggleStrip m_strip;
        private int m_changes;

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
            m_errors.AssertIsClean();
        }

        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed")]
        [DataRow(true, DisplayName = "Themed")]
        public void SingleSelect_ValueClicked_IsTheSelectedItem (bool isThemed)
        {
            GtkTestThread.Run(() =>
            {
                if (isThemed)
                {
                    ThemedColors.LoadTheme();
                }
            });
            this.Show(eSampleShape.Square);
            CollectionAssert.AreEqual(new[] { "Circle", "Square", "Triangle" }, this.ReadNames(), "Every value but the excluded one");

            HiddenPointer.Click(this.ButtonNamed("Triangle"));

            GtkTestThread.WaitUntil(() => Equals(m_strip.SelectedItem, eSampleShape.Triangle), "the click selected it");
            Assert.AreEqual(1, m_changes);
        }

        [TestMethod]
        public void Flags_ClickedOnOffAndToNone_CombineIntoOneValue ()
        {
            this.Show(eSampleSides.Top, isMulti: true);

            HiddenPointer.Click(this.ButtonNamed("Left"));
            GtkTestThread.WaitUntil(() => Equals(m_strip.SelectedItem, eSampleSides.Top | eSampleSides.Left), "both flags are in the value");
            HiddenPointer.Click(this.ButtonNamed("Top"));
            GtkTestThread.WaitUntil(() => Equals(m_strip.SelectedItem, eSampleSides.Left), "the flag clicked off left it");
            HiddenPointer.Click(this.ButtonNamed("None"));
            GtkTestThread.WaitUntil(() => Equals(m_strip.SelectedItem, eSampleSides.None), "None cleared it");
            Assert.IsFalse(GtkTestThread.Run(() => this.ButtonNamed("Left").IsSelected));
            Assert.AreEqual(3, m_changes);
        }

        [TestMethod]
        public void SelectedItem_SetFromCode_LightsItsFlagsOrRelistsForAnotherEnum ()
        {
            this.Show(eSampleSides.None, isMulti: true);

            GtkTestThread.Run(() => m_strip.SelectedItem = eSampleSides.Right | eSampleSides.Bottom);
            CollectionAssert.AreEqual(new[] { "Right", "Bottom" }, GtkTestThread.Run(() => m_strip.Strip.Buttons.Where(button => button.IsSelected).Select(button => button.Text).ToArray()));

            GtkTestThread.Run(() => m_strip.SelectedItem = eSampleShape.Circle);
            CollectionAssert.AreEqual(new[] { "Circle", "Square", "Triangle" }, this.ReadNames());

            GtkTestThread.Run(() => m_strip.SelectedItem = "not an enum");
            Assert.AreEqual(eSampleShape.Circle, GtkTestThread.Run(() => m_strip.SelectedItem));
        }

        [TestMethod]
        public void AddAll_TurnedOnWhileShowing_IsNotAChangeOfValueUntilItIsClicked ()
        {
            this.Show(eSampleSides.Top, isMulti: true);

            GtkTestThread.Run(() => m_strip.AddAll = true);
            Assert.AreEqual(0, m_changes);
            HiddenPointer.Click(this.ButtonNamed("All"));

            GtkTestThread.WaitUntil(() => Equals(m_strip.SelectedItem, eSampleSides.Top | eSampleSides.Right | eSampleSides.Bottom | eSampleSides.Left), "All is every flag");
        }

        [TestMethod]
        public void Disabled_Clicked_KeepsItsValueUntilEnabled ()
        {
            this.Show(eSampleShape.Square);
            GtkTestThread.Run(() => m_strip.Sensitive = false);

            HiddenPointer.Click(this.ButtonNamed("Circle"));
            GtkTestThread.Run(() => m_strip.Sensitive = true);
            HiddenPointer.Click(this.ButtonNamed("Triangle"));

            GtkTestThread.WaitUntil(() => Equals(m_strip.SelectedItem, eSampleShape.Triangle), "the click after enabling");
            Assert.AreEqual(1, m_changes, "It took the click while it was disabled");
        }

        [TestMethod]
        public void BindSelectedItem_GoesBothWays ()
        {
            var model = new EnumSampleModel();
            BindingSet bindings = GtkTestThread.Run(() => new BindingSet());
            this.Show(null, use: strip => bindings.BindSelectedItem(strip, model, nameof(model.Shape), () => model.Shape, value => model.Shape = (eSampleShape)value));

            HiddenPointer.Click(this.ButtonNamed("Circle"));
            GtkTestThread.WaitUntil(() => model.Shape == eSampleShape.Circle, "the click reached the source");
            GtkTestThread.Run(() => model.Shape = eSampleShape.Triangle);
            GtkTestThread.WaitUntil(() => Equals(m_strip.SelectedItem, eSampleShape.Triangle), "the source reached the strip");
            GtkTestThread.Run(bindings.Dispose);
        }

        [TestMethod]
        public void EnumToggleStrip_UsedThenTakenOutOfTheWindow_IsLetGo ()
        {
            CollectionCheck.IsLetGo(_Make, strip =>
            {
                HiddenPointer.Click(strip.Strip.Buttons[0]);
                GtkTestThread.WaitUntil(() => Equals(strip.SelectedItem, eSampleShape.Circle), "the click selected");
            });

            EnumToggleStrip _Make ()
            {
                EnumToggleStrip strip = EnumToggleStrip.New();
                strip.SelectedItem = eSampleShape.Square;
                return strip;
            }
        }

        // ===========[ Helper Methods ]===================================
        private void Show (object value, bool isMulti = false, Action<EnumToggleStrip> use = null)
        {
            GtkTestThread.Run(() =>
            {
                m_strip = EnumToggleStrip.New();
                m_strip.AllowMultiSelect = isMulti;
                m_strip.AllowNoSelection = isMulti;
                m_strip.SelectedItem = value;
                use?.Invoke(m_strip);
                m_strip.SelectedItemChanged += this.Strip_SelectedItemChanged;

                // Wide enough for a choice added later: a window keeps the width it opened with
                m_window = new TestWindow(TightRoom.New(m_strip, Gtk.Orientation.Horizontal, 400));
            });
            GtkTestThread.WaitUntil(() => m_strip.GetMapped() && (m_strip.GetWidth() > 0), "the strip is showing");
        }

        private void Strip_SelectedItemChanged (object sender, EventArgs e) => ++m_changes;

        private string[] ReadNames () => GtkTestThread.Run(() => m_strip.Strip.Buttons.Select(button => button.Text).ToArray());
        private ToggleStripItemButton ButtonNamed (string name) => GtkTestThread.Run(() => m_strip.Strip.Buttons.Single(button => button.Text == name));
    }
}
