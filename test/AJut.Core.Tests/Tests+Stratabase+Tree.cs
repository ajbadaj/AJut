namespace AJut.Core.UnitTests
{
    using System;
    using System.Collections.ObjectModel;
    using System.ComponentModel;
    using AJut.Storage;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    [TestClass]
    public class Tests_Stratabase_Tree
    {
        [TestMethod]
        public void Stratabase_Tree_ListBasics_EvaluateAccessUsability ()
        {
            const int kStratumCount = 2;
            const int kBasicOverrideLayer = 0;
            const int kSecondaryOverrideLayer = 1;
            var sb = new Stratabase(kStratumCount);
            var tree = new AnOddStrataTree(sb);

            tree.SetRootInBaseline(Guid.NewGuid());
            Assert.IsNotNull(tree.Root);

            tree.Root.ChildrenAccess.InsertElementIntoOverrideLayer(kBasicOverrideLayer, 0, Guid.NewGuid());

            Guid next = Guid.NewGuid();
            Assert.IsTrue(sb.SetBaselinePropertyValue(next, nameof(AnOddStrataTreeItem.TrackedInd), 3));
            Assert.IsTrue(sb.SetBaselinePropertyValue(next, nameof(AnOddStrataTreeItem.Name), "Dude #3"));
            Assert.IsTrue(tree.Root.ChildrenAccess.AddElementIntoOverrideLayer(kBasicOverrideLayer, next));

            Assert.IsTrue(tree.Root.ChildrenAccess.InsertElementIntoOverrideLayer(kBasicOverrideLayer, 0, Guid.NewGuid()));
            Assert.IsTrue(tree.Root.ChildrenAccess.InsertElementIntoOverrideLayer(kBasicOverrideLayer, 0, Guid.NewGuid()));
            Assert.IsTrue(tree.Root.ChildrenAccess.InsertElementIntoOverrideLayer(kBasicOverrideLayer, 0, Guid.NewGuid()));
            Assert.IsTrue(tree.Root.ChildrenAccess.InsertElementIntoOverrideLayer(kBasicOverrideLayer, 0, Guid.NewGuid()));
            Assert.IsTrue(tree.Root.ChildrenAccess.InsertElementIntoOverrideLayer(kBasicOverrideLayer, 0, Guid.NewGuid()));
            Assert.IsTrue(tree.Root.ChildrenAccess.InsertElementIntoOverrideLayer(kBasicOverrideLayer, 0, Guid.NewGuid()));
            Assert.IsTrue(tree.Root.ChildrenAccess.InsertElementIntoOverrideLayer(kBasicOverrideLayer, 0, Guid.NewGuid()));

            Assert.AreEqual(9, tree.Root.Children.Count);

            Assert.IsTrue(tree.Root.ChildrenAccess.InsertElementIntoOverrideLayer(kBasicOverrideLayer, 5, Guid.NewGuid()));

            // Inserting into a later layer will give that layer priority, and it has a new list, so 
            Assert.IsTrue(tree.Root.ChildrenAccess.AddElementIntoOverrideLayer(kSecondaryOverrideLayer, Guid.NewGuid()));
            Assert.AreEqual(1, tree.Root.Children.Count);

            // Nuking that override layer
            tree.Root.ChildrenAccess.ObliterateLayer(kSecondaryOverrideLayer);
            Assert.AreEqual(kBasicOverrideLayer, tree.Root.ChildrenAccess.ActiveLayerIndex);
            Assert.AreEqual(10, tree.Root.Children.Count);


            // Copy elements and create new layer
            tree.Root.ChildrenAccess.ResetLayerByCopyingElements(kBasicOverrideLayer, kSecondaryOverrideLayer);
            Assert.AreEqual(kSecondaryOverrideLayer, tree.Root.ChildrenAccess.ActiveLayerIndex);
            Assert.AreEqual(10, tree.Root.Children.Count);
        }

        [TestMethod]
        public void Stratabase_AdaptedListProperty_RaisesValueChangedOncePerChange ()
        {
            var sb = new Stratabase(1);
            var item = new AnOddStrataTreeItem(sb);

            int valueChangedCount = 0;
            int propertyChangedCount = 0;
            int childCountWhenRaised = -1;
            item.ChildrenPropAdapter.ValueChanged += _OnValueChanged;
            item.PropertyChanged += _OnPropertyChanged;

            Assert.IsTrue(item.ChildrenAccess.AddElementIntoBaseline(Guid.NewGuid()));
            Assert.AreEqual(1, valueChangedCount);
            Assert.AreEqual(1, propertyChangedCount);
            Assert.AreEqual(1, childCountWhenRaised, "the adapted elements were out of date when ValueChanged was raised");

            item.ChildrenAccess.RemoveAllElementsFromBaseline();
            Assert.AreEqual(2, valueChangedCount);
            Assert.AreEqual(2, propertyChangedCount);
            Assert.AreEqual(0, childCountWhenRaised);

            item.PropertyChanged -= _OnPropertyChanged;
            item.ChildrenPropAdapter.ValueChanged -= _OnValueChanged;

            void _OnValueChanged (object sender, EventArgs e)
            {
                ++valueChangedCount;
                childCountWhenRaised = item.Children.Count;
            }

            void _OnPropertyChanged (object sender, PropertyChangedEventArgs e)
            {
                if (e.PropertyName == nameof(AnOddStrataTreeItem.Children))
                {
                    ++propertyChangedCount;
                }
            }
        }

        public class AnOddStrataTree : StratabaseBackedModel
        {
            private readonly AdaptedProperty<Guid, AnOddStrataTreeItem> m_root;

            public AnOddStrataTree (Stratabase sb) : base(Guid.NewGuid(), sb)
            {
                m_root = this.GenerateAdaptedProperty<Guid, AnOddStrataTreeItem>(nameof(Root), (sb, value) => new AnOddStrataTreeItem(sb, value));
            }

            public AnOddStrataTreeItem Root
            {
                get => m_root.Value;
            }

            public void SetRootInBaseline (Guid id)
            {
                m_root.Access.SetBaselineValue(id);
            }
            public void SetRootInOverride (int layer, Guid id)
            {
                m_root.Access.SetOverrideValue(layer, id);
            }
        }

        public class AnOddStrataTreeItem : StratabaseBackedModel
        {
            private static int g_tracker = 0;
            private readonly AdaptedListProperty<Guid, AnOddStrataTreeItem> m_children;
            private readonly Property<string> m_name;
            private readonly Property<int> m_trackedInd;

            public AnOddStrataTreeItem (Stratabase sb, Guid? id = null) : base(id ?? Guid.NewGuid(), sb)
            {
                m_children = this.GenerateAdaptedListProperty<Guid, AnOddStrataTreeItem>(nameof(Children), (sb, strataElement) => new AnOddStrataTreeItem(sb, strataElement));
                m_name = this.GenerateProperty<string>(nameof(Name));
                m_trackedInd = this.GenerateProperty<int>(nameof(TrackedInd), -1);
                m_trackedInd.Access.ValueChanged += _OnTrackedIndChanged;

                if (this.TrackedInd == -1)
                {
                    this.TrackedInd = g_tracker++;
                }

                void _OnTrackedIndChanged (object _sender, EventArgs _e)
                {
                    this.NameAccess.SetOverrideValue(0, $"Item #{this.TrackedInd}");
                }
            }

            public ReadOnlyObservableCollection<AnOddStrataTreeItem> Children => m_children.Value;
            public AdaptedListProperty<Guid, AnOddStrataTreeItem> ChildrenPropAdapter => m_children;
            public StrataPropertyListAccess<Guid> ChildrenAccess => m_children.Access;

            public StrataPropertyValueAccess<string> NameAccess => m_name.Access;
            public StrataPropertyValueAccess<int> TrackerIndexAccess => m_trackedInd.Access;

            public string Name
            {
                get => m_name.Value;
                set => m_name.Access.SetBaselineValue(value);
            }

            public int TrackedInd
            {
                get => m_trackedInd.Value;
                set => m_trackedInd.Access.SetBaselineValue(value);
            }

            public override string ToString ()
            {
                return this.Name;
            }
        }
    }
}
