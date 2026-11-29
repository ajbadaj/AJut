namespace TheAJutShowRoom.UI.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Windows;
    using System.Windows.Controls;
    using AJut;
    using AJut.Storage;
    using AJut.UX.PropertyInteraction;
    using DPUtils = AJut.UX.DPUtils<PropertyGridControlExample>;

    public partial class PropertyGridControlExample : UserControl
    {
        public PropertyGridControlExample ()
        {
            this.InitializeComponent();

            this.PropertyGridItems = new SelfAwarePropertyGridSource[]
            {
                new SelfAwarePropertyGridSource () { DogsName = "Wart", DogsAge = 18 },
                new SelfAwarePropertyGridSource () { DogsName = "Bandit", DogsAge = 7 },
                new SelfAwarePropertyGridSource () { DogsName = "Brosephina", DogsAge = 3 },
            };

            this.Loaded += this.OnLoaded;
            this.Unloaded += this.OnUnloaded;
        }

        // ------ Selection-surface tester wiring ------

        private void OnLoaded (object sender, RoutedEventArgs e)
        {
            this.PropGrid.SelectedSourceObjectChanged -= this.OnSelectedSourceObjectChanged;
            this.PropGrid.SelectedSourceObjectChanged += this.OnSelectedSourceObjectChanged;
            this.UpdateSelectedSourceReadout();
        }

        private void OnUnloaded (object sender, RoutedEventArgs e)
        {
            this.PropGrid.SelectedSourceObjectChanged -= this.OnSelectedSourceObjectChanged;
        }

        private void OnSelectedSourceObjectChanged (object sender, EventArgs e)
        {
            this.UpdateSelectedSourceReadout();
        }

        private void UpdateSelectedSourceReadout ()
        {
            object selected = this.PropGrid.SelectedSourceObject;
            this.SelectedSourceReadout.Text = selected?.ToString() ?? "(none)";
        }

        private void SelectRandomToy_OnClick (object sender, RoutedEventArgs e)
        {
            // Picks a Toys element off the currently-shown dog and selects its row by reference.
            // Works whether the Toys node is expanded or collapsed (collapsed -> expands + scrolls to it).
            if (this.PropGridSelectionOptions.SelectedItem is SelfAwarePropertyGridSource dog
                && dog.Toys.Count > 0)
            {
                DogToy toy = dog.Toys[App.kRNG.Next(0, dog.Toys.Count)];
                if (!this.PropGrid.TrySelectSourceObject(toy))
                {
                    this.SelectedSourceReadout.Text = $"(could not select {toy})";
                }
            }
        }

        private void ClearSelection_OnClick (object sender, RoutedEventArgs e)
        {
            this.PropGrid.SelectedTarget = null;
        }

        public static readonly DependencyProperty PropertyGridItemsProperty = DPUtils.Register(_ => _.PropertyGridItems);
        public SelfAwarePropertyGridSource[] PropertyGridItems
        {
            get => (SelfAwarePropertyGridSource[])this.GetValue(PropertyGridItemsProperty);
            set => this.SetValue(PropertyGridItemsProperty, value);
        }

        private void SetDogAge_OnClick (object sender, RoutedEventArgs e)
        {
            ((SelfAwarePropertyGridSource)((FrameworkElement)e.OriginalSource).DataContext).DogsAge = App.kRNG.Next(1, 18);
        }

        private void SetElevatedTopSpeed_OnClick (object sender, RoutedEventArgs e)
        {
            ((SelfAwarePropertyGridSource)((FrameworkElement)e.OriginalSource).DataContext).Stats.TopSpeed = App.kRNG.Next(5, 60);
        }
    }

    /// <summary>Sub-object with its own editable properties - shows up as an expandable node.</summary>
    public class DogOwner
    {
        public string? OwnerName { get; set; } = "Unknown Owner";
        [PGEditor("Number")]
        public int OwnerAge { get; set; } = 30;

        // Null to start, so the grid shows its "Not set" editor
        public float? OptionalWeight { get; set; }
    }

    /// <summary>List element with stable identity - the selection tester resolves a selected row (the
    /// element row or any of its sub-property rows) back to this exact instance via SelectedSourceObject.</summary>
    public class DogToy : NotifyPropertyChanged
    {
        private string m_name;
        public string Name
        {
            get => m_name;
            set => this.SetAndRaiseIfChanged(ref m_name, value);
        }

        private bool m_isSqueaky;
        public bool IsSqueaky
        {
            get => m_isSqueaky;
            set => this.SetAndRaiseIfChanged(ref m_isSqueaky, value);
        }

        public override string ToString () => this.Name ?? "(toy)";
    }

    /// <summary>Sub-object for testing elevated child property recache.</summary>
    public class DogStats : NotifyPropertyChanged
    {
        private int m_topSpeed = 25;

        [PGEditor("Number")]
        public int TopSpeed
        {
            get => m_topSpeed;
            set => this.SetAndRaiseIfChanged(ref m_topSpeed, value);
        }

        private string m_favoriteToy = "Ball";
        public string FavoriteToy
        {
            get => m_favoriteToy;
            set => this.SetAndRaiseIfChanged(ref m_favoriteToy, value);
        }
    }

    public class SelfAwarePropertyGridSource : NotifyPropertyChanged, IPropertyEditManager
    {
        private string m_dogsName = string.Empty;
        [PGEditor("Text")]
        [PGLabel("Name", "Shown on the dog's tag", IconSource = "Images/PenguinExample.png", IconMargin = 4)]
        [PGToolTip("The dog's call sign")]
        public string DogsName
        {
            get => m_dogsName;
            set => this.SetAndRaiseIfChanged(ref m_dogsName, value);
        }

        private int m_dogsAge;
        [PGEditor("Number")]
        [PGGroup("Stats")]
        [PGToolTip("In dog years", ShowName = false)]
        public int DogsAge
        {
            get => m_dogsAge;
            set => this.SetAndRaiseIfChanged(ref m_dogsAge, value);
        }

        /// <summary>Non-null sub-object - should appear as expandable in the PropertyGrid tree.</summary>
        [PGGroup("Stats")]
        public DogOwner Owner { get; set; } = new DogOwner();

        private string m_dogSaveFileLocation = string.Empty;
        [PGEditor("SavePath")]
        public string DogSaveFileLocation
        {
            get => m_dogSaveFileLocation;
            set => this.SetAndRaiseIfChanged(ref m_dogSaveFileLocation, value);
        }

        // ------ Standard date editors: no template registered here, the grid supplies both ------
        private DateTime m_birthday = DateTime.Today.AddYears(-3);
        [PGToolTip("Always a date: empty text is refused")]
        public DateTime Birthday
        {
            get => m_birthday;
            set => this.SetAndRaiseIfChanged(ref m_birthday, value);
        }

        // Null to start: the date editor takes the row whole and shows its own empty field, not the "Not set" cover
        private DateTime? m_nextVetVisit;
        [PGToolTip("Empty for no date. Type one (friday, +3d, in two weeks) or pick one")]
        public DateTime? NextVetVisit
        {
            get => m_nextVetVisit;
            set => this.SetAndRaiseIfChanged(ref m_nextVetVisit, value);
        }

        /// <summary>Elevated child property - inline editor for TopSpeed. Tests RecacheEditValue cascade.</summary>
        [PGElevateChildProperty(nameof(DogStats.TopSpeed))]
        [PGGroup("Stats")]
        public DogStats Stats { get; set; } = new DogStats();

        // ------ ShowIf demo: show full stats only when ShowDetails is checked ------
        public bool ShowDetails { get; set; } = true;

        private int m_dogsWeight = 50;

        [PGShowIf(nameof(ShowDetails))]
        [PGEditor("Number")]
        [PGGroup("Stats")]
        public int DogsWeight
        {
            get => m_dogsWeight;
            set => this.SetAndRaiseIfChanged(ref m_dogsWeight, value);
        }


        // ------ PGCoerce demo: age clamped to 0-30 ------
        private int m_coercedAge = 5;

        [PGCoerce(nameof(CoerceAge))]
        [PGEditor("Number")]
        [PGGroup("Stats")]
        public int CoercedAge
        {
            get => m_coercedAge;
            set => this.SetAndRaiseIfChanged(ref m_coercedAge, value);
        }

        private object CoerceAge (object value)
        {
            if (value is int i)
            {
                return System.Math.Clamp(i, 0, 30);
            }

            return value;
        }

        // ------ PGMemberOrder demo ------
        // Declared out of source order on purpose but tagged with [PGMemberOrder]. They render inside
        // the "PGMemberOrder Demo" group in order-value sequence (10, the button at 15, then 20),
        // proving a button interleaves between properties. The labels call out each expected slot.
        [PGMemberOrder(20)]
        [PGGroup("PGMemberOrder Demo")]
        [PGLabel("Third (order=20)")]
        public string MemberOrderThird { get; set; } = "third";

        [PGMemberOrder(15)]
        [PGGroup("PGMemberOrder Demo")]
        [PGButton("Button (order=15)")]
        public void MemberOrderDemoButton ()
        {
            string temp = this.MemberOrderFirst;
            this.MemberOrderFirst = this.MemberOrderThird;
            this.MemberOrderThird = temp;
            this.RaisePropertyChanged(nameof(MemberOrderFirst));
            this.RaisePropertyChanged(nameof(MemberOrderThird));
        }

        [PGMemberOrder(10)]
        [PGGroup("PGMemberOrder Demo")]
        [PGLabel("First (order=10)")]
        public string MemberOrderFirst { get; set; } = "first";

        // ------ PGButton demo ------
        [PGButton("Randomize Age")]
        public void RandomizeAge ()
        {
            this.DogsAge = App.kRNG.Next(1, 18);
            this.RaisePropertyChanged(nameof(DogsAge));
        }

        // ------ PGList demos ------

        // Complex-element list - each row is a DogToy with identity, so the selection tester can resolve
        // a selected element (or sub-property) row back to the instance and select it programmatically.
        // ElementDisplayMemberName fills each element row's otherwise-blank value column with the toy's Name.
        [PGList(ElementDisplayMemberName = nameof(DogToy.Name))]
        [PGGroup("Lists")]
        public List<DogToy> Toys { get; set; } = new List<DogToy>
        {
            new DogToy { Name = "Rope", IsSqueaky = false },
            new DogToy { Name = "Squeaky Bone", IsSqueaky = true },
            new DogToy { Name = "Tennis Ball", IsSqueaky = false },
        };

        [PGList]
        [PGGroup("Lists")]
        public List<string> Tags { get; set; } = new List<string> { "alpha", "beta", "gamma" };

        [PGList]
        [PGGroup("Lists")]
        public float[] Weights { get; set; } = new float[] { 1.0f, 2.5f, 0.8f };

        [PGList(AddMethodName = nameof(AddCustomItem), RemoveMethodName = nameof(RemoveCustomItem))]
        [PGGroup("Lists")]
        public List<string> CustomListMethods { get; set; } = new List<string> { "custom-a", "custom-b" };

        private void AddCustomItem ()
        {
            this.CustomListMethods.Add($"custom-{this.CustomListMethods.Count}");
        }

        private void RemoveCustomItem (int index)
        {
            if (index >= 0 && index < this.CustomListMethods.Count)
            {
                this.CustomListMethods.RemoveAt(index);
            }
        }

        public IEnumerable<PropertyEditTarget> GenerateEditTargets ()
        {
            foreach (var p in PropertyEditTarget.GenerateForPropertiesOf(this))
            {
                yield return p;
            }

            yield return new PropertyEditTarget("Name Alias", () => this.DogsName, (v) => this.DogsName = (string)v) { Editor = "Text", ToolTip = "Manually-built target with a hand-set tooltip", AdditionalEvalTargets = new[] { nameof(DogsName) } };
        }
    }
}
