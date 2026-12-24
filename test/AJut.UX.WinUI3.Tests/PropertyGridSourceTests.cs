namespace AJut.UX.WinUI3.Tests
{
    using System.Collections;
    using System.ComponentModel;
    using System.Linq;
    using AJut.UX.Controls;
    using AJut.UX.PropertyInteraction;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Data;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>That a <see cref="PropertyGrid"/> shows whichever source it was given last, the single item or the items</summary>
    [TestClass]
    public class PropertyGridSourceTests
    {
        [TestMethod]
        public void PropertyGrid_GivenOneSourceAfterTheOther_ShowsTheLast ()
        {
            Assert.AreEqual(new SourceOutcome("Age", HasSingleItem: false, HasItems: true), PropertyGridTestGrids.Sources.ItemsLast, "ItemsSource set over a SingleItemSource");
            Assert.AreEqual(new SourceOutcome("Sides", HasSingleItem: true, HasItems: false), PropertyGridTestGrids.Sources.SingleLast, "SingleItemSource set over an ItemsSource");
        }

        [TestMethod]
        public void PropertyGrid_BothSourcesBound_FollowsWhicheverIsSet ()
        {
            Assert.AreEqual("Age", PropertyGridTestGrids.Sources.BoundItems.Rows, "The items, while the bound single item is null");
            Assert.AreEqual("Sides", PropertyGridTestGrids.Sources.BoundSingleAfterItems.Rows, "The single item, once the bound items are null");
            Assert.AreEqual("Age", PropertyGridTestGrids.Sources.BoundItemsAfterSingle.Rows, "The items again, once the bound single item is null");
        }

        // Run by PropertyGridTestGrids, with every other test's grids
        internal static Outcomes MakeGrids ()
        {
            var itemsLast = new PropertyGrid { SingleItemSource = new Shape() };
            itemsLast.ItemsSource = new[] { new Person(), new Person() };

            var singleLast = new PropertyGrid { ItemsSource = new[] { new Person(), new Person() } };
            singleLast.SingleItemSource = new Shape();

            // A view model that has one of the two at a time, and lets go of it before it has the other
            var viewModel = new ViewModel { Many = new[] { new Person() } };
            var bound = new PropertyGrid();
            Bind(bound, PropertyGrid.SingleItemSourceProperty, viewModel, nameof(ViewModel.One));
            Bind(bound, PropertyGrid.ItemsSourceProperty, viewModel, nameof(ViewModel.Many));
            SourceOutcome boundItems = ReadSources(bound);

            viewModel.Many = null;
            viewModel.One = new Shape();
            SourceOutcome boundSingleAfterItems = ReadSources(bound);

            viewModel.One = null;
            viewModel.Many = new[] { new Person() };
            return new Outcomes(ReadSources(itemsLast), ReadSources(singleLast), boundItems, boundSingleAfterItems, ReadSources(bound));
        }

        private static void Bind (PropertyGrid grid, DependencyProperty property, ViewModel viewModel, string path)
        {
            BindingOperations.SetBinding(grid, property, new Binding { Source = viewModel, Path = new PropertyPath(path), Mode = BindingMode.OneWay });
        }

        private static SourceOutcome ReadSources (PropertyGrid grid)
        {
            string rows = string.Join(",", (grid.PropertyTreeItems ?? []).OfType<PropertyEditTarget>().Select(row => row.PropertyPathTarget));
            return new SourceOutcome(rows, grid.SingleItemSource != null, grid.ItemsSource != null);
        }

        // ===========[ Subclasses/structs ]===================================
        public class Shape
        {
            public int Sides { get; set; } = 4;
        }

        public class Person
        {
            public int Age { get; set; } = 30;
        }

        public class ViewModel : INotifyPropertyChanged
        {
            private object m_one;
            private IEnumerable m_many;

            public event PropertyChangedEventHandler PropertyChanged;

            public object One
            {
                get => m_one;
                set
                {
                    m_one = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(One)));
                }
            }

            public IEnumerable Many
            {
                get => m_many;
                set
                {
                    m_many = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Many)));
                }
            }
        }

        internal sealed record Outcomes (
            SourceOutcome ItemsLast,
            SourceOutcome SingleLast,
            SourceOutcome BoundItems,
            SourceOutcome BoundSingleAfterItems,
            SourceOutcome BoundItemsAfterSingle
        );

        internal sealed record SourceOutcome (string Rows, bool HasSingleItem, bool HasItems);
    }
}
