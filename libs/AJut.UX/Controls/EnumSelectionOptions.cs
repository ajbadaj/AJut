namespace AJut.UX.Controls
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Diagnostics.CodeAnalysis;
    using System.Linq;
    using System.Reflection;

    /// <summary>
    /// The options an enum picker (EnumToggleStrip, EnumComboBox) offers, and the [Flags] arithmetic a multi-select one
    /// needs, the same on every UI toolkit.
    /// </summary>
    public static class EnumSelectionOptions
    {
        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// The values of <paramref name="enumType"/> a picker offers, in declaration order. A value is left out when it is
        /// marked [Browsable(false)] (System.ComponentModel) or [ExcludeFromSelection] (AJut).
        /// </summary>
        public static IEnumerable<Enum> GetSelectableValues ([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicFields)] Type enumType)
        {
            foreach (FieldInfo field in enumType.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                Enum value = (Enum)field.GetValue(null)!;

                BrowsableAttribute? browsable = field.GetCustomAttribute<BrowsableAttribute>(false);
                if ((browsable != null) && !browsable.Browsable)
                {
                    continue;
                }

                if (field.IsDefined(typeof(ExcludeFromSelectionAttribute), false))
                {
                    continue;
                }

                yield return value;
            }
        }

        /// <summary>The label a picker shows for <paramref name="value"/>.</summary>
        public static string GetDisplayName (object value) => value.ToString() ?? string.Empty;

        /// <summary>True when <paramref name="enumType"/> is a [Flags] enum, whose values a multi-select picker combines.</summary>
        public static bool IsFlags (Type enumType) => enumType.IsTaggedWithAttribute<FlagsAttribute>();

        /// <summary>The [Flags] value with every one of <paramref name="values"/> set, as a value of <paramref name="enumType"/>.</summary>
        public static Enum CombineFlags (Type enumType, IEnumerable values)
        {
            long combined = 0;
            foreach (object value in values)
            {
                combined |= Convert.ToInt64(value);
            }

            return (Enum)Enum.ToObject(enumType, combined);
        }

        /// <summary>
        /// True when <paramref name="flag"/> is fully set in <paramref name="combined"/>. A zero flag (a None value) is
        /// in every value, so it only counts as set when <paramref name="combined"/> is zero too.
        /// </summary>
        public static bool IsFlagSelected (Enum combined, object flag)
        {
            long bits = Convert.ToInt64(flag);
            long combinedBits = Convert.ToInt64(combined);
            return (bits == 0) ? (combinedBits == 0) : ((combinedBits & bits) == bits);
        }

        /// <summary>
        /// Whether <paramref name="data"/> is one of a strip's values, or a [Flags] enum's own None or All choice. A
        /// [Flags] enum's zero member is its None choice. On a multi-select strip, a member equal to every other shown
        /// value combined is its All choice (a composite of only some flags, such as ReadWrite = Read | Write beside
        /// Execute, stays a value). Anything else, a plain enum's None included, is a value.
        /// </summary>
        /// <param name="data">The item's data.</param>
        /// <param name="shownData">The data of every item the strip shows from its source.</param>
        /// <param name="allowMultiSelect">Whether the strip is multi-select; a single-select strip's All member is a value.</param>
        public static eToggleStripChoice DeclaredChoiceOf (object data, IEnumerable shownData, bool allowMultiSelect)
        {
            if ((data is not Enum value) || !IsFlags(value.GetType()))
            {
                return eToggleStripChoice.Item;
            }

            long bits = Convert.ToInt64(value);
            if (bits == 0)
            {
                return eToggleStripChoice.None;
            }

            if (!allowMultiSelect)
            {
                return eToggleStripChoice.Item;
            }

            long others = 0;
            foreach (object shown in shownData)
            {
                if ((shown is Enum shownValue) && (shownValue.GetType() == value.GetType()) && !shownValue.Equals(value))
                {
                    others |= Convert.ToInt64(shownValue);
                }
            }

            return others == bits ? eToggleStripChoice.All : eToggleStripChoice.Item;
        }

        /// <summary>
        /// Brings an enum strip's items in line with <paramref name="value"/>, as one change through the strip's own
        /// selection rules (so its None and All choices light for what the value means). On a multi-select strip over a
        /// [Flags] enum, every shown flag set in the value is selected and the rest deselected: zero selects nothing, and
        /// every flag shows All where the strip has one. On a single-select strip the value is the item selected, or
        /// nothing when the strip has no item for it. A multi-select strip over a plain enum keeps whatever else was
        /// selected, since one value only says what to add.
        /// </summary>
        public static void ApplyValueToItems (IEnumerable<ToggleStripItem> items, Enum value, bool allowMultiSelect)
        {
            IToggleStripItemList? list = (items as IToggleStripItemList) ?? items.FirstOrDefault()?.List;
            if (list == null)
            {
                return;
            }

            IEnumerable toSelect;
            if (allowMultiSelect && IsFlags(value.GetType()))
            {
                toSelect = items.Where(item => (item.Choice == eToggleStripChoice.Item) && IsFlagSelected(value, item.Data)).Select(item => item.Data).ToList();
            }
            else if (allowMultiSelect)
            {
                toSelect = list.CaptureSelection().Cast<object>().Append(value).ToList();
            }
            else
            {
                toSelect = new object[] { value };
            }

            list.SelectOnly(toSelect);
        }

        /// <summary>
        /// The enum value an enum strip's selection stands for: the [Flags] value with every selected flag set, on a
        /// multi-select strip over a [Flags] enum; otherwise <paramref name="selectedItem"/>, the strip's most recently
        /// selected value. Nothing selected on a [Flags] strip is zero, its None. A strip that has not learned its enum
        /// type yet passes null, and gets its selected item. Picking a [Flags] enum's zero value makes the value zero,
        /// whatever else is still selected: it says "none of these", so a strip that applies the value back to its items
        /// turns the rest off.
        /// </summary>
        public static object? ValueFromSelection (Type? enumType, bool allowMultiSelect, IList currentSelection, object? selectedItem)
        {
            if ((enumType != null) && IsFlags(enumType) && (currentSelection.Count == 0))
            {
                return Enum.ToObject(enumType, 0);
            }

            if (!allowMultiSelect || (enumType == null) || !IsFlags(enumType))
            {
                return selectedItem;
            }

            if ((selectedItem is Enum picked) && (Convert.ToInt64(picked) == 0) && currentSelection.Contains(picked))
            {
                return picked;
            }

            return CombineFlags(enumType, currentSelection);
        }
    }
}
