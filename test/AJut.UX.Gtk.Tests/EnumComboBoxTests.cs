namespace AJut.UX.Tests
{
    using System;
    using System.Linq;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using AJut.UX.Theming;
    using AJutShowRoomGtk.UI.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>EnumComboBox opened and picked from for real, and what it shows for a value it doesn't list</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class EnumComboBoxTests
    {
        private ErrorLog m_errors;
        private TestWindow m_window;
        private EnumComboBox m_comboBox;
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
        public void OpenedAndAValueClicked_IsTheSelectedItem (bool isThemed)
        {
            GtkTestThread.Run(() =>
            {
                if (isThemed)
                {
                    ThemedColors.LoadTheme();
                }
            });
            this.Show(eSampleShape.Square);
            Assert.AreEqual("Square", this.ReadShownText());

            this.Pick("Triangle");

            GtkTestThread.WaitUntil(() => Equals(m_comboBox.SelectedItem, eSampleShape.Triangle), "the pick selected it");
            Assert.AreEqual("Triangle", this.ReadShownText());
            Assert.AreEqual(1, m_changes);
        }

        [TestMethod]
        public void List_Closed_LetsGoOfItsWindowAndOpensAgain ()
        {
            this.Show(eSampleShape.Square);
            foreach (string name in new[] { "Triangle", "Circle" })
            {
                this.Pick(name);
                GtkTestThread.WaitUntil(() => PopoverCheck.FindPopovers(m_comboBox).All(list => !list.GetMapped()), "the list closed");
                PopoverCheck.WaitUntilClosedOnesAreLetGo(m_comboBox);
            }
        }

        [TestMethod]
        public void SelectedItem_SetFromCode_ShowsItOrRelistsForAnotherEnum ()
        {
            this.Show(eSampleShape.Square);

            GtkTestThread.Run(() => m_comboBox.SelectedItem = eSampleShape.Circle);
            Assert.AreEqual("Circle", this.ReadShownText());
            GtkTestThread.Run(() => m_comboBox.SelectedItem = eSampleSides.Bottom);
            Assert.AreEqual("Bottom", this.ReadShownText());
            Assert.AreEqual(5, GtkTestThread.Run(() => m_comboBox.Values.Count));
            Assert.AreEqual(2, m_changes, "One for each value set, and none for the list changing");

            GtkTestThread.Run(() => m_comboBox.SelectedItem = "not an enum");
            Assert.AreEqual(eSampleSides.Bottom, GtkTestThread.Run(() => m_comboBox.SelectedItem));
        }

        [TestMethod]
        public void SelectedItem_AValueThatIsNotListed_ShowsNothingUntilOneIsPicked ()
        {
            this.Show(eSampleShape.Circle);

            GtkTestThread.Run(() => m_comboBox.SelectedItem = eSampleShape.Secret);
            Assert.AreEqual("", this.ReadShownText());
            Assert.AreEqual(eSampleShape.Secret, GtkTestThread.Run(() => m_comboBox.SelectedItem));

            // The first value: what GTK would have shown by itself, so picking it would have changed nothing
            this.Pick("Circle");
            GtkTestThread.WaitUntil(() => Equals(m_comboBox.SelectedItem, eSampleShape.Circle), "the pick selected it");
            Assert.AreEqual("Circle", this.ReadShownText());
            Assert.AreEqual(3u, GtkTestThread.Run(() => m_comboBox.DropDown.GetModel().GetNItems()), "The blank row is gone");
        }

        [TestMethod]
        public void BeforeAnyValueIsSet_ShowsNothing ()
        {
            this.Show(null);

            Assert.AreEqual("", this.ReadShownText());
            Assert.IsNull(GtkTestThread.Run(() => m_comboBox.SelectedItem));
        }

        [TestMethod]
        public void BindSelectedItem_GoesBothWays ()
        {
            var model = new EnumSampleModel();
            BindingSet bindings = GtkTestThread.Run(() => new BindingSet());
            this.Show(null, comboBox => bindings.BindSelectedItem(comboBox, model, nameof(model.Shape), () => model.Shape, value => model.Shape = (eSampleShape)value));

            this.Pick("Circle");
            GtkTestThread.WaitUntil(() => model.Shape == eSampleShape.Circle, "the pick reached the source");
            GtkTestThread.Run(() => model.Shape = eSampleShape.Triangle);
            Assert.AreEqual("Triangle", this.ReadShownText());
            GtkTestThread.Run(bindings.Dispose);
        }

        [TestMethod]
        public void EnumComboBox_UsedThenTakenOutOfTheWindow_IsLetGo ()
        {
            CollectionCheck.IsLetGo(_Make, comboBox =>
            {
                Pick(comboBox, "Circle");
                GtkTestThread.WaitUntil(() => Equals(comboBox.SelectedItem, eSampleShape.Circle), "the pick selected");
                GtkTestThread.Run(() => comboBox.SelectedItem = eSampleShape.Secret);
            });

            EnumComboBox _Make ()
            {
                EnumComboBox comboBox = EnumComboBox.New();
                comboBox.SelectedItem = eSampleShape.Square;
                return comboBox;
            }
        }

        // ===========[ Helper Methods ]===================================
        private void Show (object value, Action<EnumComboBox> use = null)
        {
            GtkTestThread.Run(() =>
            {
                m_comboBox = EnumComboBox.New();
                m_comboBox.SelectedItem = value;
                use?.Invoke(m_comboBox);
                m_comboBox.SelectedItemChanged += this.ComboBox_SelectedItemChanged;
                m_window = new TestWindow(m_comboBox);
            });
            GtkTestThread.WaitUntil(() => m_comboBox.GetMapped() && (m_comboBox.GetWidth() > 0), "the drop-down is showing");
        }

        private void ComboBox_SelectedItemChanged (object sender, EventArgs e) => ++m_changes;

        private void Pick (string name) => Pick(m_comboBox, name);

        // Opens the list with a click, and clicks a row in it
        private static void Pick (EnumComboBox comboBox, string name)
        {
            HiddenPointer.Click(comboBox);
            Gtk.Popover list = GtkTestThread.Run(() => Find<Gtk.Popover>(comboBox, _ => true));
            GtkTestThread.WaitUntil(() => list.GetMapped() && (Find<Gtk.Label>(list, _IsRow) != null), "the list opened");
            HiddenPointer.Click(GtkTestThread.Run(() => Find<Gtk.Label>(list, _IsRow)));

            bool _IsRow (Gtk.Label label) => (label.GetText() == name) && label.GetMapped();
        }

        // What the closed drop-down says: the one text in it that shows
        private string ReadShownText () => GtkTestThread.Run(() => Find<Gtk.Label>(m_comboBox, label => label.GetMapped()).GetText());

        private static T Find<T> (Gtk.Widget widget, Predicate<T> isMatch)
            where T : Gtk.Widget
        {
            if (widget is T match && isMatch(match))
            {
                return match;
            }

            for (Gtk.Widget child = widget.GetFirstChild(); child != null; child = child.GetNextSibling())
            {
                T found = Find(child, isMatch);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
