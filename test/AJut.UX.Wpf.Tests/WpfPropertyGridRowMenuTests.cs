namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Reflection;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Media;
    using AJut.UX.Controls;
    using AJut.UX.PropertyInteraction;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// When a WPF PropertyGrid lets the menu on a row's label open. A test raises ContextMenuOpening on the label, as WPF does
    /// before it opens a menu: handled means no menu. WPF objects need an STA thread, and nothing is ever shown.
    /// </summary>
    [TestClass]
    public class WpfPropertyGridRowMenuTests
    {
        private static readonly Size kGridSize = new Size(400, 400);

        [TestMethod]
        public void WpfPropertyGrid_RowMenu_OpensOnlyWhileTheValueIsAwayFromItsDefault ()
        {
            StaTestThread.Run(() =>
            {
                PropertyGrid grid = MakeGrid();
                Border label = LabelOf(grid, nameof(Source.Count));
                var count = (PropertyEditTarget)label.DataContext;
                Assert.IsFalse(IsMenuLetOpen(label), "At its default, Set to default would be the only entry, and grayed out");

                count.EditValue = 9;
                Assert.IsTrue(IsMenuLetOpen(label), "The value has left its default since");

                count.EditValue = 0;
                Assert.IsFalse(IsMenuLetOpen(label), "The value is back at its default");
            });
        }

        [TestMethod]
        public void WpfPropertyGrid_RowMenu_WithAnEntryOfItsOwn_OpensAtTheDefaultToo ()
        {
            StaTestThread.Run(() =>
            {
                PropertyGrid grid = MakeGrid();
                Border label = LabelOf(grid, nameof(Source.Count));
                label.ContextMenu.Items.Add(new MenuItem { Header = "Copy name" });

                Assert.IsTrue(IsMenuLetOpen(label));
            });
        }

        [TestMethod]
        public void WpfPropertyGrid_MenuOnSomethingInsideALabel_IsLeftAlone ()
        {
            StaTestThread.Run(() =>
            {
                PropertyGrid grid = MakeGrid();
                Border label = LabelOf(grid, nameof(Source.Count));
                TextBlock name = FindInVisualTree<TextBlock>(label).First();
                name.ContextMenu = new ContextMenu { Items = { new MenuItem { Header = "Copy name" } } };

                Assert.IsTrue(IsMenuLetOpen(name));
            });
        }

        // ===========[ Helpers ]===============================================
        private static PropertyGrid MakeGrid ()
        {
            var grid = new PropertyGrid { ItemTemplateSelector = new PropertyGridTemplateSelector() };
            grid.SetSingleItemSource(new Source());
            var host = new Border { Child = grid };
            host.Measure(kGridSize);
            host.Arrange(new Rect(kGridSize));
            host.UpdateLayout();
            StaTestThread.PumpDispatcher();
            return grid;
        }

        private static Border LabelOf (PropertyGrid grid, string propertyName)
        {
            Border label = FindInVisualTree<Border>(grid)
                .FirstOrDefault(border => (border.Name == "PART_PropertyRowLabel")
                    && ((border.DataContext as PropertyEditTarget)?.PropertyPathTarget == propertyName));
            Assert.IsNotNull(label, $"The grid should have built the {propertyName} row");
            return label;
        }

        private static bool IsMenuLetOpen (FrameworkElement clicked)
        {
            // Only WPF makes these, so the constructor isn't public: (object source, bool opening)
            var opening = (ContextMenuEventArgs)Activator.CreateInstance(
                typeof(ContextMenuEventArgs),
                BindingFlags.Instance | BindingFlags.NonPublic,
                null,
                new object[] { clicked, true },
                CultureInfo.InvariantCulture
            );
            clicked.RaiseEvent(opening);
            return !opening.Handled;
        }

        private static IEnumerable<T> FindInVisualTree<T> (DependencyObject root) where T : DependencyObject
        {
            int childCount = VisualTreeHelper.GetChildrenCount(root);
            for (int index = 0; index < childCount; ++index)
            {
                DependencyObject child = VisualTreeHelper.GetChild(root, index);
                if (child is T match)
                {
                    yield return match;
                }

                foreach (T descendant in FindInVisualTree<T>(child))
                {
                    yield return descendant;
                }
            }
        }

        // ===========[ Subclasses/structs ]====================================
        private sealed class Source
        {
            public int Count { get; set; }
        }
    }
}
