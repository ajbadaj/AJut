namespace AJut.UX.Controls
{
    using System;
    using System.Collections;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Diagnostics.CodeAnalysis;
    using System.Reflection;
    using System.Runtime.CompilerServices;

    /// <summary>
    /// One option in a toggle strip: the data it stands for, the name it shows, and whether it is lit. Setting
    /// <see cref="IsSelected"/> runs the strip's selection rules through the collection the item is in: a single-select
    /// strip deselects the others, and deselecting the last selected item is refused unless the strip allows no
    /// selection. An item can also be the strip's None or All choice (<see cref="Choice"/>).
    /// </summary>
    public class ToggleStripItem : INotifyPropertyChanged
    {
        // Each data type and display path already logged as naming no property, so each is logged once
        private static readonly ConcurrentDictionary<string, byte> g_unresolvedPathsLogged = new ConcurrentDictionary<string, byte>();

        private string? m_name;
        private bool m_isSelected;
        private int m_itemIndex;
        private bool m_hasDefaultName;
        private bool m_isFirstItem;
        private bool m_isLastItem;
        private eToggleStripChoice m_choice;
        private IToggleStripItemList? m_list;

        // ===========[ Setup/Construction/Teardown ]===================================
        /// <summary>Makes the item for <paramref name="data"/>, named the way <paramref name="host"/> says; <paramref name="index"/> is -1 when not known yet.</summary>
        public ToggleStripItem (IToggleStripHost host, object data, int index)
        {
            this.Host = host;
            this.Data = data;
            m_itemIndex = index;
            if (data is ToggleStripAddedChoiceData added)
            {
                m_choice = added.Choice;
            }

            this.ResetName();
        }

        // ===========[ Events ]===================================
        public event PropertyChangedEventHandler? PropertyChanged;

        // ===========[ Properties ]===================================
        /// <summary>The source object this item stands for.</summary>
        public object Data { get; }

        /// <summary>The strip this item belongs to.</summary>
        public IToggleStripHost Host { get; }

        /// <summary>The item's position in its collection; -1 until it is in one.</summary>
        public int ItemIndex
        {
            get => m_itemIndex;
            internal set
            {
                if (this.SetAndRaiseIfChanged(ref m_itemIndex, value))
                {
                    this.IsFirstItem = (m_itemIndex == 0);
                    this.IsLastItem = m_list?.IsLast(this) ?? false;
                    if (m_hasDefaultName)
                    {
                        this.ResetNameWithDefault();
                    }
                }
            }
        }

        /// <summary>The name the strip shows for this item.</summary>
        public string? Name
        {
            get => m_name;
            set => this.SetAndRaiseIfChanged(ref m_name, value);
        }

        /// <summary>
        /// Whether the item is selected, or for a None or All choice, whether it is lit. A deselect the strip does not allow
        /// (the last selected item, with no selection disallowed, or a lit None or All, which changes only with the
        /// selection) is refused, and PropertyChanged(IsSelected) is raised anyway: every toolkit's toggle has already
        /// flipped its own state by the time the edit reaches here, and it flips back when it hears the value again.
        /// </summary>
        public bool IsSelected
        {
            get => m_isSelected;
            set
            {
                if (!value && (m_list != null) && !m_list.CanBeDeselected(this))
                {
                    // Deselect rejected - raise PropertyChanged to revert the view's toggle
                    this.RaisePropertyChanged(nameof(IsSelected));
                    m_list.HandlePickedWhileLit(this);
                    return;
                }

                if (this.SetAndRaiseIfChanged(ref m_isSelected, value))
                {
                    if (value)
                    {
                        m_list?.HandleWasSelected(this);
                    }
                    else
                    {
                        m_list?.HandleWasDeselected(this);
                    }
                }
                else if (value)
                {
                    m_list?.HandlePickedWhileLit(this);
                }
            }
        }

        /// <summary>
        /// Whether this item is one of the strip's values, its None choice, or its All choice. A choice is either one the
        /// strip added (<see cref="IsAddedChoice"/>) or a [Flags] enum's own zero member or member for every shown flag.
        /// </summary>
        public eToggleStripChoice Choice
        {
            get => m_choice;
            internal set => this.SetAndRaiseIfChanged(ref m_choice, value);
        }

        /// <summary>
        /// True for a None or All choice the strip added (AddNone, AddAll), which stands for no data of the consumer's.
        /// It shows its label as plain text, never through the strip's item template or display path.
        /// </summary>
        public bool IsAddedChoice => this.Data is ToggleStripAddedChoiceData;

        /// <summary>True for the first item in the strip.</summary>
        public bool IsFirstItem
        {
            get => m_isFirstItem;
            private set => this.SetAndRaiseIfChanged(ref m_isFirstItem, value);
        }

        /// <summary>True for the last item in the strip.</summary>
        public bool IsLastItem
        {
            get => m_isLastItem;
            private set => this.SetAndRaiseIfChanged(ref m_isLastItem, value);
        }

        // The collection the item is in, for the shared rules that work on a whole strip from one of its items.
        internal IToggleStripItemList? List => m_list;

        // ===========[ Public Interface Methods ]===================================
        internal void AttachTo (IToggleStripItemList list)
        {
            m_list = list;
        }

        // Re-evaluates the index, first and last flags even when the index itself did not change: adding an item after
        // this one keeps this one's index but takes its last-item flag away.
        internal void EvaluateOrder ()
        {
            m_itemIndex = -1;
            this.ItemIndex = m_list?.IndexOf(this) ?? -1;
        }

        // Names the item from the host's selector, else its display property path, else the data itself. An added choice is
        // named by its label, before any of those, since its data is not the consumer's.
        internal void ResetName ()
        {
            if (this.Data is ToggleStripAddedChoiceData added)
            {
                this.Name = added.Choice == eToggleStripChoice.None ? this.Host.NoneLabel : this.Host.AllLabel;
                m_hasDefaultName = false;
                return;
            }

            Func<object, string?>? selector = this.Host.ItemNameSelector;
            if (selector != null)
            {
                string? selected = selector(this.Data);
                if (selected != null)
                {
                    this.Name = selected;
                    m_hasDefaultName = false;
                    return;
                }
            }

            string? displayPropertyPath = this.Host.DisplayPropertyPath;
            if ((displayPropertyPath?.Length > 0) && (this.Data != null))
            {
                try
                {
                    string? resolved = ReadDisplayProperty(this.Data, displayPropertyPath);
                    if (resolved != null)
                    {
                        this.Name = resolved;
                        m_hasDefaultName = false;
                        return;
                    }
                }
                catch (Exception ex) when ((ex is AmbiguousMatchException) || (ex is TargetInvocationException) || (ex is TargetParameterCountException) || (ex is MethodAccessException))
                {
                    // The path names a property that cannot be read on this data (ambiguous, an indexer, inaccessible, or
                    // its getter threw). The item is still named, from the data itself.
                    Logger.LogError($"[ToggleStrip] Could not read '{displayPropertyPath}' from a {this.Data?.GetType().Name} to name its item, so it is named from the data instead", ex);
                }
            }

            this.ResetNameWithDefault();
        }

        // Sets the selection with none of the strip's rules, for a collection that has already worked out the whole change
        // and reports it once itself. The view still hears of it.
        internal void SetSelectionQuietly (bool isSelected)
        {
            if (m_isSelected != isSelected)
            {
                m_isSelected = isSelected;
                this.RaisePropertyChanged(nameof(IsSelected));
            }
        }

        // ===========[ Helper Methods ]===================================
        /// <summary>Sets <paramref name="field"/> and raises PropertyChanged when the value changed; for a toolkit's item type to add properties of its own.</summary>
        /// <returns>True when the value changed.</returns>
        protected bool SetAndRaiseIfChanged<T> (ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
            {
                return false;
            }

            field = value;
            this.RaisePropertyChanged(propertyName);
            return true;
        }

        /// <summary>Raises PropertyChanged for <paramref name="propertyName"/>.</summary>
        protected void RaisePropertyChanged (string? propertyName)
            => this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

        /// <summary>
        /// The text of the public property <paramref name="path"/> names on <paramref name="data"/>, or null when it reads null
        /// or <paramref name="data"/> has no such property, which is logged once for each type and path
        /// </summary>
        [UnconditionalSuppressMessage("Trimming", "IL2075",
            Justification = "DisplayPropertyPath names a property of the item's data, whose type is only known at runtime. A trimmed app gives the strip its items through SetItemsSource<T>, which keeps T's public properties, names them with IToggleStripHost.ItemNameSelector, or keeps the property with DynamicDependency; without any of these, a removed property leaves the item named from its data, as no path does.")]
        private static string? ReadDisplayProperty (object data, string path)
        {
            // DisplayPropertyPath names a property by a string, on data whose type is only known at runtime, so reading it
            //  takes reflection the trimmer can't follow. An app that trims can lose a property nothing else reads, and the
            //  item is then named from its data, the same as with no path at all. Each strip's SetItemsSource<T> covers the
            //  common case: its type parameter carries [DynamicallyAccessedMembers(PublicProperties)], so the trimmer keeps
            //  the item type's public properties from the call. ItemNameSelector reads the name in code the trimmer sees, for
            //  a strip that can't name its item type. Otherwise the property is kept with
            //  [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties, typeof(...))].
            Type dataType = data.GetType();
            PropertyInfo? property = dataType.GetProperty(path);
            if (property == null)
            {
                if (g_unresolvedPathsLogged.TryAdd($"{dataType.FullName}.{path}", 0))
                {
                    Logger.LogError($"[ToggleStrip] '{path}' names no public property on {dataType.FullName}, so its items are named from their data. In an app that trims, a property only DisplayPropertyPath reads can be removed: give the strip its items with SetItemsSource<T>, which keeps T's public properties, or set ItemNameSelector to name items without reflection.");
                }

                return null;
            }

            return property.GetValue(data)?.ToString();
        }

        private void ResetNameWithDefault ()
        {
            // Use Data.ToString() when it is meaningfully overridden (i.e. not
            // just the default type-name). Works naturally for strings, enums,
            // and value types. Falls back to positional label otherwise.
            string? fromData = this.Data?.ToString();
            bool usable = fromData != null && fromData != this.Data!.GetType().FullName;
            this.Name = usable ? fromData : $"Item {m_itemIndex}";
            m_hasDefaultName = !usable;
        }
    }

    /// <summary>What an item reaches in the collection it belongs to, without knowing the collection's item type.</summary>
    internal interface IToggleStripItemList
    {
        bool CanBeDeselected (ToggleStripItem item);

        void HandleWasSelected (ToggleStripItem newlySelected);

        void HandleWasDeselected (ToggleStripItem deselected);

        /// <summary>
        /// Called when an item that is already lit is picked: a click whose deselect is refused, or a select. That only changes
        /// something when the strip lit the item in place of a selection it is waiting for.
        /// </summary>
        void HandlePickedWhileLit (ToggleStripItem lit);

        int IndexOf (ToggleStripItem item);

        bool IsLast (ToggleStripItem item);

        bool SelectOnly (IEnumerable? data);

        IList CaptureSelection ();
    }

    /// <summary>
    /// The data of a None or All choice a toggle strip adds. It is the strip's own, never the consumer's, so it matches no
    /// source item and never appears in a selection.
    /// </summary>
    internal sealed record ToggleStripAddedChoiceData (eToggleStripChoice Choice)
    {
        public override string ToString () => this.Choice.ToString();
    }
}
