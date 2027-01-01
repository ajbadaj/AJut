namespace AJut.UX.Tests
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Linq;
    using System.Windows.Input;
    using AJut.UX.PropertyInteraction;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// An edit made in a row reaches the object the row stands for: after the source replaces a sub-object, changes a list
    /// in place, or hides and shows the row, and in every item when the grid shows several
    /// </summary>
    [TestClass]
    public class PropertyGridTargetingTests
    {
        // ===========[ A replaced sub-object ]=================================
        [TestMethod]
        public void PGTargeting_SubObjectReplaced_ShowsAndEditsTheNewOne ()
        {
            Address original = new Address { City = "A" };
            Person source = new Person { Address = original };
            PropertyGridController controller = Show(source);

            source.Address = new Address { City = "B" };
            Assert.AreEqual("B", Find(controller, nameof(Address.City)).EditValue, "The row shows the new object's value");

            Find(controller, nameof(Address.City)).EditValue = "C";
            Assert.AreEqual("C", source.Address.City, "The edit reaches the new object");
            Assert.AreEqual("A", original.City, "The replaced object is left alone");
        }

        [TestMethod]
        public void PGTargeting_SubObjectReplaced_KeepsItsRowsAndExpansion ()
        {
            Person source = new Person { Address = new Address { City = "A" } };
            PropertyGridController controller = Show(source);
            PropertyEditTarget city = Find(controller, nameof(Address.City));
            Find(controller, nameof(Person.Address)).IsExpanded = true;

            source.Address = new Address { City = "B" };

            Assert.IsTrue(Find(controller, nameof(Person.Address)).IsExpanded);
            Assert.AreSame(city, Find(controller, nameof(Address.City)), "An editor in the row keeps its focus");
        }

        [TestMethod]
        public void PGTargeting_SubObjectReplacedByAnEqualOne_EditsTheNewOne ()
        {
            EqualByValueHolder source = new EqualByValueHolder { Size = new EqualByValueSize { Width = 1 } };
            PropertyGridController controller = Show(source);

            source.Size = new EqualByValueSize { Width = 1 };
            source.RaiseSizeChanged();
            Find(controller, nameof(EqualByValueSize.Width)).EditValue = 5;

            Assert.AreEqual(5, source.Size.Width);
        }

        [TestMethod]
        public void PGTargeting_SubObjectReplacedByAnotherType_ShowsThatTypesRows ()
        {
            Person source = new Person { Address = new Address { City = "A" } };
            PropertyGridController controller = Show(source);

            source.Address = new ForeignAddress { City = "B", Country = "C" };
            Find(controller, nameof(ForeignAddress.Country)).EditValue = "D";

            Assert.AreEqual("D", ((ForeignAddress)source.Address).Country);
        }

        [TestMethod]
        public void PGTargeting_SubObjectSetAfterStartingNull_GetsRowsThatAreFollowed ()
        {
            Person source = new Person();
            PropertyGridController controller = Show(source);
            Assert.IsFalse(Find(controller, nameof(Person.Address)).IsExpandable, "There is nothing to expand while it is null");

            source.Address = new Address { City = "A" };
            Assert.IsTrue(Find(controller, nameof(Person.Address)).IsExpandable);

            int raised = CountTreeChanges(controller, () => Find(controller, nameof(Address.City)).EditValue = "B");
            Assert.AreEqual("B", source.Address.City);
            Assert.AreEqual(1, raised);
        }

        [TestMethod]
        public void PGTargeting_SubObjectSetToNull_HasNoRows ()
        {
            Person source = new Person { Address = new Address { City = "A" } };
            PropertyGridController controller = Show(source);

            source.Address = null;

            PropertyEditTarget address = Find(controller, nameof(Person.Address));
            Assert.AreEqual(0, address.Children.Count);
            Assert.IsFalse(address.IsExpandable);
        }

        [TestMethod]
        public void PGTargeting_ListInAReplacedSubObject_AddsToTheNewOne ()
        {
            ListOwner source = new ListOwner();
            PropertyGridController controller = Show(source);
            Bag original = source.Bag;

            source.Bag = new Bag();
            ((PropertyGridListContext)Find(controller, nameof(Bag.Numbers)).EditContext).AddElement();

            Assert.AreEqual(3, source.Bag.Numbers.Count);
            Assert.AreEqual(2, original.Numbers.Count);
        }

        [TestMethod]
        public void PGTargeting_ElevatedSubObjectReplaced_FollowsTheNewOneAndLetsGoOfTheOld ()
        {
            ElevatedOwner source = new ElevatedOwner { Child = new CountedSubscriptionSource() };
            PropertyGridController controller = Show(source);
            CountedSubscriptionSource original = source.Child;

            source.Child = new CountedSubscriptionSource();

            Assert.AreEqual(0, original.SubscriberCount, "The replaced object");
            Assert.AreEqual(1, source.Child.SubscriberCount, "The new object");

            source.Child.Name = "changed";
            Assert.AreEqual("changed", Find(controller, nameof(ElevatedOwner.Child)).EffectiveEditorTarget.EditValue);
        }

        [TestMethod]
        public void PGTargeting_ObjectEditedByItsOwnEditorReplaced_FollowsTheNewOneAndLetsGoOfTheOld ()
        {
            OwnEditorOwner source = new OwnEditorOwner { Child = new CountedSubscriptionSource() };
            PropertyGridController controller = Show(source);
            CountedSubscriptionSource original = source.Child;

            source.Child = new CountedSubscriptionSource();
            Assert.AreEqual(0, original.SubscriberCount, "The replaced object");

            int raised = CountTreeChanges(controller, () => source.Child.Name = "changed");
            Assert.AreEqual(1, raised, "An edit made inside the new object is reported");
        }

        // ===========[ A sub-object set to null ]==============================
        [TestMethod]
        public void PGTargeting_ElevatedSubObjectSetToNullAndBack_DoesNotThrow_AndEditsTheNewOne ()
        {
            ElevatedOwner source = new ElevatedOwner { Child = new CountedSubscriptionSource() };
            PropertyGridController controller = Show(source);

            source.Child = null;
            Assert.IsNull(Find(controller, nameof(ElevatedOwner.Child)).ElevatedChildTarget, "A null object has nothing to edit inline");

            source.Child = new CountedSubscriptionSource();
            Find(controller, nameof(ElevatedOwner.Child)).ElevatedChildTarget.EditValue = "edited";
            Assert.AreEqual("edited", source.Child.Name);
        }

        // ===========[ A list changed in place ]===============================
        [TestMethod]
        public void PGTargeting_ListElementRemovedInPlace_RowsAndEditsFollow ()
        {
            AddressBook source = new AddressBook();
            PropertyGridController controller = Show(source);

            source.RemoveFirst();

            PropertyEditTarget list = Find(controller, nameof(AddressBook.Items));
            Assert.AreEqual(1, list.Children.Count);
            Assert.AreEqual(1, ((PropertyGridListContext)list.EditContext).ElementCount);

            ((PropertyEditTarget)((PropertyEditTarget)list.Children[0]).Children[0]).EditValue = "edited";
            Assert.AreEqual("edited", source.Items[0].City);
        }

        [TestMethod]
        public void PGTargeting_ListElementReplacedInPlace_EditsTheNewOne ()
        {
            AddressBook source = new AddressBook();
            PropertyGridController controller = Show(source);

            source.ReplaceFirst(new Address { City = "new" });
            PropertyEditTarget first = (PropertyEditTarget)Find(controller, nameof(AddressBook.Items)).Children[0];
            ((PropertyEditTarget)first.Children[0]).EditValue = "edited";

            Assert.AreEqual("edited", source.Items[0].City);
        }

        [TestMethod]
        public void PGTargeting_ListClearedByAButton_HasNoRows ()
        {
            AddressBook source = new AddressBook();
            PropertyGridController controller = Show(source);

            Click(controller, nameof(AddressBook.ClearItems));

            Assert.AreEqual(0, Find(controller, nameof(AddressBook.Items)).Children.Count);
        }

        [TestMethod]
        public void PGTargeting_ListElementRemoved_LetsGoOfWhatIsNestedInIt ()
        {
            NestedListOwner source = new NestedListOwner();
            PropertyGridController controller = Show(source);
            CountedSubscriptionSource nested = source.Items[0].Child;
            Assert.AreEqual(1, nested.SubscriberCount, "Followed while its element is in the list");

            ((PropertyGridListContext)Find(controller, nameof(NestedListOwner.Items)).EditContext).RemoveElementAt(0);

            Assert.AreEqual(0, nested.SubscriberCount);
        }

        [TestMethod]
        public void PGTargeting_PlainListValueEdited_KeepsItsRow ()
        {
            NumberBook source = new NumberBook();
            PropertyGridController controller = Show(source);
            PropertyEditTarget list = Find(controller, nameof(NumberBook.Numbers));
            PropertyEditTarget first = (PropertyEditTarget)list.Children[0];

            first.EditValue = 7;
            source.RaiseNumbersChanged();
            Assert.AreSame(first, list.Children[0], "The change is the edit just made in that row");

            source.Numbers[0] = 8;
            source.RaiseNumbersChanged();
            Assert.AreEqual(8, first.EditValue);
        }

        [TestMethod]
        public void PGTargeting_ListReReadUnchanged_KeepsItsRowsAndReportsNothing ()
        {
            AddressBook source = new AddressBook();
            PropertyGridController controller = Show(source);
            PropertyEditTarget list = Find(controller, nameof(AddressBook.Items));
            object[] rows = list.Children.ToArray();

            int raised = CountTreeChanges(controller, controller.RefreshAllTargets);

            CollectionAssert.AreEqual(rows, list.Children.ToArray());
            Assert.AreEqual(0, raised);
        }

        // ===========[ Several items ]=========================================
        [TestMethod]
        public void PGTargeting_SeveralItems_AnEditReachesEveryItem ()
        {
            Person[] items =
            {
                new Person { Name = "1", Address = new Address { City = "1" } },
                new Person { Name = "2", Address = new Address { City = "2" } },
                new Person { Name = "3", Address = new Address { City = "3" } },
            };
            PropertyGridController controller = ShowSeveral(items);

            int raised = CountTreeChanges(controller, () => Find(controller, nameof(Person.Name)).EditValue = "all");
            Find(controller, nameof(Address.City)).EditValue = "everywhere";

            CollectionAssert.AreEqual(new[] { "all", "all", "all" }, items.Select(i => i.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "everywhere", "everywhere", "everywhere" }, items.Select(i => i.Address.City).ToArray(), "A sub-object's row");
            Assert.AreEqual(1, raised, "One edit is reported once");
        }

        [TestMethod]
        public void PGTargeting_SeveralItems_OnlySharedPropertiesGetRows ()
        {
            PropertyGridController controller = ShowSeveral(
                new Address { City = "1" },
                new ForeignAddress { City = "2", Country = "2" },
                new NumberedCity { City = "3", Country = 3 }
            );

            CollectionAssert.AreEqual(
                new[] { nameof(Address.City) },
                controller.Manager.Items.Select(t => t.PropertyPathTarget).ToArray(),
                "Country is not on every item, and is a number on one of those that have it"
            );
        }

        [TestMethod]
        public void PGTargeting_SeveralItems_ReadOnlyOnOneIsReadOnlyForAll ()
        {
            Address editable = new Address { City = "1" };
            PropertyGridController controller = ShowSeveral(editable, new FixedCity());

            PropertyEditTarget city = Find(controller, nameof(Address.City));
            city.EditValue = "edited";

            Assert.IsTrue(city.IsReadOnly);
            Assert.AreEqual("1", editable.City);
        }

        [TestMethod]
        public void PGTargeting_SeveralItems_ShowIfShowsOnlyWhenEveryItemAgrees ()
        {
            ShowIfTestSource first = new ShowIfTestSource { ShowExtra = true };
            ShowIfTestSource second = new ShowIfTestSource();
            PropertyGridController controller = ShowSeveral(first, second);
            Assert.IsNull(TryFind(controller, nameof(ShowIfTestSource.ConditionalValue)), "Only the first item shows it");

            second.ShowExtra = true;
            Find(controller, nameof(ShowIfTestSource.ConditionalValue)).EditValue = "both";

            Assert.AreEqual("both", first.ConditionalValue);
            Assert.AreEqual("both", second.ConditionalValue);
        }

        [TestMethod]
        public void PGTargeting_SeveralItems_AnElevatedEditReachesEveryItem ()
        {
            ElevatedOwner first = new ElevatedOwner { Child = new CountedSubscriptionSource() };
            ElevatedOwner second = new ElevatedOwner { Child = new CountedSubscriptionSource() };
            PropertyGridController controller = ShowSeveral(first, second);

            Find(controller, nameof(ElevatedOwner.Child)).EffectiveEditorTarget.EditValue = "both";
            Assert.AreEqual("both", first.Child.Name);
            Assert.AreEqual("both", second.Child.Name);

            controller.Dispose();
            Assert.AreEqual(0, first.Child.SubscriberCount);
            Assert.AreEqual(0, second.Child.SubscriberCount);
        }

        [TestMethod]
        public void PGTargeting_SeveralItems_ASubObjectReplacedOnTheSecond_IsTheOneEdited ()
        {
            Person first = new Person { Address = new Address { City = "1" } };
            Person second = new Person { Address = new Address { City = "2" } };
            PropertyGridController controller = ShowSeveral(first, second);

            second.Address = new Address { City = "new" };
            Find(controller, nameof(Address.City)).EditValue = "both";

            Assert.AreEqual("both", first.Address.City);
            Assert.AreEqual("both", second.Address.City);
        }

        [TestMethod]
        public void PGTargeting_SeveralItems_SetToDefaultReachesEveryItem ()
        {
            DefaultedValueSource first = new DefaultedValueSource { Size = 5 };
            DefaultedValueSource second = new DefaultedValueSource { Size = 9 };
            PropertyGridController controller = ShowSeveral(first, second);

            Find(controller, nameof(DefaultedValueSource.Size)).ResetToDefault();

            Assert.AreEqual(5, first.Size);
            Assert.AreEqual(5, second.Size, "Written though the first item, whose value shows, was already at its default");
        }

        [TestMethod]
        public void PGTargeting_SeveralItems_SetToDefaultIsOfferedUntilEveryItemIsAtIt ()
        {
            DefaultedValueSource first = new DefaultedValueSource { Size = 5 };
            DefaultedValueSource second = new DefaultedValueSource { Size = 9 };
            PropertyGridController controller = ShowSeveral(first, second);
            PropertyEditTarget size = Find(controller, nameof(DefaultedValueSource.Size));
            Assert.IsTrue(PropertyGridRowRules.CanResetToDefault(size), "The second item is away from it, though the first, whose value shows, is not");

            size.ResetToDefault();
            Assert.IsFalse(PropertyGridRowRules.CanResetToDefault(size), "Both are at it");

            second.Size = 9;
            Assert.IsTrue(PropertyGridRowRules.CanResetToDefault(size), "The second item's value is read as it is now");
        }

        [TestMethod]
        public void PGTargeting_SeveralItems_SetToDefaultOnAnElevatedRow_IsOfferedUntilEveryItemIsAtIt ()
        {
            ElevatedOwner first = new ElevatedOwner { Child = new CountedSubscriptionSource { Name = null } };
            ElevatedOwner second = new ElevatedOwner { Child = new CountedSubscriptionSource() };
            PropertyGridController controller = ShowSeveral(first, second);
            PropertyEditTarget child = Find(controller, nameof(ElevatedOwner.Child));
            Assert.IsTrue(PropertyGridRowRules.CanResetToDefault(child), "The second item's elevated property is away from its default");

            child.ResetToDefault();
            Assert.IsNull(second.Child.Name);
            Assert.IsFalse(PropertyGridRowRules.CanResetToDefault(child), "Both are at it");
        }

        [TestMethod]
        public void PGTargeting_SeveralItems_AskingWhetherToOfferSetToDefault_CoercesNothing ()
        {
            // The default is null, which this source's coercion can't take
            ShoutedName first = new ShoutedName();
            ShoutedName second = new ShoutedName { Name = "LOUD" };
            PropertyGridController controller = ShowSeveral(first, second);

            Assert.IsTrue(PropertyGridRowRules.CanResetToDefault(Find(controller, nameof(ShoutedName.Name))));
        }

        [TestMethod]
        public void PGTargeting_SeveralItems_SetToDefaultIsOffered_ThoughTheFirstLeftItUnannounced ()
        {
            DefaultedValueSource first = new DefaultedValueSource { Size = 5 };
            DefaultedValueSource second = new DefaultedValueSource { Size = 5 };
            PropertyGridController controller = ShowSeveral(first, second);
            PropertyEditTarget size = Find(controller, nameof(DefaultedValueSource.Size));
            Assert.IsFalse(PropertyGridRowRules.CanResetToDefault(size), "Both are at it");

            first.Size = 9;
            Assert.IsTrue(PropertyGridRowRules.CanResetToDefault(size), "A reset would write the first item too");
        }

        [TestMethod]
        public void PGTargeting_SetToDefaultIsOffered_ForAnObjectItsEditorChangedInPlace ()
        {
            SizedByItsOwnEditor source = new SizedByItsOwnEditor();
            PropertyEditTarget size = Find(Show(source), nameof(SizedByItsOwnEditor.Size));
            Assert.IsFalse(PropertyGridRowRules.CanResetToDefault(size), "Equal to its default, though not the same object");

            source.Size.Width = 9;
            Assert.IsTrue(PropertyGridRowRules.CanResetToDefault(size), "The same object, changed inside");
        }

        [TestMethod]
        public void PGTargeting_SetToDefaultIsNotOffered_ForAnElevatedPropertyWithNoSetter ()
        {
            PropertyEditTarget child = Find(Show(new FixedCityOwner()), nameof(FixedCityOwner.Child));
            Assert.IsFalse(child.IsAtDefaultValue, "The elevated property is away from its default");
            Assert.IsFalse(PropertyGridRowRules.CanResetToDefault(child), "But a reset has nowhere to go");
        }

        [TestMethod]
        public void PGTargeting_SeveralItems_TheShownValueHandedBackWritesNothing ()
        {
            Address first = new Address { City = "1" };
            Address second = new Address { City = "2" };
            PropertyGridController controller = ShowSeveral(first, second);

            Find(controller, nameof(Address.City)).EditValue = "1";

            Assert.AreEqual("2", second.City, "An editor that echoes what it was given has not been edited");
        }

        [TestMethod]
        public void PGTargeting_SeveralItems_ASubObjectMissingOnOne_GetsRowsOnceBothHaveIt ()
        {
            Person first = new Person { Address = new Address { City = "1" } };
            Person second = new Person();
            PropertyGridController controller = ShowSeveral(first, second);
            Assert.IsNull(TryFind(controller, nameof(Address.City)), "An edit could not reach the second item");

            second.Address = new Address { City = "2" };
            Find(controller, nameof(Address.City)).EditValue = "both";

            Assert.AreEqual("both", first.Address.City);
            Assert.AreEqual("both", second.Address.City);
        }

        [TestMethod]
        public void PGTargeting_SeveralItems_AButtonRunsOnTheFirstOnly ()
        {
            SilentButtonSource first = new SilentButtonSource();
            SilentButtonSource second = new SilentButtonSource();
            PropertyGridController controller = ShowSeveral(first, second);

            Click(controller, nameof(SilentButtonSource.Bump));

            Assert.AreEqual(1, first.Counter);
            Assert.AreEqual(0, second.Counter);
        }

        [TestMethod]
        public void PGTargeting_SeveralItems_RowsEditedInPlaceAreLeftOut ()
        {
            PropertyGridController lists = ShowSeveral(new ReorderableListSource(), new ReorderableListSource());
            Assert.IsNull(TryFind(lists, nameof(ReorderableListSource.Numbers)), "Lists have no one edit to repeat");

            PropertyGridController ownEditors = ShowSeveral(
                new OwnEditorOwner { Child = new CountedSubscriptionSource() },
                new OwnEditorOwner { Child = new CountedSubscriptionSource() }
            );
            Assert.IsNull(TryFind(ownEditors, nameof(OwnEditorOwner.Child)), "Its editor writes inside the first item's object");
        }

        // ===========[ Rows hidden by ShowIf ]=================================
        [TestMethod]
        public void PGTargeting_ValueChangedWhileHidden_ShowsTheNewValue ()
        {
            ShowIfTestSource source = new ShowIfTestSource();
            PropertyGridController controller = Show(source);

            source.ConditionalValue = "New";
            source.ShowExtra = true;

            Assert.AreEqual("New", Find(controller, nameof(ShowIfTestSource.ConditionalValue)).EditValue);
        }

        [TestMethod]
        public void PGTargeting_ValueChangedSilentlyWhileHidden_TypingTheOldValueWritesIt ()
        {
            HiddenPassThrough source = new HiddenPassThrough { Amount = 1 };
            PropertyGridController controller = Show(source);

            source.Amount = 2;
            source.IsShown = true;
            PropertyEditTarget row = Find(controller, nameof(HiddenPassThrough.ShownAmount));
            Assert.AreEqual(2, row.EditValue, "The row shows what the value became while it was hidden");

            row.EditValue = 1;
            Assert.AreEqual(1, source.Amount, "The value the row was hidden with is an edit like any other");
        }

        [TestMethod]
        public void PGTargeting_RowShownByShowIf_ReportsEditsNestedInIt ()
        {
            ConditionalOwner source = new ConditionalOwner();
            PropertyGridController controller = Show(source);

            source.IsShown = true;
            int raised = CountTreeChanges(controller, () => Find(controller, nameof(Address.City)).EditValue = "changed");

            Assert.AreEqual("changed", source.Address.City);
            Assert.AreEqual(1, raised);
        }

        [TestMethod]
        public void PGTargeting_DisposedWhileARowIsHidden_LetsGoOfWhatIsNestedInIt ()
        {
            ConditionalOwner source = new ConditionalOwner { IsShown = true };
            PropertyGridController controller = Show(source);
            Assert.AreEqual(1, source.Holder.Child.SubscriberCount, "Followed while shown");

            source.IsShown = false;
            controller.Dispose();

            Assert.AreEqual(0, source.Holder.Child.SubscriberCount);
        }

        [TestMethod]
        public void PGTargeting_ShowIfInsideAListElement_HidesAndShowsTheRow ()
        {
            ConditionalElementList source = new ConditionalElementList();
            PropertyGridController controller = Show(source);
            Assert.IsNull(TryFind(controller, nameof(ConditionalElement.Extra)), "Hidden from the start");

            Find(controller, nameof(ConditionalElement.IsShown)).EditValue = true;
            Assert.IsNotNull(TryFind(controller, nameof(ConditionalElement.Extra)), "Shown by an edit in the same element");

            ((PropertyGridListContext)Find(controller, nameof(ConditionalElementList.Items)).EditContext).AddElement();
            Assert.AreEqual(
                1,
                controller.Manager.Items.Count(t => t.PropertyPathTarget == nameof(ConditionalElement.Extra)),
                "The added element hides its own"
            );
        }

        [TestMethod]
        public void PGTargeting_ShowIfInsideAReplacedSubObject_AsksTheNewOne ()
        {
            ConditionalElementOwner source = new ConditionalElementOwner();
            PropertyGridController controller = Show(source);
            Assert.IsNull(TryFind(controller, nameof(ConditionalElement.Extra)), "Hidden from the start");

            source.Element = new ConditionalElement { IsShown = true, Extra = "new" };
            Assert.AreEqual("new", Find(controller, nameof(ConditionalElement.Extra)).EditValue);

            source.Element = null;
            source.Element = new ConditionalElement();
            Assert.IsNull(TryFind(controller, nameof(ConditionalElement.Extra)), "Rows made again are linked again");
        }

        // ===========[ Depth ]=================================================
        [TestMethod]
        public void PGTargeting_ListOfItsOwnType_StopsAtMaxRecursionDepth ()
        {
            const int kChainLength = 10;
            const int kMaxDepth = 2;

            Link head = new Link();
            for (int index = 1; index < kChainLength; ++index)
            {
                head = new Link { Links = new List<Link> { head } };
            }

            int listCount = 0;
            PropertyEditTarget list = PropertyEditTarget.GenerateForPropertiesOf(head, maxDepth: kMaxDepth).Single();
            while (list != null)
            {
                ++listCount;
                PropertyEditTarget element = list.Children.OfType<PropertyEditTarget>().FirstOrDefault();
                list = element?.Children.OfType<PropertyEditTarget>().FirstOrDefault();
            }

            Assert.AreEqual(kMaxDepth + 1, listCount, "The top level, and one for each depth allowed below it");
        }

        // ===========[ Helper Methods ]========================================
        private static PropertyGridController Show (object source)
        {
            ControllerTestHost host = new ControllerTestHost { SingleItemSource = source };
            PropertyGridController controller = new PropertyGridController(host);
            controller.OnSingleItemSourceChanged(source);
            return controller;
        }

        private static PropertyGridController ShowSeveral (params object[] items)
        {
            ControllerTestHost host = new ControllerTestHost { ItemsSource = items };
            PropertyGridController controller = new PropertyGridController(host);
            controller.OnItemsSourceChanged(items);
            return controller;
        }

        private static PropertyEditTarget Find (PropertyGridController controller, string path)
            => controller.Manager.Items.First(t => t.PropertyPathTarget == path);

        private static PropertyEditTarget TryFind (PropertyGridController controller, string path)
            => controller.Manager.Items.FirstOrDefault(t => t.PropertyPathTarget == path);

        private static void Click (PropertyGridController controller, string methodName)
            => ((ICommand)Find(controller, methodName).EditContext).Execute(null);

        private static int CountTreeChanges (PropertyGridController controller, Action edit)
        {
            int raised = 0;
            controller.PropertyTreeChanged += _OnTreeChanged;
            edit();
            controller.PropertyTreeChanged -= _OnTreeChanged;
            return raised;

            void _OnTreeChanged (object sender, EventArgs e) => ++raised;
        }

        // ===========[ Subclasses/structs ]====================================
        public class Address
        {
            public string City { get; set; }
        }

        public class ForeignAddress : Address
        {
            public string Country { get; set; }
        }

        public class NumberedCity
        {
            public string City { get; set; }
            public int Country { get; set; }
        }

        public class FixedCity
        {
            [PGShowReadonly]
            public string City { get; } = "fixed";
        }

        public class FixedCityOwner
        {
            [PGElevateChildProperty(nameof(FixedCity.City))]
            public FixedCity Child { get; set; } = new FixedCity();
        }

        public class ShoutedName
        {
            [PGCoerce(nameof(Shout))]
            public string Name { get; set; }

            public static object Shout (object value) => ((string)value).ToUpperInvariant();
        }

        public class Person : NotifyPropertyChanged
        {
            private Address m_address;

            public string Name { get; set; }

            public Address Address
            {
                get => m_address;
                set => this.SetAndRaiseIfChanged(ref m_address, value);
            }
        }

        public record EqualByValueSize
        {
            public int Width { get; set; }
        }

        public class EqualByValueHolder : NotifyPropertyChanged
        {
            public EqualByValueSize Size { get; set; }
            public void RaiseSizeChanged () => this.RaisePropertyChanged(nameof(Size));
        }

        public class SizedByItsOwnEditor
        {
            [PGEditor("Size")]
            [PGOverrideDefault(nameof(MakeDefaultSize))]
            public EqualByValueSize Size { get; set; } = MakeDefaultSize();

            public static EqualByValueSize MakeDefaultSize () => new EqualByValueSize { Width = 3 };
        }

        public class Bag
        {
            [PGList]
            public List<int> Numbers { get; set; } = new List<int> { 1, 2 };
        }

        public class ListOwner : NotifyPropertyChanged
        {
            private Bag m_bag = new Bag();
            public Bag Bag
            {
                get => m_bag;
                set => this.SetAndRaiseIfChanged(ref m_bag, value);
            }
        }

        public class ElevatedOwner : NotifyPropertyChanged
        {
            private CountedSubscriptionSource m_child;

            [PGElevateChildProperty(nameof(CountedSubscriptionSource.Name))]
            public CountedSubscriptionSource Child
            {
                get => m_child;
                set => this.SetAndRaiseIfChanged(ref m_child, value);
            }
        }

        public class OwnEditorOwner : NotifyPropertyChanged
        {
            private CountedSubscriptionSource m_child;

            [PGEditor("Counted")]
            public CountedSubscriptionSource Child
            {
                get => m_child;
                set => this.SetAndRaiseIfChanged(ref m_child, value);
            }
        }

        public class AddressBook : NotifyPropertyChanged
        {
            [PGList]
            public List<Address> Items { get; set; } = new List<Address> { new Address { City = "0" }, new Address { City = "1" } };

            public void RemoveFirst ()
            {
                this.Items.RemoveAt(0);
                this.RaisePropertyChanged(nameof(Items));
            }

            public void ReplaceFirst (Address address)
            {
                this.Items[0] = address;
                this.RaisePropertyChanged(nameof(Items));
            }

            [PGButton("Clear")]
            public void ClearItems () => this.Items.Clear();
        }

        public class NumberBook : NotifyPropertyChanged
        {
            [PGList]
            public List<int> Numbers { get; set; } = new List<int> { 1, 2 };

            public void RaiseNumbersChanged () => this.RaisePropertyChanged(nameof(Numbers));
        }

        public class NestedListOwner
        {
            [PGList]
            public List<ElevatedOwner> Items { get; set; } = new List<ElevatedOwner>
            {
                new ElevatedOwner { Child = new CountedSubscriptionSource() },
            };
        }

        public class HiddenPassThrough : NotifyPropertyChanged
        {
            private bool m_isShown;

            public bool IsShown
            {
                get => m_isShown;
                set => this.SetAndRaiseIfChanged(ref m_isShown, value);
            }

            [PGHidden]
            public int Amount { get; set; }

            [PGShowIf(nameof(IsShown))]
            public int ShownAmount
            {
                get => this.Amount;
                set => this.Amount = value;
            }
        }

        public class ConditionalOwner : NotifyPropertyChanged
        {
            private bool m_isShown;

            public bool IsShown
            {
                get => m_isShown;
                set => this.SetAndRaiseIfChanged(ref m_isShown, value);
            }

            [PGShowIf(nameof(IsShown))]
            public Address Address { get; set; } = new Address { City = "start" };

            [PGShowIf(nameof(IsShown))]
            public ElevatedOwner Holder { get; set; } = new ElevatedOwner { Child = new CountedSubscriptionSource() };
        }

        public class ConditionalElement
        {
            public bool IsShown { get; set; }

            [PGShowIf(nameof(IsShown))]
            public string Extra { get; set; }
        }

        public class ConditionalElementOwner : NotifyPropertyChanged
        {
            private ConditionalElement m_element = new ConditionalElement();
            public ConditionalElement Element
            {
                get => m_element;
                set => this.SetAndRaiseIfChanged(ref m_element, value);
            }
        }

        public class ConditionalElementList
        {
            [PGList]
            public List<ConditionalElement> Items { get; set; } = new List<ConditionalElement> { new ConditionalElement() };
        }

        public class Link
        {
            [PGList]
            public List<Link> Links { get; set; } = new List<Link>();
        }
    }
}
