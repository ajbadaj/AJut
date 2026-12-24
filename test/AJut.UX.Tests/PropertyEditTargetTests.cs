namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Linq;
    using AJut;
    using AJut.TypeManagement;
    using AJut.UX.PropertyInteraction;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    // ===========[ Test model types ]============================================

    /// <summary>Simple model with basic property types for baseline generation tests.</summary>
    public class BasicModel
    {
        public string Name { get; set; } = "Default";
        public int Count { get; set; } = 5;
        public double Value { get; set; } = 1.0;
        public bool IsEnabled { get; set; } = true;
    }

    /// <summary>Model that exercises [PGHidden] and [PGShowReadonly].</summary>
    public class VisibilityModel
    {
        public string Shown { get; set; } = "visible";

        [PGHidden]
        public string Hidden { get; set; } = "hidden";

        public string ReadOnlyNotShown { get; }

        [PGShowReadonly]
        public string ReadOnlyShown { get; } = "readonly";
    }

    /// <summary>Model that exercises [PGEditor].</summary>
    public class EditorModel
    {
        [PGEditor("Slider")]
        public double Volume { get; set; }

        public string PlainText { get; set; }
    }

    /// <summary>Model that exercises [DisplayName].</summary>
    public class DisplayNameModel
    {
        [DisplayName("Full Name")]
        public string UserName { get; set; }
    }

    /// <summary>Model that exercises [PGLabel].</summary>
    public class LabelModel
    {
        [PGLabel("Angle")]
        public double Rotation { get; set; }

        [PGLabel("Speed", "Measured in m/s")]
        public double Velocity { get; set; }

        public int PlainProperty { get; set; }
    }

    /// <summary>Model where [PGLabel] overrides [DisplayName].</summary>
    public class LabelOverridesDisplayNameModel
    {
        [DisplayName("Old Name")]
        [PGLabel("New Name", "Takes priority")]
        public string Foo { get; set; }
    }

    /// <summary>Model that exercises [PGToolTip].</summary>
    public class ToolTipModel
    {
        [PGToolTip("Sets the master volume")]
        public double Volume { get; set; }

        [PGToolTip("Raw decibel value", ShowName = false)]
        public double Decibels { get; set; }

        [PGLabel("Display Brightness")]
        [PGToolTip("0 to 100")]
        public int Brightness { get; set; }

        public string PlainProperty { get; set; }
    }

    /// <summary>Model whose lengths of time are edited as text, in seconds, through [PGTypeAlias].</summary>
    public class AliasedModel
    {
        [PGTypeAlias(typeof(SecondsAsText))]
        public TimeSpan Length { get; set; }

        [PGTypeAlias(typeof(SecondsAsText))]
        [PGOverrideDefault(nameof(GetDefaultTimeout))]
        public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

        private static TimeSpan GetDefaultTimeout () => TimeSpan.FromSeconds(30);

        public class SecondsAsText : PropertyGridTypeAliasing<TimeSpan, string>
        {
            public override string ConvertToAlias (TimeSpan sourceValue) => ((int)sourceValue.TotalSeconds).ToString();
            public override TimeSpan ConvertFromAlias (string aliasValue) => TimeSpan.FromSeconds(Int32.Parse(aliasValue));
        }
    }

    /// <summary>Model whose setters keep something other than what they are given, and raise nothing about it.</summary>
    public class ClampingModel
    {
        public const int kLoudest = 100;
        private int m_volume;
        private string m_title;

        public int Volume
        {
            get => m_volume;
            set => m_volume = Math.Min(value, kLoudest);
        }

        public string Title
        {
            get => m_title;
            set => m_title = value?.Trim();
        }
    }

    /// <summary>Model with a nullable property.</summary>
    public class NullableModel
    {
        public int? MaybeCount { get; set; }
        public float? MaybeValue { get; set; } = 3.14f;
    }

    /// <summary>Model with [PGOverrideDefault].</summary>
    public class DefaultOverrideModel
    {
        [PGOverrideDefault(42)]
        public int Score { get; set; } = 42;

        [PGOverrideDefault(10)]
        public int Modified { get; set; } = 99;
    }

    /// <summary>
    /// Rows with no default of their own (list elements, a button, a default method that is not found) beside rows
    /// that have one, for the rule that only a row away from a known default draws bold.
    /// </summary>
    public class NoDefaultRowsModel
    {
        [PGList]
        public List<int> Numbers { get; set; } = new List<int> { 5, 7 };

        [PGOverrideDefault("NotARealMethod")]
        public int Unresolved { get; set; } = 3;

        [PGOverrideDefault(10)]
        public int Modified { get; set; } = 99;

        public string Name { get; set; } = "set";

        [PGButton("Run")]
        public void Run () { }
    }

    /// <summary>Sub-object for expansion tests.</summary>
    public class InnerObject
    {
        public string Detail { get; set; } = "inner";
    }

    /// <summary>Model with a complex sub-object property.</summary>
    public class ExpandableModel
    {
        public string TopLevel { get; set; } = "top";
        public InnerObject Sub { get; set; } = new InnerObject();
    }

    /// <summary>Sub-object with an elevated property.</summary>
    public class ElevatedInnerObject
    {
        [PGElevateAsParent]
        public string MainValue { get; set; } = "elevated";

        public string OtherValue { get; set; } = "other";
    }

    /// <summary>Model with child property elevation via [PGElevateAsParent].</summary>
    public class ElevateAsParentModel
    {
        public ElevatedInnerObject Settings { get; set; } = new ElevatedInnerObject();
    }

    /// <summary>Typed wrapper used to test elevation default delegation with DeferPGAttributesToParent.</summary>
    public class TypedWrapper<T>
    {
        [PGElevateAsParent(deferPGAttributesToParent: true)]
        public T Value { get; set; }
    }

    /// <summary>Model with a typed-wrapper property to test that ResetToDefault delegates to the inner value.</summary>
    public class WrapperElevationModel
    {
        [PGEditor("Int32")]
        public TypedWrapper<int> Number { get; set; } = new TypedWrapper<int>();
    }

    /// <summary>Sub-object for [PGElevateChildProperty].</summary>
    public class ChildElevationTarget
    {
        public int X { get; set; } = 10;
        public int Y { get; set; } = 20;
    }

    /// <summary>Model with [PGElevateChildProperty].</summary>
    public class ElevateChildModel
    {
        [PGElevateChildProperty("X")]
        public ChildElevationTarget Position { get; set; } = new ChildElevationTarget();
    }

    /// <summary>INPC sub-object for testing automatic recache when the sub-object fires PropertyChanged.</summary>
    public class INPCChildElevationTarget : NotifyPropertyChanged
    {
        private int m_x = 10;
        public int X
        {
            get => m_x;
            set => this.SetAndRaiseIfChanged(ref m_x, value);
        }

        public int Y { get; set; } = 20;
    }

    /// <summary>Model with an INPC sub-object elevated via [PGElevateChildProperty].</summary>
    public class ElevateChildINPCModel
    {
        [PGElevateChildProperty("X")]
        public INPCChildElevationTarget Position { get; set; } = new INPCChildElevationTarget();
    }

    /// <summary>Model with [PGAltPropertyAlias].</summary>
    public class AltAliasModel
    {
        public string FirstName { get; set; } = "John";

        [PGAltPropertyAlias("FirstName")]
        public string FullDisplay { get; set; } = "John Doe";
    }

    /// <summary>EditContext type for PGEditContextBuilder tests.</summary>
    [TypeId("PG::TestEditCtx")]
    public class TestEditContext
    {
        public double Min { get; set; }
        public double Max { get; set; }
        public double Step { get; set; }
    }

    /// <summary>Model with [PGEditContextBuilder].</summary>
    public class EditContextBuilderModel
    {
        [PGEditor("Numeric")]
        [PGEditContextBuilder("PG::TestEditCtx", "{ \"Min\": 0.5, \"Max\": 10, \"Step\": 2 }")]
        public double Amount { get; set; } = 5.0;

        public string NoContext { get; set; } = "plain";
    }

    /// <summary>Model that combines PGLabel + PGEditContextBuilder + PGEditor.</summary>
    public class CombinedModel
    {
        [PGEditor("Numeric")]
        [PGLabel("Rotation", "Specified 0-180")]
        [PGEditContextBuilder("PG::TestEditCtx", "{ \"Min\": 0, \"Max\": 180, \"Step\": 1 }")]
        public double Rotation { get; set; } = 90.0;
    }

    /// <summary>Model whose [PGEditContextBuilder] json has one value that cannot be read.</summary>
    public class PartlyUnreadableContextModel
    {
        [PGEditContextBuilder("PG::TestEditCtx", "{ \"Min\": \"low\", \"Max\": 10, \"Step\": 2 }")]
        public double Amount { get; set; } = 5.0;
    }

    /// <summary>Model to test PGEditContextBuilder with unregistered TypeId.</summary>
    public class UnregisteredContextModel
    {
        [PGEditContextBuilder("PG::DoesNotExist", "{ \"Foo\": 1 }")]
        public int BadProp { get; set; }
    }

    /// <summary>Model to test Nullable + PGEditContextBuilder - Nullable wins for editContext.</summary>
    public class NullableWithContextModel
    {
        [PGEditContextBuilder("PG::TestEditCtx", "{ \"Min\": 0, \"Max\": 100, \"Step\": 1 }")]
        public int? NullableCount { get; set; }
    }

    /// <summary>Model where all read-only properties are shown via class-level attribute.</summary>
    [PGShowReadonly]
    public class ShowAllReadonlyModel
    {
        public string Editable { get; set; } = "edit";
        public string ReadOnly1 { get; } = "ro1";
        public string ReadOnly2 { get; } = "ro2";
    }

    // ===========[ Complex object with PGEditor (no recursion) ]===============

    /// <summary>Complex inner object used to verify PGEditor prevents recursion.</summary>
    public class WidgetConfig
    {
        public string Mode { get; set; } = "default";
        public int Priority { get; set; } = 5;
    }

    /// <summary>Model where a complex property has [PGEditor] - should NOT recurse.</summary>
    public class ComplexEditorModel
    {
        [PGEditor("WidgetEditor")]
        public WidgetConfig Config { get; set; } = new WidgetConfig();

        public WidgetConfig NormalConfig { get; set; } = new WidgetConfig();
    }

    // ===========[ List with PGEditor cascade ]================================

    /// <summary>Model with [PGList] + [PGEditor] - each element uses the custom editor.</summary>
    public class ListWithEditorModel
    {
        [PGList]
        [PGEditor("WidgetEditor")]
        public List<WidgetConfig> Widgets { get; set; } = new List<WidgetConfig>
        {
            new WidgetConfig { Mode = "fast", Priority = 1 },
            new WidgetConfig { Mode = "slow", Priority = 10 },
        };
    }

    // ===========[ List with PGElevateChildProperty cascade ]==================

    /// <summary>Model with [PGList] + [PGElevateChildProperty] - each element elevates "Mode" inline.</summary>
    public class ListWithElevateChildModel
    {
        [PGList]
        [PGElevateChildProperty(nameof(WidgetConfig.Mode))]
        public List<WidgetConfig> Widgets { get; set; } = new List<WidgetConfig>
        {
            new WidgetConfig { Mode = "alpha", Priority = 1 },
            new WidgetConfig { Mode = "beta", Priority = 2 },
        };
    }

    // ===========[ List with PGElevateAsParent on element type ]================

    /// <summary>Inner object where MainValue elevates as parent.</summary>
    public class ElevatedListElement
    {
        [PGElevateAsParent]
        public string MainValue { get; set; } = "default";

        public int Extra { get; set; } = 42;
    }

    /// <summary>Model with [PGList] on a type whose properties include [PGElevateAsParent].</summary>
    public class ListWithElevateAsParentModel
    {
        [PGList]
        public List<ElevatedListElement> Items { get; set; } = new List<ElevatedListElement>
        {
            new ElevatedListElement { MainValue = "first" },
            new ElevatedListElement { MainValue = "second" },
        };
    }

    // ===========[ List with struct elements + PGElevateChildProperty ]=========

    /// <summary>A simple struct to test elevation with value types in lists.</summary>
    public struct PointStruct
    {
        public float X { get; set; }
        public float Y { get; set; }
    }

    /// <summary>Model with [PGList] + [PGElevateChildProperty] on struct elements.</summary>
    public class ListWithStructElevationModel
    {
        [PGList]
        [PGElevateChildProperty(nameof(PointStruct.X))]
        public List<PointStruct> Points { get; set; } = new List<PointStruct>
        {
            new PointStruct { X = 1.0f, Y = 2.0f },
            new PointStruct { X = 3.0f, Y = 4.0f },
        };
    }

    // ===========[ List element header models ]================================

    /// <summary>Element type exercising every member kind ResolveDisplayMember supports.</summary>
    public class HeaderElement
    {
        public static string StaticLabel => "static-label";
        public static string StaticField = "static-field";

        public string Name { get; set; } = "unnamed";
        public int Age { get; set; }
        public string PublicField = "field-value";

        public string DescribeMethod () => $"{this.Name} ({this.Age})";
    }

    /// <summary>Plain complex-element list whose element rows show the Name header in every state.</summary>
    public class ListWithHeaderAlwaysModel
    {
        [PGList(ElementDisplayMemberName = nameof(HeaderElement.Name))]
        public List<HeaderElement> Entries { get; set; } = new List<HeaderElement>
        {
            new HeaderElement { Name = "Tony", Age = 16 },
            new HeaderElement { Name = "Jill", Age = 24 },
        };
    }

    /// <summary>Plain complex-element list whose element rows show the Name header only while collapsed.</summary>
    public class ListWithHeaderWhenCollapsedModel
    {
        [PGList(ElementDisplayMemberName = nameof(HeaderElement.Name), ElementDisplayMemberVisibility = eElementHeaderDisplay.WhenCollapsed)]
        public List<HeaderElement> Entries { get; set; } = new List<HeaderElement>
        {
            new HeaderElement { Name = "Tony", Age = 16 },
            new HeaderElement { Name = "Jill", Age = 24 },
        };
    }

    /// <summary>One header list per member kind, to exercise property/field/method/static/missing resolution.</summary>
    public class ListHeaderMemberKindsModel
    {
        [PGList(ElementDisplayMemberName = nameof(HeaderElement.Name))]
        public List<HeaderElement> ByProperty { get; set; } = NewEntries();

        [PGList(ElementDisplayMemberName = nameof(HeaderElement.PublicField))]
        public List<HeaderElement> ByField { get; set; } = NewEntries();

        [PGList(ElementDisplayMemberName = nameof(HeaderElement.DescribeMethod))]
        public List<HeaderElement> ByMethod { get; set; } = NewEntries();

        [PGList(ElementDisplayMemberName = nameof(HeaderElement.StaticLabel))]
        public List<HeaderElement> ByStatic { get; set; } = NewEntries();

        [PGList(ElementDisplayMemberName = nameof(HeaderElement.StaticField))]
        public List<HeaderElement> ByStaticField { get; set; } = NewEntries();

        [PGList(ElementDisplayMemberName = "NotARealMember")]
        public List<HeaderElement> ByMissing { get; set; } = NewEntries();

        private static List<HeaderElement> NewEntries () => new List<HeaderElement>
        {
            new HeaderElement { Name = "Tony", Age = 16 },
        };
    }

    /// <summary>INPC element so the live header refresh (element property change -> refetch) can be exercised.</summary>
    public class LiveHeaderElement : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        private string m_name;
        public string Name
        {
            get => m_name;
            set
            {
                if (m_name != value)
                {
                    m_name = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
                }
            }
        }
    }

    /// <summary>Plain complex-element list over INPC elements, so header refresh is driven live.</summary>
    public class ListWithLiveHeaderModel
    {
        [PGList(ElementDisplayMemberName = nameof(LiveHeaderElement.Name))]
        public List<LiveHeaderElement> Entries { get; set; } = new List<LiveHeaderElement>
        {
            new LiveHeaderElement { Name = "Tony" },
            new LiveHeaderElement { Name = "Jill" },
        };
    }

    // ===========[ Property filter models ]====================================

    /// <summary>Model with several properties to exercise limitToTheseProperties filtering.</summary>
    public class FilterModel
    {
        public string Alpha { get; set; } = "a";
        public string Bravo { get; set; } = "b";
        public string Charlie { get; set; } = "c";
        public int DeltaOne { get; set; } = 1;
        public int DeltaTwo { get; set; } = 2;
        public double Echo { get; set; } = 3.0;
    }

    /// <summary>Model with a sub-object for testing that filters propagate into recursive expansion.</summary>
    public class FilterParentModel
    {
        public string TopName { get; set; } = "top";
        public FilterModel Child { get; set; } = new FilterModel();
    }

    // ===========[ Max recursion depth models ]================================

    /// <summary>Deeply nested object chain for testing max recursion depth.</summary>
    public class DeepA { public DeepB Inner { get; set; } = new DeepB(); }
    public class DeepB { public DeepC Inner { get; set; } = new DeepC(); }
    public class DeepC { public string Leaf { get; set; } = "deep"; }

    public class DeepModel
    {
        public DeepA Root { get; set; } = new DeepA();
    }

    // ===========[ Tests ]=====================================================

    [TestClass]
    public class PropertyEditTargetTests
    {
        [ClassInitialize]
        public static void ClassSetup (TestContext context)
        {
            // Register TypeIds from this assembly so PGEditContextBuilder can resolve them
            TypeIdRegistrar.RegisterAllTypeIds(typeof(PropertyEditTargetTests).Assembly);
        }

        // ===[ Baseline generation tests ]===

        [TestMethod]
        public void PET_GenerateBasic_ProducesCorrectTargets ()
        {
            var model = new BasicModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            Assert.AreEqual(4, targets.Count, "BasicModel has 4 public settable properties");

            var name = Find(targets, "Name");
            Assert.AreEqual("Name", name.DisplayName);
            Assert.AreEqual("String", name.Editor);
            Assert.AreEqual("Default", name.EditValue);

            var count = Find(targets, "Count");
            Assert.AreEqual("Count", count.DisplayName);
            Assert.AreEqual("Int32", count.Editor);
            Assert.AreEqual(5, count.EditValue);

            var value = Find(targets, "Value");
            Assert.AreEqual("Double", value.Editor);

            var enabled = Find(targets, "IsEnabled");
            Assert.AreEqual("Boolean", enabled.Editor);
        }

        [TestMethod]
        public void PET_GenerateBasic_FriendlyDisplayName ()
        {
            var model = new BasicModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            // "IsEnabled" -> "Is Enabled" via ConvertToFriendlyEn
            var enabled = Find(targets, "IsEnabled");
            Assert.AreEqual("Is Enabled", enabled.DisplayName);
        }

        // ===[ Visibility tests ]===

        [TestMethod]
        public void PET_PGHidden_PropertyIsExcluded ()
        {
            var model = new VisibilityModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            Assert.IsNull(targets.FirstOrDefault(t => t.PropertyPathTarget == "Hidden"),
                "[PGHidden] property should not appear");
            Assert.IsNotNull(Find(targets, "Shown"),
                "Non-hidden settable property should appear");
        }

        [TestMethod]
        public void PET_PGShowReadonly_PropertyLevel ()
        {
            var model = new VisibilityModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            // ReadOnlyShown has [PGShowReadonly] -> included
            Assert.IsNotNull(Find(targets, "ReadOnlyShown"),
                "[PGShowReadonly] property should be included");

            // ReadOnlyNotShown has no attribute and no setter -> excluded
            Assert.IsNull(targets.FirstOrDefault(t => t.PropertyPathTarget == "ReadOnlyNotShown"),
                "Readonly without [PGShowReadonly] should be excluded");
        }

        [TestMethod]
        public void PET_PGShowReadonly_ClassLevel ()
        {
            var model = new ShowAllReadonlyModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            Assert.AreEqual(3, targets.Count, "Class-level [PGShowReadonly] should expose all 3 properties");
            Assert.IsNotNull(Find(targets, "ReadOnly1"));
            Assert.IsNotNull(Find(targets, "ReadOnly2"));
            Assert.IsNotNull(Find(targets, "Editable"));
        }

        [TestMethod]
        public void PET_PGShowReadonly_ShownPropertyWithNoSetterIsReadOnly ()
        {
            // Shown, but with no setter there is nowhere for an edit to go: the target used to get a setter that
            //  threw "Property set method not found", and its editor took edits it could not keep
            List<PropertyEditTarget> targets = PropertyEditTarget.GenerateForPropertiesOf(new VisibilityModel()).ToList();
            Assert.IsTrue(Find(targets, "ReadOnlyShown").IsReadOnly, "A [PGShowReadonly] property with no setter is read only");
            Assert.IsFalse(Find(targets, "Shown").IsReadOnly, "A property with a setter is editable");

            List<PropertyEditTarget> classLevel = PropertyEditTarget.GenerateForPropertiesOf(new ShowAllReadonlyModel()).ToList();
            Assert.IsTrue(Find(classLevel, "ReadOnly1").IsReadOnly, "Class-level [PGShowReadonly]: ReadOnly1 has no setter");
            Assert.IsTrue(Find(classLevel, "ReadOnly2").IsReadOnly, "Class-level [PGShowReadonly]: ReadOnly2 has no setter");
            Assert.IsFalse(Find(classLevel, "Editable").IsReadOnly, "Class-level [PGShowReadonly]: Editable has a setter");
        }

        // ===[ PGEditor tests ]===

        [TestMethod]
        public void PET_PGEditor_OverridesEditorKey ()
        {
            var model = new EditorModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            Assert.AreEqual("Slider", Find(targets, "Volume").Editor);
            Assert.AreEqual("String", Find(targets, "PlainText").Editor);
        }

        // ===[ DisplayName tests ]===

        [TestMethod]
        public void PET_DisplayNameAttribute_OverridesDefault ()
        {
            var model = new DisplayNameModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            Assert.AreEqual("Full Name", Find(targets, "UserName").DisplayName);
        }

        // ===[ PGLabel tests ]===

        [TestMethod]
        public void PET_PGLabel_OverridesDisplayName ()
        {
            var model = new LabelModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            Assert.AreEqual("Angle", Find(targets, "Rotation").DisplayName);
        }

        [TestMethod]
        public void PET_PGLabel_SetsSubtitle ()
        {
            var model = new LabelModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            Assert.AreEqual("Speed", Find(targets, "Velocity").DisplayName);
            Assert.AreEqual("Measured in m/s", Find(targets, "Velocity").Subtitle);
        }

        [TestMethod]
        public void PET_PGLabel_NoSubtitleWhenOmitted ()
        {
            var model = new LabelModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            // Rotation has [PGLabel("Angle")] with no subtitle
            Assert.IsNull(Find(targets, "Rotation").Subtitle);

            // PlainProperty has no PGLabel at all
            Assert.IsNull(Find(targets, "PlainProperty").Subtitle);
        }

        [TestMethod]
        public void PET_PGLabel_TakesPriorityOverDisplayName ()
        {
            var model = new LabelOverridesDisplayNameModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            var foo = Find(targets, "Foo");
            Assert.AreEqual("New Name", foo.DisplayName, "PGLabel should take priority over DisplayName");
            Assert.AreEqual("Takes priority", foo.Subtitle);
        }

        // ===[ Nullable tests ]===

        [TestMethod]
        public void PET_Nullable_EditorAndContext ()
        {
            var model = new NullableModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            var maybeCount = Find(targets, "MaybeCount");
            Assert.AreEqual("Nullable", maybeCount.Editor);
            Assert.IsInstanceOfType(maybeCount.EditContext, typeof(NullableEditorContext));
            var ctx = (NullableEditorContext)maybeCount.EditContext;
            Assert.AreEqual("Int32", ctx.InnerEditorKey);
            Assert.AreEqual(typeof(int), ctx.InnerType);

            var maybeValue = Find(targets, "MaybeValue");
            Assert.AreEqual("Nullable", maybeValue.Editor);
            var vCtx = (NullableEditorContext)maybeValue.EditContext;
            Assert.AreEqual("Single", vCtx.InnerEditorKey);
        }

        [TestMethod]
        public void PET_Nullable_ContextWinsOverPGEditContextBuilder ()
        {
            var model = new NullableWithContextModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            var target = Find(targets, "NullableCount");
            Assert.AreEqual("Nullable", target.Editor, "Nullable should take priority over PGEditContextBuilder for editor key");
            Assert.IsInstanceOfType(target.EditContext, typeof(NullableEditorContext),
                "Nullable EditContext should take priority over PGEditContextBuilder");
        }

        // ===[ Default value tests ]===

        [TestMethod]
        public void PET_DefaultTracking_Basic ()
        {
            var model = new BasicModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            SetupAll(targets);

            // Value type defaults: int=0, double=0.0, bool=false
            // Count is 5 but default is 0 -> not at default
            Assert.IsFalse(Find(targets, "Count").IsAtDefaultValue);

            // String default is null, current is "Default" -> not at default
            Assert.IsFalse(Find(targets, "Name").IsAtDefaultValue);
        }

        [TestMethod]
        public void PET_PGOverrideDefault_TracksCorrectly ()
        {
            var model = new DefaultOverrideModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            SetupAll(targets);

            var score = Find(targets, "Score");
            Assert.IsTrue(score.HasDefaultValue);
            Assert.AreEqual(42, score.DefaultValue);
            Assert.IsTrue(score.IsAtDefaultValue, "Score=42 matches [PGOverrideDefault(42)]");

            var modified = Find(targets, "Modified");
            Assert.IsTrue(modified.HasDefaultValue);
            Assert.AreEqual(10, modified.DefaultValue);
            Assert.IsFalse(modified.IsAtDefaultValue, "Modified=99 does not match [PGOverrideDefault(10)]");
        }

        [TestMethod]
        public void PET_ResetToDefault_Works ()
        {
            var model = new DefaultOverrideModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            SetupAll(targets);

            var modified = Find(targets, "Modified");
            Assert.IsFalse(modified.IsAtDefaultValue);

            modified.ResetToDefault();
            Assert.IsTrue(modified.IsAtDefaultValue);
            Assert.AreEqual(10, modified.EditValue);
            Assert.AreEqual(10, model.Modified, "ResetToDefault should push the value back to the source");
        }

        [TestMethod]
        public void PET_TypeAlias_DefaultIsInTheAliasType ()
        {
            var model = new AliasedModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            PropertyEditTarget length = Find(targets, nameof(AliasedModel.Length));
            Assert.IsTrue(length.IsAtDefaultValue, "A length of 0 is the default, though the row shows it as text");
            length.EditValue = "12";
            Assert.IsFalse(length.IsAtDefaultValue);
            length.ResetToDefault();
            Assert.AreEqual("0", length.EditValue);
            Assert.AreEqual(TimeSpan.Zero, model.Length);

            PropertyEditTarget timeout = Find(targets, nameof(AliasedModel.Timeout));
            Assert.IsTrue(timeout.IsAtDefaultValue, "A default method answers in the property's own type");
        }

        [TestMethod]
        public void PET_SourceThatClampsAValue_ShowsTheValueItKept ()
        {
            var model = new ClampingModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            PropertyEditTarget volume = Find(targets, nameof(ClampingModel.Volume));
            volume.EditValue = 500;
            Assert.AreEqual(ClampingModel.kLoudest, model.Volume);
            Assert.AreEqual(ClampingModel.kLoudest, volume.EditValue);

            // Again, now that the source has nothing to change
            volume.EditValue = 700;
            Assert.AreEqual(ClampingModel.kLoudest, volume.EditValue);

            PropertyEditTarget title = Find(targets, nameof(ClampingModel.Title));
            title.EditValue = " Padded ";
            Assert.AreEqual("Padded", title.EditValue);
        }

        [TestMethod]
        public void PET_ListElementOfPlainValues_HasNoDefault_IsNotShownModified ()
        {
            // A list element has no default to go back to, so it is never "away from" one
            var model = new NoDefaultRowsModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            PropertyEditTarget element = FirstElement(targets, nameof(NoDefaultRowsModel.Numbers));
            Assert.AreEqual(5, element.EditValue);
            Assert.IsFalse(element.HasDefaultValue);
            Assert.IsTrue(element.IsAtDefaultValue, "An element with no default counts as at default");
            Assert.IsTrue(PropertyGridRowRules.UsesDefaultValueLabel(element), "An element with no default is not bold");
        }

        [TestMethod]
        public void PET_ButtonRow_HasNoDefault_IsNotShownModified ()
        {
            PropertyEditTarget button = PropertyEditTarget.GenerateButtonsForMethodsOf(new NoDefaultRowsModel()).Single();
            button.Setup();

            Assert.IsFalse(button.HasDefaultValue);
            Assert.IsTrue(button.IsAtDefaultValue, "A button row with no default counts as at default");
            Assert.IsTrue(PropertyGridRowRules.UsesDefaultValueLabel(button), "A button row is not bold");
        }

        [TestMethod]
        public void PET_EveryRowShownModified_CanResetToDefault ()
        {
            // Bold says the value differs from its default, and reset is how it goes back, so the two have to agree
            var model = new NoDefaultRowsModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            targets.AddRange(PropertyEditTarget.GenerateButtonsForMethodsOf(model));
            SetupAll(targets);

            List<PropertyEditTarget> rows = targets
                .Concat(targets.SelectMany(t => t.Children.OfType<PropertyEditTarget>()))
                .ToList();
            List<string> boldWithoutReset = rows
                .Where(r => !PropertyGridRowRules.UsesDefaultValueLabel(r) && !PropertyGridRowRules.CanResetToDefault(r))
                .Select(r => r.PropertyPathTarget)
                .ToList();

            Assert.AreEqual(string.Empty, string.Join(", ", boldWithoutReset), "Rows shown bold that cannot reset");
            Assert.IsFalse(PropertyGridRowRules.UsesDefaultValueLabel(Find(targets, nameof(NoDefaultRowsModel.Modified))), "A row away from a known default is still bold");
        }

        // ===[ Expandable sub-object tests ]===

        [TestMethod]
        public void PET_ComplexSubObject_IsExpandable ()
        {
            var model = new ExpandableModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            var top = Find(targets, "TopLevel");
            Assert.IsFalse(top.IsExpandable);

            var sub = Find(targets, "Sub");
            Assert.IsTrue(sub.IsExpandable);
            Assert.IsTrue(sub.Children.Count > 0, "Expandable node should have children");

            // The child should be "Detail" from InnerObject
            var detail = sub.Children.OfType<PropertyEditTarget>().FirstOrDefault(t => t.PropertyPathTarget == "Detail");
            Assert.IsNotNull(detail);
            Assert.AreEqual("String", detail.Editor);
        }

        // ===[ Elevation tests ]===

        [TestMethod]
        public void PET_ElevateAsParent_InlinesChild ()
        {
            var model = new ElevateAsParentModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            var settings = Find(targets, "Settings");
            Assert.IsFalse(settings.IsExpandable, "Should not be expandable when elevation is active");
            Assert.IsNotNull(settings.ElevatedChildTarget);
            Assert.AreEqual("MainValue", settings.ElevatedChildTarget.PropertyPathTarget);
            Assert.AreEqual("String", settings.ElevatedChildTarget.Editor);
            Assert.IsTrue(settings.HasInlineEditor);
            Assert.AreSame(settings.ElevatedChildTarget, settings.EffectiveEditorTarget);
        }

        [TestMethod]
        public void PET_ElevateChildProperty_InlinesNamedChild ()
        {
            var model = new ElevateChildModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            var position = Find(targets, "Position");
            Assert.IsFalse(position.IsExpandable);
            Assert.IsNotNull(position.ElevatedChildTarget);
            Assert.AreEqual("X", position.ElevatedChildTarget.PropertyPathTarget);
            Assert.AreEqual("Int32", position.ElevatedChildTarget.Editor);
        }

        [TestMethod]
        public void PET_ElevateAsParent_IsAtDefaultValue_DelegatesFromChild ()
        {
            var model = new WrapperElevationModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            var number = Find(targets, "Number");
            Assert.IsNotNull(number.ElevatedChildTarget);

            // Child int starts at 0 which is default(int) - both should be at default
            Assert.IsTrue(number.ElevatedChildTarget.IsAtDefaultValue, "Child should start at default (0)");
            Assert.IsTrue(number.IsAtDefaultValue, "Parent should reflect child's IsAtDefaultValue");

            // Modify the child value away from default
            number.ElevatedChildTarget.EditValue = 42;
            Assert.IsFalse(number.ElevatedChildTarget.IsAtDefaultValue, "Child should not be at default after edit");
            Assert.IsFalse(number.IsAtDefaultValue, "Parent should sync when child leaves default");
        }

        [TestMethod]
        public void PET_ElevateAsParent_ResetToDefault_ResetsChildNotWrapper ()
        {
            var model = new WrapperElevationModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            var number = Find(targets, "Number");
            Assert.IsNotNull(number.ElevatedChildTarget);

            // Move child away from default, then reset via parent
            number.ElevatedChildTarget.EditValue = 99;
            Assert.IsFalse(number.IsAtDefaultValue);

            number.ResetToDefault();

            // Wrapper object must still exist - only the inner value was reset
            Assert.IsNotNull(model.Number, "Wrapper object must not be nulled out by ResetToDefault");
            Assert.AreEqual(0, model.Number.Value, "Inner value should be reset to default(int)");
            Assert.IsTrue(number.IsAtDefaultValue, "Parent IsAtDefaultValue should be true after reset");
        }

        [TestMethod]
        public void PET_ElevateAsParent_CanResetToDefault_FollowsTheChild ()
        {
            var model = new WrapperElevationModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            var number = Find(targets, "Number");
            Assert.IsFalse(PropertyGridRowRules.CanResetToDefault(number), "The child starts at its default");

            number.ElevatedChildTarget.EditValue = 42;
            Assert.IsTrue(PropertyGridRowRules.CanResetToDefault(number), "The child is away from its default");
        }

        // ===[ AltPropertyAlias tests ]===

        [TestMethod]
        public void PET_AltPropertyAlias_SetsAdditionalEvalTargets ()
        {
            var model = new AltAliasModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            var fullDisplay = Find(targets, "FullDisplay");
            Assert.IsNotNull(fullDisplay.AdditionalEvalTargets);
            CollectionAssert.Contains(fullDisplay.AdditionalEvalTargets, "FirstName");
            Assert.IsTrue(fullDisplay.ShouldEvaluateFor("FirstName"),
                "ShouldEvaluateFor should return true for aliased property");
        }

        // ===[ PGEditContextBuilder tests ]===

        [TestMethod]
        public void PET_EditContextBuilder_DeserializesContext ()
        {
            var model = new EditContextBuilderModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            var amount = Find(targets, "Amount");
            Assert.AreEqual("Numeric", amount.Editor);
            Assert.IsNotNull(amount.EditContext, "EditContext should be set by PGEditContextBuilder");
            Assert.IsInstanceOfType(amount.EditContext, typeof(TestEditContext));

            var ctx = (TestEditContext)amount.EditContext;
            Assert.AreEqual(0.5, ctx.Min);
            Assert.AreEqual(10.0, ctx.Max);
            Assert.AreEqual(2.0, ctx.Step);
        }

        [TestMethod]
        public void PET_EditContextBuilder_AValueThatCannotBeRead_KeepsTheRestOfTheContext ()
        {
            var targets = PropertyEditTarget.GenerateForPropertiesOf(new PartlyUnreadableContextModel()).ToList();

            var ctx = Find(targets, "Amount").EditContext as TestEditContext;
            Assert.IsNotNull(ctx, "one bad value cost the row its whole edit context");
            Assert.AreEqual(0.0, ctx.Min);
            Assert.AreEqual(10.0, ctx.Max);
            Assert.AreEqual(2.0, ctx.Step);
        }

        [TestMethod]
        public void PET_EditContextBuilder_NoContextWithoutAttribute ()
        {
            var model = new EditContextBuilderModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            var noCtx = Find(targets, "NoContext");
            Assert.IsNull(noCtx.EditContext, "Property without PGEditContextBuilder should have null EditContext");
        }

        [TestMethod]
        public void PET_EditContextBuilder_UnregisteredTypeId_GracefulFail ()
        {
            var model = new UnregisteredContextModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            var bad = Find(targets, "BadProp");
            Assert.IsNull(bad.EditContext, "Unregistered TypeId should result in null EditContext, not an exception");
        }

        // ===[ Combined attribute tests ]===

        [TestMethod]
        public void PET_Combined_LabelEditorContext ()
        {
            var model = new CombinedModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            var rotation = Find(targets, "Rotation");
            Assert.AreEqual("Rotation", rotation.DisplayName);
            Assert.AreEqual("Specified 0-180", rotation.Subtitle);
            Assert.AreEqual("Numeric", rotation.Editor);
            Assert.IsInstanceOfType(rotation.EditContext, typeof(TestEditContext));

            var ctx = (TestEditContext)rotation.EditContext;
            Assert.AreEqual(0.0, ctx.Min);
            Assert.AreEqual(180.0, ctx.Max);
            Assert.AreEqual(1.0, ctx.Step);
        }

        // ===[ EditValue read/write tests ]===

        [TestMethod]
        public void PET_EditValue_WritesPushesToSource ()
        {
            var model = new BasicModel { Count = 5 };
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            SetupAll(targets);

            var count = Find(targets, "Count");
            count.EditValue = 42;
            Assert.AreEqual(42, model.Count, "Setting EditValue should push the value to the source object");
            Assert.AreEqual(42, count.EditValue);
        }

        [TestMethod]
        public void PET_ReadOnly_ManualTarget_DoesNotWrite ()
        {
            // Manually create a readonly target (no setter) to test IsReadOnly behavior
            string value = "original";
            var target = new PropertyEditTarget("Test", () => value, setValue: null);
            target.Setup();

            Assert.IsTrue(target.IsReadOnly);
            Assert.AreEqual("original", target.EditValue);

            // Attempting to set EditValue on a readonly target is a no-op
            target.EditValue = "changed";
            Assert.AreEqual("original", target.EditValue, "ReadOnly target should not accept writes");
        }

        // ===[ RecacheEditValue tests ]===

        [TestMethod]
        public void PET_RecacheEditValue_ReflectsSourceChange ()
        {
            var model = new BasicModel { Name = "Original" };
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            SetupAll(targets);

            var name = Find(targets, "Name");
            Assert.AreEqual("Original", name.EditValue);

            // Change the source directly (not through EditValue)
            model.Name = "Changed";
            Assert.AreEqual("Original", name.EditValue, "Before recache, EditValue should be stale");

            name.RecacheEditValue();
            Assert.AreEqual("Changed", name.EditValue, "After recache, EditValue should reflect source");
        }

        [TestMethod]
        public void PET_RecacheEditValue_ElevateChildProperty_CascadesToChild ()
        {
            var model = new ElevateChildModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            var position = Find(targets, "Position");
            Assert.IsNotNull(position.ElevatedChildTarget);
            Assert.AreEqual(10, position.ElevatedChildTarget.EditValue, "Initial elevated child value should be 10");

            // Change the source directly (external to PropertyGrid)
            model.Position.X = 99;

            // Before fix: elevated child would remain stale at 10
            position.RecacheEditValue();
            Assert.AreEqual(99, position.ElevatedChildTarget.EditValue,
                "RecacheEditValue must cascade to elevated child target (PGElevateChildProperty)");
        }

        [TestMethod]
        public void PET_RecacheEditValue_ElevateAsParent_CascadesToChild ()
        {
            var model = new ElevateAsParentModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            var settings = Find(targets, "Settings");
            Assert.IsNotNull(settings.ElevatedChildTarget);
            Assert.AreEqual("elevated", settings.ElevatedChildTarget.EditValue, "Initial elevated child value");

            // Change the source directly (external to PropertyGrid)
            model.Settings.MainValue = "externally changed";

            // Before fix: elevated child would remain stale
            settings.RecacheEditValue();
            Assert.AreEqual("externally changed", settings.ElevatedChildTarget.EditValue,
                "RecacheEditValue must cascade to elevated child target (PGElevateAsParent)");
        }

        [TestMethod]
        public void PET_RecacheEditValue_WrapperElevation_CascadesToChild ()
        {
            var model = new WrapperElevationModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            var number = Find(targets, "Number");
            Assert.IsNotNull(number.ElevatedChildTarget);
            Assert.AreEqual(0, number.ElevatedChildTarget.EditValue, "Initial wrapped value should be default(int)");

            // Change the source directly (external to PropertyGrid)
            model.Number.Value = 77;

            // Before fix: elevated child would remain stale at 0
            number.RecacheEditValue();
            Assert.AreEqual(77, number.ElevatedChildTarget.EditValue,
                "RecacheEditValue must cascade to elevated child target (wrapper with PGElevateAsParent)");
        }

        [TestMethod]
        public void PET_RecacheEditValue_ElevatedChild_UpdatesIsAtDefaultValue ()
        {
            var model = new WrapperElevationModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            var number = Find(targets, "Number");
            Assert.IsTrue(number.IsAtDefaultValue, "Should start at default (0)");

            // Change source directly away from default
            model.Number.Value = 55;
            number.RecacheEditValue();

            Assert.IsFalse(number.ElevatedChildTarget.IsAtDefaultValue,
                "After recache, elevated child should not be at default");
            Assert.IsFalse(number.IsAtDefaultValue,
                "After recache, parent should reflect child's non-default state");

            // Change source directly back to default
            model.Number.Value = 0;
            number.RecacheEditValue();

            Assert.IsTrue(number.ElevatedChildTarget.IsAtDefaultValue,
                "After recache back to default, elevated child should be at default");
            Assert.IsTrue(number.IsAtDefaultValue,
                "After recache back to default, parent should reflect child's default state");
        }

        // ===[ INPC sub-object auto-recache tests ]===

        [TestMethod]
        public void PET_ElevatedSubObject_INPC_AutoRecachesChild ()
        {
            var model = new ElevateChildINPCModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            var position = Find(targets, "Position");
            Assert.IsNotNull(position.ElevatedChildTarget);
            Assert.AreEqual(10, position.ElevatedChildTarget.EditValue, "Initial elevated child value");

            // Change the sub-object property directly - no manual RecacheEditValue call.
            // The sub-object is INPC, so PropertyEditTarget should auto-recache.
            model.Position.X = 42;
            Assert.AreEqual(42, position.ElevatedChildTarget.EditValue,
                "INPC sub-object change should automatically recache the elevated child target");
        }

        [TestMethod]
        public void PET_ElevatedSubObject_INPC_Teardown_StopsAutoRecache ()
        {
            var model = new ElevateChildINPCModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            var position = Find(targets, "Position");

            // Verify auto-recache works before teardown
            model.Position.X = 42;
            Assert.AreEqual(42, position.ElevatedChildTarget.EditValue);

            // Teardown should unsubscribe from INPC
            position.Teardown();

            // Now changes should NOT auto-recache
            model.Position.X = 99;
            Assert.AreEqual(42, position.ElevatedChildTarget.EditValue,
                "After Teardown, INPC changes should not auto-recache");
        }

        // ===[ PGEditor on complex object prevents recursion ]===

        [TestMethod]
        public void PET_PGEditor_ComplexObject_DoesNotRecurse ()
        {
            var model = new ComplexEditorModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            var config = Find(targets, "Config");
            Assert.AreEqual("WidgetEditor", config.Editor);
            Assert.IsFalse(config.IsExpandable, "[PGEditor] on complex type should prevent recursion");
            Assert.AreEqual(0, config.Children.Count, "No children when [PGEditor] overrides complex type");

            // The EditValue should be the WidgetConfig object itself
            Assert.AreSame(model.Config, config.EditValue, "EditValue should be the whole object");
        }

        [TestMethod]
        public void PET_PGEditor_ComplexObject_NormalStillRecurses ()
        {
            var model = new ComplexEditorModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            var normal = Find(targets, "NormalConfig");
            Assert.IsTrue(normal.IsExpandable, "Complex type without [PGEditor] should still recurse");
            Assert.IsTrue(normal.Children.Count > 0, "Should have children from recursion");
        }

        // ===[ List with PGEditor cascade ]===

        [TestMethod]
        public void PET_PGList_WithPGEditor_ElementsUseCustomEditor ()
        {
            var model = new ListWithEditorModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            var list = Find(targets, "Widgets");
            Assert.IsTrue(list.IsListEditor);
            Assert.AreEqual(2, list.Children.Count);

            var elem0 = list.Children.OfType<PropertyEditTarget>().First();
            Assert.AreEqual("WidgetEditor", elem0.Editor, "Element should use [PGEditor] from list property");
            Assert.IsFalse(elem0.IsExpandable, "Element should not be expandable with [PGEditor] override");
            Assert.AreEqual(0, elem0.Children.Count, "No child recursion with [PGEditor] override");
            Assert.AreSame(model.Widgets[0], elem0.EditValue, "EditValue should be the whole element object");
        }

        // ===[ List with PGElevateChildProperty cascade ]===

        [TestMethod]
        public void PET_PGList_WithElevateChild_ElementsElevateNamedProperty ()
        {
            var model = new ListWithElevateChildModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            var list = Find(targets, "Widgets");
            Assert.AreEqual(2, list.Children.Count);

            var elem0 = list.Children.OfType<PropertyEditTarget>().First();
            Assert.IsFalse(elem0.IsExpandable, "Element with elevation should not be expandable");
            Assert.IsNotNull(elem0.ElevatedChildTarget, "Element should have an elevated child target");
            Assert.AreEqual("Mode", elem0.ElevatedChildTarget.PropertyPathTarget);
            Assert.AreEqual("String", elem0.ElevatedChildTarget.Editor);

            // Verify the elevated value is correct
            elem0.ElevatedChildTarget.Setup();
            Assert.AreEqual("alpha", elem0.ElevatedChildTarget.EditValue);

            // Verify write-through works
            elem0.ElevatedChildTarget.EditValue = "changed";
            Assert.AreEqual("changed", model.Widgets[0].Mode, "Write should push through to source");
        }

        // ===[ List with PGElevateAsParent on element type ]===

        [TestMethod]
        public void PET_PGList_ElevateAsParent_RespectedOnElementType ()
        {
            var model = new ListWithElevateAsParentModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            var list = Find(targets, "Items");
            Assert.AreEqual(2, list.Children.Count);

            var elem0 = list.Children.OfType<PropertyEditTarget>().First();
            Assert.IsFalse(elem0.IsExpandable, "Element with [PGElevateAsParent] should not be expandable");
            Assert.IsNotNull(elem0.ElevatedChildTarget, "Element should have elevated child target");
            Assert.AreEqual("MainValue", elem0.ElevatedChildTarget.PropertyPathTarget);
            Assert.AreEqual("String", elem0.ElevatedChildTarget.Editor);

            elem0.ElevatedChildTarget.Setup();
            Assert.AreEqual("first", elem0.ElevatedChildTarget.EditValue);

            // Write-through
            elem0.ElevatedChildTarget.EditValue = "modified";
            Assert.AreEqual("modified", model.Items[0].MainValue);
        }

        // ===[ List with struct elevation ]===

        [TestMethod]
        public void PET_PGList_StructElements_ElevateChildWithWriteBack ()
        {
            var model = new ListWithStructElevationModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            var list = Find(targets, "Points");
            Assert.AreEqual(2, list.Children.Count);

            var elem0 = list.Children.OfType<PropertyEditTarget>().First();
            Assert.IsFalse(elem0.IsExpandable);
            Assert.IsNotNull(elem0.ElevatedChildTarget);
            Assert.AreEqual("X", elem0.ElevatedChildTarget.PropertyPathTarget);

            elem0.ElevatedChildTarget.Setup();
            Assert.AreEqual(1.0f, elem0.ElevatedChildTarget.EditValue);

            // Struct write-back: setting the elevated child should modify the struct in the list
            elem0.ElevatedChildTarget.EditValue = 99.0f;
            Assert.AreEqual(99.0f, model.Points[0].X, "Struct elevation write-back should update the list element");

            // Y should remain untouched
            Assert.AreEqual(2.0f, model.Points[0].Y, "Other struct fields should be unaffected");
        }

        // ===[ Max recursion depth ]===

        [TestMethod]
        public void PET_MaxRecursionDepth_DefaultFive_AllowsDeepRecursion ()
        {
            var model = new DeepModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            // Root (depth 0) -> DeepA.Inner (depth 1) -> DeepB.Inner (depth 2) -> DeepC.Leaf (depth 3)
            var root = Find(targets, "Root");
            Assert.IsTrue(root.IsExpandable, "Depth 0 should be expandable");

            var deepA = root.Children.OfType<PropertyEditTarget>().FirstOrDefault(t => t.PropertyPathTarget == "Inner");
            Assert.IsNotNull(deepA);
            Assert.IsTrue(deepA.IsExpandable, "Depth 1 should be expandable");

            var deepB = deepA.Children.OfType<PropertyEditTarget>().FirstOrDefault(t => t.PropertyPathTarget == "Inner");
            Assert.IsNotNull(deepB);
            Assert.IsTrue(deepB.IsExpandable, "Depth 2 should be expandable");

            var leaf = deepB.Children.OfType<PropertyEditTarget>().FirstOrDefault(t => t.PropertyPathTarget == "Leaf");
            Assert.IsNotNull(leaf, "Depth 3 leaf property should exist");
        }

        [TestMethod]
        public void PET_MaxRecursionDepth_Two_StopsEarly ()
        {
            var model = new DeepModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model, maxDepth: 2).ToList();
            SetupAll(targets);

            // Root (depth 0) -> DeepA.Inner (depth 1) - should be expandable
            var root = Find(targets, "Root");
            Assert.IsTrue(root.IsExpandable);

            var deepA = root.Children.OfType<PropertyEditTarget>().FirstOrDefault(t => t.PropertyPathTarget == "Inner");
            Assert.IsNotNull(deepA);
            Assert.IsTrue(deepA.IsExpandable, "Depth 1 should still be expandable");

            // DeepB.Inner (depth 2) would need depth 3 to expand - should NOT recurse
            var deepB = deepA.Children.OfType<PropertyEditTarget>().FirstOrDefault(t => t.PropertyPathTarget == "Inner");
            Assert.IsNotNull(deepB);
            Assert.IsFalse(deepB.IsExpandable, "Depth 2 should NOT be expandable when maxDepth=2");
        }

        [TestMethod]
        public void PET_MaxRecursionDepth_Zero_NoRecursion ()
        {
            var model = new DeepModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model, maxDepth: 0).ToList();
            SetupAll(targets);

            var root = Find(targets, "Root");
            Assert.IsFalse(root.IsExpandable, "MaxDepth 0 should prevent all recursion");
        }

        // ===[ Property filter tests ]=============================================

        [TestMethod]
        public void PET_NoFilter_ReturnsAllProperties ()
        {
            var model = new FilterModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            Assert.AreEqual(6, targets.Count, "No filter should return all 6 settable properties");
        }

        [TestMethod]
        public void PET_FilterExactName_ReturnsSingleProperty ()
        {
            var model = new FilterModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model, limtToTheseProperties: new[] { "Alpha" }).ToList();
            SetupAll(targets);

            Assert.AreEqual(1, targets.Count);
            Assert.IsNotNull(Find(targets, "Alpha"));
        }

        [TestMethod]
        public void PET_FilterMultipleExactNames_ReturnsOnlyThose ()
        {
            var model = new FilterModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model, limtToTheseProperties: new[] { "Alpha", "Charlie", "Echo" }).ToList();
            SetupAll(targets);

            Assert.AreEqual(3, targets.Count);
            Assert.IsNotNull(Find(targets, "Alpha"));
            Assert.IsNotNull(Find(targets, "Charlie"));
            Assert.IsNotNull(Find(targets, "Echo"));
            Assert.IsNull(Find(targets, "Bravo"));
            Assert.IsNull(Find(targets, "DeltaOne"));
            Assert.IsNull(Find(targets, "DeltaTwo"));
        }

        [TestMethod]
        public void PET_FilterNonexistentName_ReturnsEmpty ()
        {
            var model = new FilterModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model, limtToTheseProperties: new[] { "DoesNotExist" }).ToList();

            Assert.AreEqual(0, targets.Count);
        }

        [TestMethod]
        public void PET_FilterRegex_MatchesMultipleProperties ()
        {
            var model = new FilterModel();

            // "Delta.*" contains non-letter chars so PropertyMatcher should treat it as regex
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model, limtToTheseProperties: new[] { "Delta.*" }).ToList();
            SetupAll(targets);

            Assert.AreEqual(2, targets.Count, "Regex 'Delta.*' should match DeltaOne and DeltaTwo");
            Assert.IsNotNull(Find(targets, "DeltaOne"));
            Assert.IsNotNull(Find(targets, "DeltaTwo"));
        }

        [TestMethod]
        public void PET_FilterRegexAnchoredPrefix_MatchesCorrectly ()
        {
            var model = new FilterModel();

            // "^D" should match DeltaOne and DeltaTwo only
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model, limtToTheseProperties: new[] { "^D" }).ToList();
            SetupAll(targets);

            Assert.AreEqual(2, targets.Count, "Regex '^D' should match DeltaOne and DeltaTwo");
            Assert.IsNotNull(Find(targets, "DeltaOne"));
            Assert.IsNotNull(Find(targets, "DeltaTwo"));
        }

        [TestMethod]
        public void PET_FilterRegexEndAnchor_MatchesCorrectly ()
        {
            var model = new FilterModel();

            // "o$" should match Bravo, Echo, and DeltaTwo (all end in 'o')
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model, limtToTheseProperties: new[] { "o$" }).ToList();
            SetupAll(targets);

            Assert.AreEqual(3, targets.Count, "Regex 'o$' should match Bravo, Echo, and DeltaTwo");
            Assert.IsNotNull(Find(targets, "Bravo"));
            Assert.IsNotNull(Find(targets, "Echo"));
            Assert.IsNotNull(Find(targets, "DeltaTwo"));
        }

        [TestMethod]
        public void PET_FilterMixedExactAndRegex_CombinesResults ()
        {
            var model = new FilterModel();

            // "Alpha" is exact (letters only), "Delta.*" is regex
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model, limtToTheseProperties: new[] { "Alpha", "Delta.*" }).ToList();
            SetupAll(targets);

            Assert.AreEqual(3, targets.Count, "Should get Alpha + DeltaOne + DeltaTwo");
            Assert.IsNotNull(Find(targets, "Alpha"));
            Assert.IsNotNull(Find(targets, "DeltaOne"));
            Assert.IsNotNull(Find(targets, "DeltaTwo"));
        }

        [TestMethod]
        public void PET_FilterExactName_IsCaseSensitive ()
        {
            var model = new FilterModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model, limtToTheseProperties: new[] { "alpha" }).ToList();

            Assert.AreEqual(0, targets.Count, "Exact match should be case-sensitive");
        }

        [TestMethod]
        public void PET_FilterPropagatesIntoSubObjects ()
        {
            var model = new FilterParentModel();

            // The filter propagates into sub-objects. When we filter for "TopName" and "Child",
            // Child's sub-properties (Alpha, Bravo, etc.) don't match the filter either,
            // so Child won't be expandable - it has no visible children.
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model, limtToTheseProperties: new[] { "TopName", "Child" }).ToList();
            SetupAll(targets);

            Assert.AreEqual(2, targets.Count, "Should get TopName and Child");
            Assert.IsNotNull(Find(targets, "TopName"));

            var child = Find(targets, "Child");
            Assert.IsNotNull(child);
            Assert.IsFalse(child.IsExpandable, "Child's sub-properties don't match the filter so it should not be expandable");
        }

        [TestMethod]
        public void PET_FilterPropagatesIntoSubObjects_MatchingChildProps ()
        {
            var model = new FilterParentModel();

            // Filter includes "Child" (top-level) and "Alpha" (a sub-property of FilterModel).
            // Child should be expandable because Alpha passes the filter in the recursive call.
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model, limtToTheseProperties: new[] { "Child", "Alpha" }).ToList();
            SetupAll(targets);

            var child = Find(targets, "Child");
            Assert.IsNotNull(child);
            Assert.IsTrue(child.IsExpandable, "Child should be expandable because Alpha matches the filter in the sub-object");
            Assert.AreEqual(1, child.Children.Count, "Only Alpha should appear as a child");
        }

        [TestMethod]
        public void PET_FilterWithHiddenProperty_HiddenStillExcluded ()
        {
            var model = new VisibilityModel();

            // Even when the filter names the hidden property, [PGHidden] should still win
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model, limtToTheseProperties: new[] { "Shown", "Hidden" }).ToList();
            SetupAll(targets);

            Assert.AreEqual(1, targets.Count);
            Assert.IsNotNull(Find(targets, "Shown"));
            Assert.IsNull(Find(targets, "Hidden"));
        }

        [TestMethod]
        public void PET_FilterRegexPartialMatch_MatchesSubstring ()
        {
            var model = new FilterModel();

            // "l" is letters-only so it's treated as exact match, not regex - should match nothing
            var exactTargets = PropertyEditTarget.GenerateForPropertiesOf(model, limtToTheseProperties: new[] { "l" }).ToList();
            Assert.AreEqual(0, exactTargets.Count, "Single letter exact match should find no property named 'l'");

            // ".*l.*" has non-letter chars, so it's treated as regex - should match Alpha, Charlie, DeltaOne, DeltaTwo
            var regexTargets = PropertyEditTarget.GenerateForPropertiesOf(model, limtToTheseProperties: new[] { ".*l.*" }).ToList();
            Assert.IsTrue(regexTargets.Count > 0, "Regex '.*l.*' should match properties containing 'l'");
        }

        [TestMethod]
        public void PET_FilterWithMaxDepth_BothApply ()
        {
            var model = new BasicModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model, maxDepth: 0, limtToTheseProperties: new[] { "Name", "Count" }).ToList();
            SetupAll(targets);

            Assert.AreEqual(2, targets.Count, "Filter + maxDepth should both apply");
            Assert.IsNotNull(Find(targets, "Name"));
            Assert.IsNotNull(Find(targets, "Count"));
        }

        // ===[ PGToolTip tests ]===

        [TestMethod]
        public void PET_PGToolTip_ShowName_PrefixesDisplayName ()
        {
            var model = new ToolTipModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            var volume = Find(targets, "Volume");
            Assert.AreEqual("Volume: Sets the master volume", volume.ToolTip);
            Assert.AreEqual("Volume: Sets the master volume", volume.EffectiveToolTip);
        }

        [TestMethod]
        public void PET_PGToolTip_ShowNameFalse_TextOnly ()
        {
            var model = new ToolTipModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            var decibels = Find(targets, "Decibels");
            Assert.AreEqual("Raw decibel value", decibels.ToolTip);
            Assert.AreEqual("Raw decibel value", decibels.EffectiveToolTip);
        }

        [TestMethod]
        public void PET_PGToolTip_UsesLabelForNamePrefix ()
        {
            var model = new ToolTipModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            var brightness = Find(targets, "Brightness");
            Assert.AreEqual("Display Brightness: 0 to 100", brightness.ToolTip,
                "Name prefix should use the [PGLabel] display name, not the raw property name");
        }

        [TestMethod]
        public void PET_NoToolTipAttribute_EffectiveToolTipFallsBackToDisplayName ()
        {
            var model = new ToolTipModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();

            var plain = Find(targets, "PlainProperty");
            Assert.IsNull(plain.ToolTip, "No attribute -> raw ToolTip should stay null");
            Assert.AreEqual(plain.DisplayName, plain.EffectiveToolTip,
                "EffectiveToolTip should fall back to the display name when no tooltip is set");
        }

        [TestMethod]
        public void PET_ManualToolTip_OverridesFallback ()
        {
            // Hand-built target (no attributes) should still be able to carry a tooltip.
            var target = new PropertyEditTarget("Manual", () => "x", v => { })
            {
                DisplayName = "Manual",
                ToolTip = "Hand-built hint",
            };
            target.Setup();

            Assert.AreEqual("Hand-built hint", target.EffectiveToolTip);
        }

        // ===[ List element header ]==============================================

        [TestMethod]
        public void PET_PGList_ElementHeader_ResolvesPropertyFieldMethodAndStatic ()
        {
            var model = new ListHeaderMemberKindsModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            Assert.AreEqual("Tony", FirstElement(targets, "ByProperty").ListElementHeaderText);
            Assert.AreEqual("field-value", FirstElement(targets, "ByField").ListElementHeaderText);
            Assert.AreEqual("Tony (16)", FirstElement(targets, "ByMethod").ListElementHeaderText);
            Assert.AreEqual("static-label", FirstElement(targets, "ByStatic").ListElementHeaderText);
            Assert.AreEqual("static-field", FirstElement(targets, "ByStaticField").ListElementHeaderText);

            // A member that does not exist resolves to no header text and stays hidden.
            var missing = FirstElement(targets, "ByMissing");
            Assert.IsTrue(string.IsNullOrEmpty(missing.ListElementHeaderText));
            Assert.IsFalse(missing.IsListElementHeaderVisible);
        }

        [TestMethod]
        public void PET_PGList_ElementHeader_Always_FillsValueColumnAndIsVisible ()
        {
            var model = new ListWithHeaderAlwaysModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            var list = Find(targets, "Entries");
            var elements = list.Children.OfType<PropertyEditTarget>().ToList();
            Assert.AreEqual(2, elements.Count);

            // Expandable complex element rows have no inline editor, so the header occupies the value column.
            Assert.IsTrue(elements[0].IsExpandable);
            Assert.IsFalse(elements[0].HasInlineEditor);
            Assert.AreEqual("Tony", elements[0].ListElementHeaderText);
            Assert.AreEqual("Jill", elements[1].ListElementHeaderText);
            Assert.IsTrue(elements[0].IsListElementHeaderVisible, "Header should be visible on a collapsed row");
        }

        [TestMethod]
        public void PET_PGList_ElementHeader_Always_StaysVisibleWhenExpanded ()
        {
            var model = new ListWithHeaderAlwaysModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            var elem0 = Find(targets, "Entries").Children.OfType<PropertyEditTarget>().First();
            elem0.IsExpanded = true;
            Assert.IsTrue(elem0.IsListElementHeaderVisible, "Always mode keeps the header visible while expanded");
        }

        [TestMethod]
        public void PET_PGList_ElementHeader_WhenCollapsed_HidesWhileExpanded ()
        {
            var model = new ListWithHeaderWhenCollapsedModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            var elem0 = Find(targets, "Entries").Children.OfType<PropertyEditTarget>().First();
            Assert.IsTrue(elem0.IsListElementHeaderVisible, "Collapsed row should show the header");

            elem0.IsExpanded = true;
            Assert.IsFalse(elem0.IsListElementHeaderVisible, "Expanded row should hide a when-collapsed header");

            elem0.IsExpanded = false;
            Assert.IsTrue(elem0.IsListElementHeaderVisible, "Re-collapsing should restore the header");
        }

        [TestMethod]
        public void PET_PGList_ElementHeader_ReResolvesOnExpandToggle ()
        {
            var model = new ListWithHeaderAlwaysModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            var elem0 = Find(targets, "Entries").Children.OfType<PropertyEditTarget>().First();
            Assert.AreEqual("Tony", elem0.ListElementHeaderText);

            // An edit made while expanded should reflect once the row's expand state changes - no
            // event subscription is involved, the header re-resolves from the live element.
            model.Entries[0].Name = "Anthony";
            elem0.IsExpanded = true;
            elem0.IsExpanded = false;
            Assert.AreEqual("Anthony", elem0.ListElementHeaderText);
        }

        [TestMethod]
        public void PET_PGList_ElementHeader_RefreshesLiveWhenElementMemberChanges ()
        {
            var model = new ListWithLiveHeaderModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            var elem0 = Find(targets, "Entries").Children.OfType<PropertyEditTarget>().First();
            Assert.AreEqual("Tony", elem0.ListElementHeaderText);

            // No expand/collapse - an INPC element raises PropertyChanged, so the header refreshes live.
            model.Entries[0].Name = "Anthony";
            Assert.AreEqual("Anthony", elem0.ListElementHeaderText);
        }

        [TestMethod]
        public void PET_PGList_ElementHeader_TeardownUnsubscribesLiveRefresh ()
        {
            var model = new ListWithLiveHeaderModel();
            var targets = PropertyEditTarget.GenerateForPropertiesOf(model).ToList();
            SetupAll(targets);

            var elem0 = Find(targets, "Entries").Children.OfType<PropertyEditTarget>().First();
            elem0.Teardown();

            // After teardown the element's PropertyChanged is no longer observed - the subscription is gone,
            // so a later change neither updates the header nor leaves the target pinned to the element.
            model.Entries[0].Name = "Anthony";
            Assert.AreEqual("Tony", elem0.ListElementHeaderText, "Header must not update after teardown");
        }

        // ===[ Helpers ]==========================================================

        private static PropertyEditTarget Find (List<PropertyEditTarget> targets, string propertyPath)
        {
            return targets.FirstOrDefault(t => t.PropertyPathTarget == propertyPath);
        }

        private static PropertyEditTarget FirstElement (List<PropertyEditTarget> targets, string listPropertyPath)
        {
            return Find(targets, listPropertyPath).Children.OfType<PropertyEditTarget>().First();
        }

        private static void SetupAll (List<PropertyEditTarget> targets)
        {
            foreach (var t in targets)
            {
                t.Setup();
            }
        }
    }
}
