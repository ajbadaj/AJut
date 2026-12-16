namespace TheAJutShowRoom.UI.Controls
{
    using System;
    using System.ComponentModel;
    using AJut;

    public enum eDisplayMode
    {
        Compact,
        Standard,
        Comfortable,
        Wide,
    }

    [Flags]
    public enum eToppings
    {
        None        = 0,
        Cheese      = 1 << 0,
        Mushrooms   = 1 << 1,
        Olives      = 1 << 2,
        Pepperoni   = 1 << 3,
        Pineapple   = 1 << 4,
    }

    [Flags]
    public enum eSeasons
    {
        None = 0,
        Spring = 1 << 0,
        Summer = 1 << 1,
        Autumn = 1 << 2,
        Winter = 1 << 3,
        All = Spring | Summer | Autumn | Winter,
    }

    public enum eExclusionDemo
    {
        Visible1,
        [Browsable(false)]
        HiddenViaBrowsable,
        Visible2,
        [ExcludeFromSelection]
        HiddenViaAjutAttr,
        Visible3,
    }
}
