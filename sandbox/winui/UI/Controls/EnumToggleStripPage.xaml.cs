namespace AJutShowRoomWinUI.UI.Controls
{
    using System.Collections;
    using System.Linq;
    using AJutShowRoomWinUI.UI.Samples;
    using Microsoft.UI.Xaml.Controls;

    /// <summary>
    /// EnumToggleStrip bound to a plain enum, a [Flags] enum, an enum with members excluded two ways, a plain enum laid
    /// out vertically, a [Flags] enum wrapping its values, sized alike, onto more rows, and None and All choices.
    /// </summary>
    public sealed partial class EnumToggleStripPage : Page
    {
        public EnumToggleStripPage ()
        {
            this.InitializeComponent();
        }

        public eDisplayMode DisplayMode { get; set; } = eDisplayMode.Standard;
        public eToppings Toppings { get; set; } = eToppings.Cheese | eToppings.Pepperoni;
        public eExclusionDemo ExclusionPick { get; set; } = eExclusionDemo.Visible1;
        public eDisplayMode VerticalDisplayMode { get; set; } = eDisplayMode.Comfortable;
        public eToppings WrapToppings { get; set; } = eToppings.Mushrooms | eToppings.Olives;
        public eSeasons Seasons { get; set; } = eSeasons.Summer;
        public eToppings ChoicesToppings { get; set; } = eToppings.Cheese;
        public object ChoicesDisplayMode { get; set; } = eDisplayMode.Standard;

        /// <summary>An enum strip's value and its SelectedItems as one line, for the None and All demos.</summary>
        public string ValueText (object value, IList selected)
        {
            string items = (selected?.Count > 0) ? string.Join(", ", selected.Cast<object>()) : "nothing";
            return $"SelectedItem: {value ?? "null"}, SelectedItems: {items}";
        }

        public string DemoCode { get; } = @"<ajut:EnumToggleStrip SelectedItem=""{x:Bind DisplayMode, Mode=TwoWay}""/>
<ajut:EnumToggleStrip AllowMultiSelect=""True"" AllowNoSelection=""True""
                      SelectedItem=""{x:Bind Toppings, Mode=TwoWay}""/>
<ajut:EnumToggleStrip SelectedItem=""{x:Bind ExclusionPick, Mode=TwoWay}""/>
<ajut:EnumToggleStrip Orientation=""Vertical""
                      SelectedItem=""{x:Bind VerticalDisplayMode, Mode=TwoWay}""/>
<ajut:EnumToggleStrip AllowMultiSelect=""True"" AllowNoSelection=""True""
                      OverflowBehavior=""Wrap"" EnsureUniformSize=""True"" MaxWidth=""220""
                      SelectedItem=""{x:Bind WrapToppings, Mode=TwoWay}""/>

<!-- None and All: a [Flags] enum's own None and All are its choices; AddAll adds one where it declares none -->
<ajut:EnumToggleStrip AllowMultiSelect=""True"" SelectedItem=""{x:Bind Seasons, Mode=TwoWay}""/>
<ajut:EnumToggleStrip AllowMultiSelect=""True"" AllowNoSelection=""True"" AddAll=""True"" AllPlacement=""Last""
                      SelectedItem=""{x:Bind ChoicesToppings, Mode=TwoWay}""/>
<ajut:EnumToggleStrip AllowNoSelection=""True"" AddNone=""True""
                      SelectedItem=""{x:Bind ChoicesDisplayMode, Mode=TwoWay}""/>

[Flags]
public enum eSeasons { None = 0, Spring = 1 << 0, Summer = 1 << 1, Autumn = 1 << 2, Winter = 1 << 3, All = Spring | Summer | Autumn | Winter }

// The bound property picks the enum type, and the strip builds its options from it
public eDisplayMode DisplayMode { get; set; } = eDisplayMode.Standard;
public eToppings Toppings { get; set; } = eToppings.Cheese | eToppings.Pepperoni;
public eExclusionDemo ExclusionPick { get; set; } = eExclusionDemo.Visible1;
public eDisplayMode VerticalDisplayMode { get; set; } = eDisplayMode.Comfortable;
public eToppings WrapToppings { get; set; } = eToppings.Mushrooms | eToppings.Olives;

[Flags]
public enum eToppings { None = 0, Cheese = 1 << 0, Mushrooms = 1 << 1, Olives = 1 << 2, Pepperoni = 1 << 3, Pineapple = 1 << 4 }

public enum eExclusionDemo
{
    Visible1,
    [Browsable(false)] HiddenViaBrowsable,
    Visible2,
    [ExcludeFromSelection] HiddenViaAjutAttr,
    Visible3,
}";
    }
}
