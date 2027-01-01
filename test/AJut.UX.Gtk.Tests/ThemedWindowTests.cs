namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Runtime.CompilerServices;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using AJut.UX.Theming;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>ThemedWindow under a real mouse: its caption buttons, its events, and what is put in it</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class ThemedWindowTests
    {
        private readonly List<string> m_events = new List<string>();
        private ErrorLog m_errors;
        private BindingSet m_bindings;
        private ThemedWindow m_window;
        private bool m_refusesToClose;

        [TestInitialize]
        public void Setup () => m_errors = new ErrorLog();

        [TestCleanup]
        public void Teardown ()
        {
            GtkTestThread.Run(() =>
            {
                m_window?.Destroy();
                m_bindings?.Dispose();
                ThemedColors.UnloadTheme();
                ThemedColors.ChosenIsDark = null;
            });
            m_errors.AssertIsClean();
        }

        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed")]
        [DataRow(true, DisplayName = "Themed")]
        public void ThemedWindow_ButtonsInItsContentsAndItsTitleBar_BothClick (bool isThemed)
        {
            AJutButton inContents = GtkTestThread.Run(AJutButton.New);
            AJutButton inTitleBar = GtkTestThread.Run(AJutButton.New);
            this.Show(isThemed, () =>
            {
                inContents.Title = "Contents";
                inTitleBar.Title = "Title bar";
                inContents.Clicked += this.Button_Clicked;
                inTitleBar.Clicked += this.Button_Clicked;
                m_window.WindowContents = inContents;
                m_window.TitleBarContent = inTitleBar;
            });

            HiddenPointer.Click(inContents);
            GtkTestThread.WaitUntil(() => m_events.Contains("Contents"), "the button in the contents clicked");
            HiddenPointer.Click(inTitleBar);
            GtkTestThread.WaitUntil(() => m_events.Contains("Title bar"), "the button in the title bar clicked");
        }

        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed")]
        [DataRow(true, DisplayName = "Themed")]
        public void ThemedWindow_CloseButtonClicked_AsksFirstAndClosesOnceItMay (bool isThemed)
        {
            this.Show(isThemed);
            Gtk.Widget close = GtkTestThread.Run(() => FindCaptionButton(m_window.GetTitlebar(), "close"));

            m_refusesToClose = true;
            HiddenPointer.Click(close);
            GtkTestThread.WaitUntil(() => m_events.Count > 0, "the window was asked");
            CollectionAssert.AreEqual(new[] { "Closing" }, m_events);
            Assert.IsTrue(GtkTestThread.Run(m_window.GetMapped), "It stayed open");

            m_refusesToClose = false;
            HiddenPointer.Click(close);
            GtkTestThread.WaitUntil(() => m_events.Contains("Closed"), "the window closed");
            CollectionAssert.AreEqual(new[] { "Closing", "Closing", "Closed" }, m_events);
        }

        [TestMethod]
        public void ThemedWindow_RequestClose_AsksAndHidingAndDestroyDoNot ()
        {
            this.Show(false);
            m_refusesToClose = true;
            GtkTestThread.Run(m_window.RequestClose);
            GtkTestThread.WaitUntil(() => m_events.Contains("Closing"), "RequestClose asked");

            GtkTestThread.Run(() =>
            {
                m_window.SetVisible(false);
                m_window.SetVisible(true);
            });
            CollectionAssert.AreEqual(new[] { "Closing" }, m_events, "Hidden and shown again, it is still open");

            GtkTestThread.Run(m_window.Destroy);
            CollectionAssert.AreEqual(new[] { "Closing", "Closed" }, m_events);
        }

        [TestMethod]
        public void TextBeingTyped_IsWrittenBeforeClosing_AndTypingGoesOnIfItStaysOpen ()
        {
            m_refusesToClose = true;
            Gtk.Entry entry = this.ShowEntry();
            HiddenKeyboard.Focus(entry);
            HiddenKeyboard.Tap("a");
            GtkTestThread.WaitUntil(() => entry.GetText() == "a", "the key was typed");

            GtkTestThread.Run(m_window.RequestClose);
            CollectionAssert.AreEqual(new[] { "Wrote a", "Closing" }, m_events);

            HiddenKeyboard.Tap("b");
            GtkTestThread.WaitUntil(() => entry.GetText() == "ab", "the entry kept the keyboard, and its place in the text");
        }

        // Closed from the taskbar, a window need not be the active one
        [TestMethod]
        public void DateBeingTyped_IsTakenBeforeClosing_WhenTheWindowIsNotActive ()
        {
            m_refusesToClose = true;
            DateTimeEditIngressControl dateField = GtkTestThread.Run(DateTimeEditIngressControl.New);
            this.Show(false, () =>
            {
                dateField.UserEditComplete += (sender, e) => m_events.Add($"Took {dateField.EditDateTime:yyyy-MM-dd}");
                m_window.WindowContents = dateField;
            });
            HiddenKeyboard.Focus(dateField.TextField);
            foreach (string key in new[] { "2", "0", "2", "6", "minus", "7", "minus", "8" })
            {
                HiddenKeyboard.Tap(key);
            }

            GtkTestThread.WaitUntil(() => dateField.TextField.GetText() == "2026-7-8", "the date was typed");
            TestWindow second = GtkTestThread.Run(() => new TestWindow(Gtk.Entry.New()));
            try
            {
                HiddenKeyboard.SwitchTo(second.Window);
                GtkTestThread.WaitUntil(() => !m_window.GetIsActive(), "the date's window is no longer the active one");
                GtkTestThread.Run(m_window.RequestClose);
                CollectionAssert.AreEqual(new[] { "Took 2026-07-08", "Closing" }, m_events);
            }
            finally
            {
                GtkTestThread.Run(second.Dispose);
            }
        }

        [TestMethod]
        [DataRow("close", eCaptionButton.Close)]
        [DataRow("maximize", eCaptionButton.Maximize)]
        [DataRow("minimize", eCaptionButton.Minimize)]
        public void Chrome_PointerOverACaptionButtonAndOff_SaysWhichOneAndThenNone (string name, eCaptionButton button)
        {
            this.Show(true);
            Gtk.Widget titleBar = GtkTestThread.Run(m_window.GetTitlebar);

            HiddenPointer.MoveTo(GtkTestThread.Run(() => FindCaptionButton(titleBar, name)));
            GtkTestThread.WaitUntil(() => m_window.Chrome.HoveredCaptionButton == button, $"the chrome state said the pointer is over {name}");
            Assert.AreEqual(button == eCaptionButton.Close, m_window.Chrome.IsHoveringOverClose);

            HiddenPointer.MoveTo(titleBar, 0.3, 0.5);
            GtkTestThread.WaitUntil(() => m_window.Chrome.HoveredCaptionButton == null, "the chrome state said the pointer is over none of them");
        }

        [TestMethod]
        public void Title_Changed_ShowsInTheTitleBar () => GtkTestThread.Run(() =>
        {
            m_window = ThemedWindow.New();
            m_window.SetTitle("First");
            m_window.Title = "Second";

            var label = (Gtk.Label)Find(m_window.GetTitlebar(), widget => widget.HasCssClass("title"));
            Assert.AreEqual("Second", label.GetText());
        });

        [TestMethod]
        public void ThemedWindow_DerivedFromClosedAndDropped_IsLetGo ()
        {
            WeakReference window = _MakeUseAndClose();
            GtkTestThread.WaitUntil(() => _IsGone(window), "the window was collected once it had closed");

            [MethodImpl(MethodImplOptions.NoInlining)]
            WeakReference _MakeUseAndClose ()
            {
                DerivedThemedWindow window = GtkTestThread.Run(() =>
                {
                    var window = DerivedThemedWindow.New();
                    window.TitleBarContent = Gtk.Label.New("Title bar");
                    window.WindowContents = AJutButton.New();
                    window.Present();
                    return window;
                });
                GtkTestThread.WaitUntil(() => window.GetMapped() && (window.GetWidth() > 0), "the window is showing");
                HiddenPointer.MoveTo(GtkTestThread.Run(() => FindCaptionButton(window.GetTitlebar(), "close")));
                GtkTestThread.WaitUntil(() => window.Chrome.IsHoveringOverClose, "the pointer is over close");
                GtkTestThread.Run(window.Destroy);
                return new WeakReference(window);
            }

            static bool _IsGone (WeakReference window)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                return !window.IsAlive;
            }
        }

        // ===========[ Helper Methods ]===================================
        private void Show (bool isThemed, Action fill = null)
        {
            GtkTestThread.Run(() =>
            {
                if (isThemed)
                {
                    ThemedColors.LoadTheme();
                }

                m_window = ThemedWindow.New();
                m_window.Title = "Window";
                m_window.SetDefaultSize(400, 200);
                m_window.Closing += this.Window_Closing;
                m_window.Closed += this.Window_Closed;
                fill?.Invoke();
                m_window.Present();
            });
            GtkTestThread.WaitUntil(() => m_window.GetMapped() && (m_window.GetWidth() > 0), "the window is showing");
        }

        /// <summary>Shows a window with an entry in it that writes its text on Return, or when the keyboard leaves it</summary>
        private Gtk.Entry ShowEntry ()
        {
            Gtk.Entry entry = GtkTestThread.Run(Gtk.Entry.New);
            this.Show(false, () =>
            {
                var model = new Model();
                m_bindings = new BindingSet();
                m_bindings.BindText(entry, model, nameof(Model.Text), () => model.Text, _Write, commitOnly: true);
                m_window.WindowContents = entry;

                void _Write (string value)
                {
                    if (model.Text != value)
                    {
                        model.Text = value;
                        m_events.Add($"Wrote {value}");
                    }
                }
            });
            return entry;
        }

        private void Button_Clicked (object sender, EventArgs e) => m_events.Add(((AJutButton)sender).Title);
        private void Window_Closed (object sender, EventArgs e) => m_events.Add("Closed");

        private void Window_Closing (object sender, CancelEventArgs e)
        {
            m_events.Add("Closing");
            e.Cancel = m_refusesToClose;
        }

        private static Gtk.Widget FindCaptionButton (Gtk.Widget titleBar, string name)
        {
            return Find(titleBar, widget => widget.GetParent() is Gtk.WindowControls && widget.HasCssClass(name));
        }

        private static Gtk.Widget Find (Gtk.Widget widget, Predicate<Gtk.Widget> isMatch)
        {
            if (isMatch(widget))
            {
                return widget;
            }

            for (Gtk.Widget child = widget.GetFirstChild(); child != null; child = child.GetNextSibling())
            {
                if (Find(child, isMatch) is Gtk.Widget found)
                {
                    return found;
                }
            }

            return null;
        }

        // ===========[ Subclasses/structs ]===================================
        private sealed class Model : NotifyPropertyChanged
        {
            private string m_text = String.Empty;

            public string Text
            {
                get => m_text;
                set => this.SetAndRaiseIfChanged(ref m_text, value);
            }
        }
    }

    /// <summary>An app's own window, made from ThemedWindow the way its comment says to</summary>
    [GObject.Subclass<ThemedWindow>]
    public partial class DerivedThemedWindow : ThemedWindow
    {
        public static new DerivedThemedWindow New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());
    }
}
