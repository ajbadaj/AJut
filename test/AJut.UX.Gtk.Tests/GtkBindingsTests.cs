namespace AJut.UX.Tests
{
    using System;
    using System.Windows.Input;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// Each GTK binding with a real widget: what the model has shows, what the user does to the widget reaches the model, and
    /// neither happens once the set is disposed
    /// </summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class GtkBindingsTests
    {
        private readonly Model m_model = new Model();
        private BindingSet m_bindings;
        private TestWindow m_window;
        private TestWindow m_secondWindow;

        [TestInitialize]
        public void Setup () => m_bindings = GtkTestThread.Run(() => new BindingSet());

        [TestCleanup]
        public void Teardown () => GtkTestThread.Run(() =>
        {
            m_bindings.Dispose();
            m_window?.Dispose();
            m_secondWindow?.Dispose();
        });

        [TestMethod]
        public void BindText_Live_EveryKeystrokeReachesTheModel ()
        {
            Gtk.Entry entry = this.Show(() =>
            {
                m_model.Text = "a";
                var entry = Gtk.Entry.New();
                m_bindings.BindText(entry, m_model, nameof(Model.Text), () => m_model.Text, value => m_model.Text = value);
                return entry;
            });
            Assert.AreEqual("a", GtkTestThread.Run(entry.GetText));

            HiddenKeyboard.Focus(entry);
            HiddenKeyboard.Tap("End");
            HiddenKeyboard.Tap("b");
            GtkTestThread.WaitUntil(() => m_model.Text == "ab", "the key reached the model");

            GtkTestThread.Run(() => m_model.Text = "from the model");
            Assert.AreEqual("from the model", GtkTestThread.Run(entry.GetText));

            this.AssertDisposedSetDoesNothing(() => entry.SetText("later"), () => m_model.Text, () => m_model.Text = "changed", entry.GetText);
        }

        [TestMethod]
        [DataRow("Return")]
        [DataRow("Tab")]
        public void BindText_CommitOnly_WaitsForReturnOrForTheFocusToLeave (string commitKey)
        {
            Gtk.Button next = GtkTestThread.Run(() => Gtk.Button.NewWithLabel("Next"));
            Gtk.Entry entry = this.ShowCommitOnlyEntry(next);
            HiddenKeyboard.Focus(entry);
            HiddenKeyboard.Tap("b");
            GtkTestThread.WaitUntil(() => entry.GetText() == "b", "the key was typed");
            Assert.AreEqual("", m_model.Text, "Typing alone wrote the model");

            HiddenKeyboard.Tap(commitKey);
            GtkTestThread.WaitUntil(() => m_model.Text == "b", "the text reached the model");
        }

        [TestMethod]
        public void BindText_CommitOnly_WindowSwitchedAwayFromAndBack_KeepsTheHalfTypedText_AndTheCursor ()
        {
            Gtk.Button next = GtkTestThread.Run(() => Gtk.Button.NewWithLabel("Next"));
            Gtk.Entry entry = this.ShowCommitOnlyEntry(next);
            HiddenKeyboard.Focus(entry);
            HiddenKeyboard.Tap("a");
            HiddenKeyboard.Tap("c");
            HiddenKeyboard.Tap("Left");
            GtkTestThread.WaitUntil(() => (entry.GetText() == "ac") && (entry.GetPosition() == 1), "the cursor is between the two");

            m_secondWindow = HiddenKeyboard.SwitchToNewWindow(m_window.Window);
            Assert.AreEqual("", GtkTestThread.Run(() => m_model.Text), "Going to another window wrote the model");

            HiddenKeyboard.SwitchTo(m_window.Window);
            HiddenKeyboard.Tap("b");
            GtkTestThread.WaitUntil(() => entry.GetText() == "abc", "the next key went in where the cursor was");
            Assert.AreEqual("", GtkTestThread.Run(() => m_model.Text));
            HiddenKeyboard.Tap("Tab");
            GtkTestThread.WaitUntil(() => m_model.Text == "abc", "leaving the entry wrote the model");
        }

        // GTK says nothing of the entry losing the focus then, since it had none to lose
        [TestMethod]
        [DataRow(true, DisplayName = "The window closed")]
        [DataRow(false, DisplayName = "The focus moved on")]
        public void BindText_CommitOnly_LeftWhileItsWindowIsNotActive_WritesTheModel (bool isWindowClosed)
        {
            Gtk.Button next = GtkTestThread.Run(() => Gtk.Button.NewWithLabel("Next"));
            Gtk.Entry entry = this.ShowCommitOnlyEntry(next);
            HiddenKeyboard.Focus(entry);
            HiddenKeyboard.Tap("b");
            GtkTestThread.WaitUntil(() => entry.GetText() == "b", "the key was typed");

            m_secondWindow = HiddenKeyboard.SwitchToNewWindow(m_window.Window);
            GtkTestThread.Run(() =>
            {
                if (isWindowClosed)
                {
                    m_window.Window.Close();
                }
                else
                {
                    next.GrabFocus();
                }

                Assert.AreEqual("b", m_model.Text);
            });
        }

        [TestMethod]
        public void BindLabel_ModelChanges_Shows ()
        {
            Gtk.Label label = this.Show(() =>
            {
                m_model.Text = "from the start";
                var label = Gtk.Label.New(null);
                m_bindings.BindLabel(label, m_model, nameof(Model.Text), () => m_model.Text);
                return label;
            });

            GtkTestThread.Run(() => m_model.Text = "shown");
            Assert.AreEqual("shown", GtkTestThread.Run(label.GetText));
            GtkTestThread.Run(() => m_model.Text = null);
            Assert.AreEqual("", GtkTestThread.Run(label.GetText));
        }

        [TestMethod]
        public void BindChecked_CheckBox_GoesBothWays () => this.CheckGoesBothWays(
            Gtk.CheckButton.New,
            box => m_bindings.BindChecked(box, m_model, nameof(Model.IsOn), () => m_model.IsOn, value => m_model.IsOn = value),
            box => box.GetActive()
        );

        [TestMethod]
        public void BindChecked_StockToggleButton_GoesBothWays () => this.CheckGoesBothWays(
            () => Gtk.ToggleButton.NewWithLabel("Toggle"),
            toggle => m_bindings.BindChecked(toggle, m_model, nameof(Model.IsOn), () => m_model.IsOn, value => m_model.IsOn = value),
            toggle => toggle.GetActive()
        );

        [TestMethod]
        public void BindChecked_Switch_GoesBothWays () => this.CheckGoesBothWays(
            Gtk.Switch.New,
            toggle => m_bindings.BindChecked(toggle, m_model, nameof(Model.IsOn), () => m_model.IsOn, value => m_model.IsOn = value),
            toggle => toggle.GetActive()
        );

        [TestMethod]
        public void BindChecked_AJutToggleButton_GoesBothWays () => this.CheckGoesBothWays(
            AJutToggleButton.New,
            toggle => m_bindings.BindChecked(toggle, m_model, nameof(Model.IsOn), () => m_model.IsOn, value => m_model.IsOn = value),
            toggle => toggle.IsChecked
        );

        [TestMethod]
        public void BindDoubleValue_Slider_GoesBothWays ()
        {
            Gtk.Scale slider = this.Show(() =>
            {
                m_model.Amount = 20;
                var slider = Gtk.Scale.NewWithRange(Gtk.Orientation.Horizontal, 0, 100, 1);
                slider.SetSizeRequest(200, -1);
                m_bindings.BindDoubleValue(slider, m_model, nameof(Model.Amount), () => m_model.Amount, value => m_model.Amount = value, BindingComparers.Tolerance(0.001));
                return slider;
            });
            Assert.AreEqual(20, GtkTestThread.Run(slider.GetValue));

            HiddenKeyboard.Focus(slider);
            HiddenKeyboard.Tap("End");
            GtkTestThread.WaitUntil(() => m_model.Amount == 100, "the slider reached the model");
            this.AssertDisposedSetDoesNothing(() => slider.SetValue(5), () => m_model.Amount, () => m_model.Amount = 60, slider.GetValue);
        }

        [TestMethod]
        public void BindDoubleValue_SpinButton_GoesBothWays ()
        {
            Gtk.SpinButton spinner = this.Show(() =>
            {
                m_model.Amount = 20;
                var spinner = Gtk.SpinButton.NewWithRange(0, 100, 1);
                m_bindings.BindDoubleValue(spinner, m_model, nameof(Model.Amount), () => m_model.Amount, value => m_model.Amount = value);
                return spinner;
            });
            Assert.AreEqual(20, GtkTestThread.Run(spinner.GetValue));

            HiddenKeyboard.Focus(spinner);
            HiddenKeyboard.Tap("Up");
            GtkTestThread.WaitUntil(() => m_model.Amount == 21, "the step reached the model");
            this.AssertDisposedSetDoesNothing(() => spinner.SetValue(5), () => m_model.Amount, () => m_model.Amount = 60, spinner.GetValue);
        }

        [TestMethod]
        public void BindSelectedIndex_DropDown_GoesBothWays ()
        {
            Gtk.DropDown dropDown = this.Show(() =>
            {
                m_model.Index = 1;
                var dropDown = Gtk.DropDown.NewFromStrings(new[] { "Zero", "One", "Two" });
                m_bindings.BindSelectedIndex(dropDown, m_model, nameof(Model.Index), () => m_model.Index, value => m_model.Index = value);
                return dropDown;
            });
            Assert.AreEqual(1u, GtkTestThread.Run(dropDown.GetSelected));

            // GTK reports a pick from the list the same way as this
            GtkTestThread.Run(() => dropDown.SetSelected(2));
            Assert.AreEqual(2, m_model.Index, "The pick reached the model");
            this.AssertDisposedSetDoesNothing(() => dropDown.SetSelected(0), () => m_model.Index, () => m_model.Index = 1, dropDown.GetSelected);
        }

        [TestMethod]
        public void BindVisibleAndBindEnabled_ModelChanges_AppliesThem ()
        {
            Gtk.Button button = this.Show(() =>
            {
                m_model.IsOn = true;
                var button = Gtk.Button.NewWithLabel("Button");
                m_bindings.BindVisible(button, m_model, nameof(Model.IsOn), () => m_model.IsOn);
                m_bindings.BindEnabled(button, m_model, nameof(Model.Amount), () => m_model.Amount > 0);
                return button;
            });

            GtkTestThread.Run(() =>
            {
                Assert.IsTrue(button.GetVisible());
                Assert.IsFalse(button.IsSensitive());
                m_model.IsOn = false;
                m_model.Amount = 1;
                Assert.IsFalse(button.GetVisible());
                Assert.IsTrue(button.IsSensitive());
            });
        }

        [TestMethod]
        public void BindCommand_StockAndAJutButtons_RunItOnlyWhileItCanRun ()
        {
            var command = new RunCounter();
            AJutButton ajutButton = GtkTestThread.Run(AJutButton.New);
            Gtk.Button button = this.Show(() =>
            {
                var button = Gtk.Button.NewWithLabel("Stock");
                ajutButton.Title = "AJut";
                m_bindings.BindCommand(button, command);
                m_bindings.BindCommand(ajutButton, command);
                return button;
            }, ajutButton);

            HiddenPointer.Click(button);
            GtkTestThread.WaitUntil(() => command.Runs == 1, "the stock button ran the command");
            HiddenPointer.Click(ajutButton);
            GtkTestThread.WaitUntil(() => command.Runs == 2, "the AJut button ran the command");

            GtkTestThread.Run(() =>
            {
                command.CanRun = false;
                Assert.IsFalse(button.IsSensitive());
                Assert.IsFalse(ajutButton.IsSensitive());

                m_bindings.Dispose();
                command.CanRun = true;
                Assert.IsFalse(button.IsSensitive(), "A disposed set still followed the command");
            });
        }

        [TestMethod]
        public void Dispose_WidgetKept_LetsGoOfTheModelAndWhatTheReadersCaptured ()
        {
            Gtk.Entry entry = null;
            WeakReference model = GtkTestThread.Run(() => _BindAndDispose(out entry));

            GtkTestThread.WaitUntil(
                () =>
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    return !model.IsAlive;
                },
                "the model was collected while the entry it had been bound to is still here"
            );
            GC.KeepAlive(entry);

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
            static WeakReference _BindAndDispose (out Gtk.Entry entry)
            {
                var model = new Model();
                entry = Gtk.Entry.New();
                using (var bindings = new BindingSet())
                {
                    bindings.BindText(entry, model, nameof(Model.Text), () => model.Text, value => model.Text = value);
                }

                return new WeakReference(model);
            }
        }

        // ===========[ Helper Methods ]===================================
        private T Show<T> (Func<T> make, params Gtk.Widget[] others)
            where T : Gtk.Widget
        {
            T widget = GtkTestThread.Run(make);
            GtkTestThread.Run(() =>
            {
                m_window = new TestWindow(widget);
                Array.ForEach(others, m_window.Add);
            });
            GtkTestThread.WaitUntil(() => widget.GetMapped() && (widget.GetWidth() > 0), "the widget is showing");
            return widget;
        }

        private Gtk.Entry ShowCommitOnlyEntry (Gtk.Widget next) => this.Show(() =>
        {
            var entry = Gtk.Entry.New();
            m_bindings.BindText(entry, m_model, nameof(Model.Text), () => m_model.Text, value => m_model.Text = value, commitOnly: true);
            return entry;
        }, next);

        private void CheckGoesBothWays<T> (Func<T> make, Action<T> bind, Func<T, bool> readIsOn)
            where T : Gtk.Widget
        {
            T widget = this.Show(() =>
            {
                m_model.IsOn = true;
                T widget = make();
                bind(widget);
                return widget;
            });
            Assert.IsTrue(GtkTestThread.Run(() => readIsOn(widget)), "The model's value showed from the start");

            HiddenPointer.Click(widget);
            GtkTestThread.WaitUntil(() => !m_model.IsOn, "the click reached the model");
            GtkTestThread.Run(() => m_model.IsOn = true);
            Assert.IsTrue(GtkTestThread.Run(() => readIsOn(widget)), "A change in the model showed");

            GtkTestThread.Run(m_bindings.Dispose);
            HiddenPointer.Click(widget);
            GtkTestThread.WaitUntil(() => !readIsOn(widget), "the click after Dispose changed the widget");
            Assert.IsTrue(m_model.IsOn, "A disposed set still wrote the model");
        }

        private void AssertDisposedSetDoesNothing<TModel, TWidget> (Action editWidget, Func<TModel> readModel, Action editModel, Func<TWidget> readWidget) => GtkTestThread.Run(() =>
        {
            m_bindings.Dispose();
            TModel model = readModel();
            editWidget();
            Assert.AreEqual(model, readModel(), "A disposed set still wrote the model");
            TWidget widget = readWidget();
            editModel();
            Assert.AreEqual(widget, readWidget(), "A disposed set still showed the model");
        });

        // ===========[ Subclasses/structs ]===================================
        private sealed class RunCounter : ICommand
        {
            private bool m_canRun = true;

            public event EventHandler CanExecuteChanged;

            public int Runs { get; private set; }

            public bool CanRun
            {
                set
                {
                    m_canRun = value;
                    this.CanExecuteChanged?.Invoke(this, EventArgs.Empty);
                }
            }

            public bool CanExecute (object parameter) => m_canRun;
            public void Execute (object parameter) => ++this.Runs;
        }

        private sealed class Model : NotifyPropertyChanged
        {
            private string m_text = "";
            public string Text
            {
                get => m_text;
                set => this.SetAndRaiseIfChanged(ref m_text, value);
            }

            private bool m_isOn;
            public bool IsOn
            {
                get => m_isOn;
                set => this.SetAndRaiseIfChanged(ref m_isOn, value);
            }

            private double m_amount;
            public double Amount
            {
                get => m_amount;
                set => this.SetAndRaiseIfChanged(ref m_amount, value);
            }

            private int m_index;
            public int Index
            {
                get => m_index;
                set => this.SetAndRaiseIfChanged(ref m_index, value);
            }
        }
    }
}
