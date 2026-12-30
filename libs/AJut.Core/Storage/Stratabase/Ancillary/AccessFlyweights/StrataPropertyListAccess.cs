namespace AJut.Storage
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Collections.Specialized;
    using System.Linq;

    /// <summary>
    /// Represents a property access for a list. You could just store a list manually, but every override layer would essentially be a 100% override of the entire list.
    /// By using this access instead, you can store insertion overrides in any layer, and access the cached list here.
    /// </summary>
    /// <typeparam name="TElement">The type of element stored and inserted through out the <see cref="Stratabase"/></typeparam>
    public class StrataPropertyListAccess<TElement> : StrataPropertyAccessBase<ObservableCollection<TElement>>
    {
        private readonly ObservableCollection<TElement> m_currentListCache = new ObservableCollection<TElement>();

        // =========================[ Construction ]===================================
        internal StrataPropertyListAccess (Stratabase.ObjectDataAccessManager owner, string propertyName)
            : base(owner, propertyName)
        {
            // Named here, so Stratabase can make lists of it on a platform without dynamic code
            StrataListElementType.Register<TElement>();

            this.ODAM.LayerListElementsChanged += this.OnLayerListElementsChanged;
            this.ODAM.LayerListElementsCleared += this.OnLayerListCleared;
            this.ReloadElementsFromActiveLayer();
            this.Elements = new ReadOnlyObservableCollection<TElement>(m_currentListCache);
        }

        /// <summary>
        /// Replaces the cached elements with the list stored in the active layer. The active layer decides, not whether a baseline
        /// is set: a baseline under a higher override is not what this property reads (AJU-37). When the active layer holds no
        /// list of <typeparamref name="TElement"/>, or of a type derived from it, the cache is left as it is.
        /// </summary>
        private void ReloadElementsFromActiveLayer ()
        {
            IList storedList = null;
            bool foundList = this.IsActiveLayerBaseline
                ? this.ODAM.TryGetBaselineValue(this.PropertyName, out storedList)
                : (this.ActiveLayerIndex >= 0 && this.ODAM.TryGetOverrideValue(this.ActiveLayerIndex, this.PropertyName, out storedList));

            // A list access of a derived type may have made the list, as a list of that type
            if (foundList && IsStoreEditedList(storedList) && storedList is IEnumerable<TElement> elements)
            {
                // TODO: It would be nice to take a more surgical approach
                m_currentListCache.Clear();
                m_currentListCache.AddEach(elements);
            }
        }

        private static bool IsStoreEditedList (IList storedList) => storedList != null && Stratabase.IsStoreEditedListType(storedList.GetType());

        private void OnLayerListElementsChanged (object sender, StratabaseListElementsChangedEventArgs e)
        {
            if (e.PropertyName != this.PropertyName)
            {
                return;
            }

            // A first add makes the list straight in the layer's storage, without a whole value being set, so this is the only word
            //  of the property becoming set
            this.IsSet = true;
            if (e.IsBaseline)
            {
                this.IsBaselineSet = true;
            }

            // Becoming active reloads the cache from the layer, which already holds this change, so it is not applied again
            if (this.ActiveLayerIndex == kUnsetLayerIndex)
            {
                this.ActiveLayerIndex = e.IsBaseline ? kBaselineLayerIndex : e.LayerIndex;
            }
            else if (e.LayerIndex > this.ActiveLayerIndex)
            {
                this.ActiveLayerIndex = e.LayerIndex;
            }
            else if (e.LayerIndex == this.ActiveLayerIndex)
            {
                if (e.WasElementAdded)
                {
                    m_currentListCache.Insert(e.ElementIndex, (TElement)e.Element);
                }
                else if (e.WasElementRemoved)
                {
                    m_currentListCache.RemoveAt(e.ElementIndex);
                }
            }

            this.TriggerValueChanged();
        }

        private void OnLayerListCleared (object sender, StratabaseChangeEventArgs e)
        {
            if (e.PropertyName != this.PropertyName)
            {
                return;
            }

            if (e.LayerIndex == this.ActiveLayerIndex)
            {
                m_currentListCache.Clear();
                this.TriggerValueChanged();
            }
        }

        protected override void OnActiveLayerChanged (int formerActiveLayer)
        {
            base.OnActiveLayerChanged(formerActiveLayer);
            if (this.ActiveLayerIndex != kUnsetLayerIndex)
            {
                this.ReloadElementsFromActiveLayer();
            }
            else
            {
                // No layer holds the property any more, whether its last value was cleared or everything was
                m_currentListCache.Clear();
            }
        }

        protected override void OnActiveLayerValueReplaced ()
        {
            // A whole new list in the layer that was already active: the index did not move, so OnActiveLayerChanged never ran (AJU-37)
            base.OnActiveLayerValueReplaced();
            this.ReloadElementsFromActiveLayer();
        }

        protected override void HandleAdditionalDispose ()
        {
            this.ODAM.LayerListElementsChanged -= this.OnLayerListElementsChanged;
            this.ODAM.LayerListElementsCleared -= this.OnLayerListCleared;
        }

        /// <summary>
        /// This is kind of weird, but I wanted it to live here. Essentially Strabase may know the template type as a type during construction
        /// and need to create list insertion data, but since the classes are typed that is tricky. Using extension methods to call this indirectly
        /// allows us to more cleanly and in a more unified location, generate the list insertions.
        /// </summary>
        internal static object GenerateStorageForBaselineListAccess (object[] elements)
        {
            var data = new List<TElement>();
            for (int index = 0; index < elements.Length; ++index)
            {
                var target = (TElement)elements[index];
                data.Add(target);
            }

            return data;
        }

        // =========================[ Public Interface ]===================================

        public int FindElementIndex (Predicate<TElement> predicate, int startIndex = 0)
        {
            return this.Elements.IndexOf(predicate, startIndex);
        }

        public void ObliterateLayer (int layer)
        {
            this.ODAM.ObliteratePropertyStorageInLayer(layer, this.PropertyName);
        }

        public bool EstablishListElementType<T> (bool clearIfIncorrectElementsExist = true)
        {
            return this.ODAM.EstablishListElementType(this.PropertyName, typeof(T), clearIfIncorrectElementsExist);
        }

        public bool EstablishListElementType (Type elementType, bool clearIfIncorrectElementsExist = true)
        {
            return this.ODAM.EstablishListElementType(this.PropertyName, elementType, clearIfIncorrectElementsExist);
        }

        public bool InsertElementIntoActiveLayer (int index, TElement newElement)
        {
            if (this.IsActiveLayerBaseline)
            {
                this.EstablishListElementType(typeof(TElement));
                return this.ODAM.InsertElementIntoBaselineList(this.PropertyName, index, newElement);
            }

            return this.InsertElementIntoOverrideLayer(this.ActiveLayerIndex, index, newElement);
        }

        /// <summary>
        /// Inserts an element at the given index into the BASELINE layer
        /// </summary>
        /// <param name="index">Index to insert at</param>
        /// <param name="newElement">Element to insert</param>
        /// <returns>bool indicating <c>true</c> if insertion was successful, or <c>false</c> if it wasn't</returns>
        public bool InsertElementIntoBaseline (int index, TElement newElement)
        {
            this.EstablishListElementType(typeof(TElement));
            return this.ODAM.InsertElementIntoBaselineList(this.PropertyName, index, newElement);
        }

        public bool InsertElementIntoOverrideLayer (int layer, int index, TElement newElement)
        {
            this.EstablishListElementType(typeof(TElement));
            return this.ODAM.InsertElementIntoOverrideLayerList(layer, this.PropertyName, index, newElement);
        }

        public bool AddElementIntoBaseline (TElement newElement)
        {
            this.EstablishListElementType(typeof(TElement));
            return this.ODAM.AddElementIntoBaselineList(this.PropertyName, newElement);
        }

        public bool AddElementIntoOverrideLayer (int layer, TElement newElement)
        {
            this.EstablishListElementType(typeof(TElement));
            return this.ODAM.AddElementIntoOverrideList(layer, this.PropertyName, newElement);
        }

        public void RemoveAllElementsFrom (int layer)
        {
            this.ODAM.RemoveAllElementsInOverrideLayerList(layer, this.PropertyName);
        }

        public void RemoveAllElementsFromBaseline ()
        {
            this.ODAM.RemoveAllElementsInBaselineList(this.PropertyName);
        }

        public bool RemoveElementFromBaselineList (TElement element)
        {
            // Looked up in the baseline's own list: the cache is the active layer's list, and an index into one is not an index
            //  into the other
            return this.ODAM.TryGetBaselineValue(this.PropertyName, out IList storedList)
                && IsStoreEditedList(storedList)
                && this.RemoveElementFromBaselineListByIndex(storedList.IndexOf(element));
        }

        public bool RemoveElementFromBaselineListByIndex (int elementIndex)
        {
            if (elementIndex != -1)
            {
                return this.ODAM.RemoveElementFromBaselineList(this.PropertyName, elementIndex);
            }

            return false;
        }
        public bool RemoveElementFromOverrideLayerList (int layer, TElement element)
        {
            // Looked up in the named layer's own list, for the same reason as the baseline's
            return this.ODAM.TryGetOverrideValue(layer, this.PropertyName, out IList storedList)
                && IsStoreEditedList(storedList)
                && this.RemoveElementFromOverrideLayerListByIndex(layer, storedList.IndexOf(element));
        }

        public bool RemoveElementFromOverrideLayerListByIndex (int layer, int elementIndex)
        {
            if (elementIndex != -1)
            {
                return this.ODAM.RemoveElementFromOverrideLayerList(layer, this.PropertyName, elementIndex);
            }

            return false;
        }

        public bool ResetLayerByCopyingElementsToActive (int layerCopyFrom)
        {
            return this.ResetLayerByCopyingElements(layerCopyFrom, this.ActiveLayerIndex);
        }

        public bool ResetLayerByCopyingElements (int layerCopyFrom, int layerCopyTo)
        {
            if (!this.ODAM.TryGetOverrideValue(layerCopyFrom, this.PropertyName, out List<TElement> copyFrom))
            {
                return false;
            }

            return this.ODAM.SetOverrideValue(layerCopyTo, this.PropertyName, copyFrom.ToList());
        }


        public bool ResetLayerByCopyingElementsFromBaselineToActive ()
        {
            return this.ResetLayerByCopyingElementsFromBaseline(this.ActiveLayerIndex);
        }

        public bool ResetLayerByCopyingElementsFromBaseline (int overrideLayerToCopyTo)
        {
            if (!this.ODAM.TryGetBaselineValue(this.PropertyName, out List<TElement> copyFrom))
            {
                return false;
            }

            return this.ODAM.SetOverrideValue(overrideLayerToCopyTo, this.PropertyName, copyFrom.ToList());
        }

        public bool ResetBaselineByCopyingElementsFrom (int overrideLayerToCopyFrom)
        {
            if (!this.ODAM.TryGetOverrideValue(overrideLayerToCopyFrom, this.PropertyName, out List<TElement> copyFrom))
            {
                return false;
            }

            return this.ODAM.SetBaselineValue(this.PropertyName, copyFrom.ToList());
        }


        public int GetCount () => this.Elements.Count;
        public TElement GetElementAt (int elementIndex) => m_currentListCache[elementIndex];

        public ReadOnlyObservableCollection<TElement> Elements { get; }
    }
}