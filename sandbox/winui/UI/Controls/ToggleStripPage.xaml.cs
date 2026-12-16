namespace AJutShowRoomWinUI.UI.Controls
{
    using System.Collections;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;
    using AJut.UX.Controls;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;

    /// <summary>
    /// The stock ToggleStrip demos: single, multi, allow-none, uniform sizing, the overflow behaviors, a custom corner
    /// radius, None and All choices, the same again laid out vertically, and a SelectionChanged log that shows who made
    /// each change.
    /// </summary>
    public sealed partial class ToggleStripPage : Page
    {
        // ===========[ Setup/Construction/Teardown ]==============================
        public ToggleStripPage ()
        {
            this.InitializeComponent();

            // ToggleStrip demo items
            this.ToggleStripSingle.ItemsSource = new[] { "Option A", "Option B", "Option C" };
            this.ToggleStripMulti.ItemsSource = new[] { "Bold", "Italic", "Underline", "Strikethrough" };
            this.ToggleStripFreeform.ItemsSource = new[] { "First", "Second", "Third" };
            this.ToggleStripCustom.ItemsSource = new[] { "Red", "Green", "Blue" };
            this.ToggleStripUniform.ItemsSource = new[] { "S", "Medium", "Extra Large" };
            this.ToggleStripOverflow.ItemsSource = new[] { "One", "Two", "Three", "Four", "Five", "Six", "Seven" };
            this.ToggleStripOverflowContentSized.ItemsSource = new[] { "One", "Two", "Three", "Four", "Five", "Six", "Seven" };
            this.ToggleStripWrap.ItemsSource = new[] { "One", "Two", "Three", "Four", "Five", "Six", "Seven" };
            this.ToggleStripScroll.ItemsSource = new[] { "One", "Two", "Three", "Four", "Five", "Six", "Seven" };
            this.ToggleStripDisabled.ItemsSource = new[] { "Selected", "Not selected", "Neither" };
            this.ToggleStripDisabledScroll.ItemsSource = new[] { "One", "Two", "Three", "Four", "Five", "Six", "Seven" };

            // None and All demo items
            this.ToggleStripChoices.ItemsSource = new[] { "Red", "Green", "Blue" };
            this.ToggleStripChoicesLast.ItemsSource = new[] { "Red", "Green", "Blue" };
            this.ToggleStripChoicesSingle.ItemsSource = new[] { "Red", "Green", "Blue" };

            // Vertical demo items: the uniform one mixes line counts so the even heights show
            this.ToggleStripVertical.ItemsSource = new[] { "Top", "Middle", "Bottom" };
            this.ToggleStripVerticalUniform.ItemsSource = new[] { "One line", "Two\nlines", "Three" };
            this.ToggleStripVerticalClip.ItemsSource = new[] { "One", "Two", "Three", "Four", "Five", "Six", "Seven" };
            this.ToggleStripVerticalOverflow.ItemsSource = new[] { "One", "Two", "Three", "Four", "Five", "Six", "Seven" };
            this.ToggleStripVerticalWrap.ItemsSource = new[] { "One", "Two", "Three", "Four", "Five", "Six", "Seven" };
            this.ToggleStripVerticalScroll.ItemsSource = new[] { "One", "Two", "Three", "Four", "Five", "Six", "Seven" };
            this.ToggleStripVerticalSwitched.ItemsSource = new[] { "One", "Two", "Three", "Four", "Five", "Six", "Seven" };

            // Who made the change: the strip selects its first choice as the items arrive, the log's first change from code
            this.ToggleStripUserChange.SetItemsSource(BuildUserChangeChoices());
        }

        // ===========[ Properties ]===============================================
        /// <summary>
        /// One line per SelectionChanged from the who-made-the-change strip, newest first.
        /// </summary>
        public ObservableCollection<string> SelectionLog { get; } = new ObservableCollection<string>();

        public string DemoCode { get; } = @"<ajut:ToggleStrip x:Name=""ToggleStripSingle""/>
<ajut:ToggleStrip x:Name=""ToggleStripMulti"" AllowMultiSelect=""True""/>
<ajut:ToggleStrip x:Name=""ToggleStripFreeform"" AllowNoSelection=""True""/>
<ajut:ToggleStrip x:Name=""ToggleStripUniform"" EnsureUniformSize=""True""/>
<ajut:ToggleStrip x:Name=""ToggleStripOverflow"" Width=""220"" OverflowBehavior=""OverflowPopup""/>
<ajut:ToggleStrip x:Name=""ToggleStripOverflowContentSized"" OverflowBehavior=""OverflowPopup""/>
<ajut:ToggleStrip x:Name=""ToggleStripWrap"" MaxWidth=""220"" AllowMultiSelect=""True"" OverflowBehavior=""Wrap""/>
<ajut:ToggleStrip x:Name=""ToggleStripScroll"" Width=""220"" OverflowBehavior=""Scroll""/>
<ajut:ToggleStrip x:Name=""ToggleStripCustom"" CornerRadius=""15""/>

<!-- None and All: AddNone needs AllowNoSelection, AddAll needs AllowMultiSelect. Read the selection from SelectedItems:
     while All is lit, the items show unlit though every one is selected -->
<ajut:ToggleStrip x:Name=""ToggleStripChoices"" AllowMultiSelect=""True"" AllowNoSelection=""True""
                  AddNone=""True"" AddAll=""True""/>
<ajut:ToggleStrip x:Name=""ToggleStripChoicesLast"" AllowMultiSelect=""True"" AllowNoSelection=""True""
                  AddNone=""True"" AddAll=""True"" NonePlacement=""Last"" AllPlacement=""Last""
                  NoneLabel=""Nothing"" AllLabel=""Everything""/>

<!-- Vertical: overflow and scrolling work along the height, so the constrained strips get a Height -->
<ajut:ToggleStrip x:Name=""ToggleStripVertical"" Orientation=""Vertical""/>
<ajut:ToggleStrip x:Name=""ToggleStripVerticalUniform"" Orientation=""Vertical"" EnsureUniformSize=""True""/>
<ajut:ToggleStrip x:Name=""ToggleStripVerticalClip"" Orientation=""Vertical"" Height=""120""/>
<ajut:ToggleStrip x:Name=""ToggleStripVerticalOverflow"" Orientation=""Vertical"" Height=""120"" OverflowBehavior=""OverflowPopup""/>
<ajut:ToggleStrip x:Name=""ToggleStripVerticalWrap"" Orientation=""Vertical"" MaxHeight=""120"" OverflowBehavior=""Wrap""/>
<ajut:ToggleStrip x:Name=""ToggleStripVerticalScroll"" Orientation=""Vertical"" Height=""120"" OverflowBehavior=""Scroll""/>

<!-- Who made the change: IsUserChange is true for a click or tap, false for a selection set from code or an ItemsSource swap -->
<ajut:ToggleStrip x:Name=""ToggleStripUserChange"" AllowMultiSelect=""True"" DisplayPropertyPath=""Name""
                  SelectionChanged=""ToggleStripUserChange_OnSelectionChanged""/>

// Code-behind: the strips take any IEnumerable as ItemsSource
this.ToggleStripSingle.ItemsSource = new[] { ""Option A"", ""Option B"", ""Option C"" };
this.ToggleStripMulti.ItemsSource = new[] { ""Bold"", ""Italic"", ""Underline"", ""Strikethrough"" };
this.ToggleStripVerticalUniform.ItemsSource = new[] { ""One line"", ""Two\nlines"", ""Three"" };

// Who made the change: log each change, and tell a restore from code apart from the user's own pick
private void ToggleStripUserChange_OnSelectionChanged (object sender, ToggleStrip.ToggleStripSelectionChangedEventArgs e)
{
    string selected = string.Join("", "", e.CurrentSelection.OfType<UserChangeChoice>().Select(choice => choice.Name));
    this.SelectionLog.Insert(0, $""IsUserChange: {e.IsUserChange}, selected: {selected}"");
}

// Rebuilt with fresh choices, the strip selects its first; the earlier selection is put back from code
List<string> selectedNames = this.ToggleStripUserChange.SelectedItems.OfType<UserChangeChoice>().Select(choice => choice.Name).ToList();
List<UserChangeChoice> freshChoices = BuildUserChangeChoices();
this.ToggleStripUserChange.SetItemsSource(freshChoices);
this.ToggleStripUserChange.SelectedItems = freshChoices.Where(choice => selectedNames.Contains(choice.Name)).ToList();";

        // ===========[ Public Interface Methods ]=================================
        /// <summary>A strip's SelectedItems as one line, for the None and All demos; x:Bind calls it again as the list changes.</summary>
        public string SelectionText (IList selected)
        {
            string items = (selected?.Count > 0) ? string.Join(", ", selected.Cast<object>()) : "nothing";
            return $"SelectedItems: {items}";
        }

        // ===========[ Helper Methods ]===========================================
        private void ToggleStripUserChange_OnSelectionChanged (object sender, ToggleStrip.ToggleStripSelectionChangedEventArgs e)
        {
            string selected = string.Join(", ", e.CurrentSelection.OfType<UserChangeChoice>().Select(choice => choice.Name));
            this.SelectionLog.Insert(0, $"{this.SelectionLog.Count + 1}. IsUserChange: {e.IsUserChange}, selected: {selected}");
        }

        private void UserChangeSetFromCode_OnClick (object sender, RoutedEventArgs e)
        {
            this.ToggleStripUserChange.SelectedItems = this.ToggleStripUserChange.ItemsSource
                .OfType<UserChangeChoice>()
                .Where(choice => (choice.Name == "Two") || (choice.Name == "Four"))
                .ToList();
        }

        private void UserChangeRebuild_OnClick (object sender, RoutedEventArgs e)
        {
            // 1. Note what is selected by name: the fresh choices are new objects, so the old ones won't match them
            List<string> selectedNames = this.ToggleStripUserChange.SelectedItems
                .OfType<UserChangeChoice>()
                .Select(choice => choice.Name)
                .ToList();

            // 2. Hand the strip fresh choices, as a view that rebuilds its strip would. The old selection names none of
            //    them, so the strip selects its first choice, and logs that as a change from code
            List<UserChangeChoice> freshChoices = BuildUserChangeChoices();
            this.ToggleStripUserChange.SetItemsSource(freshChoices);

            // 3. Put the earlier selection back from code, which logs as a change from code too (or nothing, when the
            //    earlier selection was the first choice alone)
            this.ToggleStripUserChange.SelectedItems = freshChoices
                .Where(choice => selectedNames.Contains(choice.Name))
                .ToList();
        }

        private static List<UserChangeChoice> BuildUserChangeChoices ()
        {
            string[] names = { "One", "Two", "Three", "Four", "Five" };
            return names.Select(name => new UserChangeChoice(name)).ToList();
        }

        // ===========[ Subclasses/structs ]=======================================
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
