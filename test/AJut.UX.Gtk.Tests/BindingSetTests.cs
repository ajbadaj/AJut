namespace AJut.UX.Tests
{
    using System;
    using AJut.UX.CodeBinding;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary><see cref="BindingSet"/> between a model and real GTK widgets, on GTK's own main loop</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class BindingSetTests
    {
        private PressCounter m_counter;
        private PressCounterWindow m_window;

        [TestInitialize]
        public void Setup ()
        {
            m_counter = new PressCounter();
            m_window = GtkTestThread.Run(() => new PressCounterWindow(m_counter));
        }

        [TestCleanup]
        public void Teardown ()
        {
            GtkTestThread.Run(m_window.Dispose);
        }

        [TestMethod]
        public void BindingSet_ButtonPressedWithTheMouse_ReachesTheModelAndTheLabel ()
        {
            HiddenPointer.Click(m_window.Button);

            GtkTestThread.WaitUntil(() => m_counter.PressCount == 1, "the press reached the model");
            Assert.AreEqual("Pressed 1", GtkTestThread.Run(m_window.Label.GetText));
        }

        [TestMethod]
        public void BindingSet_ModelDisablesTheButton_PressesDoNothingUntilItIsEnabledAgain ()
        {
            GtkTestThread.Run(() => m_counter.CanPress = false);
            HiddenPointer.Click(m_window.Button);

            GtkTestThread.Run(() => m_counter.CanPress = true);
            HiddenPointer.Click(m_window.Button);

            GtkTestThread.WaitUntil(() => m_counter.PressCount > 0, "the press after enabling reached the model");
            Assert.AreEqual(1, m_counter.PressCount, "The press while disabled counted");
        }

        [TestMethod]
        public void BindingSet_ModelChangedOffTheGtkThread_ReachesTheLabel ()
        {
            m_counter.PressCount = 12;

            GtkTestThread.WaitUntil(() => m_window.Label.GetText() == "Pressed 12", "the change reached the label");
        }

        // ===========[ Subclasses/structs ]===================================
        private sealed class PressCounter : NotifyPropertyChanged
        {
            private int m_pressCount;
            public int PressCount
            {
                get => m_pressCount;
                set => this.SetAndRaiseIfChanged(ref m_pressCount, value);
            }

            private bool m_canPress = true;
            public bool CanPress
            {
                get => m_canPress;
                set => this.SetAndRaiseIfChanged(ref m_canPress, value);
            }
        }

        private sealed class PressCounterWindow : IDisposable
        {
            private readonly PressCounter m_counter;
            private readonly BindingSet m_bindings = new BindingSet();
            private readonly Gtk.Window m_window = Gtk.Window.New();

            public PressCounterWindow (PressCounter counter)
            {
                m_counter = counter;
                this.Button.OnClicked += this.Button_OnClicked;
                m_bindings.Watch(counter, nameof(PressCounter.PressCount), () => this.Label.SetText($"Pressed {counter.PressCount}"));
                m_bindings.Watch(counter, nameof(PressCounter.CanPress), () => this.Button.SetSensitive(counter.CanPress));

                var content = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
                content.Append(this.Button);
                content.Append(this.Label);
                m_window.SetChild(content);
                m_window.Present();
            }

            public void Dispose ()
            {
                m_bindings.Dispose();
                this.Button.OnClicked -= this.Button_OnClicked;
                m_window.Destroy();
            }

            public Gtk.Button Button { get; } = Gtk.Button.NewWithLabel("Press");
            public Gtk.Label Label { get; } = Gtk.Label.New(null);

            private void Button_OnClicked (Gtk.Button sender, EventArgs e) => ++m_counter.PressCount;
        }
    }
}
