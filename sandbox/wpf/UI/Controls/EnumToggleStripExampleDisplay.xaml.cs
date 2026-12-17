namespace TheAJutShowRoom.UI.Controls
{
    using System.Windows;
    using System.Windows.Controls;

    using DPUtils = AJut.UX.DPUtils<EnumToggleStripExampleDisplay>;

    public partial class EnumToggleStripExampleDisplay : UserControl
    {
        public EnumToggleStripExampleDisplay ()
        {
            this.InitializeComponent();
        }

        public static readonly DependencyProperty DisplayModeProperty = DPUtils.Register(_ => _.DisplayMode, eDisplayMode.Standard);
        public eDisplayMode DisplayMode
        {
            get => (eDisplayMode)this.GetValue(DisplayModeProperty);
            set => this.SetValue(DisplayModeProperty, value);
        }

        public static readonly DependencyProperty ToppingsProperty = DPUtils.Register(_ => _.Toppings, eToppings.Cheese | eToppings.Pepperoni);
        public eToppings Toppings
        {
            get => (eToppings)this.GetValue(ToppingsProperty);
            set => this.SetValue(ToppingsProperty, value);
        }

        public static readonly DependencyProperty WrapToppingsProperty = DPUtils.Register(_ => _.WrapToppings, eToppings.Mushrooms | eToppings.Olives);
        public eToppings WrapToppings
        {
            get => (eToppings)this.GetValue(WrapToppingsProperty);
            set => this.SetValue(WrapToppingsProperty, value);
        }

        public static readonly DependencyProperty SeasonsProperty = DPUtils.Register(_ => _.Seasons, eSeasons.Summer);
        public eSeasons Seasons
        {
            get => (eSeasons)this.GetValue(SeasonsProperty);
            set => this.SetValue(SeasonsProperty, value);
        }

        public static readonly DependencyProperty ChoicesToppingsProperty = DPUtils.Register(_ => _.ChoicesToppings, eToppings.Cheese);
        public eToppings ChoicesToppings
        {
            get => (eToppings)this.GetValue(ChoicesToppingsProperty);
            set => this.SetValue(ChoicesToppingsProperty, value);
        }

        // An object, not an eDisplayMode: picking None leaves the strip's SelectedItem null
        public static readonly DependencyProperty ChoicesDisplayModeProperty = DPUtils.Register(_ => _.ChoicesDisplayMode, (object)eDisplayMode.Standard);
        public object ChoicesDisplayMode
        {
            get => this.GetValue(ChoicesDisplayModeProperty);
            set => this.SetValue(ChoicesDisplayModeProperty, value);
        }

        public static readonly DependencyProperty ExclusionPickProperty = DPUtils.Register(_ => _.ExclusionPick, eExclusionDemo.Visible1);
        public eExclusionDemo ExclusionPick
        {
            get => (eExclusionDemo)this.GetValue(ExclusionPickProperty);
            set => this.SetValue(ExclusionPickProperty, value);
        }
    }
}
