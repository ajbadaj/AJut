namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Input;
    using System.Windows.Markup;
    using AJut.Tree;
    using AJut.UX.Controls;
    using AJut.UX.PropertyInteraction;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// What an app saves when it calls <see cref="PropertyGrid.CommitPendingEdit"/> with text still being typed in a row, as a
    /// save shortcut does. The rows are templated and typed in through their own text boxes. WPF objects need an STA thread,
    /// so each test runs on one, and nothing is ever shown.
    /// </summary>
    [TestClass]
    public class WpfPropertyGridPendingEditTests
    {
        [TestMethod]
        public void WpfPropertyGrid_CommitPendingEdit_WritesTheTextBeingTyped_AndTypingGoesOn ()
        {
            StaTestThread.Run(() =>
            {
                var settings = new Settings();
                var test = new GridUnderTest(settings);
                TextBox title = test.StartTyping(nameof(Settings.Title), "Typed");
                title.Select(1, 2);
                Assert.AreEqual("Old", settings.Title, "Typing alone writes nothing");

                test.Grid.CommitPendingEdit();

                Assert.AreEqual("Typed", settings.Title);
                Assert.IsTrue(title.IsFocused, "The text box kept the focus");
                Assert.AreEqual("yp", title.SelectedText, "And its selection");

                // Typing goes on where it was, and is written the next time too
                title.SelectedText = "ap";
                test.Grid.CommitPendingEdit();
                Assert.AreEqual("Taped", settings.Title);
            });
        }

        [TestMethod]
        public void WpfPropertyGrid_CommitPendingEdit_SeveralItems_WritesThemAll ()
        {
            StaTestThread.Run(() =>
            {
                var items = new[] { new Settings(), new Settings { Title = "Other" } };
                var test = new GridUnderTest(items);
                test.StartTyping(nameof(Settings.Title), "Typed");

                test.Grid.CommitPendingEdit();

                CollectionAssert.AreEqual(new[] { "Typed", "Typed" }, items.Select(item => item.Title).ToArray());
            });
        }

        [TestMethod]
        public void WpfPropertyGrid_CommitPendingEdit_TextTheSourceCoerces_IsShownAsItWasKept_WithTheCursorInPlace ()
        {
            StaTestThread.Run(() =>
            {
                var settings = new Settings();
                var test = new GridUnderTest(settings);
                TextBox code = test.StartTyping(nameof(Settings.Code), "abc");
                code.CaretIndex = 2;

                test.Grid.CommitPendingEdit();
                StaTestThread.PumpDispatcher();

                Assert.AreEqual("ABC", settings.Code);
                Assert.AreEqual("ABC", code.Text);
                Assert.AreEqual(2, code.CaretIndex);
            });
        }

        [TestMethod]
        public void WpfPropertyGrid_CommitPendingEdit_DateBeingTyped_IsWritten_AndTextThatIsNoDateIsLeft ()
        {
            StaTestThread.Run(() =>
            {
                var settings = new Settings();
                var test = new GridUnderTest(settings);
                TextBox started = test.StartTyping(nameof(Settings.Started), "2026-12-24");

                test.Grid.CommitPendingEdit();
                Assert.AreEqual(new DateTime(2026, 12, 24), settings.Started);

                started.SelectAll();
                started.SelectedText = "soonish";
                test.Grid.CommitPendingEdit();
                Assert.AreEqual(new DateTime(2026, 12, 24), settings.Started, "Text that is no date is refused");
                Assert.AreEqual("soonish", started.Text, "And it stays as typed, to be fixed");
            });
        }

        [TestMethod]
        public void WpfPropertyGrid_CommitPendingEdit_NumberPastItsMaximum_IsPutBackInRange ()
        {
            StaTestThread.Run(() =>
            {
                var settings = new Settings();
                var test = new GridUnderTest(settings);
                TextBox count = test.StartTyping(nameof(Settings.Count), "5500");

                test.Grid.CommitPendingEdit();

                Assert.AreEqual(GridUnderTest.kMaximum, settings.Count);
                Assert.AreEqual(GridUnderTest.kMaximum.ToString(), count.Text);
            });
        }

        [TestMethod]
        public void WpfPropertyGrid_CommitPendingEdit_PathInsideTheFixedRoot_IsShortened ()
        {
            StaTestThread.Run(() =>
            {
                var settings = new Settings();
                var test = new GridUnderTest(settings);
                test.StartTyping(nameof(Settings.Folder), GridUnderTest.kFixedRoot + @"\Child");

                test.Grid.CommitPendingEdit();

                Assert.AreEqual("Child", settings.Folder);
            });
        }

        [TestMethod]
        [DataRow(nameof(Settings.Title))]
        [DataRow(nameof(Settings.Note))]
        [DataRow(nameof(Settings.Started))]
        [DataRow(nameof(Settings.Count))]
        public void WpfPropertyGrid_CommitPendingEdit_NothingTyped_WritesAndRaisesNothing (string focusedRow)
        {
            StaTestThread.Run(() =>
            {
                var settings = new Settings();
                var test = new GridUnderTest(settings);
                test.FocusRow(focusedRow);
                settings.Writes.Clear();

                test.Grid.CommitPendingEdit();

                Assert.AreEqual(String.Empty, String.Join(", ", settings.Writes));
                Assert.AreEqual(0, test.EditsReported);
                Assert.IsNull(settings.Note, "Text with no value yet is still that, not empty text");
            });
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>A grid with its rows built, whose rows can be typed in</summary>
        private sealed class GridUnderTest
        {
            public const int kMaximum = 10;
            public const string kFixedRoot = @"C:\AJutTest\Root";

            private static readonly Size kMeasureSize = new Size(500, 600);
            private readonly Border m_host;

            public GridUnderTest (Settings source) : this()
            {
                this.Grid.SetSingleItemSource(source);
                this.LayOut();
            }

            public GridUnderTest (IEnumerable<Settings> sources) : this()
            {
                this.Grid.SetItemsSource(sources);
                this.LayOut();
            }

            private GridUnderTest ()
            {
                var selector = new PropertyGridTemplateSelector();
                selector.RegisteredTemplates.Add("String", LoadTemplate("<TextBox Text=\"{Binding Path=EditValue, Mode=TwoWay}\"/>"));
                selector.RegisteredTemplates.Add("Int32", LoadTemplate($"<ajut:NumericEditor Value=\"{{Binding Path=EditValue, Mode=TwoWay}}\" Maximum=\"{kMaximum}\" OutOfBoundsResponse=\"FixOnCommit\"/>"));
                selector.RegisteredTemplates.Add("Path", LoadTemplate($"<ajut:PathSelectionControl SelectedPath=\"{{Binding Path=EditValue, Mode=TwoWay}}\" PathType=\"Folder\" ShortenPathToFixedRoot=\"True\" FixedRootPath=\"{kFixedRoot}\"/>"));

                this.Grid = new PropertyGrid { ItemTemplateSelector = selector };
                this.Grid.PropertyTreeChanged += this.Grid_OnPropertyTreeChanged;
                m_host = new Border { Child = this.Grid };
            }

            public PropertyGrid Grid { get; }

            /// <summary>How many edits the grid has raised</summary>
            public int EditsReported { get; private set; }

            /// <summary>Puts the focus in a row's text box. Nothing here is in a window, so it is the focus of the grid's focus scope, not the keyboard's.</summary>
            public TextBox FocusRow (string propertyName)
            {
                ContentPresenter editorArea = FindInVisualTree<ContentPresenter>(this.Grid)
                    .First(presenter => ReferenceEquals(presenter.ContentTemplateSelector, this.Grid.ItemTemplateSelector)
                        && (presenter.Content is PropertyEditTarget target)
                        && (target.PropertyPathTarget == propertyName));
                TextBox textBox = FindInVisualTree<TextBox>(editorArea).First();
                FocusManager.SetFocusedElement(FocusManager.GetFocusScope(this.Grid), textBox);
                return textBox;
            }

            /// <summary>Replaces a row's text as typing does, and leaves the focus in it</summary>
            public TextBox StartTyping (string propertyName, string text)
            {
                TextBox textBox = this.FocusRow(propertyName);
                textBox.SelectAll();
                textBox.SelectedText = text;
                return textBox;
            }

            private void LayOut ()
            {
                m_host.Measure(kMeasureSize);
                m_host.Arrange(new Rect(kMeasureSize));
                m_host.UpdateLayout();
                StaTestThread.PumpDispatcher();
            }

            private static IEnumerable<T> FindInVisualTree<T> (DependencyObject root)
            {
                return TreeTraversal<DependencyObject>.All(root, getChildrenMethodOverride: DependencyObjectXT.GetVisualChildren).OfType<T>();
            }

            private void Grid_OnPropertyTreeChanged (object sender, EventArgs e) => ++this.EditsReported;

            private static DataTemplate LoadTemplate (string editorXaml)
            {
                return (DataTemplate)XamlReader.Parse(
                    "<DataTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\""
                    + " xmlns:ajut=\"clr-namespace:AJut.UX.Controls;assembly=AJut.UX.Wpf\">"
                    + editorXaml
                    + "</DataTemplate>"
                );
            }
        }

        /// <summary>One of each kind of row that is typed in, noting every write</summary>
        private sealed class Settings : NotifyPropertyChanged
        {
            private string m_title = "Old";
            private string m_note;
            private string m_code = "X";
            private string m_folder = String.Empty;
            private DateTime m_started = new DateTime(2026, 1, 2);
            private int m_count = 5;

            public List<string> Writes { get; } = new List<string>();

            public string Title { get => m_title; set => this.Write(ref m_title, value, nameof(Title)); }
            public string Note { get => m_note; set => this.Write(ref m_note, value, nameof(Note)); }

            [PGCoerce(nameof(ToUpper))]
            public string Code { get => m_code; set => this.Write(ref m_code, value, nameof(Code)); }

            [PGEditor("Path")]
            public string Folder { get => m_folder; set => this.Write(ref m_folder, value, nameof(Folder)); }

            public DateTime Started { get => m_started; set => this.Write(ref m_started, value, nameof(Started)); }
            public int Count { get => m_count; set => this.Write(ref m_count, value, nameof(Count)); }

            private object ToUpper (object value) => ((string)value).ToUpperInvariant();

            private void Write<T> (ref T field, T value, string propertyName)
            {
                this.Writes.Add(propertyName);
                this.SetAndRaiseIfChanged(ref field, value, propertyName);
            }
        }
    }
}
