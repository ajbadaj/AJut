namespace AJut.Core.UnitTests
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;
    using System.Reflection;
    using AJut.Storage;
    using AJut.Text.AJson;
    using AJut.TypeManagement;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    [TestClass]
    public class StratabaseTests
    {
        [TestInitialize]
        public void Stratabase_Test_Setup()
        {
            TypeIdRegistrar.RegisterAllTypeIds(typeof(StratabaseTests).Assembly);
        }
        [TestMethod]
        public void Stratabase_AccessBeforeSet ()
        {
            Stratabase sb = new Stratabase(1);
            var id = Guid.NewGuid();
            StrataPropertyValueAccess<double> pi = sb.GeneratePropertyAccess<double>(id, "Pi");

            sb.SetBaselinePropertyValue(id, "Pi", 2.9);
            Assert.AreEqual(2.9, pi.GetValue());

            sb.SetOverridePropertyValue(0, id, "Pi", 3.14159);
            Assert.AreEqual(3.14159, pi.GetValue());
        }

        [TestMethod]
        public void Stratabase_AccessAfterSet ()
        {
            Stratabase sb = new Stratabase(1);
            var id = Guid.NewGuid();

            sb.SetBaselinePropertyValue(id, "Pi", 2.9);
            sb.SetOverridePropertyValue(0, id, "Pi", 3.14159);

            StrataPropertyValueAccess<double> pi = sb.GeneratePropertyAccess<double>(id, "Pi");
            Assert.AreEqual(3.14159, pi.GetValue());
        }

        [TestMethod]
        public void Stratabase_ClearAndIsSet ()
        {
            Stratabase sb = new Stratabase(1);
            var id = Guid.NewGuid();
            StrataPropertyValueAccess<double> pi = sb.GeneratePropertyAccess<double>(id, "Pi");
            Assert.IsFalse(pi.IsSet);

            sb.SetBaselinePropertyValue(id, "Pi", 2.9);
            Assert.IsTrue(pi.IsSet);
            Assert.AreEqual(2.9, pi.GetValue());

            sb.SetOverridePropertyValue(0, id, "Pi", 3.14159);
            Assert.AreEqual(3.14159, pi.GetValue());

            sb.ClearPropertyOverride(0, id, "Pi");
            Assert.IsTrue(pi.IsSet);
            Assert.AreEqual(2.9, pi.GetValue());

            sb.ClearPropertyBaseline(id, "Pi");
            Assert.IsFalse(pi.IsSet);
        }

        [TestMethod]
        public void Stratabase_ClearAndIsBaselineSet ()
        {
            Stratabase sb = new Stratabase(1);
            var id = Guid.NewGuid();
            StrataPropertyValueAccess<double> pi = sb.GeneratePropertyAccess<double>(id, "Pi");
            Assert.IsFalse(pi.IsBaselineSet);
            Assert.IsFalse(pi.IsSet);

            sb.SetBaselinePropertyValue(id, "Pi", 2.9);
            Assert.IsTrue(pi.IsSet);
            Assert.AreEqual(2.9, pi.GetValue());

            sb.SetOverridePropertyValue(0, id, "Pi", 3.14159);
            Assert.AreEqual(3.14159, pi.GetValue());

            sb.ClearPropertyBaseline(id, "Pi");
            Assert.IsFalse(pi.IsBaselineSet);
            Assert.IsTrue(pi.IsSet);
        }

        [TestMethod]
        public void Stratabase_EventsFire ()
        {
            bool expectingIsBaselineSetChange = false, expectingIsSetChange = false, expectingValueChange = false;
            Stratabase sb = new Stratabase(1);
            var id = Guid.NewGuid();
            StrataPropertyValueAccess<double> pi = sb.GeneratePropertyAccess<double>(id, "Pi");
            pi.IsBaselineSetChanged += _OnIsBaselineSetChanged;
            pi.IsSetChanged += _OnIsSetChanged;
            pi.ValueChanged += _OnValueChanged;

            expectingIsBaselineSetChange = true;
            expectingIsSetChange = true;
            expectingValueChange = true;
            pi.SetBaselineValue(3.14159);
            Assert.IsFalse(expectingIsSetChange);
            Assert.IsFalse(expectingIsBaselineSetChange);
            Assert.IsFalse(expectingValueChange);

            expectingValueChange = true;
            pi.SetOverrideValue(0, 5.0);
            Assert.IsFalse(expectingValueChange);

            expectingIsBaselineSetChange = true;
            pi.ClearBaselineValue();
            Assert.IsFalse(expectingIsBaselineSetChange);

            expectingValueChange = true;
            expectingIsSetChange = true;
            pi.ClearOverrideValue(0);
            Assert.IsFalse(expectingIsSetChange);
            Assert.IsFalse(expectingValueChange);

            void _OnIsBaselineSetChanged (object sender, EventArgs e)
            {
                Assert.IsTrue(expectingIsBaselineSetChange);
                expectingIsBaselineSetChange = false;
            }

            void _OnIsSetChanged (object sender, EventArgs e)
            {
                Assert.IsTrue(expectingIsSetChange);
                expectingIsSetChange = false;
            }

            void _OnValueChanged (object sender, EventArgs e)
            {
                Assert.IsTrue(expectingValueChange);
                expectingValueChange = false;
            }
        }

        [TestMethod]
        public void Stratabase_SetData_Simple ()
        {
            var data = new TestData
            {
                Name = "Bob",
                Value = 2
            };

            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data.Id, data);

            var name = sb.GeneratePropertyAccess<string>(data.Id, nameof(TestData.Name));
            var value = sb.GeneratePropertyAccess<int>(data.Id, nameof(TestData.Value));

            Assert.AreEqual(data.Name, name.GetValue());
            Assert.AreEqual(data.Value, value.GetValue());
        }

        [TestMethod]
        public void Stratabase_SetData_WithLists ()
        {
            var data = new TestDataWithList
            {
                Name = "Bob",
                Value = 2
            };

            data.ChildList.Add(new TestData
            {
                Name = "Mary",
                Value = 6
            });

            data.ChildList.Add(new TestData
            {
                Name = "Gillian",
                Value = 8
            });

            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data.Id, data);

            var name = sb.GeneratePropertyAccess<string>(data.Id, nameof(TestDataWithList.Name));
            var value = sb.GeneratePropertyAccess<int>(data.Id, nameof(TestDataWithList.Value));
            var childList = sb.GenerateListPropertyAccess<TestData>(data.Id, nameof(TestDataWithList.ChildList));

            Assert.AreEqual(data.Name, name.GetValue());
            Assert.AreEqual(data.Value, value.GetValue());
            Assert.AreEqual(data.ChildList.Count, childList.GetCount());

            Assert.AreEqual(data.ChildList[0], childList.Elements[0]);
            Assert.AreEqual(data.ChildList[1], childList.Elements[1]);
        }


        [TestMethod]
        public void Stratabase_SetData_MultiDot_Test ()
        {
            MultiDotThing1 thing = new MultiDotThing1
            {
                Name = "Test",
                Other = new MultiDotThing2
                {
                    Value = 3,
                    Foo = new MultiDotThing3
                    {
                        Bar = 3.14159
                    }
                }
            };

            Guid id = Guid.NewGuid();

            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(id, thing);

            var name = sb.GeneratePropertyAccess<string>(id, "Name");
            var intValue = sb.GeneratePropertyAccess<int>(id, "Other.Value");
            var doubleValue = sb.GeneratePropertyAccess<double>(id, "Other.Foo.Bar");

            Assert.AreEqual(thing.Name, name.GetValue());
            Assert.AreEqual(thing.Other.Value, intValue.GetValue());
            Assert.AreEqual(thing.Other.Foo.Bar, doubleValue.GetValue());
        }

        [TestMethod]
        public void Stratabase_SetData_MultiDot_WithListTest ()
        {
            MultiDotThing1 thing = new MultiDotThing1
            {
                Other = new MultiDotThing2
                {
                    IndexedItems = new List<int>(new[] { 10, 11, 12, 13 }),
                }
            };

            Guid id = Guid.NewGuid();

            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(id, thing);

            var intValues = new[]{
                sb.GeneratePropertyAccess<int>(id, "Other.IndexedItems[0]"),
                sb.GeneratePropertyAccess<int>(id, "Other.IndexedItems[1]"),
                sb.GeneratePropertyAccess<int>(id, "Other.IndexedItems[2]"),
                sb.GeneratePropertyAccess<int>(id, "Other.IndexedItems[3]"),
            };

            Assert.AreEqual(thing.Other.IndexedItems[0], intValues[0].GetValue());
            Assert.AreEqual(thing.Other.IndexedItems[1], intValues[1].GetValue());
            Assert.AreEqual(thing.Other.IndexedItems[2], intValues[2].GetValue());
            Assert.AreEqual(thing.Other.IndexedItems[3], intValues[3].GetValue());
        }

        [TestMethod]
        public void Stratabase_10000Layers ()
        {
            const int kTestCount = 10000;
            const string kPropName = "data";
            Stratabase sb = new Stratabase(kTestCount);
            var id = Guid.NewGuid();

            int value = -1;
            sb.SetBaselinePropertyValue(id, kPropName, ++value);
            while (value < kTestCount)
            {
                sb.SetOverridePropertyValue(value++, id, kPropName, value);
            }

            var data = sb.GeneratePropertyAccess<int>(id, kPropName);
            Assert.AreEqual(value, data.GetValue());
        }

        [TestMethod]
        public void Stratabase_ToFromJson ()
        {
            MultiDotThing1 thing = new MultiDotThing1
            {
                Name = "CrazyTest",
                Other = new MultiDotThing2
                {
                    IndexedItems = new List<int>(new[] { 10, 11, 12, 13 }),
                },
            };

            Guid id = Guid.NewGuid();

            Stratabase sb = new Stratabase(3);
            sb.SetBaselineFromPropertiesOf(id, thing);
            sb.SetOverridePropertyValue(2, id, "Name", "SettingSomethingElse");

            var nameAccess = sb.GeneratePropertyAccess<string>(id, "Name");
            var intValues = new[]{
                sb.GeneratePropertyAccess<int>(id, "Other.IndexedItems[0]"),
                sb.GeneratePropertyAccess<int>(id, "Other.IndexedItems[1]"),
                sb.GeneratePropertyAccess<int>(id, "Other.IndexedItems[2]"),
                sb.GeneratePropertyAccess<int>(id, "Other.IndexedItems[3]"),
            };

            var foo = new MultiDotThing3() { Bar = 5.5555 };
            var fooAccess = sb.GeneratePropertyAccess<MultiDotThing3>(id, "Other.Foo");
            fooAccess.SetBaselineValue(foo);

            Assert.AreEqual("SettingSomethingElse", nameAccess.GetValue());
            Assert.AreEqual(thing.Other.IndexedItems[0], intValues[0].GetValue());
            Assert.AreEqual(thing.Other.IndexedItems[1], intValues[1].GetValue());
            Assert.AreEqual(thing.Other.IndexedItems[2], intValues[2].GetValue());
            Assert.AreEqual(thing.Other.IndexedItems[3], intValues[3].GetValue());
            Assert.AreEqual(foo, fooAccess.GetValue());

            var json = sb.SerializeToJson();
            Assert.IsFalse(json.HasErrors, json.GetErrorReport());

            Stratabase sb2 = Stratabase.DeserializeFromJson(json);
            Assert.AreEqual(3, sb2.OverrideLayerCount);

            var nameAccess2 = sb2.GeneratePropertyAccess<string>(id, "Name");
            var intValues2 = new[]{
                sb2.GeneratePropertyAccess<int>(id, "Other.IndexedItems[0]"),
                sb2.GeneratePropertyAccess<int>(id, "Other.IndexedItems[1]"),
                sb2.GeneratePropertyAccess<int>(id, "Other.IndexedItems[2]"),
                sb2.GeneratePropertyAccess<int>(id, "Other.IndexedItems[3]"),
            };
            var fooAccess2 = sb2.GeneratePropertyAccess<MultiDotThing3>(id, "Other.Foo");

            Assert.AreEqual("SettingSomethingElse", nameAccess2.GetValue());
            Assert.AreEqual(thing.Other.IndexedItems[0], intValues2[0].GetValue());
            Assert.AreEqual(thing.Other.IndexedItems[1], intValues2[1].GetValue());
            Assert.AreEqual(thing.Other.IndexedItems[2], intValues2[2].GetValue());
            Assert.AreEqual(thing.Other.IndexedItems[3], intValues2[3].GetValue());
            Assert.AreEqual(foo.Bar, fooAccess2.GetValue().Bar);

            nameAccess2.ClearOverrideValue(2);
            Assert.AreEqual(thing.Name, nameAccess2.GetValue());
        }

        [TestMethod]
        public void Stratabase_ToFromJson_Filtered ()
        {
            MultiDotThing1 thing = new MultiDotThing1
            {
                Name = "CrazyTest",
                Other = new MultiDotThing2
                {
                    IndexedItems = new List<int>(new[] { 10, 11, 12, 13 }),
                },
            };

            Guid id = Guid.NewGuid();

            Stratabase sb = new Stratabase(3);
            sb.SetBaselineFromPropertiesOf(id, thing);
            sb.SetOverridePropertyValue(2, id, "Name", "SettingSomethingElse");

            var nameAccess = sb.GeneratePropertyAccess<string>(id, "Name");
            var intValues = new[]{
                sb.GeneratePropertyAccess<int>(id, "Other.IndexedItems[0]"),
                sb.GeneratePropertyAccess<int>(id, "Other.IndexedItems[1]"),
                sb.GeneratePropertyAccess<int>(id, "Other.IndexedItems[2]"),
                sb.GeneratePropertyAccess<int>(id, "Other.IndexedItems[3]"),
            };

            var foo = new MultiDotThing3() { Bar = 5.5555 };
            var fooAccess = sb.GeneratePropertyAccess<MultiDotThing3>(id, "Other.Foo");
            fooAccess.SetBaselineValue(foo);

            Assert.AreEqual("SettingSomethingElse", nameAccess.GetValue());
            Assert.AreEqual(thing.Other.IndexedItems[0], intValues[0].GetValue());
            Assert.AreEqual(thing.Other.IndexedItems[1], intValues[1].GetValue());
            Assert.AreEqual(thing.Other.IndexedItems[2], intValues[2].GetValue());
            Assert.AreEqual(thing.Other.IndexedItems[3], intValues[3].GetValue());
            Assert.AreEqual(foo, fooAccess.GetValue());

            var json = sb.SerializeToJson(includeBaseline: true);
            Assert.IsFalse(json.HasErrors, json.GetErrorReport());

            Stratabase sb2 = Stratabase.DeserializeFromJson(json);
            Assert.AreEqual(3, sb2.OverrideLayerCount);

            var nameAccess2 = sb2.GeneratePropertyAccess<string>(id, "Name");
            var intValues2 = new[]{
                sb2.GeneratePropertyAccess<int>(id, "Other.IndexedItems[0]"),
                sb2.GeneratePropertyAccess<int>(id, "Other.IndexedItems[1]"),
                sb2.GeneratePropertyAccess<int>(id, "Other.IndexedItems[2]"),
                sb2.GeneratePropertyAccess<int>(id, "Other.IndexedItems[3]"),
            };
            var fooAccess2 = sb2.GeneratePropertyAccess<MultiDotThing3>(id, "Other.Foo");

            // Not "SettingSomethingElse" because layer [2] was not included in the serialization
            Assert.AreEqual("CrazyTest", nameAccess2.GetValue());

            Assert.AreEqual(thing.Other.IndexedItems[0], intValues2[0].GetValue());
            Assert.AreEqual(thing.Other.IndexedItems[1], intValues2[1].GetValue());
            Assert.AreEqual(thing.Other.IndexedItems[2], intValues2[2].GetValue());
            Assert.AreEqual(thing.Other.IndexedItems[3], intValues2[3].GetValue());
            Assert.AreEqual(foo.Bar, fooAccess2.GetValue().Bar);

            nameAccess2.ClearOverrideValue(2);
            Assert.AreEqual(thing.Name, nameAccess2.GetValue());
        }

        [TestMethod]
        public void Stratabase_ToFromObject ()
        {
            TestDataWithList data = new TestDataWithList
            {
                Name = "Test #1",
                Value = 20,
            };
            data.ChildList.Add(new TestData
            {
                Name = "Child",
                Value = 6
            });

            Stratabase sb = new Stratabase(3);
            sb.SetBaselineFromPropertiesOf(data);

            TestDataWithList found = new TestDataWithList();
            sb.SetObjectWithProperties(data.Id, ref found);

            Assert.AreEqual(data.Name, found.Name);
            Assert.AreEqual(data.Value, found.Value);
            Assert.AreEqual(1, data.ChildList?.Count ?? 0);
            Assert.AreEqual(1, found.ChildList?.Count ?? 0);
            Assert.AreEqual(data.ChildList[0].Name, found.ChildList[0].Name);
            Assert.AreEqual(data.ChildList[0].Value, found.ChildList[0].Value);

            sb.SetOverridePropertyValue(2, data.Id, "Name", "Test #4");

            found = new TestDataWithList();
            sb.SetObjectWithProperties(data.Id, ref found);
            Assert.AreEqual("Test #4", found.Name);
        }

        [TestMethod]
        public void Stratabase_TestFail_SetObjectWithReferenceProperties ()
        {
            TestDataContainer tdc = new TestDataContainer
            {
                StrValue = "TDC",
                Foo = new TestData
                {
                    Name = "TDC: Child",
                    Value = 4
                }
            };

            Stratabase sb = new Stratabase(3);
            sb.SetBaselineFromPropertiesOf(tdc);

            TestDataContainer found = new TestDataContainer { Id = tdc.Id };
            sb.SetObjectWithProperties(tdc.Id, ref found);

            Assert.AreEqual(tdc.StrValue, found.StrValue);
            Assert.AreEqual(tdc.Foo.Name, found.Foo.Name);
            Assert.AreEqual(tdc.Foo.Value, found.Foo.Value);
        }


        [TestMethod]
        public void Stratabase_NoDynamicCode_BuiltInValueTypeListsStillWork ()
        {
            using (DynamicCodeAvailability.SimulateUnsupported())
            {
                var data = new ThingWithTwoLists();
                data.Ints.AddRange(new[] { 1, 2, 3 });

                Stratabase sb = new Stratabase(1);
                sb.SetBaselineFromPropertiesOf(data);

                Assert.IsTrue(sb.TryGetBaselinePropertyValue(data.Id, nameof(ThingWithTwoLists.Ints), out List<int> stored));
                CollectionAssert.AreEqual(new[] { 1, 2, 3 }, stored);
            }
        }

        [TestMethod]
        public void Stratabase_NoDynamicCode_ReferenceTypeListsStillWork ()
        {
            using (DynamicCodeAvailability.SimulateUnsupported())
            {
                var data = new TestDataWithList { Name = "Bob" };
                data.ChildList.Add(new TestData { Name = "Mary" });

                Stratabase sb = new Stratabase(1);
                sb.SetBaselineFromPropertiesOf(data.Id, data);

                Assert.IsTrue(sb.TryGetBaselinePropertyValue(data.Id, nameof(TestDataWithList.ChildList), out List<TestData> stored));
                Assert.AreEqual(1, stored.Count);
            }
        }

        [TestMethod]
        public void Stratabase_NoDynamicCode_AnUnregisteredStructListSaysWhatToRegister ()
        {
            using (DynamicCodeAvailability.SimulateUnsupported())
            {
                var data = new ThingWithUnregisteredStructList();
                data.Points.Add(new UnregisteredStrataPoint { X = 1 });

                Stratabase sb = new Stratabase(1);
                var error = Assert.ThrowsExactly<InvalidOperationException>(() => sb.SetBaselineFromPropertiesOf(data));
                StringAssert.Contains(error.Message, nameof(Stratabase.RegisterListElementType));
                StringAssert.Contains(error.Message, nameof(UnregisteredStrataPoint));
            }
        }

        [TestMethod]
        public void Stratabase_NoDynamicCode_ARegisteredStructListWorks ()
        {
            Stratabase.RegisterListElementType<RegisteredStrataPoint>();
            using (DynamicCodeAvailability.SimulateUnsupported())
            {
                var data = new ThingWithRegisteredStructList();
                data.Points.Add(new RegisteredStrataPoint { X = 7 });

                Stratabase sb = new Stratabase(1);
                sb.SetBaselineFromPropertiesOf(data);

                Assert.IsTrue(sb.TryGetBaselinePropertyValue(data.Id, nameof(ThingWithRegisteredStructList.Points), out List<RegisteredStrataPoint> stored));
                Assert.AreEqual(7, stored[0].X);
            }
        }

        [TestMethod]
        public void Stratabase_NoDynamicCode_AListAccessRegistersItsElementType ()
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            using (sb.GenerateListPropertyAccess<AccessRegisteredStrataPoint>(id, "Points"))
            {
            }

            using (DynamicCodeAvailability.SimulateUnsupported())
            {
                Assert.IsTrue(sb.InsertElementIntoBaselineList(id, "Points", 0, new AccessRegisteredStrataPoint { X = 3 }));
                Assert.AreEqual(1, sb.GetElementCountInBaseline(id, "Points"));
            }
        }

        [TestMethod]
        public void Stratabase_ListAccess_ABaseAddsAfterADerivedFirstAdd ()
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            using (StrataPropertyListAccess<TestData> list = sb.GenerateListPropertyAccess<TestData>(id, "Items"))
            {
                list.AddElementIntoBaseline(new DerivedTestData { Name = "Derived first" });
                list.AddElementIntoBaseline(new TestData { Name = "Base second" });

                Assert.AreEqual(2, list.Elements.Count);
                Assert.AreEqual("Base second", list.Elements[1].Name);
            }
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_FillsAListConfigArray ()
        {
            var data = new TestDataWithArray { Name = "Bob", Numbers = new[] { 4, 5, 6 } };

            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data.Id, data);

            var found = new TestDataWithArray(data.Id);
            sb.SetObjectWithProperties(data.Id, ref found);

            CollectionAssert.AreEqual(data.Numbers, found.Numbers);
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_FillsEveryPropertyAfterAListConfigList ()
        {
            // The first list config list used to end the whole fill, so every property stored after it was left unset
            var data = new ThingWithTwoConfigListsAndAName
            {
                Ints = new List<int> { 1, 2 },
                Strings = new List<string> { "a", "b", "c" },
                Name = "after the lists",
            };

            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data);

            var found = new ThingWithTwoConfigListsAndAName { Id = data.Id };
            sb.SetObjectWithProperties(data.Id, ref found);

            CollectionAssert.AreEqual(data.Ints, found.Ints);
            CollectionAssert.AreEqual(data.Strings, found.Strings);
            Assert.AreEqual(data.Name, found.Name);
        }

        [TestMethod]
        public void Stratabase_TestFail_SetObjectWithReferenceListProperties ()
        {
            var data = new TestDataWithReferenceList
            {
                Name = "Bob",
                Value = 2
            };

            data.ChildList.Add(new TestData
            {
                Name = "Mary",
                Value = 6
            });

            data.ChildList.Add(new TestData
            {
                Name = "Gillian",
                Value = 8
            });

            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data.Id, data);

            TestDataWithReferenceList found = new TestDataWithReferenceList { Id = data.Id };
            sb.SetObjectWithProperties(data.Id, ref found);

            Assert.AreEqual(data.Name, found.Name);
            Assert.AreEqual(data.Value, found.Value);
            Assert.AreEqual(data.ChildList.Count, found.ChildList.Count);
            Assert.AreEqual(data.ChildList[0].Name, found.ChildList[0].Name);
            Assert.AreEqual(data.ChildList[0].Value, found.ChildList[0].Value);
            Assert.AreEqual(data.ChildList[1].Name, found.ChildList[1].Name);
            Assert.AreEqual(data.ChildList[1].Value, found.ChildList[1].Value);

            var name = sb.GeneratePropertyAccess<string>(data.Id, nameof(TestDataWithList.Name));
            var value = sb.GeneratePropertyAccess<int>(data.Id, nameof(TestDataWithList.Value));
            var childList = sb.GenerateListPropertyAccess<Guid>(data.Id, nameof(TestDataWithList.ChildList));

            Assert.AreEqual(data.Name, name.GetValue());
            Assert.AreEqual(data.Value, value.GetValue());
            Assert.AreEqual(data.ChildList.Count, childList.GetCount());

            Assert.AreEqual(data.ChildList[0].Id, childList.Elements[0]);
            Assert.AreEqual(data.ChildList[1].Id, childList.Elements[1]);
        }


        [TestMethod]
        public void Stratabase_NewUnsetAccess_DoesNotGiveIsSetTrue ()
        {
            Stratabase sb = new Stratabase(1);

            // First check with an id that was not already present
            Guid id = Guid.NewGuid();
            var access = sb.GeneratePropertyAccess<int>(id, "ThisDoesNotExist");
            Assert.IsFalse(access.IsBaselineSet);
            Assert.IsFalse(access.IsSet);
            access.Dispose();

            // Next check with an id that has data present
            id = Guid.NewGuid();
            sb.SetBaselinePropertyValue(id, "Test", 28);
            access = sb.GeneratePropertyAccess<int>(id, "ThisDoesNotExist");
            Assert.IsFalse(access.IsBaselineSet);
            Assert.IsFalse(access.IsSet);
        }

        [TestMethod]
        public void Stratabase_ClearAll ()
        {
            Stratabase sb = new Stratabase(2);
            Guid testId = Guid.NewGuid();

            var test0 = sb.GeneratePropertyAccess<int>(testId, "Test0");
            var test1 = sb.GeneratePropertyAccess<int>(testId, "Test1");
            var test2 = sb.GeneratePropertyAccess<int>(testId, "Test2");

            test0.SetBaselineValue(0);
            test1.SetBaselineValue(1);
            test2.SetBaselineValue(2);

            test0.SetOverrideValue(0, 10);
            test1.SetOverrideValue(0, 20);
            test2.SetOverrideValue(0, 30);

            test1.SetOverrideValue(1, 40);

            Assert.AreEqual(10, test0.GetValue());
            Assert.AreEqual(40, test1.GetValue());
            Assert.AreEqual(30, test2.GetValue());

            Guid otherId = Guid.NewGuid();
            var other0 = sb.GeneratePropertyAccess<int>(otherId, "Other0");
            other0.SetBaselineValue(100);
            other0.SetOverrideValue(0, 200);
            other0.SetOverrideValue(1, 300);

            Assert.AreEqual(300, other0.GetValue());

            sb.ClearAll();
            Assert.IsFalse(test0.IsSet);
            Assert.IsFalse(test1.IsSet);
            Assert.IsFalse(test2.IsSet);
            Assert.IsFalse(other0.IsSet);
        }

        [TestMethod]
        public void Stratabase_ClearAllFor ()
        {
            Stratabase sb = new Stratabase(2);
            Guid testId = Guid.NewGuid();

            var test0 = sb.GeneratePropertyAccess<int>(testId, "Test0");
            var test1 = sb.GeneratePropertyAccess<int>(testId, "Test1");
            var test2 = sb.GeneratePropertyAccess<int>(testId, "Test2");

            test0.SetBaselineValue(0);
            test1.SetBaselineValue(1);
            test2.SetBaselineValue(2);

            test0.SetOverrideValue(0, 10);
            test1.SetOverrideValue(0, 20);
            test2.SetOverrideValue(0, 30);

            test1.SetOverrideValue(1, 40);

            Assert.AreEqual(10, test0.GetValue());
            Assert.AreEqual(40, test1.GetValue());
            Assert.AreEqual(30, test2.GetValue());

            Guid otherId = Guid.NewGuid();
            var other0 = sb.GeneratePropertyAccess<int>(otherId, "Other0");
            other0.SetBaselineValue(100);
            other0.SetOverrideValue(0, 200);
            other0.SetOverrideValue(1, 300);

            Assert.AreEqual(300, other0.GetValue());

            sb.ClearAllFor(testId);
            Assert.IsFalse(test0.IsSet);
            Assert.IsFalse(test1.IsSet);
            Assert.IsFalse(test2.IsSet);

            Assert.IsTrue(other0.IsSet);
            Assert.AreEqual(300, other0.GetValue());
        }

        [TestMethod]
        public void Stratabase_ChangeEvents ()
        {
            Guid? changedItemId = null;

            string changedProp = null;
            object changedData = null;
            bool? changeWasRemoval = null;
            int? changedLayer = null;
            bool? changeWasBaseline = null;

            Stratabase sb = new Stratabase(1);
            sb.BaselineDataChanged += _BaselineDataChanged;
            sb.OverrideDataChanged += _OverrideDataChanged;

            Guid item = Guid.NewGuid();
            sb.SetBaselinePropertyValue(item, "Test", 1);
            _AssertBaselineMatch(item, "Test", false, 1);

            sb.ClearPropertyBaseline(item, "Test");
            _AssertBaselineMatch(item, "Test", true);

            sb.SetOverridePropertyValue(0, item, "Test", 2);
            _AssertOverrideMatch(0, item, "Test", false, 2);

            sb.ClearPropertyOverride(0, item, "Test");
            _AssertOverrideMatch(0, item, "Test", true);

            // Test End
            sb.BaselineDataChanged -= _BaselineDataChanged;
            sb.OverrideDataChanged -= _OverrideDataChanged;

            void _AssertBaselineMatch (Guid id, string prop, bool wasRemoval, object data = null)
            {
                _AssertDoesMatch(id, prop, data, wasRemoval);
            }

            void _AssertOverrideMatch (int layer, Guid id, string prop, bool wasRemoval, object data = null)
            {
                _AssertDoesMatch(id, prop, data, wasRemoval, layer);
            }

            void _AssertDoesMatch (Guid expectedId, string expectedProp, object expectedData, bool expectedWasRemoval, int? expectedOverrideLayer = null)
            {
                bool expectedIsBaseline = !expectedOverrideLayer.HasValue;
                Assert.IsTrue(changeWasBaseline.HasValue);
                Assert.AreEqual(expectedIsBaseline, changeWasBaseline.Value);

                Assert.IsTrue(changedItemId.HasValue);
                Assert.AreEqual(expectedId, changedItemId.Value);

                Assert.AreEqual(expectedProp, changedProp);
                Assert.AreEqual(expectedData, changedData);

                Assert.IsTrue(changeWasRemoval.HasValue);
                Assert.AreEqual(expectedWasRemoval, changeWasRemoval.Value);

                if (!expectedIsBaseline)
                {
                    Assert.IsTrue(changedLayer.HasValue);
                    Assert.AreEqual(expectedOverrideLayer.Value, changedLayer.Value);
                }


                changedItemId = null;
                changedProp = null;
                changedData = null;
                changeWasBaseline = null;
                changedLayer = null;
            }


            void _BaselineDataChanged (object sender, BaselineStratumModificationEventArgs e)
            {
                changeWasBaseline = true;
                changedItemId = e.ItemId;
                changedProp = e.PropertyName;
                changedData = e.NewData;
                changeWasRemoval = e.WasPropertyRemoved;
            }

            void _OverrideDataChanged (object sender, OverrideStratumModificationEventArgs e)
            {
                changeWasBaseline = false;
                changedItemId = e.ItemId;
                changedProp = e.PropertyName;
                changedData = e.NewData;
                changedLayer = e.LayerIndex;
                changeWasRemoval = e.WasPropertyRemoved;
            }
        }

        [TestMethod]
        public void Stratabase_ReferenceLists_TreeTest ()
        {
            /*      Root
             *      /|\
             *     / | \
             *    A  B  C
             *       |
             *       D
             * */
            TreeItem R = new TreeItem { Name = "Root" };
            TreeItem A = new TreeItem { Name = "A" };
            TreeItem B = new TreeItem { Name = "B" };
            TreeItem C = new TreeItem { Name = "C" };
            TreeItem D = new TreeItem { Name = "D" };
            R.Children.Add(A);
            R.Children.Add(C);

            B.Children.Add(D);

            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(R);

            StrataTreeItem r = new StrataTreeItem(sb, R.Id);
            StrataTreeItem a = r.Children[0];
            StrataTreeItem b = r.InsertItemIntoBaseline(1, B);
            StrataTreeItem c = r.Children[2];
            StrataTreeItem d = b.Children[0];

            Assert.AreEqual(R.Name, r.Name);
            Assert.AreEqual(A.Name, a.Name);
            Assert.AreEqual(B.Name, b.Name);
            Assert.AreEqual(C.Name, c.Name);
            Assert.AreEqual(D.Name, d.Name);
        }

        [TestMethod]
        public void Stratabase_PropertyReference ()
        {
            TestDataContainer tdc = new TestDataContainer
            {
                StrValue = "TDC",
                Foo = new TestData
                {
                    Name = "TDC: Child",
                    Value = 4
                }
            };

            Stratabase sb = new Stratabase(2);
            sb.SetBaselineFromPropertiesOf(tdc);

            var strValueAccess = sb.GeneratePropertyAccess<string>(tdc.Id, nameof(TestDataContainer.StrValue));

            var fooRef = sb.GeneratePropertyAccess<Guid>(tdc.Id, nameof(TestDataContainer.Foo));
            StrataPropertyAdapter<Guid, StrataTestData> fooAdapter = new StrataPropertyAdapter<Guid, StrataTestData>(fooRef, (_sb, _id) => new StrataTestData(_sb, _id));
            var foo = fooAdapter.Value;

            Assert.AreEqual("TDC", strValueAccess.GetValue());
            Assert.AreEqual("TDC: Child", foo.Name);
            Assert.AreEqual(4, foo.Value);
        }

        [TestMethod]
        public void Stratabase_TESTFAIL_Arrays ()
        {
            ThingWithArr arrThing = new ThingWithArr();
            arrThing.Ints = new int[] { 1, 2, 3 };
            Stratabase sb = new Stratabase(2);

            Guid thing = Guid.NewGuid();
            sb.SetBaselineFromPropertiesOf(thing, arrThing);

            var intsAccess = sb.GeneratePropertyAccess<int[]>(thing, nameof(ThingWithArr.Ints));
            Assert.IsNotNull(intsAccess.GetValue());
            Assert.AreEqual(3, intsAccess.GetValue().Length);
            Assert.AreEqual(1, intsAccess.GetValue()[0]);
            Assert.AreEqual(2, intsAccess.GetValue()[1]);
            Assert.AreEqual(3, intsAccess.GetValue()[2]);
        }

        [TestMethod]
        public void Stratabase_TESTFAIL_InheritedData ()
        {
            Base v = new GrandChild
            {
                Id = Guid.NewGuid(),
                IntValue = 5,
                StringValue = "55",
                BoolValue = true,
            };

            Stratabase sb = new Stratabase(2);
            sb.SetBaselineFromPropertiesOf(v);

            GrandChild gc = new GrandChild { Id = v.Id };
            sb.SetObjectWithProperties(ref gc);

            Assert.AreEqual(((GrandChild)v).IntValue, gc.IntValue);
            Assert.AreEqual(((GrandChild)v).StringValue, gc.StringValue);
            Assert.AreEqual(((GrandChild)v).BoolValue, gc.BoolValue);
        }

        [TestMethod]
        public void Stratabase_REGRESSION_CertainTypesFailing()
        {
            var data = new StrataTestTypeFailures();
            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data);
        }

        [TestMethod]
        public void Stratabase_REGRESSION_SetObjectWithStructValuesDoesNotWork ()
        {
            var data = new StrataTestDataWithStructies
            {
                NormalStructPoint = new FakePointStructyThing(3, 1),
                DotStorePoint = new FakePointStructyThing(11, 316),
            };

            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data);

            string wholeStructProp = nameof(StrataTestDataWithStructies.NormalStructPoint);

            List<string> allProps = sb.GetAllBaselinePropertiesFor(data.Id).ToList();
            Assert.IsTrue(allProps.Contains(wholeStructProp), $"Missing property: '{wholeStructProp}'");
            Assert.IsTrue(allProps.Contains(_DotPt("X")), $"Missing property: '{_DotPt("X")}'");
            Assert.IsTrue(allProps.Contains(_DotPt("Y")), $"Missing property: '{_DotPt("Y")}'");

            var x = sb.GeneratePropertyAccess<double>(data.Id, _DotPt("X"));
            x.SetBaselineValue(83.0);

            var structAccess = sb.GeneratePropertyAccess<FakePointStructyThing>(data.Id, wholeStructProp);
            structAccess.SetOverrideValue(0, new FakePointStructyThing(1.1, 1.1));

            var output = new StrataTestDataWithStructies { Id = data.Id };
            sb.SetObjectWithProperties(ref output);

            Assert.AreEqual(83.0, output.DotStorePoint.X);
            Assert.AreEqual(1.1, output.NormalStructPoint.Y);

            string _DotPt (string part) => $"{nameof(StrataTestDataWithStructies.DotStorePoint)}.{part}";
        }

        [TestMethod]
        public void Stratabase_REGRESSION_SetObjectWithDotClassValuesDoesNotWork ()
        {
            var data = new DotClassStore
            {
                ClassThing = new DotClass {  A = "Foo", B = 2 }
            };

            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data);

            string wholeStructProp = nameof(DotClassStore.ClassThing);

            List<string> allProps = sb.GetAllBaselinePropertiesFor(data.Id).ToList();
            Assert.IsTrue(!allProps.Contains(wholeStructProp), "Did not do dot storage properly");
            Assert.IsTrue(allProps.Contains(_DotPt("A")), $"Missing property: '{_DotPt("X")}'");
            Assert.IsTrue(allProps.Contains(_DotPt("B")), $"Missing property: '{_DotPt("Y")}'");

            var a = sb.GeneratePropertyAccess<string>(data.Id, _DotPt("A"));
            a.SetBaselineValue("Bar");

            var b = sb.GeneratePropertyAccess<int>(data.Id, _DotPt("B"));
            b.SetBaselineValue(23);

            var output = new DotClassStore { Id = data.Id };
            sb.SetObjectWithProperties(ref output);

            Assert.AreEqual("Bar", output.ClassThing.A);
            Assert.AreEqual(23, output.ClassThing.B);

            string _DotPt (string part) => $"{nameof(DotClassStore.ClassThing)}.{part}";
        }

        [TestMethod]
        public void Stratabase_Serialization_TypeIdSerializedInAndOut ()
        {
            var data_a = new TestDerivedClassDataA(Guid.NewGuid()) { 
                A = "TestA",
                Item = new DerivedTypedItem(),
                Foo = 2,
            };

            var data_b = new TestDerivedClassDataB(Guid.NewGuid())
            {
                B = true,
                Foo = 3,
            };

            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data_a);
            sb.SetBaselineFromPropertiesOf(data_b);

            string[] allProps_a = sb.GetAllBaselinePropertiesFor(data_a.Id).ToArray();
            Assert.IsTrue(allProps_a.Contains(Stratabase.kTypeIdStorage));
            Assert.IsTrue(allProps_a.Contains($"Item.{Stratabase.kTypeIdStorage}"));
            Assert.IsFalse(allProps_a.Contains("Item"));

            Assert.IsTrue(sb.TryGetBaselinePropertyValue(data_a.Id, "__type", out string typeId_a));
            Assert.AreEqual(TestDerivedClassDataA.kTypeId, typeId_a);

            Assert.IsTrue(sb.TryGetBaselinePropertyValue(data_b.Id, "__type", out string typeId_b));
            Assert.AreEqual(TestDerivedClassDataB.kTypeId, typeId_b);

            TestDerivedClassDataA test_a = new TestDerivedClassDataA(data_a.Id);
            sb.SetObjectWithProperties(data_a.Id, ref test_a);
            Assert.AreEqual(data_a.A, test_a.A);
            Assert.AreEqual(data_a.Foo, test_a.Foo);

            TestDerivedClassDataB test_b = new TestDerivedClassDataB(data_b.Id);
            sb.SetObjectWithProperties(data_b.Id, ref test_b);
            Assert.AreEqual(data_b.B, test_b.B);
            Assert.AreEqual(data_b.Foo, test_b.Foo);
        }

        [TestMethod]
        public void Stratabase_REGRESSION_ThingsWithTwoListsFail ()
        {
            ThingWithTwoLists two = new ThingWithTwoLists
            {
                Ints = new List<int> { 1, 2, 345 },
                Strings = new List<string> { "1", "2", "345 but strings!" },
            };

            Stratabase sb = new Stratabase(1);
            Assert.IsTrue(sb.SetBaselineFromPropertiesOf(two));
            StrataPropertyListAccess<int> ints = sb.GenerateListPropertyAccess<int>(two.Id, nameof(ThingWithTwoLists.Ints));
            Assert.IsNotNull(ints);
            
            StrataPropertyListAccess<string> strs = sb.GenerateListPropertyAccess<string>(two.Id, nameof(ThingWithTwoLists.Strings));
            Assert.IsNotNull(strs);

            sb.InsertElementIntoBaselineList(two.Id, nameof(ThingWithTwoLists.Ints), 0, 0);
            Assert.AreEqual(4, ints.Elements.Count);
            Assert.AreEqual(0, ints.Elements[0]);
            Assert.AreEqual(two.Ints[0], ints.Elements[1]);
            Assert.AreEqual(two.Ints[1], ints.Elements[2]);
            Assert.AreEqual(two.Ints[2], ints.Elements[3]);

            Assert.AreEqual(3, strs.Elements.Count);
            Assert.AreEqual(two.Strings[0], strs.Elements[0]);
            Assert.AreEqual(two.Strings[1], strs.Elements[1]);
            Assert.AreEqual(two.Strings[2], strs.Elements[2]);

            sb.InsertElementIntoBaselineList(two.Id, nameof(ThingWithTwoLists.Strings), 0, "Zero");
            Assert.AreEqual(4, ints.Elements.Count);
            Assert.AreEqual(0, ints.Elements[0]);
            Assert.AreEqual(two.Ints[0], ints.Elements[1]);
            Assert.AreEqual(two.Ints[1], ints.Elements[2]);
            Assert.AreEqual(two.Ints[2], ints.Elements[3]);

            Assert.AreEqual(4, strs.Elements.Count);
            Assert.AreEqual("Zero", strs.Elements[0]);
            Assert.AreEqual(two.Strings[0], strs.Elements[1]);
            Assert.AreEqual(two.Strings[1], strs.Elements[2]);
            Assert.AreEqual(two.Strings[2], strs.Elements[3]);
        }

        [TestMethod]
        public void Stratabase_REGRESSION_ElementRemoval ()
        {
            ThingWithTwoLists two = new ThingWithTwoLists
            {
                Ints = new List<int> { 1, 2, 345 },
                Strings = new List<string> { "1", "2", "345 but strings!" },
            };

            // Fill a stratabase baseline layer with this object's data
            Stratabase sb = new Stratabase(1);
            Assert.IsTrue(sb.SetBaselineFromPropertiesOf(two));

            // Create accessors for easy testing
            StrataPropertyListAccess<int> ints = sb.GenerateListPropertyAccess<int>(two.Id, nameof(ThingWithTwoLists.Ints));
            Assert.IsNotNull(ints);

            StrataPropertyListAccess<string> strs = sb.GenerateListPropertyAccess<string>(two.Id, nameof(ThingWithTwoLists.Strings));
            Assert.IsNotNull(strs);
            
            // Baseline: Ensure counts and items match
            Assert.AreEqual(3, ints.Elements.Count);
            Assert.AreEqual(two.Ints[0], ints.Elements[0]);
            Assert.AreEqual(two.Ints[1], ints.Elements[1]);
            Assert.AreEqual(two.Ints[2], ints.Elements[2]);

            Assert.AreEqual(3, strs.Elements.Count);
            Assert.AreEqual(two.Strings[0], strs.Elements[0]);
            Assert.AreEqual(two.Strings[1], strs.Elements[1]);
            Assert.AreEqual(two.Strings[2], strs.Elements[2]);

            // Remove Ints[0]: Ensure counts and items match
            ints.RemoveElementFromBaselineListByIndex(0);
            Assert.AreEqual(2, ints.Elements.Count);
            Assert.AreEqual(two.Ints[1], ints.Elements[0]);
            Assert.AreEqual(two.Ints[2], ints.Elements[1]);

            Assert.AreEqual(3, strs.Elements.Count);
            Assert.AreEqual(two.Strings[0], strs.Elements[0]);
            Assert.AreEqual(two.Strings[1], strs.Elements[1]);
            Assert.AreEqual(two.Strings[2], strs.Elements[2]);

            // Remove Ints[0]: Ensure counts and items match
            ints.RemoveElementFromBaselineListByIndex(0);
            Assert.AreEqual(1, ints.Elements.Count);
            Assert.AreEqual(two.Ints[2], ints.Elements[0]);

            Assert.AreEqual(3, strs.Elements.Count);
            Assert.AreEqual(two.Strings[0], strs.Elements[0]);
            Assert.AreEqual(two.Strings[1], strs.Elements[1]);
            Assert.AreEqual(two.Strings[2], strs.Elements[2]);
        }

        [TestMethod]
        public void Stratabase_CopyListsAround_BasicTest ()
        {
            ThingWithTwoLists two = new ThingWithTwoLists
            {
                Ints = new List<int> { 1, 2, 345 },
                Strings = new List<string> { "1", "2", "345 but strings!" },
            };

            // Setup new stratabase baseline with data from above obj
            Stratabase sb = new Stratabase(2);
            Assert.IsTrue(sb.SetBaselineFromPropertiesOf(two));
            StrataPropertyListAccess<int> ints = sb.GenerateListPropertyAccess<int>(two.Id, nameof(ThingWithTwoLists.Ints));
            Assert.IsNotNull(ints);

            StrataPropertyListAccess<string> strs = sb.GenerateListPropertyAccess<string>(two.Id, nameof(ThingWithTwoLists.Strings));
            Assert.IsNotNull(strs);

            // Baseline: Element count & contents match
            Assert.AreEqual(3, ints.Elements.Count);
            Assert.AreEqual(two.Ints[0], ints.Elements[0]);
            Assert.AreEqual(two.Ints[1], ints.Elements[1]);
            Assert.AreEqual(two.Ints[2], ints.Elements[2]);
            _AssertStrsMatch();

            // Insert[0]: Element count & contents match
            ints.InsertElementIntoBaseline(0, 555);
            Assert.AreEqual(4, ints.Elements.Count);
            Assert.AreEqual(555, ints.Elements[0]);
            Assert.AreEqual(two.Ints[0], ints.Elements[1]);
            Assert.AreEqual(two.Ints[1], ints.Elements[2]);
            Assert.AreEqual(two.Ints[2], ints.Elements[3]);
            _AssertStrsMatch();

            // Setting override layer #0 from baseline
            ints.ResetLayerByCopyingElementsFromBaseline(0);
            Assert.AreEqual(0, ints.ActiveLayerIndex);
            Assert.AreEqual(4, ints.Elements.Count);
            Assert.AreEqual(555, ints.Elements[0]);
            Assert.AreEqual(two.Ints[0], ints.Elements[1]);
            Assert.AreEqual(two.Ints[1], ints.Elements[2]);
            Assert.AreEqual(two.Ints[2], ints.Elements[3]);
            _AssertStrsMatch();

            // Setting override layer #1 from layer #0
            ints.ResetLayerByCopyingElements(0, /* ---? */ 1);
            Assert.AreEqual(1, ints.ActiveLayerIndex);
            Assert.AreEqual(4, ints.Elements.Count);
            Assert.AreEqual(555, ints.Elements[0]);
            Assert.AreEqual(two.Ints[0], ints.Elements[1]);
            Assert.AreEqual(two.Ints[1], ints.Elements[2]);
            Assert.AreEqual(two.Ints[2], ints.Elements[3]);
            _AssertStrsMatch();

            // Clearing layer #1
            ints.RemoveAllElementsFrom(1);
            Assert.AreEqual(1, ints.ActiveLayerIndex);
            Assert.AreEqual(0, ints.Elements.Count);
            _AssertStrsMatch();

            // Adding new single element to layer #1
            ints.InsertElementIntoOverrideLayer(1, 0, 999);
            Assert.AreEqual(1, ints.ActiveLayerIndex);
            Assert.AreEqual(1, ints.Elements.Count);
            Assert.AreEqual(999, ints.Elements[0]);
            _AssertStrsMatch();

            // Reset baseline from layer #1
            ints.ResetBaselineByCopyingElementsFrom(1);
            Assert.AreEqual(1, ints.ActiveLayerIndex);
            Assert.AreEqual(1, ints.Elements.Count);
            Assert.AreEqual(999, ints.Elements[0]);
            _AssertStrsMatch();

            // Destroy layer #1, making layer #0 the new top (pre removeall data)
            ints.ObliterateLayer(1);
            Assert.AreEqual(0, ints.ActiveLayerIndex);
            Assert.AreEqual(4, ints.Elements.Count);
            Assert.AreEqual(555, ints.Elements[0]);
            Assert.AreEqual(two.Ints[0], ints.Elements[1]);
            Assert.AreEqual(two.Ints[1], ints.Elements[2]);
            Assert.AreEqual(two.Ints[2], ints.Elements[3]);
            _AssertStrsMatch();

            // Destroy layer #0, making baeline the new top (with the reset data set earlier, single element)
            ints.ObliterateLayer(0);
            Assert.IsTrue(ints.IsActiveLayerBaseline);
            Assert.AreEqual(1, ints.Elements.Count);
            Assert.AreEqual(999, ints.Elements[0]);
            _AssertStrsMatch();

            // There was once a bug that made list removal of unrelated elements hit each other, this is more a paranoia test
            void _AssertStrsMatch ()
            {
                Assert.AreEqual(3, strs.Elements.Count);
                Assert.AreEqual(two.Strings[0], strs.Elements[0]);
                Assert.AreEqual(two.Strings[1], strs.Elements[1]);
                Assert.AreEqual(two.Strings[2], strs.Elements[2]);
            }
        }

        [TestMethod]
        public void Stratabase_ListAccess_WholeListSetIntoTheActiveOverrideLayer_RefreshesElements ()
        {
            // The list access caches its elements, and only reloaded them when the active layer moved, so a new list landing in
            //  the layer that was already active never reached Elements (AJU-37)
            Stratabase sb = new Stratabase(2);
            Guid id = Guid.NewGuid();
            sb.SetOverridePropertyValue(0, id, "List", new List<int> { 1, 2 });
            StrataPropertyListAccess<int> access = sb.GenerateListPropertyAccess<int>(id, "List");
            Assert.AreEqual(0, access.ActiveLayerIndex);
            CollectionAssert.AreEqual(new[] { 1, 2 }, access.Elements.ToArray());

            sb.SetOverridePropertyValue(0, id, "List", new List<int> { 7, 8, 9 });

            CollectionAssert.AreEqual(new[] { 7, 8, 9 }, access.Elements.ToArray(), "Elements still holds the list the layer had before");
        }

        [TestMethod]
        public void Stratabase_ListAccess_WholeListSetIntoTheActiveBaseline_RefreshesElements ()
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            sb.SetBaselinePropertyValue(id, "List", new List<int> { 1 });
            StrataPropertyListAccess<int> access = sb.GenerateListPropertyAccess<int>(id, "List");
            Assert.IsTrue(access.IsActiveLayerBaseline);

            sb.SetBaselinePropertyValue(id, "List", new List<int> { 5, 6 });

            CollectionAssert.AreEqual(new[] { 5, 6 }, access.Elements.ToArray(), "Elements still holds the list the baseline had before");
        }

        [TestMethod]
        public void Stratabase_ListAccess_ElementsAreCurrentWhenValueChangedIsRaised ()
        {
            // A listener reads Elements from its ValueChanged handler, so the cache has to be current before the event goes out
            Stratabase sb = new Stratabase(2);
            Guid id = Guid.NewGuid();
            sb.SetOverridePropertyValue(0, id, "List", new List<int> { 1, 2 });
            StrataPropertyListAccess<int> access = sb.GenerateListPropertyAccess<int>(id, "List");
            int[] seenInHandler = null;
            access.ValueChanged += _OnValueChanged;

            sb.SetOverridePropertyValue(0, id, "List", new List<int> { 4 });

            access.ValueChanged -= _OnValueChanged;
            Assert.IsNotNull(seenInHandler, "ValueChanged was not raised");
            CollectionAssert.AreEqual(new[] { 4 }, seenInHandler, "Elements was stale inside the ValueChanged handler");

            void _OnValueChanged (object sender, EventArgs e)
            {
                seenInHandler = access.Elements.ToArray();
            }
        }

        [TestMethod]
        public void Stratabase_ListAccess_CreatedOverABaselineAndAHigherOverride_ShowsTheActiveLayer ()
        {
            // The initial load read the baseline whenever one was set, without checking which layer is active (AJU-37)
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            sb.SetBaselinePropertyValue(id, "List", new List<int> { 1 });
            sb.SetOverridePropertyValue(0, id, "List", new List<int> { 2, 3 });

            StrataPropertyListAccess<int> access = sb.GenerateListPropertyAccess<int>(id, "List");

            Assert.AreEqual(0, access.ActiveLayerIndex);
            CollectionAssert.AreEqual(new[] { 2, 3 }, access.Elements.ToArray(), "Elements shows the baseline's list under an active override");
        }

        [TestMethod]
        public void Stratabase_AccessManagers_AreReleasedWhenTheirAccessesAre ()
        {
            // Access managers were only released when nothing was subscribed to them, and the store subscribes to every one, so every
            //  id ever accessed kept a manager for the life of the store (AJU-39)
            const int kIdCount = 100;
            Stratabase sb = new Stratabase(1);
            Assert.AreEqual(0, CountAccessManagers(sb));

            for (int index = 0; index < kIdCount; ++index)
            {
                StrataPropertyValueAccess<int> access = sb.GeneratePropertyAccess<int>(Guid.NewGuid(), "Value");
                access.Dispose();
            }

            Assert.AreEqual(0, CountAccessManagers(sb), $"{kIdCount} ids were accessed and every access released");
        }

        [TestMethod]
        public void Stratabase_AccessManagers_AreReleasedWhenTheirIdsAreCleared ()
        {
            const int kIdCount = 100;
            Stratabase sb = new Stratabase(1);

            for (int index = 0; index < kIdCount; ++index)
            {
                Guid id = Guid.NewGuid();
                sb.SetBaselinePropertyValue(id, "Value", index);
                sb.ClearAllFor(id);
            }

            Assert.AreEqual(0, CountAccessManagers(sb), $"{kIdCount} ids were written and then cleared, with no access to any of them");
        }

        [TestMethod]
        public void Stratabase_ListAccess_DisposeUnhooksEveryAccessManagerEvent ()
        {
            // An access manager outlives its accesses, so any handler a disposed access leaves on it keeps that access alive too
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            sb.SetBaselinePropertyValue(id, "List", new List<int> { 1 });
            StrataPropertyListAccess<int> access = sb.GenerateListPropertyAccess<int>(id, "List");
            Stratabase.ObjectDataAccessManager manager = sb.GetAccessManager(id);

            access.Dispose();

            foreach (string eventName in new[] { "LayerDataSet", "LayerDataRemoved", "LayerListElementsChanged", "LayerListElementsCleared" })
            {
                FieldInfo eventField = typeof(Stratabase.ObjectDataAccessManager).GetField(eventName, BindingFlags.NonPublic | BindingFlags.Instance);
                Assert.IsNotNull(eventField, $"ObjectDataAccessManager.{eventName} was renamed; update this test");

                Delegate handlers = (Delegate)eventField.GetValue(manager);
                bool isStillHooked = handlers?.GetInvocationList().Any(h => ReferenceEquals(h.Target, access)) ?? false;
                Assert.IsFalse(isStillHooked, $"the disposed list access is still subscribed to {eventName}");
            }
        }

        [TestMethod]
        public void Stratabase_ClearAll_NotificationsOff_KeepsAccessObjectsInSync ()
        {
            // With notifications off only the store-wide events stay quiet, the same as a silent import. Access objects cache
            //  whether a property is set, so one that misses the clear keeps reporting a value that is gone.
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            sb.SetBaselinePropertyValue(id, "Value", 3);
            sb.SetOverridePropertyValue(0, id, "Value", 4);
            StrataPropertyValueAccess<int> access = sb.GeneratePropertyAccess<int>(id, "Value");
            int storeEventCount = 0, valueChangedCount = 0;
            sb.BaselineDataChanged += _OnBaselineDataChanged;
            sb.OverrideDataChanged += _OnOverrideDataChanged;
            access.ValueChanged += _OnValueChanged;

            sb.ClearAll(notifyOfRemovals: false);

            sb.BaselineDataChanged -= _OnBaselineDataChanged;
            sb.OverrideDataChanged -= _OnOverrideDataChanged;
            access.ValueChanged -= _OnValueChanged;

            Assert.AreEqual(0, storeEventCount, "the store-wide events stay quiet");
            Assert.IsFalse(access.IsSet, "the access object still reports the cleared value as set");
            Assert.AreEqual(1, valueChangedCount, "the access object raises its own ValueChanged");

            void _OnBaselineDataChanged (object sender, BaselineStratumModificationEventArgs e) => ++storeEventCount;
            void _OnOverrideDataChanged (object sender, OverrideStratumModificationEventArgs e) => ++storeEventCount;
            void _OnValueChanged (object sender, EventArgs e) => ++valueChangedCount;
        }

        [TestMethod]
        public void Stratabase_ClearAllFor_NotificationsOff_ClearsListAccessElements ()
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            Guid otherId = Guid.NewGuid();
            sb.SetBaselinePropertyValue(id, "List", new List<int> { 1, 2 });
            sb.SetBaselinePropertyValue(otherId, "List", new List<int> { 5 });
            StrataPropertyListAccess<int> list = sb.GenerateListPropertyAccess<int>(id, "List");
            StrataPropertyListAccess<int> otherList = sb.GenerateListPropertyAccess<int>(otherId, "List");

            sb.ClearAllFor(id, notifyOfRemovals: false);

            Assert.AreEqual(0, list.Elements.Count, "the list access still holds the cleared elements");
            Assert.IsFalse(list.IsSet, "the list access still reports the cleared list as set");
            CollectionAssert.AreEqual(new[] { 5 }, otherList.Elements.ToArray(), "another id was touched by the clear");
        }

        [TestMethod]
        public void Stratabase_ClearAllFor_RaisesOneEmptyPropertyEventOnceTheValuesAreGone ()
        {
            // Listeners rely on this shape: one store event per cleared id, with an empty property name, raised after the values
            //  are already gone, never one event per property
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            sb.SetBaselinePropertyValue(id, "First", 1);
            sb.SetBaselinePropertyValue(id, "Second", 2);
            sb.SetOverridePropertyValue(0, id, "First", 10);
            var seen = new List<string>();
            bool wasStillStoredDuringEvent = false;
            sb.BaselineDataChanged += _OnBaselineDataChanged;
            sb.OverrideDataChanged += _OnOverrideDataChanged;

            sb.ClearAllFor(id);

            sb.BaselineDataChanged -= _OnBaselineDataChanged;
            sb.OverrideDataChanged -= _OnOverrideDataChanged;

            CollectionAssert.AreEqual(new[] { String.Empty }, seen, "expected exactly one event, with an empty property name");
            Assert.IsFalse(wasStillStoredDuringEvent, "the event was raised before the values were removed");

            void _OnBaselineDataChanged (object sender, BaselineStratumModificationEventArgs e) => _Record(e.ItemId, e.PropertyName);
            void _OnOverrideDataChanged (object sender, OverrideStratumModificationEventArgs e) => _Record(e.ItemId, e.PropertyName);
            void _Record (Guid itemId, string propertyName)
            {
                Assert.AreEqual(id, itemId);
                seen.Add(propertyName);
                wasStillStoredDuringEvent |= sb.Contains(id);
            }
        }

        [TestMethod]
        public void Stratabase_WritingAnIdAgainAfterClearAllFor_RaisesTheStoreEvent ()
        {
            // An id can come back after it was cleared, and listeners of the store-wide events have to hear about it
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            sb.SetOverridePropertyValue(0, id, "Value", 1);
            sb.ClearAllFor(id);
            var seen = new List<string>();
            sb.OverrideDataChanged += _OnOverrideDataChanged;

            sb.SetOverridePropertyValue(0, id, "Value", 2);

            sb.OverrideDataChanged -= _OnOverrideDataChanged;
            CollectionAssert.AreEqual(new[] { "Value" }, seen);

            void _OnOverrideDataChanged (object sender, OverrideStratumModificationEventArgs e) => seen.Add(e.PropertyName);
        }

        [TestMethod]
        public void Stratabase_DeserializedStore_TryGetReadsStoredValues ()
        {
            // A freshly deserialized store holds values but no access managers yet, so nothing that reads may depend on one
            Guid id = Guid.NewGuid();
            Stratabase source = new Stratabase(1);
            source.SetBaselinePropertyValue(id, "Name", "stored");
            source.SetOverridePropertyValue(0, id, "Count", 3);
            source.SetBaselinePropertyValue(id, "List", new List<int> { 7, 8 });

            Stratabase loaded = Stratabase.DeserializeFromJson(source.SerializeToJson());

            Assert.IsTrue(loaded.TryGetBaselinePropertyValue(id, "Name", out string name), "a stored baseline value was not found");
            Assert.AreEqual("stored", name);
            Assert.IsTrue(loaded.TryGetOverridePropertyValue(0, id, "Count", out int count), "a stored override value was not found");
            Assert.AreEqual(3, count);
            Assert.IsTrue(loaded.TryGetBaselineElementValue(id, "List", 1, out int element), "a stored list element was not found");
            Assert.AreEqual(8, element);
            Assert.AreEqual(2, loaded.GetElementCountInBaseline(id, "List"));
        }

        [TestMethod]
        public void Stratabase_DeserializedStore_ClearAllClearsAndNotifies ()
        {
            Guid first = Guid.NewGuid(), second = Guid.NewGuid();
            Stratabase source = new Stratabase(1);
            source.SetBaselinePropertyValue(first, "Value", 1);
            source.SetOverridePropertyValue(0, second, "Value", 2);
            Stratabase loaded = Stratabase.DeserializeFromJson(source.SerializeToJson());
            var cleared = new List<Guid>();
            loaded.BaselineDataChanged += _OnBaselineDataChanged;

            loaded.ClearAll();

            loaded.BaselineDataChanged -= _OnBaselineDataChanged;
            Assert.IsFalse(loaded.Contains(first), "ClearAll left a stored baseline value in place");
            Assert.IsFalse(loaded.Contains(second), "ClearAll left a stored override value in place");
            CollectionAssert.AreEquivalent(new[] { first, second }, cleared, "expected one clear event per stored id");

            void _OnBaselineDataChanged (object sender, BaselineStratumModificationEventArgs e)
            {
                if (e.WasPropertyRemoved && e.PropertyName == String.Empty)
                {
                    cleared.Add(e.ItemId);
                }
            }
        }

        [TestMethod]
        public void Stratabase_DeserializedStore_SetObjectWithPropertiesFillsTheObject ()
        {
            var data = new TestData { Name = "loaded", Value = 9 };
            Stratabase source = new Stratabase(1);
            source.SetBaselineFromPropertiesOf(data);
            Stratabase loaded = Stratabase.DeserializeFromJson(source.SerializeToJson());

            var found = new TestData(data.Id);
            loaded.SetObjectWithProperties(data.Id, ref found);

            Assert.AreEqual("loaded", found.Name, "nothing was set on the object");
            Assert.AreEqual(9, found.Value);
        }

        [TestMethod]
        public void Stratabase_AccessAfterClearAllFor_HearsTheNextWrite ()
        {
            // A clear has to leave the access with no active layer: one still pointing at the layer it last saw treats a later
            //  write below that layer as hidden, and raises nothing for it
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            sb.SetOverridePropertyValue(0, id, "Value", 1);
            StrataPropertyValueAccess<int> access = sb.GeneratePropertyAccess<int>(id, "Value");
            Assert.AreEqual(0, access.ActiveLayerIndex);
            sb.ClearAllFor(id);
            int valueChangedCount = 0;
            access.ValueChanged += _OnValueChanged;

            sb.SetBaselinePropertyValue(id, "Value", 5);

            access.ValueChanged -= _OnValueChanged;
            Assert.AreEqual(1, valueChangedCount, "the baseline write after the clear raised no ValueChanged");
            Assert.IsTrue(access.IsActiveLayerBaseline);
            Assert.AreEqual(5, access.GetValue());

            void _OnValueChanged (object sender, EventArgs e) => ++valueChangedCount;
        }

        [TestMethod]
        public void Stratabase_ListAccessAfterClearAllFor_ShowsTheNextBaselineList ()
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            sb.SetOverridePropertyValue(0, id, "List", new List<int> { 1 });
            StrataPropertyListAccess<int> list = sb.GenerateListPropertyAccess<int>(id, "List");
            sb.ClearAllFor(id);

            sb.SetBaselinePropertyValue(id, "List", new List<int> { 4, 5 });

            CollectionAssert.AreEqual(new[] { 4, 5 }, list.Elements.ToArray(), "the list access did not pick up the list written after the clear");
        }

        [TestMethod]
        public void Stratabase_ClearingTheActiveLayer_RaisesValueChangedAsALowerLayerTakesOver ()
        {
            // The property is still set, by the baseline, but its value changed, and listeners read on ValueChanged
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            sb.SetBaselinePropertyValue(id, "Value", 1);
            sb.SetOverridePropertyValue(0, id, "Value", 2);
            StrataPropertyValueAccess<int> access = sb.GeneratePropertyAccess<int>(id, "Value");
            int valueChangedCount = 0;
            access.ValueChanged += _OnValueChanged;

            sb.ClearPropertyOverride(0, id, "Value");

            access.ValueChanged -= _OnValueChanged;
            Assert.AreEqual(1, valueChangedCount, "clearing the active layer let the baseline show through without a ValueChanged");
            Assert.IsTrue(access.IsActiveLayerBaseline);
            Assert.AreEqual(1, access.GetValue());

            void _OnValueChanged (object sender, EventArgs e) => ++valueChangedCount;
        }

        [TestMethod]
        public void Stratabase_AccessAfterItsLastValueIsCleared_HearsTheNextWrite ()
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            sb.SetOverridePropertyValue(0, id, "Value", 1);
            StrataPropertyValueAccess<int> access = sb.GeneratePropertyAccess<int>(id, "Value");
            sb.ClearPropertyOverride(0, id, "Value");
            Assert.IsFalse(access.IsSet);
            int valueChangedCount = 0;
            access.ValueChanged += _OnValueChanged;

            sb.SetBaselinePropertyValue(id, "Value", 5);

            access.ValueChanged -= _OnValueChanged;
            Assert.AreEqual(1, valueChangedCount, "the baseline write after the last value was cleared raised no ValueChanged");
            Assert.AreEqual(5, access.GetValue());

            void _OnValueChanged (object sender, EventArgs e) => ++valueChangedCount;
        }

        [TestMethod]
        public void Stratabase_EnsureListElementType_NullInsertionAtFirstElementWorks ()
        {
            Stratabase sb = new Stratabase(1);

            Guid target = Guid.NewGuid();
            string property = "listThing";
            Assert.IsFalse(sb.InsertElementIntoBaselineList(target, property, 0, null));
            Assert.IsTrue(sb.EstablishListElementType<TestData>(target, property));
            Assert.IsTrue(sb.InsertElementIntoBaselineList(target, property, 0, null));
            Assert.IsTrue(sb.TryGetBaselineElementValue(target, property, 0, out object value));
            Assert.IsNull(value);
        }

        [TestMethod]
        public void Stratabase_EnsureListElementType_FailsIfDataExistsAndFalsePassedIn ()
        {
            Stratabase sb = new Stratabase(1);

            Guid target = Guid.NewGuid();
            string property = "listThing";
            Assert.IsTrue(sb.InsertElementIntoBaselineList(target, property, 0, 5));
            Assert.IsFalse(sb.EstablishListElementType<TestData>(target, property, false));

            // Make sure we didn't lose the existing list data
            Assert.IsTrue(sb.TryGetBaselinePropertyElementValue(target, property, 0, out object value));
            Assert.AreEqual(5, value);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void Stratabase_EnsureListElementType_SucceedsWhenRestablishedWithCastableType (bool clearFirst)
        {
            Stratabase sb = new Stratabase(1);

            Guid target = Guid.NewGuid();
            string property = "listThing";
            Child child = new Child { Id = target, IntValue = 5, StringValue = "Sweet" };
            Assert.IsTrue(sb.InsertElementIntoBaselineList(target, property, 0, child));
            Assert.IsTrue(sb.EstablishListElementType<Base>(target, property, clearIfIncorrectElementsExist: clearFirst));
            Assert.AreEqual(1, sb.GetElementCount(target, property));
            Assert.IsTrue(sb.TryGetBaselinePropertyElementValue(target, property, 0, out object value));
            Child castedChild = value as Child;
            Assert.IsNotNull(castedChild);
            Assert.AreSame(child, castedChild);
        }

        [TestMethod]
        public void Stratabase_TypedRead_OfAWronglyTypedValue_ReturnsFalse ()
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            sb.SetBaselinePropertyValue(id, "Value", "five");
            sb.SetOverridePropertyValue(0, id, "Value", "five");

            Assert.IsFalse(sb.TryGetBaselinePropertyValue(id, "Value", out int baselineValue));
            Assert.AreEqual(0, baselineValue);
            Assert.IsFalse(sb.TryGetOverridePropertyValue(0, id, "Value", out int overrideValue));
            Assert.AreEqual(0, overrideValue);
            Assert.AreEqual(-1, sb.GetElementCountInBaseline(id, "Value"), "a value that is not a list has no element count");
        }

        [TestMethod]
        public void Stratabase_TypedRead_OfAStoredNull_SucceedsOnlyWhereTCanHoldNull ()
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            sb.SetBaselinePropertyValue(id, "Value", null);

            Assert.IsTrue(sb.TryGetBaselinePropertyValue(id, "Value", out string asString));
            Assert.IsNull(asString);
            Assert.IsTrue(sb.TryGetBaselinePropertyValue(id, "Value", out int? asNullableInt));
            Assert.IsNull(asNullableInt);
            Assert.IsFalse(sb.TryGetBaselinePropertyValue(id, "Value", out int asInt));
            Assert.AreEqual(0, asInt);
        }

        [TestMethod]
        public void Stratabase_TypedElementRead_OfAWronglyTypedElement_ReturnsFalse ()
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            Assert.IsTrue(sb.InsertElementIntoBaselineList(id, "Values", 0, 5));
            Assert.IsTrue(sb.InsertElementIntoOverrideList(0, id, "Values", 0, 5));

            Assert.IsFalse(sb.TryGetBaselineElementValue(id, "Values", 0, out string baselineElement));
            Assert.IsNull(baselineElement);
            Assert.IsFalse(sb.TryGetOverridePropertyElementValue(0, id, "Values", 0, out string overrideElement));
            Assert.IsNull(overrideElement);
        }

        [TestMethod]
        public void Stratabase_ElementRead_OutsideTheList_ReturnsFalse ()
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            Assert.IsTrue(sb.InsertElementIntoBaselineList(id, "Values", 0, 5));

            Assert.IsFalse(sb.TryGetBaselineElementValue(id, "Values", 1, out int pastTheEnd));
            Assert.AreEqual(0, pastTheEnd);
            Assert.IsFalse(sb.TryGetBaselineElementValue(id, "Values", -1, out int beforeTheStart));
            Assert.AreEqual(0, beforeTheStart);
        }

        [TestMethod]
        public void Stratabase_AccessOverAWronglyTypedValue_ReadsItAsUnset ()
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            sb.SetBaselinePropertyValue(id, "Value", 5);
            sb.SetOverridePropertyValue(0, id, "Value", "five");
            using StrataPropertyValueAccess<int> access = sb.GeneratePropertyAccess<int>(id, "Value");

            Assert.IsTrue(access.TryGetBaselineValue(out int baselineValue));
            Assert.AreEqual(5, baselineValue);
            Assert.IsFalse(access.TryGetOverrideValue(0, out int overrideValue));
            Assert.AreEqual(0, overrideValue);
            Assert.AreEqual(0, access.GetValue(), "a wrongly typed value in the active layer read as a lower layer's value");
        }

        [TestMethod]
        public void Stratabase_Load_ASaveHoldingArrays_FromAPublishedVersion ()
        {
            Stratabase loaded = Stratabase.DeserializeFromJson(JsonHelper.ParseText(kSaveHoldingArraysFrom2_4_0));
            Assert.IsNotNull(loaded);

            Guid id = Guid.Parse("7c1f0f1e-52c4-4f0b-9a55-0d6a0c1b2e3f");
            Assert.IsTrue(loaded.TryGetBaselinePropertyValue(id, "Name", out string name));
            Assert.AreEqual("n", name);
            Assert.IsTrue(loaded.TryGetBaselinePropertyValue(id, "Tags", out string[] tags));
            CollectionAssert.AreEqual(new[] { "a", "b" }, tags);
            Assert.IsTrue(loaded.TryGetBaselinePropertyValue(id, "Counts", out int[] counts));
            CollectionAssert.AreEqual(new[] { 3, 1, 2 }, counts);
            Assert.IsTrue(loaded.TryGetOverridePropertyValue(0, id, "Tags", out string[] overrideTags));
            CollectionAssert.AreEqual(new[] { "c" }, overrideTags);

            // The list stored beside the arrays still takes elements of its own type
            using StrataPropertyListAccess<string> items = loaded.GenerateListPropertyAccess<string>(id, "Items");
            Assert.IsTrue(items.AddElementIntoBaseline("z"));
            CollectionAssert.AreEqual(new[] { "x", "y", "z" }, items.Elements);
        }

        [TestMethod]
        public void Stratabase_Load_AValueThatCannotBeRead_CostsOnlyItself ()
        {
            Guid id = Guid.NewGuid();
            Stratabase source = new Stratabase(1);
            source.SetBaselinePropertyValue(id, "Name", "kept");
            source.SetBaselinePropertyValue(id, "Mode", eLoadedMode.Renamed);
            source.SetBaselinePropertyValue(id, "Counts", new[] { 3, 12345, 2 });
            source.SetBaselinePropertyValue(id, "Items", new List<int> { 4, 12345, 6 });
            source.SetOverridePropertyValue(0, id, "Count", 9);
            string text = source.SerializeToJson().ToString();
            StringAssert.Contains(text, nameof(eLoadedMode.Renamed));
            StringAssert.Contains(text, "12345");

            Json json = JsonHelper.ParseText(text.Replace(nameof(eLoadedMode.Renamed), "NoLongerAMember").Replace("12345", "1.5"));
            Stratabase loaded = Stratabase.DeserializeFromJson(json);

            Assert.IsNotNull(loaded, "one bad value cost the whole store");
            Assert.IsTrue(json.HasErrors, "the values that could not be read were not reported");
            Assert.AreEqual(3, json.Errors.Count, json.GetErrorReport());

            // Everything around the bad values is as it was saved
            Assert.IsTrue(loaded.TryGetBaselinePropertyValue(id, "Name", out string name));
            Assert.AreEqual("kept", name);
            Assert.IsTrue(loaded.TryGetOverridePropertyValue(0, id, "Count", out int count));
            Assert.AreEqual(9, count);

            // A bad element holds its place, in an array and in a list
            Assert.IsTrue(loaded.TryGetBaselinePropertyValue(id, "Counts", out int[] counts));
            CollectionAssert.AreEqual(new[] { 3, 0, 2 }, counts);
            using StrataPropertyListAccess<int> items = loaded.GenerateListPropertyAccess<int>(id, "Items");
            CollectionAssert.AreEqual(new[] { 4, 0, 6 }, items.Elements);
            Assert.IsTrue(items.AddElementIntoBaseline(7));
            CollectionAssert.AreEqual(new[] { 4, 0, 6, 7 }, items.Elements);

            // The bad value is there with nothing in it, and filling an object goes on past it
            Assert.IsTrue(loaded.TryGetBaselinePropertyValue(id, "Mode", out object mode));
            Assert.IsNull(mode);
            var found = new ThingLoadedWithBadValues();
            loaded.SetObjectWithProperties(id, ref found);
            Assert.AreEqual("kept", found.Name);
            Assert.AreEqual(9, found.Count);
            Assert.AreEqual(eLoadedMode.First, found.Mode, "a stored null sets an enum to its default");
            CollectionAssert.AreEqual(new[] { 3, 0, 2 }, found.Counts);
            CollectionAssert.AreEqual(new[] { 4, 0, 6, 7 }, found.Items);
        }

        [TestMethod]
        public void Stratabase_ToFromJson_AnObjectsDirectlyStoredArray_ComesBack ()
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            sb.SetBaselineFromPropertiesOf(id, new ThingWithArr { Ints = new[] { 1, 2, 3 } });

            Stratabase loaded = Stratabase.DeserializeFromJson(sb.SerializeToJson());

            Assert.IsTrue(loaded.TryGetBaselinePropertyValue(id, nameof(ThingWithArr.Ints), out int[] ints));
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, ints);
        }

        [TestMethod]
        public void Stratabase_ListAccess_RemovingAnElement_RemovesItFromTheLayerNamed ()
        {
            Stratabase sb = new Stratabase(2);
            Guid id = Guid.NewGuid();
            using StrataPropertyListAccess<string> list = sb.GenerateListPropertyAccess<string>(id, "Items");
            _Add("a", "b", "c", element => list.AddElementIntoBaseline(element));
            _Add("b", "c", "a", element => list.AddElementIntoOverrideLayer(0, element));
            _Add("c", "x", "a", element => list.AddElementIntoOverrideLayer(1, element));

            Assert.IsTrue(list.RemoveElementFromBaselineList("c"));
            Assert.IsTrue(sb.TryGetBaselinePropertyValue(id, "Items", out List<string> baseline));
            CollectionAssert.AreEqual(new[] { "a", "b" }, baseline);

            Assert.IsTrue(list.RemoveElementFromOverrideLayerList(0, "c"));
            Assert.IsTrue(sb.TryGetOverridePropertyValue(0, id, "Items", out List<string> lowerOverride));
            CollectionAssert.AreEqual(new[] { "b", "a" }, lowerOverride);

            // Only the active layer holds this one, so there is nothing to remove from the baseline
            Assert.IsFalse(list.RemoveElementFromBaselineList("x"));
            CollectionAssert.AreEqual(new[] { "a", "b" }, baseline);
            CollectionAssert.AreEqual(new[] { "c", "x", "a" }, list.Elements);

            void _Add (string first, string second, string third, Func<string, bool> add)
            {
                Assert.IsTrue(add(first) && add(second) && add(third));
            }
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_FillsWhatOnlyAnOverrideLayerHolds ()
        {
            Stratabase sb = new Stratabase(2);
            Guid id = Guid.NewGuid();
            sb.SetBaselinePropertyValue(id, nameof(TestData.Name), "base");
            sb.SetOverridePropertyValue(0, id, nameof(TestData.Value), 5);
            sb.SetOverridePropertyValue(1, id, nameof(TestData.Value), 7);

            var found = new TestData(id);
            sb.SetObjectWithProperties(ref found);
            Assert.AreEqual("base", found.Name);
            Assert.AreEqual(7, found.Value);

            Guid overrideOnlyId = Guid.NewGuid();
            sb.SetOverridePropertyValue(0, overrideOnlyId, nameof(TestData.Name), "no baseline at all");

            var overrideOnly = new TestData(overrideOnlyId);
            sb.SetObjectWithProperties(ref overrideOnly);
            Assert.AreEqual("no baseline at all", overrideOnly.Name);
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_FillsAListWithNoConfig ()
        {
            var data = new ThingWithTwoLists { Ints = new List<int> { 1, 2 }, Strings = new List<string> { "a" } };
            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data);
            sb.SetOverridePropertyValue(0, data.Id, nameof(ThingWithTwoLists.Strings), new List<string> { "b", "c" });

            var found = new ThingWithTwoLists { Id = data.Id };
            sb.SetObjectWithProperties(ref found);
            CollectionAssert.AreEqual(new[] { 1, 2 }, found.Ints);
            CollectionAssert.AreEqual(new[] { "b", "c" }, found.Strings);

            // The object's list is its own: changing it changes nothing in the store
            found.Ints.Add(3);
            Assert.IsTrue(sb.TryGetBaselinePropertyValue(data.Id, nameof(ThingWithTwoLists.Ints), out List<int> stored));
            CollectionAssert.AreEqual(new[] { 1, 2 }, stored);
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_FillsADirectlyStoredArray ()
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            sb.SetBaselineFromPropertiesOf(id, new ThingWithArr { Ints = new[] { 1, 2, 3 } });

            var found = new ThingWithArr();
            sb.SetObjectWithProperties(id, ref found);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, found.Ints);

            // The object's array is its own: changing it changes nothing in the store
            found.Ints[0] = 99;
            Assert.IsTrue(sb.TryGetBaselinePropertyValue(id, nameof(ThingWithArr.Ints), out int[] stored));
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, stored);
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_AListThatDoesNotFit_DoesNotStopTheFill ()
        {
            Stratabase sb = new Stratabase(1);
            var found = new ThingWithTwoLists();
            sb.SetBaselinePropertyValue(found.Id, nameof(ThingWithTwoLists.Ints), new List<string> { "not a number" });
            sb.SetBaselinePropertyValue(found.Id, nameof(ThingWithTwoLists.Strings), new List<string> { "a", null });

            sb.SetObjectWithProperties(ref found);

            Assert.AreEqual(0, found.Ints.Count);
            CollectionAssert.AreEqual(new[] { "a", null }, found.Strings);
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_AStoredNullList_SetsNull ()
        {
            Stratabase sb = new Stratabase(1);
            var found = new ThingWithTwoConfigListsAndAName();
            sb.SetBaselinePropertyValue(found.Id, nameof(ThingWithTwoConfigListsAndAName.Ints), null);
            sb.SetBaselinePropertyValue(found.Id, nameof(ThingWithTwoConfigListsAndAName.Name), "after the list");

            sb.SetObjectWithProperties(ref found);

            Assert.IsNull(found.Ints);
            Assert.AreEqual("after the list", found.Name);
        }

        [TestMethod]
        [DataRow(-1)]
        [DataRow(1)]
        [DataRow(5)]
        public void Stratabase_RemovingAnElementOutsideTheList_ReturnsFalse (int elementIndex)
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            Assert.IsTrue(sb.InsertElementIntoBaselineList(id, "Items", 0, "a"));
            Assert.IsTrue(sb.InsertElementIntoOverrideList(0, id, "Items", 0, "b"));

            Assert.IsFalse(sb.RemoveElementFromBaselineList(id, "Items", elementIndex));
            Assert.IsFalse(sb.RemoveElementFromOverrideList(0, id, "Items", elementIndex));

            Assert.AreEqual(1, sb.GetElementCountInBaseline(id, "Items"));
            Assert.AreEqual(1, sb.GetElementCountInOverrideLayer(0, id, "Items"));
        }

        [TestMethod]
        public void Stratabase_RemovingAnElement_ReportsTheElementRemoved ()
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            Assert.IsTrue(sb.InsertElementIntoBaselineList(id, "Items", 0, "a"));
            Assert.IsTrue(sb.InsertElementIntoBaselineList(id, "Items", 1, "b"));

            object removed = null;
            Stratabase.ObjectDataAccessManager accessManager = sb.GetAccessManager(id);
            accessManager.LayerListElementsChanged += _OnElementsChanged;
            Assert.IsTrue(sb.RemoveElementFromBaselineList(id, "Items", 1));
            accessManager.LayerListElementsChanged -= _OnElementsChanged;

            Assert.AreEqual("b", removed);

            void _OnElementsChanged (object sender, StratabaseListElementsChangedEventArgs e) => removed = e.Element;
        }

        [TestMethod]
        public void Stratabase_EnsureListElementType_CanChangeBeforeTheListExists ()
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();

            Assert.IsTrue(sb.EstablishListElementType<object>(id, "Items"));
            Assert.IsTrue(sb.EstablishListElementType<string>(id, "Items"));

            Assert.IsTrue(sb.InsertElementIntoBaselineList(id, "Items", 0, "a"));
            Assert.IsTrue(sb.TryGetBaselinePropertyValue(id, "Items", out List<string> items), "the list was not made of the type established last");
            CollectionAssert.AreEqual(new[] { "a" }, items);
        }

        [TestMethod]
        public void Stratabase_ListAccess_ABaseAccessFollowsAListADerivedAccessMakes ()
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            using StrataPropertyListAccess<TestData> baseList = sb.GenerateListPropertyAccess<TestData>(id, "Items");
            using StrataPropertyListAccess<DerivedTestData> derivedList = sb.GenerateListPropertyAccess<DerivedTestData>(id, "Items");
            Assert.IsTrue(baseList.EstablishListElementType(typeof(TestData)));

            var first = new DerivedTestData();
            var second = new DerivedTestData();
            Assert.IsTrue(derivedList.AddElementIntoBaseline(first));
            Assert.IsTrue(derivedList.AddElementIntoBaseline(second));
            CollectionAssert.AreEqual(new TestData[] { first, second }, baseList.Elements);

            Assert.IsTrue(baseList.RemoveElementFromBaselineList(first));
            CollectionAssert.AreEqual(new TestData[] { second }, baseList.Elements);
            CollectionAssert.AreEqual(new[] { second }, derivedList.Elements);
        }

        [TestMethod]
        public void Stratabase_ListAccess_AddsAfterAChangeOfElementType_AreAllKept ()
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            Assert.IsTrue(sb.InsertElementIntoBaselineList(id, "Items", 0, 5));

            using StrataPropertyListAccess<string> list = sb.GenerateListPropertyAccess<string>(id, "Items");
            Assert.IsTrue(list.AddElementIntoBaseline("a"));
            Assert.IsTrue(list.AddElementIntoBaseline("b"));

            Assert.IsTrue(sb.TryGetBaselinePropertyValue(id, "Items", out List<string> items));
            CollectionAssert.AreEqual(new[] { "a", "b" }, items);
        }

        [TestMethod]
        public void Stratabase_ListAccess_AddsToAWholeListSetOverOneOfAnotherType ()
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            Assert.IsTrue(sb.InsertElementIntoBaselineList(id, "Items", 0, 5));
            Assert.IsTrue(sb.SetBaselinePropertyValue(id, "Items", new List<string> { "a" }));

            using StrataPropertyListAccess<string> list = sb.GenerateListPropertyAccess<string>(id, "Items");
            Assert.IsTrue(list.AddElementIntoBaseline("b"));

            Assert.IsTrue(sb.TryGetBaselinePropertyValue(id, "Items", out List<string> items));
            CollectionAssert.AreEqual(new[] { "a", "b" }, items);
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void Stratabase_ListAccess_ReportsBeingSetByItsFirstAdd (bool addIntoBaseline)
        {
            Stratabase sb = new Stratabase(1);
            using StrataPropertyListAccess<string> list = sb.GenerateListPropertyAccess<string>(Guid.NewGuid(), "Items");

            int isSetChangedCount = 0;
            int isBaselineSetChangedCount = 0;
            bool wasSetInValueChanged = false;
            list.IsSetChanged += _OnIsSetChanged;
            list.IsBaselineSetChanged += _OnIsBaselineSetChanged;
            list.ValueChanged += _OnValueChanged;

            Assert.IsTrue(addIntoBaseline ? list.AddElementIntoBaseline("a") : list.AddElementIntoOverrideLayer(0, "a"));
            Assert.IsTrue(addIntoBaseline ? list.AddElementIntoBaseline("b") : list.AddElementIntoOverrideLayer(0, "b"));

            list.IsSetChanged -= _OnIsSetChanged;
            list.IsBaselineSetChanged -= _OnIsBaselineSetChanged;
            list.ValueChanged -= _OnValueChanged;

            Assert.IsTrue(list.IsSet);
            Assert.AreEqual(1, isSetChangedCount);
            Assert.AreEqual(addIntoBaseline, list.IsBaselineSet);
            Assert.AreEqual(addIntoBaseline ? 1 : 0, isBaselineSetChangedCount);
            Assert.IsTrue(wasSetInValueChanged, "ValueChanged went out before the property read as set");

            void _OnIsSetChanged (object sender, EventArgs e) => ++isSetChangedCount;
            void _OnIsBaselineSetChanged (object sender, EventArgs e) => ++isBaselineSetChangedCount;
            void _OnValueChanged (object sender, EventArgs e) => wasSetInValueChanged = list.IsSet;
        }

        [TestMethod]
        public void Stratabase_ListAccess_ABaselineAddUnderAnOverride_ReportsTheBaselineAsSet ()
        {
            Stratabase sb = new Stratabase(1);
            using StrataPropertyListAccess<string> list = sb.GenerateListPropertyAccess<string>(Guid.NewGuid(), "Items");
            Assert.IsTrue(list.AddElementIntoOverrideLayer(0, "a"));
            Assert.IsFalse(list.IsBaselineSet);

            Assert.IsTrue(list.AddElementIntoBaseline("b"));

            Assert.IsTrue(list.IsBaselineSet);
            Assert.AreEqual(0, list.ActiveLayerIndex);
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void Stratabase_ListAccess_ClearingItsLastValue_EmptiesElements (bool isInBaseline)
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            using StrataPropertyListAccess<string> list = sb.GenerateListPropertyAccess<string>(id, "Items");
            Assert.IsTrue(isInBaseline ? list.AddElementIntoBaseline("a") : list.AddElementIntoOverrideLayer(0, "a"));

            Assert.IsTrue(isInBaseline ? sb.ClearPropertyBaseline(id, "Items") : sb.ClearPropertyOverride(0, id, "Items"));

            Assert.AreEqual(0, list.Elements.Count);
            Assert.IsFalse(list.IsSet);
        }

        [TestMethod]
        public void Stratabase_ResetListByCopyingElements_CopiesTheSourceIntoTheTarget ()
        {
            Stratabase sb = new Stratabase(2);
            Guid id = Guid.NewGuid();
            sb.SetBaselinePropertyValue(id, "Items", new List<string> { "a", "b" });
            using StrataPropertyListAccess<string> list = sb.GenerateListPropertyAccess<string>(id, "Items");

            // Baseline to a layer holding no list yet, then up a layer over one that does, then back down
            sb.ResetListLayerByCopyingElementsFromBaseline(0, id, "Items");
            _AssertHolds(0, "a", "b");
            CollectionAssert.AreEqual(new[] { "a", "b" }, list.Elements);

            sb.SetOverridePropertyValue(1, id, "Items", new List<string> { "old" });
            sb.ResetListLayerByCopyingElements(0, 1, id, "Items");
            _AssertHolds(1, "a", "b");
            CollectionAssert.AreEqual(new[] { "a", "b" }, list.Elements);

            Assert.IsTrue(sb.InsertElementIntoOverrideList(1, id, "Items", 0, "new"));
            _AssertHolds(0, "a", "b");
            sb.ResetBaselineByCopyingElementsFrom(1, id, "Items");
            _AssertHolds(-1, "new", "a", "b");
            _AssertHolds(1, "new", "a", "b");

            void _AssertHolds (int layer, params string[] expected)
            {
                List<string> found;
                Assert.IsTrue(layer == -1
                    ? sb.TryGetBaselinePropertyValue(id, "Items", out found)
                    : sb.TryGetOverridePropertyValue(layer, id, "Items", out found)
                );
                CollectionAssert.AreEqual(expected, found);
            }
        }

        [TestMethod]
        public void Stratabase_ResetListByCopyingElements_WithNothingToCopy_LeavesTheTargetAlone ()
        {
            Stratabase sb = new Stratabase(2);
            Guid id = Guid.NewGuid();
            sb.SetOverridePropertyValue(0, id, "Items", new List<string> { "kept" });

            sb.ResetListLayerByCopyingElementsFromBaseline(0, id, "Items");
            sb.ResetListLayerByCopyingElements(1, 0, id, "Items");

            Assert.IsTrue(sb.TryGetOverridePropertyValue(0, id, "Items", out List<string> items));
            CollectionAssert.AreEqual(new[] { "kept" }, items);
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_FillsValuesNestedThreeDeep ()
        {
            var data = new NestedTop { Outer = new NestedMid { Inner = new NestedLeaf { Value = 5 } } };
            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data);

            var found = new NestedTop { Id = data.Id };
            sb.SetObjectWithProperties(ref found);

            Assert.AreEqual(5, found.Outer?.Inner?.Value);
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_ASubObjectThatCannotBeMade_DoesNotStopTheFill ()
        {
            Stratabase sb = new Stratabase(1);
            var found = new NestedTop();
            sb.SetBaselinePropertyValue(found.Id, "Outer.Typed.Bar", "TypedItemBase is abstract, and no type id says what to make");
            sb.SetBaselinePropertyValue(found.Id, "Outer.Inner.Value", 5);

            sb.SetObjectWithProperties(ref found);

            Assert.IsNull(found.Outer.Typed);
            Assert.AreEqual(5, found.Outer.Inner.Value);
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_FillsATypedSubObjectNestedThreeDeep ()
        {
            var data = new NestedTop { Outer = new NestedMid { Typed = new DerivedTypedItem { Bar = "bar", Bat = 3 } } };
            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data);

            var found = new NestedTop { Id = data.Id };
            sb.SetObjectWithProperties(ref found);

            var typed = found.Outer?.Typed as DerivedTypedItem;
            Assert.IsNotNull(typed);
            Assert.AreEqual("bar", typed.Bar);
            Assert.AreEqual(3, typed.Bat);
        }

        // ===========[ Indexed lists, dictionaries and structs on an object fill ]===========

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_FillsAnIndexedList ()
        {
            var data = new ThingWithIndexedLists { Numbers = new List<int> { 1, 2, 3 }, Names = new[] { "a", "b" }, Last = "last" };
            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data);
            sb.SetOverridePropertyValue(0, data.Id, "Numbers[1]", 9);

            _FillAndCheck(sb);
            _FillAndCheck(Stratabase.DeserializeFromJson(sb.SerializeToJson()));

            void _FillAndCheck (Stratabase store)
            {
                var found = new ThingWithIndexedLists { Id = data.Id };
                store.SetObjectWithProperties(ref found);
                CollectionAssert.AreEqual(new[] { 1, 9, 3 }, found.Numbers);
                CollectionAssert.AreEqual(new[] { "a", "b" }, found.Names);
                Assert.AreEqual("last", found.Last);
            }
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_FillsAnIndexedListInASubObject ()
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            sb.SetBaselineFromPropertiesOf(id, new MultiDotThing1 { Other = new MultiDotThing2 { Value = 2, IndexedItems = new List<int> { 4, 5 } } });

            var found = new MultiDotThing1();
            sb.SetObjectWithProperties(id, ref found);

            Assert.AreEqual(2, found.Other.Value);
            CollectionAssert.AreEqual(new[] { 4, 5 }, found.Other.IndexedItems);
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_FillsAnIndexedListOfObjects ()
        {
            var data = new ThingWithIndexedLists
            {
                Children = new List<TestData> { new TestData { Name = "first", Value = 1 }, new TestData { Name = "second", Value = 2 } },
                References = new List<TestData> { new TestData { Name = "third", Value = 3 } },
            };
            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data);

            _FillAndCheck(sb);
            _FillAndCheck(Stratabase.DeserializeFromJson(sb.SerializeToJson()));

            void _FillAndCheck (Stratabase store)
            {
                var found = new ThingWithIndexedLists { Id = data.Id };
                store.SetObjectWithProperties(ref found);
                _Check(data.Children, found.Children);
                _Check(data.References, found.References);
            }

            void _Check (List<TestData> expected, List<TestData> actual)
            {
                Assert.IsNotNull(actual, "The list was left out");
                CollectionAssert.AreEqual(expected.Select(item => item.Id).ToList(), actual.Select(item => item.Id).ToList());
                CollectionAssert.AreEqual(expected.Select(item => item.Name).ToList(), actual.Select(item => item.Name).ToList());
                CollectionAssert.AreEqual(expected.Select(item => item.Value).ToList(), actual.Select(item => item.Value).ToList());
            }
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_AnIndexedListStoredAgainShorter_HasOnlyWhatIsLeft ()
        {
            var data = new ThingWithIndexedLists { Numbers = new List<int> { 1, 2, 3 } };
            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data);
            data.Numbers.RemoveAt(0);
            sb.SetBaselineFromPropertiesOf(data);

            var found = new ThingWithIndexedLists { Id = data.Id };
            sb.SetObjectWithProperties(ref found);

            CollectionAssert.AreEqual(new[] { 2, 3 }, found.Numbers);
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_FillsADictionary ()
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            sb.SetBaselinePropertyValue(id, nameof(ThingWithDictionaries.Counts), new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "a", 1 }, { "b", 2 } });
            sb.SetBaselinePropertyValue(id, nameof(ThingWithDictionaries.Names), new Dictionary<int, string> { { 1, "base" } });
            sb.SetOverridePropertyValue(0, id, nameof(ThingWithDictionaries.Names), new Dictionary<int, string> { { 2, "override" } });

            ThingWithDictionaries found = _Fill(sb);
            Assert.AreEqual(1, found.Counts["A"], "The keys are still compared the way the stored dictionary compares them");

            // The object's dictionary is its own: changing it changes nothing in the store
            found.Counts.Add("c", 3);
            Assert.IsTrue(sb.TryGetBaselinePropertyValue(id, nameof(ThingWithDictionaries.Counts), out Dictionary<string, int> stored));
            Assert.AreEqual(2, stored.Count);

            _Fill(Stratabase.DeserializeFromJson(sb.SerializeToJson()));

            ThingWithDictionaries _Fill (Stratabase store)
            {
                var filled = new ThingWithDictionaries();
                store.SetObjectWithProperties(id, ref filled);
                CollectionAssert.AreEquivalent(new Dictionary<string, int> { { "a", 1 }, { "b", 2 } }, filled.Counts);
                Assert.AreEqual(1, filled.Names?.Count);
                Assert.AreEqual("override", filled.Names[2]);
                return filled;
            }
        }

        [TestMethod]
        public void Stratabase_ToFromJson_AnArrayList_ComesBack ()
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            sb.SetBaselinePropertyValue(id, "Items", new ArrayList { "a", true, null, 1.5 });
            string saved = sb.SerializeToJson().ToString();

            Json json = JsonHelper.ParseText(saved);
            Stratabase loaded = Stratabase.DeserializeFromJson(json);

            Assert.IsTrue(loaded.TryGetBaselinePropertyValue(id, "Items", out ArrayList items));
            Assert.IsNotNull(items, json.GetErrorReport());
            CollectionAssert.AreEqual(new object[] { "a", true, null, 1.5 }, items);
            Assert.AreEqual(saved, loaded.SerializeToJson().ToString(), "Saving it again writes what was read");
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_FillsAClassInsideAStruct ()
        {
            var data = new ThingWithAStructHoldingAClass { Holder = new StructHoldingALeaf { Number = 3, Leaf = new NestedLeaf { Value = 5 } } };
            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data);

            var found = new ThingWithAStructHoldingAClass { Id = data.Id };
            sb.SetObjectWithProperties(ref found);

            Assert.AreEqual(3, found.Holder.Number);
            Assert.AreEqual(5, found.Holder.Leaf?.Value);
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_FillsAnIndexedListOfTypedObjects ()
        {
            var data = new ThingWithMoreIndexedLists
            {
                Typed = new List<TestBaseClassData>
                {
                    new TestDerivedClassDataA(Guid.NewGuid()) { Foo = 1, A = "a", Item = new DerivedTypedItem { Bar = "bar", Bat = 3 } },
                    new TestDerivedClassDataB(Guid.NewGuid()) { Foo = 2, B = true },
                },
            };
            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data);
            sb.SetOverridePropertyValue(0, data.Typed[1].Id, "Typed[1].Foo", 20);

            var found = new ThingWithMoreIndexedLists { Id = data.Id };
            sb.SetObjectWithProperties(ref found);

            Assert.AreEqual(2, found.Typed?.Count);
            var first = found.Typed[0] as TestDerivedClassDataA;
            Assert.AreEqual(data.Typed[0].Id, first?.Id);
            Assert.AreEqual(1, first.Foo);
            Assert.AreEqual("a", first.A);
            Assert.AreEqual(3, (first.Item as DerivedTypedItem)?.Bat);
            var second = found.Typed[1] as TestDerivedClassDataB;
            Assert.AreEqual(true, second?.B);
            Assert.AreEqual(20, second.Foo, "An override of one element's value");
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_AnIndexedListOfElementsWithNoIds_IsLeftAlone ()
        {
            // An element with no id of its own is stored under the empty id, along with every other object's, so there is no
            //  telling whose it is
            var data = new ThingWithMoreIndexedLists { Ids = new List<Guid> { Guid.NewGuid() }, Leaves = new List<NestedLeaf> { new NestedLeaf { Value = 5 } }, Last = "last" };
            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data);

            var found = new ThingWithMoreIndexedLists { Id = data.Id };
            sb.SetObjectWithProperties(ref found);

            Assert.IsNull(found.Ids);
            Assert.IsNull(found.Leaves);
            Assert.AreEqual("last", found.Last);
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_AnIndexedElementCleared_IsNotInTheList ()
        {
            var data = new ThingWithIndexedLists { Numbers = new List<int> { 1, 2, 3 } };
            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data);
            Assert.IsTrue(sb.ClearPropertyBaseline(data.Id, "Numbers[1]"));

            var found = new ThingWithIndexedLists { Id = data.Id };
            sb.SetObjectWithProperties(ref found);

            CollectionAssert.AreEqual(new[] { 1, 3 }, found.Numbers);
        }

        [TestMethod]
        public void Stratabase_SetBaselineFromPropertiesOf_AShorterIndexedList_RemovesNothingFromTheStore ()
        {
            var data = new ThingWithIndexedLists { Numbers = new List<int> { 1, 2, 3 } };
            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data);
            int removed = 0;
            sb.BaselineDataChanged += _CountRemovals;

            // An object that was only partly filled in says its list is empty too, and the store may hold the only copy
            sb.SetBaselineFromPropertiesOf(new ThingWithIndexedLists { Id = data.Id, Numbers = new List<int>(), Last = "last" });

            Assert.AreEqual(0, removed);
            Assert.IsTrue(sb.TryGetBaselinePropertyValue(data.Id, "Numbers[2]", out int third));
            Assert.AreEqual(3, third);
            Assert.IsNull(_Fill().Numbers, "The list last stored was empty");

            // Setting an element past the end makes the list that long again
            sb.SetBaselinePropertyValue(data.Id, "Numbers[0]", 7);
            CollectionAssert.AreEqual(new[] { 7 }, _Fill().Numbers);

            ThingWithIndexedLists _Fill ()
            {
                var found = new ThingWithIndexedLists { Id = data.Id };
                sb.SetObjectWithProperties(ref found);
                return found;
            }

            void _CountRemovals (object sender, BaselineStratumModificationEventArgs e)
            {
                removed += e.WasPropertyRemoved ? 1 : 0;
            }
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_AnIndexedListOrDictionaryHoldingAnything_IsKept ()
        {
            // The object may be the only place these are, so what the store holds never replaces them
            Stratabase sb = new Stratabase(1);
            var lists = new ThingWithIndexedLists { Numbers = new List<int> { 1, 2, 3, 4 } };
            sb.SetOverridePropertyValue(0, lists.Id, "Numbers[2]", 9);
            sb.SetBaselinePropertyValue(lists.Id, nameof(ThingWithIndexedLists.Last), "last");
            sb.SetObjectWithProperties(ref lists);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, lists.Numbers);
            Assert.AreEqual("last", lists.Last);

            Guid id = Guid.NewGuid();
            sb.SetBaselinePropertyValue(id, nameof(ThingWithDictionaries.Counts), new Dictionary<string, int> { { "stored", 1 } });
            sb.SetBaselinePropertyValue(id, nameof(ThingWithDictionaries.Names), new Dictionary<int, string> { { 1, "stored" } });
            var dictionaries = new ThingWithDictionaries { Counts = new Dictionary<string, int> { { "not stored", 2 } }, Names = new Dictionary<int, string>() };
            sb.SetObjectWithProperties(id, ref dictionaries);
            CollectionAssert.AreEquivalent(new[] { "not stored" }, dictionaries.Counts.Keys);
            Assert.AreEqual("stored", dictionaries.Names[1], "An empty one has nothing to keep");
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_AWholeListOverIndexedElements_IsTheListUsed ()
        {
            var data = new ThingWithIndexedLists { Numbers = new List<int> { 1, 2, 3 } };
            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data);
            sb.SetOverridePropertyValue(0, data.Id, nameof(ThingWithIndexedLists.Numbers), new List<int> { 7 });

            var found = new ThingWithIndexedLists { Id = data.Id };
            sb.SetObjectWithProperties(ref found);

            CollectionAssert.AreEqual(new[] { 7 }, found.Numbers);
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_AnIndexedElementWhoseValuesAreElsewhere_LeavesTheListAlone ()
        {
            // Each element's values are stored under its place in the list, so an id moved to another place has none there
            var data = new ThingWithIndexedLists { Children = new List<TestData> { new TestData { Name = "first" }, new TestData { Name = "second" } } };
            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data);
            sb.SetOverridePropertyValue(0, data.Id, "Children[0]", data.Children[1].Id);

            var found = new ThingWithIndexedLists { Id = data.Id };
            sb.SetObjectWithProperties(ref found);

            Assert.IsNull(found.Children, "An element was made with none of its values");
        }

        [TestMethod]
        public void Stratabase_ToFromJson_AnArrayListsNumberThatDoesNotFitADouble_IsReported ()
        {
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            sb.SetBaselinePropertyValue(id, "Items", new ArrayList { 0.1234567890123456789012345m, ulong.MaxValue, 1.50m, 0.1f, 1E+300, -3 });

            Json json = JsonHelper.ParseText(sb.SerializeToJson().ToString());
            Stratabase loaded = Stratabase.DeserializeFromJson(json);

            // Saving again would write the rounded numbers over what was saved, so whoever loads this has to be told
            Assert.AreEqual(2, json.Errors.Count, json.GetErrorReport());
            Assert.IsTrue(loaded.TryGetBaselinePropertyValue(id, "Items", out ArrayList items));
            CollectionAssert.AreEqual(new object[] { 1.5, 0.1, 1E+300, -3L }, items.Cast<object>().Skip(2).ToArray());
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_AnIndexedListImportedBack_HasEveryElementAgain ()
        {
            var data = new ThingWithIndexedLists { Numbers = new List<int> { 1, 2, 3 } };
            Stratabase sb = new Stratabase(1);
            sb.SetBaselineFromPropertiesOf(data);
            StratumEntry[] before = sb.ExportBaseline();
            data.Numbers.RemoveRange(1, 2);
            sb.SetBaselineFromPropertiesOf(data);

            sb.ImportIntoBaseline(before);

            var found = new ThingWithIndexedLists { Id = data.Id };
            sb.SetObjectWithProperties(ref found);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, found.Numbers);
        }

        [TestMethod]
        public void Stratabase_SetObjectWithProperties_AListPropertyThatThrowsWhenRead_DoesNotStopTheFill ()
        {
            Stratabase sb = new Stratabase(1);
            var found = new ThingWithAListThatThrowsUntilSet();
            sb.SetBaselinePropertyValue(found.Id, "Numbers[0]", 1);
            sb.SetBaselinePropertyValue(found.Id, "More[0]", 2);

            sb.SetObjectWithProperties(ref found);

            CollectionAssert.AreEqual(new[] { 2 }, found.More);
        }

        [TestMethod]
        public void Stratabase_SetBaselineFromPropertiesOf_AReferenceWithNoIdYet_WithAnEmptyListOfTheSameName_IsStored ()
        {
            var data = new ThingWithAReferenceToIndexedLists { Numbers = new List<int>(), Other = new ThingWithIndexedLists { Id = Guid.Empty, Numbers = new List<int>() }, Name = "name" };
            Stratabase sb = new Stratabase(1);

            Assert.IsTrue(sb.SetBaselineFromPropertiesOf(data));

            Assert.IsTrue(sb.TryGetBaselinePropertyValue(data.Id, nameof(ThingWithAReferenceToIndexedLists.Name), out string name));
            Assert.AreEqual("name", name);
        }

        [TestMethod]
        public void Stratabase_ToFromJson_AnArrayListsObject_IsReported ()
        {
            // An item is saved with nothing to say what type it was, so an object can't be made again
            Stratabase sb = new Stratabase(1);
            Guid id = Guid.NewGuid();
            sb.SetBaselinePropertyValue(id, "Items", new ArrayList { "a", new NestedLeaf { Value = 5 }, "b" });

            Json json = JsonHelper.ParseText(sb.SerializeToJson().ToString());
            Stratabase loaded = Stratabase.DeserializeFromJson(json);

            Assert.AreEqual(1, json.Errors.Count, json.GetErrorReport());
            Assert.IsTrue(loaded.TryGetBaselinePropertyValue(id, "Items", out ArrayList items));
            CollectionAssert.AreEqual(new object[] { "a", null, "b" }, items);
        }

        /// <summary>
        /// A whole store saved to json by the published AJut.Core 2.4.0, kept as it was written so a save already on disk is
        /// known to load: a string, two arrays and a list in the baseline, and an array in the override layer
        /// </summary>
        private const string kSaveHoldingArraysFrom2_4_0 = """
            {
                "__ajson" : 2,
                "BaselineData" : [
                    {
                        "__value-type" : "System.Collections.Generic.Dictionary`2[[System.String, System.Private.CoreLib, Version=10.0.0.0, Culture=neutral, PublicKeyToken=7cec85d7bea7798e],[System.Object, System.Private.CoreLib, Version=10.0.0.0, Culture=neutral, PublicKeyToken=7cec85d7bea7798e]], System.Private.CoreLib, Version=10.0.0.0, Culture=neutral, PublicKeyToken=7cec85d7bea7798e",
                        "Key" : "7c1f0f1e-52c4-4f0b-9a55-0d6a0c1b2e3f",
                        "Value" : [
                            {
                                "__value-type" : "System.String, System.Private.CoreLib, Version=10.0.0.0, Culture=neutral, PublicKeyToken=7cec85d7bea7798e",
                                "Key" : "Name",
                                "Value" : "n"
                            },
                            {
                                "__value-type" : "System.String[], System.Private.CoreLib, Version=10.0.0.0, Culture=neutral, PublicKeyToken=7cec85d7bea7798e",
                                "Key" : "Tags",
                                "Value" : [
                                    "a",
                                    "b"
                                ]
                            },
                            {
                                "__value-type" : "System.Int32[], System.Private.CoreLib, Version=10.0.0.0, Culture=neutral, PublicKeyToken=7cec85d7bea7798e",
                                "Key" : "Counts",
                                "Value" : [
                                    3,
                                    1,
                                    2
                                ]
                            },
                            {
                                "__value-type" : "System.Collections.Generic.List`1[[System.String, System.Private.CoreLib, Version=10.0.0.0, Culture=neutral, PublicKeyToken=7cec85d7bea7798e]], System.Private.CoreLib, Version=10.0.0.0, Culture=neutral, PublicKeyToken=7cec85d7bea7798e",
                                "Key" : "Items",
                                "Value" : [
                                    "x",
                                    "y"
                                ]
                            }
                        ]
                    }
                ],
                "OverrideLayers" : [
                    [
                        {
                            "__value-type" : "System.Collections.Generic.Dictionary`2[[System.String, System.Private.CoreLib, Version=10.0.0.0, Culture=neutral, PublicKeyToken=7cec85d7bea7798e],[System.Object, System.Private.CoreLib, Version=10.0.0.0, Culture=neutral, PublicKeyToken=7cec85d7bea7798e]], System.Private.CoreLib, Version=10.0.0.0, Culture=neutral, PublicKeyToken=7cec85d7bea7798e",
                            "Key" : "7c1f0f1e-52c4-4f0b-9a55-0d6a0c1b2e3f",
                            "Value" : [
                                {
                                    "__value-type" : "System.String[], System.Private.CoreLib, Version=10.0.0.0, Culture=neutral, PublicKeyToken=7cec85d7bea7798e",
                                    "Key" : "Tags",
                                    "Value" : [
                                        "c"
                                    ]
                                }
                            ]
                        }
                    ]
                ]
            }
            """;

        /// <summary>
        /// How many access managers the store holds, read from its private map so the count needs nothing added to the store itself
        /// </summary>
        private static int CountAccessManagers (Stratabase sb)
        {
            FieldInfo objectAccess = typeof(Stratabase).GetField("m_objectAccess", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(objectAccess, "Stratabase.m_objectAccess was renamed; update this test");
            return ((IDictionary)objectAccess.GetValue(sb)).Count;
        }

        public class ThingWithIndexedLists
        {
            [StratabaseId]
            public Guid Id { get; set; } = Guid.NewGuid();

            [StrataListConfig(eStrataListConfig.GenerateIndexedSubProperties)]
            public List<int> Numbers { get; set; }

            [StrataListConfig(eStrataListConfig.GenerateIndexedSubProperties)]
            public string[] Names { get; set; }

            [StrataListConfig(eStrataListConfig.GenerateIndexedSubProperties)]
            public List<TestData> Children { get; set; }

            [StrataListConfig(eStrataListConfig.GenerateIndexedSubProperties, buildReferenceList: true)]
            public List<TestData> References { get; set; }

            public string Last { get; set; }
        }

        public class ThingWithMoreIndexedLists
        {
            [StratabaseId]
            public Guid Id { get; set; } = Guid.NewGuid();

            [StrataListConfig(eStrataListConfig.GenerateIndexedSubProperties)]
            public List<TestBaseClassData> Typed { get; set; }

            [StrataListConfig(eStrataListConfig.GenerateIndexedSubProperties)]
            public List<Guid> Ids { get; set; }

            [StrataListConfig(eStrataListConfig.GenerateIndexedSubProperties)]
            public List<NestedLeaf> Leaves { get; set; }

            public string Last { get; set; }
        }

        public class ThingWithAReferenceToIndexedLists
        {
            [StratabaseId]
            public Guid Id { get; set; } = Guid.NewGuid();

            [StrataListConfig(eStrataListConfig.GenerateIndexedSubProperties)]
            public List<int> Numbers { get; set; }

            [StratabaseReference]
            public ThingWithIndexedLists Other { get; set; }

            public string Name { get; set; }
        }

        public class ThingWithAListThatThrowsUntilSet
        {
            private List<int> m_numbers;

            [StratabaseId]
            public Guid Id { get; set; } = Guid.NewGuid();

            [StrataListConfig(eStrataListConfig.GenerateIndexedSubProperties)]
            public List<int> Numbers
            {
                get => m_numbers ?? throw new InvalidOperationException("Not set yet");
                set => m_numbers = value;
            }

            [StrataListConfig(eStrataListConfig.GenerateIndexedSubProperties)]
            public List<int> More { get; set; }
        }

        public class ThingWithDictionaries
        {
            public Dictionary<string, int> Counts { get; set; }
            public IDictionary<int, string> Names { get; set; }
        }

        public class ThingWithAStructHoldingAClass
        {
            [StratabaseId]
            public Guid Id { get; set; } = Guid.NewGuid();

            [StrataStoreAsDotElements]
            public StructHoldingALeaf Holder { get; set; }
        }

        public struct StructHoldingALeaf
        {
            public int Number { get; set; }
            public NestedLeaf Leaf { get; set; }
        }

        public class DotClassStore
        {
            [StratabaseId]
            public Guid Id { get; init; } = Guid.NewGuid();

            public DotClass ClassThing { get; set; }
        }
        public class DotClass
        {
            public string A { get; set; }
            public int B { get; set; }
        }

        public class Base
        {
            [StratabaseId]
            public Guid Id { get; set; }
            public int IntValue { get; set; }
        }

        public class Child : Base
        {
            public string StringValue { get; set; }
        }

        public class GrandChild : Child
        {
            public bool BoolValue { get; set; }
        }

        public class ThingWithArr
        {
            [StrataListConfig(eStrataListConfig.StoreListDirectly)]
            public int[] Ints { get; set; }
        }


        public class TestData
        {
            public TestData ()
            {
                this.Id = Guid.NewGuid();
            }

            [StratabaseIdConstructor]
            public TestData (Guid id)
            {
                this.Id = id;
            }

            [StratabaseId]
            public Guid Id { get; init; }
            public string Name { get; set; }
            public int Value { get; set; }
        }

        public class DerivedTestData : TestData
        {
        }

        // Each of these structs is used by one test only, since registering an element type lasts the whole run
        public struct UnregisteredStrataPoint
        {
            public int X { get; set; }
        }

        public struct RegisteredStrataPoint
        {
            public int X { get; set; }
        }

        public struct AccessRegisteredStrataPoint
        {
            public int X { get; set; }
        }

        public class ThingWithUnregisteredStructList
        {
            [StratabaseId]
            public Guid Id { get; set; } = Guid.NewGuid();
            public List<UnregisteredStrataPoint> Points { get; set; } = new List<UnregisteredStrataPoint>();
        }

        public class ThingWithRegisteredStructList
        {
            [StratabaseId]
            public Guid Id { get; set; } = Guid.NewGuid();
            public List<RegisteredStrataPoint> Points { get; set; } = new List<RegisteredStrataPoint>();
        }

        public class TestDataWithArray : TestData
        {
            public TestDataWithArray () : base() { }

            [StratabaseIdConstructor]
            public TestDataWithArray (Guid id) : base(id) { }

            [StrataListConfig(eStrataListConfig.ObservableElementManagement)]
            public int[] Numbers { get; set; }
        }

        public class TestDataWithList : TestData
        {
            public TestDataWithList () : base() { }

            [StratabaseIdConstructor]
            public TestDataWithList (Guid id) : base(id) { }

            [StrataListConfig(eStrataListConfig.ObservableElementManagement)]
            public List<TestData> ChildList { get; set; } = new List<TestData>();
        }

        public class TestDataWithReferenceList : TestData
        {
            public TestDataWithReferenceList () : base() { }

            [StratabaseIdConstructor]
            public TestDataWithReferenceList (Guid id) : base(id) { }

            [StrataListConfig(eStrataListConfig.ObservableElementManagement, buildReferenceList: true)]
            public List<TestData> ChildList { get; set; } = new List<TestData>();
        }

        public class MultiDotThing1
        {
            public string Name { get; set; }
            public MultiDotThing2 Other { get; set; }
        }

        public class MultiDotThing2
        {
            public int Value { get; set; }

            [StrataListConfig(eStrataListConfig.GenerateIndexedSubProperties)]
            public List<int> IndexedItems { get; set; }

            public MultiDotThing3 Foo { get; set; }
        }

        public class MultiDotThing3
        {
            public double Bar { get; set; }

            static MultiDotThing3 ()
            {
                JsonHelper.RegisterTypeId("TEST_MultiDotThing3", typeof(MultiDotThing3));
            }
        }

        public class TreeItem
        {
            [StratabaseId]
            public Guid Id { get; } = Guid.NewGuid();

            public string Name { get; set; }

            [StrataListConfig(eStrataListConfig.ObservableElementManagement, buildReferenceList: true)]
            public List<TreeItem> Children { get; set; } = new List<TreeItem>();
        }

        public class StrataTreeItem : NotifyPropertyChanged
        {
            private readonly Stratabase m_sb;
            private readonly StrataPropertyValueAccess<string> m_name;
            private readonly StrataPropertyListAccess<Guid> m_childrenIds;
            private readonly StrataListPropertyAdapter<Guid, StrataTreeItem> m_children;

            public StrataTreeItem (Stratabase sb, Guid id)
            {
                this.Id = id;
                m_sb = sb;
                m_name = sb.GeneratePropertyAccess<string>(id, nameof(TreeItem.Name));
                m_name.ValueChanged += (o, e) => this.RaisePropertyChanged(nameof(Name));

                m_childrenIds = sb.GenerateListPropertyAccess<Guid>(id, nameof(TreeItem.Children));
                m_children = new StrataListPropertyAdapter<Guid, StrataTreeItem>(m_childrenIds, _GenerateItem);

                StrataTreeItem _GenerateItem (Stratabase _sb, Guid _id)
                {
                    return new StrataTreeItem(_sb, _id);
                }
            }

            public Guid Id { get; }
            public string Name
            {
                get => m_name.GetValue();
                set => m_name.SetBaselineValue(value);
            }

            public ReadOnlyObservableCollection<StrataTreeItem> Children => m_children.Elements;
            public StrataTreeItem InsertItemIntoBaseline (int index, TreeItem item)
            {
                if (!m_sb.Contains(item.Id) && !m_sb.SetBaselineFromPropertiesOf(item))
                {
                    return null;
                }

                m_childrenIds.InsertElementIntoBaseline(index, item.Id);
                return this.Children[index];
            }

            //public bool Remove (StrataTreeItem child)
            //{
            //    return this.RemoveAt(this.Children.IndexOf(child));
            //}

            //public bool RemoveAt (int index)
            //{
            //    if (index < 0 || index >= this.Children.Count)
            //    {
            //        return false;
            //    }

            //    return m_childrenIds.RemoveElementFromBaselineList(index, idnex);
            //}
        }

        public class TestDataContainer
        {
            public TestDataContainer()
            {
            }
            
            [StratabaseIdConstructor]
            public TestDataContainer(Guid id)
            {
                this.Id = id;
            }

            [StratabaseId]
            public Guid Id { get; init; } = Guid.NewGuid();

            public string StrValue { get; set; }

            [StratabaseReference]
            public TestData Foo { get; set; }
        }

        public class StrataTestData
        {
            StrataPropertyValueAccess<string> m_name;
            StrataPropertyValueAccess<int> m_value;

            public StrataTestData (Stratabase sb, Guid id)
            {
                m_name = sb.GeneratePropertyAccess<string>(id, nameof(TestData.Name));
                m_value = sb.GeneratePropertyAccess<int>(id, nameof(TestData.Value));
            }

            public string Name => m_name.GetValue();
            public int Value => m_value.GetValue();
        }

        public class StrataTestTypeFailures
        {
            [StratabaseId]
            public Guid Id { get; } = Guid.NewGuid();
            public DateTime DT { get; } = DateTime.Now;
        }

        public struct FakePointStructyThing
        {
            public double X { get; set; }
            public double Y { get; set; }

            public FakePointStructyThing (double x = 0.0, double y = 0.0)
            {
                this.X = x;
                this.Y = y;
            }
        }

        public class StrataTestDataWithStructies
        {
            [StratabaseId]
            public Guid Id { get;  init; } = Guid.NewGuid();
            public FakePointStructyThing NormalStructPoint { get; set; }
            
            [StrataStoreAsDotElements]
            public FakePointStructyThing DotStorePoint { get; set; }
        }

        public class TestBaseClassData
        {
            public TestBaseClassData (Guid id)
            {
                this.Id = id;
            }

            [StratabaseId]
            public Guid Id { get; set; }
            public int Foo { get; set; }
        }

        [TypeId(kTypeId)]
        public class TestDerivedClassDataA : TestBaseClassData
        {
            public const string kTypeId = "DataA";

            [StratabaseIdConstructor]
            public TestDerivedClassDataA (Guid id) : base (id) { }

            public string A { get; set; }

            [StrataStoreAsDotElements]
            public TypedItemBase Item { get; set; }
        }

        [TypeId(kTypeId)]
        public class TestDerivedClassDataB : TestBaseClassData
        {
            public const string kTypeId = "DataB";

            [StratabaseIdConstructor]
            public TestDerivedClassDataB (Guid id) : base(id) { }

            public bool B { get; set; }
        }

        public abstract class TypedItemBase
        {
            public string Bar { get; set; }
        }

        [TypeId(kTypeId)]
        public class DerivedTypedItem : TypedItemBase
        {
            public const string kTypeId = "DerivedTypedItem";
            public int Bat { get; set; }
        }

        public class NestedTop
        {
            [StratabaseId]
            public Guid Id { get; set; } = Guid.NewGuid();
            public NestedMid Outer { get; set; }
        }

        public class NestedMid
        {
            public NestedLeaf Inner { get; set; }
            public TypedItemBase Typed { get; set; }
        }

        public class NestedLeaf
        {
            public int Value { get; set; }
        }

        public enum eLoadedMode { First, Renamed }

        public class ThingLoadedWithBadValues
        {
            public string Name { get; set; }
            public eLoadedMode Mode { get; set; } = eLoadedMode.Renamed;
            public int Count { get; set; }
            public int[] Counts { get; set; }
            public List<int> Items { get; set; }
        }

        public class ThingWithTwoConfigListsAndAName
        {
            [StratabaseId]
            public Guid Id { get; set; } = Guid.NewGuid();

            [StrataListConfig]
            public List<int> Ints { get; set; } = new List<int>();

            [StrataListConfig]
            public List<string> Strings { get; set; } = new List<string>();

            public string Name { get; set; }
        }

        public class ThingWithTwoLists
        {
            [StratabaseId]
            public Guid Id { get; set; } = Guid.NewGuid();
            public List<int> Ints { get; set; } = new List<int>();
            public List<string> Strings { get; set; } = new List<string>();
        }

    }
}
