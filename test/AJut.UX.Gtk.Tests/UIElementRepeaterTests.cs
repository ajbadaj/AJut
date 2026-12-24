namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>UIElementRepeater on GTK: a container kept in step with a collection, in a window and out of one</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class UIElementRepeaterTests
    {
        private ErrorLog m_errors;
        private TestWindow m_window;

        [TestInitialize]
        public void Setup () => m_errors = new ErrorLog();

        [TestCleanup]
        public void Teardown ()
        {
            GtkTestThread.Run(() => m_window?.Dispose());
            m_errors.AssertIsClean();
        }

        [TestMethod]
        [DataRow("Box")]
        [DataRow("AutoGrid")]
        [DataRow("SimpleWrapPanel")]
        public void Collection_Changed_TheContainerFollows_AndKeepsItsOwnAfter (string containerKind)
        {
            var labels = new ObservableCollection<Gtk.Widget>();
            Gtk.Widget container = null;
            Gtk.Label own = null;
            GtkTestThread.Run(() =>
            {
                container = MakeContainer(containerKind, own = Gtk.Label.New("Own"));
                labels.Add(Gtk.Label.New("A"));
                labels.Add(Gtk.Label.New("B"));
                UIElementRepeater repeater = MakeRepeater(container, labels);
                Assert.AreEqual("A B Own", Read(container));
                m_window = new TestWindow(repeater);

                labels.Add(Gtk.Label.New("C"));
                Assert.AreEqual("A B C Own", Read(container));
                labels.Move(0, 2);
                Assert.AreEqual("B C A Own", Read(container));
                labels.RemoveAt(1);
                Assert.AreEqual("B A Own", Read(container));
            });
            GtkTestThread.WaitUntil(() => labels.All(label => label.GetMapped() && (label.GetHeight() > 0)) && own.GetMapped(), "every label is showing");

            GtkTestThread.Run(labels.Clear);
            Assert.AreEqual("Own", GtkTestThread.Run(() => Read(container)));
        }

        [TestMethod]
        public void Container_Replaced_TakesTheWidgetsWithIt () => GtkTestThread.Run(() =>
        {
            Gtk.Widget first = MakeContainer("AutoGrid", Gtk.Label.New("Own"));
            Gtk.Widget second = MakeContainer("Box", Gtk.Label.New("Another"));
            UIElementRepeater repeater = MakeRepeater(first, new[] { Gtk.Label.New("A"), Gtk.Label.New("B") });
            repeater.Container = second;
            Assert.IsNull(first.GetParent());
            Assert.AreEqual("Own", Read(first));
            Assert.AreEqual("A B Another", Read(second));

            repeater.Container = null;
            Assert.AreEqual("Another", Read(second));
            repeater.Container = first;
            Assert.AreEqual("A B Own", Read(first));
        });

        [TestMethod]
        public void Widget_InSomeOtherWidget_IsMoved () => GtkTestThread.Run(() =>
        {
            Gtk.Label label = Gtk.Label.New("A");
            Gtk.Box before = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
            before.Append(label);
            Gtk.Widget container = MakeContainer("SimpleWrapPanel", Gtk.Label.New("Own"));
            MakeRepeater(container, new[] { label });
            Assert.IsNull(before.GetFirstChild());
            Assert.AreEqual("A Own", Read(container));
        });

        [TestMethod]
        public void Collection_ChangedWhileOutOfTheWindow_IsCaughtUpOnComingBack () => GtkTestThread.Run(() =>
        {
            var labels = new ObservableCollection<Gtk.Widget> { Gtk.Label.New("A") };
            Gtk.Widget container = MakeContainer("AutoGrid", Gtk.Label.New("Own"));
            UIElementRepeater repeater = MakeRepeater(container, labels);
            m_window = new TestWindow(repeater);
            m_window.Remove(repeater);
            labels.Insert(0, Gtk.Label.New("B"));
            Assert.AreEqual("A Own", Read(container));
            m_window.Add(repeater);
            Assert.AreEqual("B A Own", Read(container));
        });

        [TestMethod]
        public void Button_PutInByTheCollection_TakesItsClick ()
        {
            int clicks = 0;
            var buttons = new ObservableCollection<Gtk.Widget>();
            GtkTestThread.Run(() => m_window = new TestWindow(MakeRepeater(AutoGrid.New(), buttons)));
            AJutButton button = GtkTestThread.Run(() =>
            {
                AJutButton button = AJutButton.New();
                button.Title = "Added later";
                button.Clicked += (sender, e) => ++clicks;
                buttons.Add(button);
                return button;
            });
            HiddenPointer.Click(button);
            GtkTestThread.WaitUntil(() => clicks == 1, "the button was clicked");
        }

        [TestMethod]
        public void Repeater_OutOfItsWindow_IsLetGo_ThoughItsCollectionIsKept ()
        {
            var labels = new ObservableCollection<Gtk.Widget>();
            CollectionCheck.IsLetGo(
                () => MakeRepeater(MakeContainer("AutoGrid", Gtk.Label.New("Own")), labels),
                repeater => GtkTestThread.Run(() => labels.Add(AJutButton.New()))
            );
            Assert.AreEqual(1, labels.Count);
        }

        // ===========[ Helper Methods ]===================================
        private static UIElementRepeater MakeRepeater (Gtk.Widget container, IEnumerable<Gtk.Widget> children)
        {
            UIElementRepeater repeater = UIElementRepeater.New();
            repeater.Container = container;
            repeater.DisplayChildren = children;
            return repeater;
        }

        private static Gtk.Widget MakeContainer (string kind, Gtk.Widget own)
        {
            switch (kind)
            {
                case "AutoGrid":
                    AutoGrid grid = AutoGrid.New();
                    grid.Append(own);
                    return grid;

                case "SimpleWrapPanel":
                    SimpleWrapPanel panel = SimpleWrapPanel.New();
                    panel.Append(own);
                    return panel;

                default:
                    Gtk.Box box = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
                    box.Append(own);
                    return box;
            }
        }

        /// <summary>The text of a container's labels, in order</summary>
        private static string Read (Gtk.Widget container)
        {
            var texts = new List<string>();
            for (Gtk.Widget child = container.GetFirstChild(); child != null; child = child.GetNextSibling())
            {
                if (child is Gtk.Label label)
                {
                    texts.Add(label.GetText());
                }
            }

            return String.Join(' ', texts);
        }
    }
}
