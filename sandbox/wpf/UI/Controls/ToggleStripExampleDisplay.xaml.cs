namespace TheAJutShowRoom.UI.Controls
{
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;
    using System.Windows;
    using System.Windows.Controls;
    using AJut.UX.Controls;
    using DPUtils = AJut.UX.DPUtils<ToggleStripExampleDisplay>;

    public partial class ToggleStripExampleDisplay : UserControl
    {
        private int m_addedItemCounter;
        private int m_selectionChangedReproCount;
        public ToggleStripExampleDisplay()
        {
            this.ZeroToggleElementsSource = new ObservableCollection<string>();
            this.InitializeComponent();

            // Set here rather than bound: the strip sits in a BumpStack, which holds it outside this page's logical tree,
            // so a binding from it back to this page finds nothing
            this.EmptyStrip.ItemsSource = this.ZeroToggleElementsSource;

            // Who made the change: the log is set from code for the same reason, and the strip selects its first choice as
            // the items arrive, the log's first change from code
            this.UserChangeLog.ItemsSource = this.SelectionLog;
            this.UserChangeStrip.SetItemsSource(BuildUserChangeChoices());
        }


        public ObservableCollection<string> ZeroToggleElementsSource { get; }

        /// <summary>
        /// One line per SelectionChanged from the who-made-the-change strip, newest first.
        /// </summary>
        public ObservableCollection<string> SelectionLog { get; } = new ObservableCollection<string>();

        public string ToggleStripExample { get; } = @"<ajut:ToggleStrip Margin=""0,0,0,5"">
    <ajut:ToggleStrip.ItemsSource>
        <x:Array Type=""{x:Type sys:String}"">
            <sys:String>Plain</sys:String>
            <sys:String>Toggle</sys:String>
            <sys:String>Strip</sys:String>
            <sys:String>No</sys:String>
            <sys:String>Formatting</sys:String>
        </x:Array>
    </ajut:ToggleStrip.ItemsSource>
</ajut:ToggleStrip>";

        private void AddItemToZeroToggle_OnClick (object sender, System.Windows.RoutedEventArgs e)
        {
            this.ZeroToggleElementsSource.Add($"item #{++m_addedItemCounter}");
        }

        private void ClearItemsFromZeroToggle_OnClick (object sender, System.Windows.RoutedEventArgs e)
        {
            this.ZeroToggleElementsSource.Clear();
        }

        private void OnSelectionChangedRepro (object sender, AJut.UX.Controls.ToggleStrip.ToggleStripSelectionChangedEventArgs e)
        {
            ++m_selectionChangedReproCount;
            string current = string.Join(", ", e.CurrentSelection.OfType<object>());
            this.SelectionChangedReproStatus.Text = $"SelectionChanged fired {m_selectionChangedReproCount} times - current: [{current}]";
        }

        private void UserChangeStrip_OnSelectionChanged (object sender, ToggleStrip.ToggleStripSelectionChangedEventArgs e)
        {
            string selected = string.Join(", ", e.CurrentSelection.OfType<UserChangeChoice>().Select(choice => choice.Name));
            this.SelectionLog.Insert(0, $"{this.SelectionLog.Count + 1}. IsUserChange: {e.IsUserChange}, selected: {selected}");
        }

        private void UserChangeSetFromCode_OnClick (object sender, RoutedEventArgs e)
        {
            this.UserChangeStrip.SelectedItems = this.UserChangeStrip.ItemsSource
                .OfType<UserChangeChoice>()
                .Where(choice => (choice.Name == "Two") || (choice.Name == "Four"))
                .ToList();
        }

        private void UserChangeRebuild_OnClick (object sender, RoutedEventArgs e)
        {
            // 1. Note what is selected by name: the fresh choices are new objects, so the old ones won't match them
            List<string> selectedNames = this.UserChangeStrip.SelectedItems
                .OfType<UserChangeChoice>()
                .Select(choice => choice.Name)
                .ToList();

            // 2. Hand the strip fresh choices, as a view that rebuilds its strip would. The old selection names none of
            //    them, so the strip selects its first choice, and logs that as a change from code
            List<UserChangeChoice> freshChoices = BuildUserChangeChoices();
            this.UserChangeStrip.SetItemsSource(freshChoices);

            // 3. Put the earlier selection back from code, which logs as a change from code too (or nothing, when the
            //    earlier selection was the first choice alone)
            this.UserChangeStrip.SelectedItems = freshChoices
                .Where(choice => selectedNames.Contains(choice.Name))
                .ToList();
        }

        private static List<UserChangeChoice> BuildUserChangeChoices ()
        {
            string[] names = { "One", "Two", "Three", "Four", "Five" };
            return names.Select(name => new UserChangeChoice(name)).ToList();
        }

        /// <summary>
        /// A choice in the who-made-the-change strip. A class, not a record, so it compares by reference and each rebuild's
        /// choices are new data that the earlier selection does not name.
        /// </summary>
        public sealed class UserChangeChoice
        {
            public UserChangeChoice (string name)
            {
                this.Name = name;
            }

            public string Name { get; }
        }
    }
}
