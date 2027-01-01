namespace AJut.Storage
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Diagnostics.CodeAnalysis;
    using System.Linq;
    using System.Reflection;
    using System.Security.Cryptography.X509Certificates;
    using System.Xml.Linq;
    using AJut.TypeManagement;

    public delegate bool ObjectEqualityTester (object o1, object o2);

    /// <summary>
    /// A layered storage container of property values. Property groups (simply called "objects") are unified under a single <see cref="Guid"/> id. The property
    /// data for each object is stored in one baseline layer, and a variable number (set at construction time) of override layers (from 0-<see cref="OverrideLayerCount"/>).
    /// The highest stored value, which is to say the largest index of override layer, down to baseline (effectively index -1) is the effective value for a given property.
    /// To simplify access, flyweights are available with <see cref="IStrataPropertyAccess"/> instances - in addition property adapters are also available for automatic conversion
    /// of storage value to used value (for instance maybe you store a string, but you use an enum).
    /// <para>
    /// Threading: a <see cref="Stratabase"/> is single threaded. It takes no locks, every read, write, enumeration and change event
    /// runs on the calling thread, and nothing in it is safe to touch from two threads at once. Code that works with one from more
    /// than one thread must marshal every access to a single thread (usually the UI thread) itself.
    /// </para>
    /// </summary>
    public sealed partial class Stratabase
    {
        public const string kTypeIdStorage = "__type";
        private const string kObjectReflectionMessage = "Reads or writes an object's properties through reflection, and trimming can remove a property or constructor nothing else uses.";
        private const string kObjectListMessage = "Makes the array or list for a list property from its type at runtime, which an ahead of time compiled build (iOS, NativeAOT) may never have compiled.";

        /// <summary>
        /// Used with <see cref="ObjectDataAccessManager.TryFindActiveLayer(int, string, out int)"/>, index that indicates the baseline layer
        /// </summary>
        internal const int kActiveLayerBaseline = -1;

        /// <summary>
        /// Used with <see cref="ObjectDataAccessManager.TryFindActiveLayer(int, string, out int)"/>, index that indicates that there is no layer set
        /// </summary>
        internal const int kActiveLayerNotSet = -2;

        private readonly Stratum m_baselineStorageLayer;
        private readonly Stratum[] m_overrideStorageLayers;
        private readonly Dictionary<Guid, ObjectDataAccessManager> m_objectAccess = new Dictionary<Guid, ObjectDataAccessManager>();

        // ===============================[ Construction ]=====================================

        /// <summary>
        /// Construct a stratabase with the number of override layers specified. The number of override layers cannot be 
        /// changed after construction. Result will be a stratabase with 1 baseline laye and {<paramref name="overrideLayerCount"/>} 
        /// override layers
        /// </summary>
        public Stratabase (int overrideLayerCount)
        {
            this.OverrideLayerCount = overrideLayerCount;
            m_overrideStorageLayers = new Stratum[overrideLayerCount];

            m_baselineStorageLayer = new Stratum();
            for (int layer = 0; layer < overrideLayerCount; ++layer)
            {
                m_overrideStorageLayers[layer] = new Stratum();
            }
        }

        // =================================[ Events ]=========================================

        /// <summary>
        /// Indicates that data in the baseline layer has changed
        /// </summary>
        public event EventHandler<BaselineStratumModificationEventArgs> BaselineDataChanged;

        /// <summary>
        /// Indicates that data in the override layer has changed
        /// </summary>
        public event EventHandler<OverrideStratumModificationEventArgs> OverrideDataChanged;

        // ==========================[ Public Properties ]=====================================

        /// <summary>
        /// How many override layers does this <see cref="Stratabase"/> bave
        /// </summary>
        public int OverrideLayerCount { get; }

        /// <summary>
        /// The function that the <see cref="Stratabase"/> uses to determine property equality, can be reset at any time,
        /// though only future changes will use new equality tester.
        /// </summary>
        public ObjectEqualityTester ValueEqualityTester { get; set; } = (o1, o2) => o1?.Equals(o2) ?? false;

        // ====================================================================================
        // ===========================[ Public Methods ]=======================================
        // ====================================================================================

        /// <summary>
        /// Check to see if the <see cref="Stratabase"/> is currently tracking an object with the given id
        /// </summary>
        public bool Contains (Guid id)
        {
            if (m_baselineStorageLayer.ContainsKey(id))
            {
                return true;
            }

            for (int overrideLayerIndex = 0; overrideLayerIndex < m_overrideStorageLayers.Length; ++overrideLayerIndex)
            {
                if (m_overrideStorageLayers[overrideLayerIndex].ContainsKey(id))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Looks up all property names registered at the baseline layer for a given target
        /// </summary>
        public IEnumerable<string> GetAllBaselinePropertiesFor (Guid targetId)
        {
            if (m_baselineStorageLayer.TryGetValue(targetId, out PseudoPropertyBag propbag))
            {
                return propbag.m_storage.Keys;
            }

            return Enumerable.Empty<string>();
        }

        /// <summary>
        /// Looks up all property names stored in one override layer for a given target. This is a live view of the layer: do not
        /// modify the <see cref="Stratabase"/> while enumerating it (the same rule as enumerating any Dictionary).
        /// </summary>
        public IEnumerable<string> GetAllOverridePropertiesFor (int layer, Guid targetId)
        {
            this.ValidateOverrideLayerIndex(layer);
            if (m_overrideStorageLayers[layer].TryGetValue(targetId, out PseudoPropertyBag propbag))
            {
                return propbag.m_storage.Keys;
            }

            return Enumerable.Empty<string>();
        }

        // ----------------- Clear -----------------

        /// <summary>
        /// Clear the entire <see cref="Stratabase"/>. Each cleared id raises one removal with an empty property name.
        /// </summary>
        /// <param name="notifyOfRemovals">When false, <see cref="BaselineDataChanged"/> and <see cref="OverrideDataChanged"/> are not raised for the
        /// clear. Property access objects still see it, so they never report a cleared value as set; this is the same meaning
        /// <see cref="ImportIntoOverrideLayer"/> gives its notifyOfChanges.</param>
        public void ClearAll (bool notifyOfRemovals = true)
        {
            // Every id that holds a value, plus every id with an access manager. A freshly deserialized store holds values with no
            //  managers yet, and its clear still has to reach the store-wide listeners, which hear it through a manager.
            var ids = new HashSet<Guid>(m_baselineStorageLayer.Keys);
            foreach (Stratum stratum in m_overrideStorageLayers)
            {
                ids.UnionWith(stratum.Keys);
            }

            ids.UnionWith(m_objectAccess.Keys);
            foreach (Guid id in ids)
            {
                this.EnsureDataAccess(id).ClearAll(notifyOfRemovals);
            }
        }

        /// <summary>
        /// Clear the <see cref="Stratabase"/> of all properties associated to the given <paramref name="id"/>, raising one removal with an
        /// empty property name
        /// </summary>
        /// <param name="id">The id to clear</param>
        /// <param name="notifyOfRemovals">When false, <see cref="BaselineDataChanged"/> and <see cref="OverrideDataChanged"/> are not raised for the
        /// clear. Property access objects still see it, the same meaning <see cref="ImportIntoOverrideLayer"/> gives its notifyOfChanges.</param>
        public void ClearAllFor (Guid id, bool notifyOfRemovals = true)
        {
            ObjectDataAccessManager odam = this.GetAccessManager(id);
            if (odam == null && this.Contains(id))
            {
                odam = this.EnsureDataAccess(id);
            }

            odam?.ClearAll(notifyOfRemovals);
        }

        /// <summary>
        /// Clear a property set on the baseline.
        /// </summary>
        /// <returns>True if the property was found and cleared, false otherwise.</returns>
        public bool ClearPropertyBaseline (Guid id, string property)
        {
            ObjectDataAccessManager odam = this.EnsureDataAccess(id);
            bool wasCleared = odam.ObliteratePropertyStorageInBaseline(property);
            this.ReleaseAccessManagerIfUnused(odam);
            return wasCleared;
        }

        /// <summary>
        /// Clear a property set on an override layer.
        /// </summary>
        /// <returns>True if the property was found and cleared, false otherwise.</returns>
        public bool ClearPropertyOverride (int layer, Guid id, string property)
        {
            ObjectDataAccessManager odam = this.EnsureDataAccess(id);
            bool wasCleared = odam.ObliteratePropertyStorageInLayer(layer, property);
            this.ReleaseAccessManagerIfUnused(odam);
            return wasCleared;
        }

        // ----------------- Set From Properties of Object -----------------

        /// <summary>
        /// Extract the properties of <paramref name="data"/> and set baseline values with the result. Id must be specified by the object via
        /// the <see cref="StratabaseIdAttribute"/> or the operation will fail.
        /// </summary>
        [RequiresUnreferencedCode(kObjectReflectionMessage)]
        public bool SetBaselineFromPropertiesOf (object data)
        {
            return this.SetBaselineFromPropertiesOf(null, data);
        }

        /// <summary>
        /// Extract the properties of <paramref name="data"/> and set baseline values with the result. Id must be specified in the parameter or must be 
        /// specified by the object via the <see cref="StratabaseIdAttribute"/> or the operation will fail.
        /// </summary>
        [RequiresUnreferencedCode(kObjectReflectionMessage)]
        public bool SetBaselineFromPropertiesOf (Guid? id, object data)
        {
            var objectEvaluation = ObjectEvaluation.Generate(id, null, data);
            if (objectEvaluation == null)
            {
                return false;
            }

            this.SetBaselineData(objectEvaluation);
            string typeId = TypeIdRegistrar.GetTypeIdFor(data.GetType());
            if (typeId != null)
            {
                this.SetBaselinePropertyValue(objectEvaluation.Id, kTypeIdStorage, typeId);
            }

            return true;
        }

        /// <summary>
        /// Pull properties from the Stratabase from the object with the matching <paramref name="objectId"/> and set the passed in object's properties with the highest order stratabase values
        /// </summary>
        [RequiresUnreferencedCode(kObjectReflectionMessage)]
        [RequiresDynamicCode(kObjectListMessage)]
        public void SetObjectWithProperties<T> (Guid objectId, ref T source)
        {
            object objCasted = source;
            SetObjectWithProperties(objectId, ref objCasted);
        }

        [RequiresUnreferencedCode(kObjectReflectionMessage)]
        [RequiresDynamicCode(kObjectListMessage)]
        private object CreateAndSetObjectWith (Type targetPropType, Guid targetId, string pathPrefix = "", string idPropertyName = null)
        {
            object childObj = null;

            if (this.TryGetBaselinePropertyValue(targetId, pathPrefix + kTypeIdStorage, out string typeId)
                && TypeIdRegistrar.TryGetType(typeId, out Type properTargetPropType))
            {
                targetPropType = properTargetPropType;
            }

            var constructor = targetPropType.GetConstructors().Where(c => c.IsTaggedWithAttribute<StratabaseIdConstructorAttribute>() && c.GetParameters().Length == 1 && c.GetParameters()[0].ParameterType == typeof(Guid)).FirstOrDefault();
            if (constructor != null)
            {
                childObj = constructor.Invoke(new object[] { targetId });
            }
            else
            {
                childObj = Activator.CreateInstance(targetPropType);

                // Resolve setting the id
                var classId = targetPropType.GetAttributes<StratabaseIdAttribute>().FirstOrDefault();
                if (classId != null)
                {
                    _SetIdIfPossible(childObj.GetType().GetProperty(classId.PropertyName));
                }
                else if (idPropertyName != null)
                {
                    _SetIdIfPossible(childObj.GetType().GetProperty(idPropertyName));
                }
                else
                {
                    _SetIdIfPossible(targetPropType.GetProperties().FirstOrDefault(p => p.IsTaggedWithAttribute<StratabaseIdAttribute>()));
                }

                void _SetIdIfPossible (PropertyInfo _idProp)
                {
                    if (_idProp?.CanWrite ?? false)
                    {
                        _idProp.SetValue(childObj, targetId);
                    }
                }
            }

            this.FillFromStoredValues(targetId, pathPrefix, childObj);
            return childObj;
        }

        /// <summary>
        /// Pull properties from the Stratabase from the object with the matching <paramref name="objectId"/> and set the passed in object's properties with the highest order stratabase values
        /// </summary>
        [RequiresUnreferencedCode(kObjectReflectionMessage)]
        [RequiresDynamicCode(kObjectListMessage)]
        public void SetObjectWithProperties (Guid objectId, ref object source)
        {
            this.FillFromStoredValues(objectId, String.Empty, source);
        }

        // Fills an object from the values stored for an id. An element of an indexed list has its values stored under its own id,
        //  but with the element's place in front of each name ("Items[2].Name"): that is its pathPrefix, and only the names
        //  starting with it are its values. For everything else it is empty.
        [RequiresUnreferencedCode(kObjectReflectionMessage)]
        [RequiresDynamicCode(kObjectListMessage)]
        private void FillFromStoredValues (Guid objectId, string pathPrefix, object source)
        {
            string[] storedPropPaths = this.FindStoredPropertyNames(objectId)
                    .Where(name => name.StartsWith(pathPrefix, StringComparison.Ordinal))
                    .Select(name => name.Substring(pathPrefix.Length))
                    .ToArray();

            // If there is a type id for a sub object, then pre-allocate the sub-object to make set easier. Shortest path first, so
            //  a sub-object is in place before the ones inside of it.
            foreach (string typeIdKey in storedPropPaths.Where(k => k.EndsWith("." + kTypeIdStorage)).OrderBy(k => k.Length))
            {
                if (this.TrySearchStoredValue(objectId, pathPrefix + typeIdKey, out object storedTypeId) && storedTypeId is string typeId)
                {
                    string remainingPropPath = typeIdKey.Substring(0, typeIdKey.Length - (kTypeIdStorage.Length + 1));
                    PropertyInfo targetProp = _FindTargetProperty(source, remainingPropPath, out object childTarget);
                    targetProp?.SetValue(childTarget, AJutActivator.CreateInstanceOf(typeId));
                }
            }

            // Each indexed list's elements by their index. An index nothing is stored for is passed over.
            var indexedLists = new Dictionary<string, SortedDictionary<int, object>>();

            foreach (string propPath in storedPropPaths)
            {
                if (kTypeIdStorage == propPath || !this.TrySearchStoredValue(objectId, pathPrefix + propPath, out object storedPropValue))
                {
                    continue;
                }

                // An indexed list is set once, when all of its elements are known
                if (TryParseElementName(propPath, out string indexedListPath, out int elementIndex))
                {
                    if (_IsPastTheEnd(propPath))
                    {
                        continue;
                    }

                    if (!indexedLists.TryGetValue(indexedListPath, out SortedDictionary<int, object> elements))
                    {
                        elements = new SortedDictionary<int, object>();
                        indexedLists.Add(indexedListPath, elements);
                    }

                    elements[elementIndex] = storedPropValue;
                    continue;
                }

                PropertyInfo targetProp = _FindTargetProperty(source, propPath, out object target);
                if (!_IsFilled(targetProp))
                {
                    continue;
                }

                // Do references differently
                if (storedPropValue is Guid targetId && targetProp.IsTaggedWithAttribute<StratabaseReferenceAttribute>())
                {
                    try
                    {
                        targetProp.SetValue(target, this.CreateAndSetObjectWith(targetProp.PropertyType, targetId));
                    }
                    catch
                    {
                        Debug.Assert(true, $"Setting property {targetProp.Name} with stored value {storedPropValue} failed and threw an exception");
                    }
                }

                // Lists and arrays are built fresh for the object, so changing the object's never changes what the store holds
                else if (storedPropValue is IList storedElements && ObjectEvaluation.EvaluateListCompatibility(targetProp, out StrataListConfigAttribute listConfig))
                {
                    try
                    {
                        targetProp.SetValueExtended(source, propPath, target, _BuildListFor(targetProp.PropertyType, storedElements, listConfig));
                    }
                    catch (Exception exc)
                    {
                        // The elements may not fit the property's own element type, or its kind of list may not be one that can be
                        //  made empty and added to
                        Logger.LogError($"{nameof(Stratabase)} - could not build a {targetProp.PropertyType.Name} for '{propPath}' on a {source.GetType().Name}, so its stored list was skipped", exc);
                    }
                }

                // So are dictionaries, for a property with nothing in it
                else if (storedPropValue is IDictionary storedEntries && _TakesADictionary(targetProp.PropertyType, storedEntries))
                {
                    try
                    {
                        if (_KeepsWhatItHolds(targetProp, target, propPath))
                        {
                            continue;
                        }

                        targetProp.SetValueExtended(source, propPath, target, _BuildDictionaryFor(targetProp.PropertyType, storedEntries));
                    }
                    catch (Exception exc)
                    {
                        // The entries may not fit the property's own types, or its kind of dictionary may not be one that can be made
                        //  empty and added to
                        Logger.LogError($"{nameof(Stratabase)} - could not build a {targetProp.PropertyType.Name} for '{propPath}' on a {source.GetType().Name}, so its stored dictionary was skipped", exc);
                    }
                }

                // Any other kind of collection (a set) is left alone
                else if (storedPropValue == null || targetProp.PropertyType == typeof(string) || !typeof(IEnumerable).IsAssignableFrom(targetProp.PropertyType))
                {
                    try
                    {
                        targetProp.SetValueExtended(source, propPath, target, storedPropValue);
                    }
                    catch
                    {
                        Debug.Assert(true, $"Setting property {targetProp.Name} with stored value {storedPropValue} failed and threw an exception");
                    }
                }
            }

            foreach (KeyValuePair<string, SortedDictionary<int, object>> indexedList in indexedLists)
            {
                // A whole list stored under the property's own name is the list, and was set above
                if (storedPropPaths.Contains(indexedList.Key))
                {
                    continue;
                }

                PropertyInfo targetProp = _FindTargetProperty(source, indexedList.Key, out object target);
                if (!_IsFilled(targetProp)
                    || !ObjectEvaluation.EvaluateListCompatibility(targetProp, out StrataListConfigAttribute listConfig)
                    || (listConfig.Config != eStrataListConfig.GenerateIndexedSubProperties))
                {
                    continue;
                }

                try
                {
                    if (_KeepsWhatItHolds(targetProp, target, indexedList.Key))
                    {
                        continue;
                    }

                    var elements = new List<object>();
                    foreach (KeyValuePair<int, object> stored in indexedList.Value)
                    {
                        elements.Add(_BuildIndexedElementFor(targetProp, listConfig, MakeElementName(pathPrefix + indexedList.Key, stored.Key), stored.Value));
                    }

                    targetProp.SetValueExtended(source, indexedList.Key, target, _BuildListFor(targetProp.PropertyType, elements, listConfig));
                }
                catch (Exception exc)
                {
                    Logger.LogError($"{nameof(Stratabase)} - could not build a {targetProp.PropertyType.Name} for '{indexedList.Key}' on a {source.GetType().Name}, so its stored elements were skipped", exc);
                }
            }

            static bool _IsFilled (PropertyInfo _targetProp)
            {
                return _targetProp?.SetMethod != null
                    && !(_targetProp.GetAttributes<StrataIgnoreAttribute>().FirstOrDefault()?.WhenOutput ?? false);
            }

            // Left over from when the list was longer, with no override layer setting it either
            bool _IsPastTheEnd (string _elementPath)
            {
                string _name = pathPrefix + _elementPath;
                return this.TryGetStoredBag(kActiveLayerBaseline, objectId, out PseudoPropertyBag _baselineBag)
                    && _baselineBag.IsPastIndexedListEnd(_name)
                    && !m_overrideStorageLayers.Any(_layer => _layer.TryGetValue(objectId, out PseudoPropertyBag _bag) && _bag.ContainsKey(_name));
            }

            // An indexed list or a dictionary that already holds something stays as it is. The object may be the only place that
            //  is, and what the store has may be older, or a single override.
            static bool _KeepsWhatItHolds (PropertyInfo _targetProp, object _target, string _path)
            {
                if (!_targetProp.CanRead
                    || _targetProp.GetValue(_target) is not IEnumerable _held
                    || !_held.Cast<object>().Any())
                {
                    return false;
                }

                Logger.LogInfo($"[WARNING] {nameof(Stratabase)} - '{_path}' on a {_target.GetType().Name} already holds something, so it was not filled. Empty it first to fill it from the store.");
                return true;
            }

            // An element that is an object of its own is stored as its id, and its values under that id
            object _BuildIndexedElementFor (PropertyInfo _listProp, StrataListConfigAttribute _listConfig, string _elementName, object _element)
            {
                // _BuildListFor makes the objects of a reference list
                if (_element is not Guid _id || _listConfig.BuildReferenceList)
                {
                    return _element;
                }

                // An element with no id of its own (a Guid, a struct, a class with no [StratabaseId]) is stored under the empty id,
                //  along with every other object's. There is no telling whose values those are, so nothing is made of them.
                if (_id == Guid.Empty)
                {
                    throw new InvalidOperationException($"The element '{_elementName}' has no id of its own, so what it held was not stored with its list");
                }

                string _elementPrefix = _elementName + ".";
                Type _elementType = _listProp.PropertyType.IsArray ? _listProp.PropertyType.GetElementType() : _listProp.PropertyType.GenericTypeArguments[0];
                string[] _storedForElement = this.FindStoredPropertyNames(_id);
                if (!_storedForElement.Any(_name => _name.StartsWith(_elementPrefix, StringComparison.Ordinal)))
                {
                    if (_elementType.IsInstanceOfType(_element))
                    {
                        return _element;
                    }

                    // An object with no values at all is just its id. One with values under other names was stored at another place
                    //  in the list, or by itself, and would come back without them.
                    if (_storedForElement.Length > 0)
                    {
                        throw new InvalidOperationException($"The object at '{_elementName}' has its values stored somewhere else than under that name");
                    }
                }

                string _idPropertyName = _listProp.GetAttributes<StratabaseIdAttribute>().FirstOrDefault(_attr => !_attr.IsClassDefault)?.PropertyName;
                return this.CreateAndSetObjectWith(_elementType, _id, _elementPrefix, _idPropertyName);
            }

            static bool _TakesADictionary (Type _propertyType, IDictionary _storedEntries)
            {
                return typeof(IEnumerable).IsAssignableFrom(_propertyType)
                    && (_propertyType.IsInstanceOfType(_storedEntries) || typeof(IDictionary).IsAssignableFrom(_propertyType));
            }

            static IDictionary _BuildDictionaryFor (Type _propertyType, IDictionary _storedEntries)
            {
                // A property typed as an interface takes the kind of dictionary that is stored
                bool _isStoredKind = _propertyType.IsInstanceOfType(_storedEntries);
                Type _dictionaryType = _isStoredKind ? _storedEntries.GetType() : _propertyType;

                // .NET's dictionaries name what they compare keys with Comparer, and have a constructor that takes it
                object _comparer = _isStoredKind ? _dictionaryType.GetProperty(nameof(Dictionary<object, object>.Comparer))?.GetValue(_storedEntries) : null;
                ConstructorInfo _comparerConstructor = _comparer == null
                    ? null
                    : _dictionaryType.GetConstructors().FirstOrDefault(_c => _c.GetParameters().Length == 1 && _c.GetParameters()[0].ParameterType.IsInstanceOfType(_comparer));

                var _dictionary = (IDictionary)(_comparerConstructor?.Invoke(new[] { _comparer }) ?? Activator.CreateInstance(_dictionaryType));
                foreach (DictionaryEntry _entry in _storedEntries)
                {
                    _dictionary.Add(_entry.Key, _entry.Value);
                }

                return _dictionary;
            }

            IList _BuildListFor (Type _listType, IList _storedElements, StrataListConfigAttribute _listConfig)
            {
                // An array stored directly is already the right type, whatever its rank
                if (_storedElements is Array _storedArray && _storedArray.GetType() == _listType)
                {
                    return (IList)_storedArray.Clone();
                }

                if (_listType.IsArray)
                {
                    Type _arrayElementType = _listType.GetElementType();
                    Array _array = Array.CreateInstance(_arrayElementType, _storedElements.Count);
                    for (int index = 0; index < _storedElements.Count; ++index)
                    {
                        _array.SetValue(_ConvertElementToOutputElement(_arrayElementType, _storedElements[index]), index);
                    }

                    return _array;
                }

                Type _elementType = _listType.GenericTypeArguments[0];
                IList _list = (IList)Activator.CreateInstance(_listType);
                foreach (object _element in _storedElements)
                {
                    _list.Add(_ConvertElementToOutputElement(_elementType, _element));
                }

                return _list;

                // We ...might... be dealing with list references, in which case we need to convert guid back to final form.
                object _ConvertElementToOutputElement (Type _outputType, object _element)
                {
                    return _element is Guid _id && _listConfig.BuildReferenceList
                        ? this.CreateAndSetObjectWith(_outputType, _id)
                        : _element;
                }
            }

            // Finds the property a stored path names, making each null sub-object on the way to it. One that can't be made (an
            //  abstract type with no type id stored, no setter, no parameterless constructor) costs the values below it, not the
            //  rest of the fill.
            static PropertyInfo _FindTargetProperty (object _source, string _propPath, out object _target)
            {
                try
                {
                    return _source.GetComplexProperty(_propPath, out _target, ensureSubObjectPath: true);
                }
                catch (Exception exc)
                {
                    Logger.LogError($"{nameof(Stratabase)} - could not make the sub-objects leading to '{_propPath}' on a {_source.GetType().Name}, so its stored value was skipped", exc);
                    _target = null;
                    return null;
                }
            }
        }

        /// <summary>
        /// Determine the object id as you would serializtion from the passed in object, then pull properties from the Stratabase with the matching id and set the passed in object's properties with the highest order stratabase values.
        /// </summary>
        [RequiresUnreferencedCode(kObjectReflectionMessage)]
        [RequiresDynamicCode(kObjectListMessage)]
        public void SetObjectWithProperties<T> (ref T source)
        {
            if (source == null)
            {
                return;
            }

            if (!ObjectEvaluation.DetermineObjectId(source, out Guid id))
            {
                throw new ArgumentException($"Object of type {source.GetType().Name} passed in to {nameof(SetObjectWithProperties)} was not assigned a StratabaseId in it's class layout, nor passed in with a guid.");
            }

            this.SetObjectWithProperties(id, ref source);
        }

        // ----------------- Set Property Value -----------------

        /// <summary>
        /// Directly set an object (indicated by id) property (indicated by property name) on the baseline layer with the value specified.
        /// </summary>
        public bool SetBaselinePropertyValue (Guid id, string property, object value)
        {
            return EnsureDataAccess(id).SetBaselineValue(property, value);
        }

        /// <summary>
        /// Directly set an object (indicated by id) property (indicated by property name) on the override layer (0-<see cref="OverrideLayerCount"/>) with the value specified.
        /// </summary>
        public bool SetOverridePropertyValue (int layer, Guid id, string property, object value)
        {
            if (!m_objectAccess.TryGetValue(id, out ObjectDataAccessManager accessManager))
            {
                accessManager = new ObjectDataAccessManager(this, id);
            }

            return accessManager.SetOverrideValue(layer, property, value);
        }

        // ----------------- List Element Misc -----------------

        public int GetElementCount (Guid id, string property)
        {
            for (int layer = m_overrideStorageLayers.Length - 1; layer >= 0; --layer)
            {
                if (this.TryReadStored(layer, id, property, out object _))
                {
                    return this.CountStoredElements(layer, id, property);
                }
            }

            return this.CountStoredElements(kActiveLayerBaseline, id, property);
        }

        public int GetElementCountInBaseline (Guid id, string property) => this.CountStoredElements(kActiveLayerBaseline, id, property);
        public int GetElementCountInOverrideLayer (int layer, Guid id, string property) => this.CountStoredElements(layer, id, property);

        /// <summary>
        /// It may be that inserting directly into a list fails if it's the first insertion and the element is null. In cases like that and others, 
        /// separately establishing the list element type can fix problems proactively if you know you might run into them.
        /// </summary>
        /// <typeparam name="TElement">The element type to establish</typeparam>
        /// <param name="id">The object's id</param>
        /// <param name="property">The property name</param>
        /// <param name="clearIfIncorrectElementsExist">If the list has already been established and the elements are of a different type, then should the list be cleared first?</param>
        /// <returns>bool indicating if the list type is correct (can be false if <paramref name="clearIfIncorrectElementsExist"/> is <c>false</c> and elements of a different type are already established).</returns>
        public bool EstablishListElementType<TElement> (Guid id, string property, bool clearIfIncorrectElementsExist = true)
        {
            StrataListElementType.Register<TElement>();
            return this.EstablishListElementType(id, property, typeof(TElement), clearIfIncorrectElementsExist);
        }

        /// <summary>
        /// Lets Stratabase store lists of <typeparamref name="TElement"/> on a platform without dynamic code (an iOS build
        /// compiled ahead of time). Stratabase stores a list as a List of its element type, and where it only has that type at
        /// runtime (a list property found on an object, the first element added) it cannot make that List for a value type it
        /// was never compiled for. The common built-in value types are registered already, and using a
        /// <see cref="StrataPropertyListAccess{TElement}"/> or <see cref="EstablishListElementType{TElement}"/> registers
        /// its element type. Call this at startup for any other struct a list holds. Registering one twice is harmless, and
        /// a platform with a JIT never needs it.
        /// </summary>
        public static void RegisterListElementType<TElement> ()
        {
            StrataListElementType.Register<TElement>();
        }

        /// <summary>
        /// It may be that inserting directly into a list fails if it's the first insertion and the element is null. In cases like that and others, 
        /// separately establishing the list element type can fix problems proactively if you know you might run into them.
        /// </summary>
        /// <param name="id">The object's id</param>
        /// <param name="property">The property name</param>
        /// <param name="elementType">The element type to establish</param>
        /// <param name="clearIfIncorrectElementsExist">If the list has already been established and the elements are of a different type, then should the list be cleared first?</param>
        /// <returns>bool indicating if the list type is correct (can be false if <paramref name="clearIfIncorrectElementsExist"/> is <c>false</c> and elements of a different type are already established).</returns>
        public bool EstablishListElementType (Guid id, string property, Type elementType, bool clearIfIncorrectElementsExist = true)
        {
            return EnsureDataAccess(id).EstablishListElementType(property, elementType, clearIfIncorrectElementsExist);
        }

        // ----------------- Insert Element Value -----------------

        public bool InsertElementIntoBaselineList (Guid id, string property, int elementIndex, object newElement)
        {
            return this.EnsureDataAccess(id).InsertElementIntoBaselineList(property, elementIndex, newElement);
        }

        public bool InsertElementIntoOverrideList (int layer, Guid id, string property, int elementIndex, object newElement)
        {
            return EnsureDataAccess(id).InsertElementIntoOverrideLayerList(layer, property, elementIndex, newElement);
        }

        public bool RemoveElementFromBaselineList (Guid id, string property, int elementIndex)
        {
            return EnsureDataAccess(id).RemoveElementFromBaselineList(property, elementIndex);
        }

        public bool RemoveElementFromOverrideList (int layer, Guid id, string property, int elementIndex)
        {
            return EnsureDataAccess(id).RemoveElementFromOverrideLayerList(layer, property, elementIndex);
        }

        public void RemoveAllElementsFromBaselineList (Guid id, string property)
        {
            EnsureDataAccess(id).RemoveAllElementsInBaselineList(property);
        }

        public void RemoveAllElementsFromOverrideList (int layer, Guid id, string property)
        {
            EnsureDataAccess(id).RemoveAllElementsInOverrideLayerList(layer, property);
        }

        public void ResetListLayerByCopyingElements (int layerCopyFrom, int layerCopyTo, Guid id, string propertyName)
        {
            EnsureDataAccess(id).ResetListLayerByCopyingElements(layerCopyFrom, layerCopyTo, propertyName);
        }

        public void ResetListLayerByCopyingElementsFromBaseline (int layerCopyTo, Guid id, string propertyName)
        {
            EnsureDataAccess(id).ResetListLayerByCopyingElementsFromBaseline(layerCopyTo, propertyName);
        }

        public void ResetBaselineByCopyingElementsFrom (int overrideLayerToCopyFrom, Guid id, string propertyName)
        {
            EnsureDataAccess(id).ResetBaselineByCopyingElementsFrom(overrideLayerToCopyFrom, propertyName);
        }

        // ----------------- Get Property Value -----------------

        /// <summary>
        /// Try and extract a baseline property value for a given object id (typed)
        /// </summary>
        public bool TryGetBaselinePropertyValue<T> (Guid id, string property, out T value)
        {
            return this.TryReadStored(kActiveLayerBaseline, id, property, out value);
        }

        /// <summary>
        /// Try and extract a baseline property value for a given object id (untyped)
        /// </summary>
        public bool TryGetBaselinePropertyValue (Guid id, string property, out object value)
        {
            return TryGetBaselinePropertyValue<object>(id, property, out value);
        }

        /// <summary>
        /// Try and extract an override property value for a given object id (typed)
        /// </summary>
        public bool TryGetOverridePropertyValue<T> (int layer, Guid id, string property, out T value)
        {
            return this.TryReadStored(layer, id, property, out value);
        }

        /// <summary>
        /// Try and extract an override property value for a given object id (untyped)
        /// </summary>
        public bool TryGetOverridePropertyValue (int layer, Guid id, string property, out object value)
        {
            return TryGetOverridePropertyValue<object>(layer, id, property, out value);
        }

        // ----------------- Get Element Value -----------------

        /// <summary>
        /// Try and extract a baseline property value for a given object id (typed)
        /// </summary>
        public bool TryGetBaselineElementValue<T> (Guid id, string property, int elementIndex, out T value)
        {
            return this.TryReadStoredElement(kActiveLayerBaseline, id, property, elementIndex, out value);
        }

        /// <summary>
        /// Try and extract a baseline property value for a given object id (untyped)
        /// </summary>
        public bool TryGetBaselinePropertyElementValue (Guid id, string property, int elementIndex, out object value)
        {
            return TryGetBaselineElementValue<object>(id, property, elementIndex, out value);
        }

        /// <summary>
        /// Try and extract an override property value for a given object id (typed)
        /// </summary>
        public bool TryGetOverridePropertyElementValue<T> (int layer, Guid id, string property, int elementIndex, out T value)
        {
            return this.TryReadStoredElement(layer, id, property, elementIndex, out value);
        }

        /// <summary>
        /// Try and extract an override property value for a given object id (untyped)
        /// </summary>
        public bool TryGetOverridePropertyElementValue (int layer, Guid id, string property, int elementIndex, out object value)
        {
            return TryGetOverridePropertyElementValue<object>(layer, id, property, elementIndex, out value);
        }

        // ------- Get Typing Info ----------

        public bool TryGetTypeIdForItem (Guid id, out string typeId)
        {
            return this.TryGetBaselinePropertyValue(id, kTypeIdStorage, out typeId);
        }

        public bool TryGetTypeForItem (Guid id, out Type targetType)
        {
            targetType = null;
            return this.TryGetTypeIdForItem(id, out string typeId)
                && TypeIdRegistrar.TryGetType(typeId, out targetType);
        }

        // ------- Generate Property Access ----------

        /// <summary>
        /// Generate a property acces for the given object (id) and property (propertyName)
        /// </summary>
        public StrataPropertyValueAccess<TProperty> GeneratePropertyAccess<TProperty> (Guid id, string propertyName)
        {
            return EnsureDataAccess(id).GeneratePropertyValueAccess<TProperty>(propertyName);
        }

        /// <summary>
        /// Generate a property acces for a list for the given object (id) and property (propertyName). If you want lists stored directly in each layer, do not use <see cref="StrataPropertyListAccess{TElement}"/>.
        /// If you want a singluar cohesive list where insertions can be specified on any layer, the only way of doing so is by using the <see cref="StrataPropertyListAccess{TElement}"/>.
        /// </summary>
        public StrataPropertyListAccess<TElement> GenerateListPropertyAccess<TElement> (Guid id, string propertyName)
        {
            return EnsureDataAccess(id).GenerateListPropertyAccess<TElement>(propertyName);
        }

        // ===========================[ Utility Methods ]======================================

        internal ObjectDataAccessManager GetAccessManager (Guid id)
        {
            return m_objectAccess.TryGetValue(id, out ObjectDataAccessManager accessManager) ? accessManager : null;
        }

        internal ObjectDataAccessManager EnsureDataAccess (Guid id)
        {
            if (!m_objectAccess.TryGetValue(id, out ObjectDataAccessManager accessManager))
            {
                accessManager = new ObjectDataAccessManager(this, id);
            }

            return accessManager;
        }

        // Reads go straight to storage and never create anything. An access manager only routes change events, so a value has to
        //  be readable whether or not one exists for its id (a freshly deserialized store has none), and a read must not create a
        //  manager or an empty property bag, or reading alone would grow the store.

        private bool TryGetStoredBag (int layer, Guid id, out PseudoPropertyBag propertyBag)
        {
            Stratum stratum = layer == kActiveLayerBaseline ? m_baselineStorageLayer : m_overrideStorageLayers[layer];
            return stratum.TryGetValue(id, out propertyBag);
        }

        private bool TryReadStored<T> (int layer, Guid id, string property, out T value)
        {
            if (this.TryGetStoredBag(layer, id, out PseudoPropertyBag propertyBag)
                && propertyBag.TryGetValue(property, out object storedValue))
            {
                return TryReadStoredAs(storedValue, out value);
            }

            value = default;
            return false;
        }

        /// <summary>
        /// Reads a stored value as a <typeparamref name="T"/>, returning false (with <paramref name="value"/> left default) when it is
        /// not one, rather than throwing
        /// </summary>
        private static bool TryReadStoredAs<T> (object storedValue, out T value)
        {
            // Every typed read lands here. A store holds plain objects, so nothing stops one caller writing a string under a key
            //  another reads as an int, and a hard cast would throw InvalidCastException out of a Try read and into whatever drew
            //  or bound through it. A Try read of the wrong type is a failed read, the same as an unset one.
            if (storedValue is T typedValue)
            {
                value = typedValue;
                return true;
            }

            // A stored null is still a held value (writing null is not clearing), but "is T" never matches null. It reads as
            //  any T that can hold null (a class, an interface, a Nullable<>), and fails a value type, which cannot.
            value = default;
            return storedValue is null && value is null;
        }

        private bool TryReadStoredElement<T> (int layer, Guid id, string property, int elementIndex, out T value)
        {
            if (this.TryGetStoredBag(layer, id, out PseudoPropertyBag propertyBag))
            {
                return propertyBag.TryGetElementValue(property, elementIndex, out value);
            }

            value = default;
            return false;
        }

        private int CountStoredElements (int layer, Guid id, string property)
        {
            return this.TryReadStored(layer, id, property, out IList list) ? list.Count : -1;
        }

        /// <summary>
        /// Finds the effective stored value: the highest override layer holding the property, down to the baseline
        /// </summary>
        private bool TrySearchStoredValue (Guid id, string property, out object value)
        {
            for (int layer = m_overrideStorageLayers.Length - 1; layer >= 0; --layer)
            {
                if (this.TryReadStored(layer, id, property, out value))
                {
                    return true;
                }
            }

            return this.TryReadStored(kActiveLayerBaseline, id, property, out value);
        }

        /// <summary>
        /// The name of every property any layer holds for the object, each one once: the baseline's first, then what only an
        /// override layer holds
        /// </summary>
        private string[] FindStoredPropertyNames (Guid id)
        {
            // Read from storage rather than through an access manager: a freshly deserialized store holds values before any
            //  manager exists for them
            return m_overrideStorageLayers.Prepend(m_baselineStorageLayer)
                    .Where(stratum => stratum.ContainsKey(id))
                    .SelectMany(stratum => stratum[id].Keys)
                    .Distinct()
                    .ToArray();
        }

        internal PseudoPropertyBag GetBaselinePropertyBagFor (Guid id)
        {
            if (!m_baselineStorageLayer.TryGetValue(id, out PseudoPropertyBag propertyBag))
            {
                propertyBag = new PseudoPropertyBag(this);
                m_baselineStorageLayer.Add(id, propertyBag);
            }

            return propertyBag;
        }

        internal PseudoPropertyBag GetOverridePropertyBagFor (int overrideLayer, Guid id)
        {
            if (!m_overrideStorageLayers[overrideLayer].TryGetValue(id, out PseudoPropertyBag propertyBag))
            {
                propertyBag = new PseudoPropertyBag(this);
                m_overrideStorageLayers[overrideLayer].Add(id, propertyBag);
            }

            return propertyBag;
        }

        private void OnObjectDataAccessManagerAdded (ObjectDataAccessManager odam)
        {
            m_objectAccess.Add(odam.Id, odam);
            odam.LayerDataRemoved -= this.Odam_LayerDataRemoved;
            odam.LayerDataRemoved += this.Odam_LayerDataRemoved;

            odam.LayerDataSet -= this.Odam_LayerDataSet;
            odam.LayerDataSet += this.Odam_LayerDataSet;
        }

        /// <summary>
        /// Releases an access manager once no property access object is attached to it and its id holds no value in any layer, so the
        /// store only keeps managers for ids that hold data or are being watched, however many ids come and go (AJU-39). A manager
        /// an access object holds is never released. Property bags left with nothing in them go with it.
        /// </summary>
        private void ReleaseAccessManagerIfUnused (ObjectDataAccessManager odam)
        {
            if (odam.HasAccessObjects || this.HoldsAnyValue(odam.Id))
            {
                return;
            }

            if (m_baselineStorageLayer.TryGetValue(odam.Id, out PseudoPropertyBag baselineBag) && baselineBag.IsEmpty)
            {
                m_baselineStorageLayer.Remove(odam.Id);
            }

            foreach (Stratum stratum in m_overrideStorageLayers)
            {
                if (stratum.TryGetValue(odam.Id, out PseudoPropertyBag overrideBag) && overrideBag.IsEmpty)
                {
                    stratum.Remove(odam.Id);
                }
            }

            if (m_objectAccess.TryGetValue(odam.Id, out ObjectDataAccessManager registered) && ReferenceEquals(registered, odam))
            {
                this.OnObjectDataAccessManagerRemoved(odam);
            }
        }

        private bool HoldsAnyValue (Guid id)
        {
            if (m_baselineStorageLayer.TryGetValue(id, out PseudoPropertyBag baselineBag) && !baselineBag.IsEmpty)
            {
                return true;
            }

            foreach (Stratum stratum in m_overrideStorageLayers)
            {
                if (stratum.TryGetValue(id, out PseudoPropertyBag overrideBag) && !overrideBag.IsEmpty)
                {
                    return true;
                }
            }

            return false;
        }

        private void OnObjectDataAccessManagerRemoved (ObjectDataAccessManager odam)
        {
            m_objectAccess.Remove(odam.Id);
            odam.LayerDataRemoved -= this.Odam_LayerDataRemoved;
            odam.LayerDataSet -= this.Odam_LayerDataSet;
        }

        private void Odam_LayerDataSet (object sender, StratabasePropertyChangeEventArgs e)
        {
            // Property access objects listen to the access manager directly, so they have already seen this change
            if (e.SuppressStoreEvents)
            {
                return;
            }

            if (e.IsBaseline)
            {
                this.BaselineDataChanged?.Invoke(this, new BaselineStratumModificationEventArgs(e.ItemId, e.PropertyName, e.OldValue, e.NewValue, false));
            }
            else
            {
                this.OverrideDataChanged?.Invoke(this, new OverrideStratumModificationEventArgs(e.LayerIndex, e.ItemId, e.PropertyName, e.OldValue, e.NewValue, false));
            }
        }

        private void Odam_LayerDataRemoved (object sender, StratabasePropertyChangeEventArgs e)
        {
            // Property access objects listen to the access manager directly, so they have already seen this change
            if (e.SuppressStoreEvents)
            {
                return;
            }

            if (e.IsBaseline)
            {
                this.BaselineDataChanged?.Invoke(this, new BaselineStratumModificationEventArgs(e.ItemId, e.PropertyName, e.OldValue, null, true));
            }
            else
            {
                this.OverrideDataChanged?.Invoke(this, new OverrideStratumModificationEventArgs(e.LayerIndex, e.ItemId, e.PropertyName, e.OldValue, null, true));
            }
        }

        // ===========================[ Utility Classes ]======================================

        /// <summary>
        /// Manager of all changes and interactions, focused on a particular object.
        /// ALL CHANGES GO THROUGH HERE! This ensures proper routing of events. Stores properties for a given object (indicated by <see cref="Id"/>).
        /// </summary>
        internal class ObjectDataAccessManager
        {
            // How many property access objects are attached. The store's own subscriptions are deliberately not counted: the store
            //  subscribes to every manager, so counting it would keep every manager alive forever.
            private int m_accessObjectCount;

            public ObjectDataAccessManager (Stratabase stratabase, Guid id)
            {
                this.SB = stratabase;
                this.Id = id;

                this.SB.OnObjectDataAccessManagerAdded(this);
            }

            internal event EventHandler<StratabasePropertyChangeEventArgs> LayerDataSet;
            internal event EventHandler<StratabasePropertyChangeEventArgs> LayerDataRemoved;
            internal event EventHandler<StratabaseListElementsChangedEventArgs> LayerListElementsChanged;
            internal event EventHandler<StratabaseChangeEventArgs> LayerListElementsCleared;

            public Guid Id { get; }
            public Stratabase SB { get; }

            /// <summary>
            /// True while any property access object is attached to this manager
            /// </summary>
            public bool HasAccessObjects => m_accessObjectCount > 0;

            /// <summary>
            /// Determines the active layer set, if any
            /// </summary>
            /// <param name="propertyName">The property to look for</param>
            /// <param name="activeLayer">The active layer found or -1 for Baseline (or not set of return is false)</param>
            /// <returns>True if the active layer is found, false if the property is not set</returns>
            public bool TryFindActiveLayer (string propertyName, out int activeLayer)
            {
                return this.TryFindActiveLayer(this.SB.OverrideLayerCount - 1, propertyName, out activeLayer);
            }

            /// <summary>
            /// Determines the active layer set, if any
            /// </summary>
            /// <param name="startingTestLayerIndex">What override layer to start looking at, or -1 for baseline</param>
            /// <param name="propertyName">The property to look for</param>
            /// <param name="activeLayer">The active layer found or -1 for Baseline (or not set of return is false)</param>
            /// <returns>True if the active layer is found, false if the property is not set</returns>
            public bool TryFindActiveLayer (int startingTestLayerIndex, string propertyName, out int activeLayer)
            {
                if (this.SearchForFirstOverrideLayerIndexSet(startingTestLayerIndex, propertyName, out activeLayer))
                {
                    return true;
                }
                else if (this.HasBaselineValueSet(propertyName))
                {
                    activeLayer = kActiveLayerBaseline;
                    return true;
                }

                activeLayer = kActiveLayerNotSet;
                return false;
            }

            public bool ObliteratePropertyStorageInBaseline (string propertyName, bool notifyStore = true)
            {
                if (this.SB.GetBaselinePropertyBagFor(this.Id).PullValueOut(propertyName, out object oldValue))
                {
                    this.LayerDataRemoved?.Invoke(this,
                        new StratabasePropertyChangeEventArgs
                        {
                            ItemId = this.Id,
                            PropertyName = propertyName,
                            OldValue = oldValue,
                            NewValue = null,
                            SuppressStoreEvents = !notifyStore,
                        }
                    );
                    return true;
                }

                return false;
            }

            public Result<object> ObliteratePropertyStorageInLayer (int overrideLayer, string propertyName, bool notifyStore = true)
            {
                if (this.SB.GetOverridePropertyBagFor(overrideLayer, this.Id).PullValueOut(propertyName, out object oldValue))
                {
                    this.LayerDataRemoved?.Invoke(this,
                        new StratabasePropertyChangeEventArgs
                        {
                            ItemId = this.Id,
                            LayerIndex = overrideLayer,
                            PropertyName = propertyName,
                            OldValue = oldValue,
                            NewValue = null,
                            SuppressStoreEvents = !notifyStore,
                        }
                    );
                    return true;
                }

                return false;
            }

            // ------------- Generate PA ----------------

            public StrataPropertyValueAccess<TProp> GeneratePropertyValueAccess<TProp> (string propertyName)
            {
                return new StrataPropertyValueAccess<TProp>(this, propertyName);
            }

            public StrataPropertyListAccess<TElement> GenerateListPropertyAccess<TElement> (string propertyName)
            {
                return new StrataPropertyListAccess<TElement>(this, propertyName);
            }

            // ------------- Set Value ----------------

            public bool SetBaselineValue (string property, object newValue, bool notifyStore = true)
            {
                if (this.SB.GetBaselinePropertyBagFor(this.Id).SetValue(property, newValue, out object oldValue))
                {
                    this.LayerDataSet?.Invoke(this,
                        new StratabasePropertyChangeEventArgs
                        {
                            ItemId = this.Id,
                            PropertyName = property,
                            OldValue = oldValue,
                            NewValue = newValue,
                            SuppressStoreEvents = !notifyStore,
                        }
                    );
                    return true;
                }

                return false;
            }

            public bool SetOverrideValue (int overrideLayerIndex, string property, object newValue, bool notifyStore = true)
            {
                if (this.SB.GetOverridePropertyBagFor(overrideLayerIndex, this.Id).SetValue(property, newValue, out object oldValue))
                {
                    this.LayerDataSet?.Invoke(this,
                        new StratabasePropertyChangeEventArgs
                        {
                            ItemId = this.Id,
                            LayerIndex = overrideLayerIndex,
                            PropertyName = property,
                            OldValue = oldValue,
                            NewValue = newValue,
                            SuppressStoreEvents = !notifyStore,
                        }
                    );
                    return true;
                }

                return false;
            }

            // ------------- Element Management: Insert / Remove ----------------

            public bool EstablishListElementType(string propertyName, Type elementType, bool clearIfIncorrectElementsExist)
            {
                bool soFarSoGood = true;
                if (!this.SB.GetBaselinePropertyBagFor(this.Id).EnsureListElementsOfType(propertyName, elementType, clearIfIncorrectElementsExist))
                {
                    soFarSoGood = false;
                }
                for (int overrideLayerIndex = 0; overrideLayerIndex < this.SB.OverrideLayerCount; ++overrideLayerIndex)
                {
                    if (!this.SB.GetOverridePropertyBagFor(overrideLayerIndex, this.Id).EnsureListElementsOfType(propertyName, elementType, clearIfIncorrectElementsExist))
                    {
                        soFarSoGood = false;
                    }
                }

                return soFarSoGood;
            }

            public bool InsertElementIntoBaselineList (string propertyName, int elementIndex, object newElement)
            {
                if (this.SB.GetBaselinePropertyBagFor(this.Id).InsertElement(propertyName, elementIndex, newElement))
                {
                    this.LayerListElementsChanged?.Invoke(this,
                        new StratabaseListElementsChangedEventArgs
                        {
                            ItemId = this.Id,
                            PropertyName = propertyName,
                            ElementIndex = elementIndex,
                            Element = newElement,
                            WasElementAdded = true,
                        }
                    );

                    return true;
                }

                return false;
            }

            public bool InsertElementIntoOverrideLayerList (int overrideLayerIndex, string propertyName, int elementIndex, object newElement)
            {
                if (this.SB.GetOverridePropertyBagFor(overrideLayerIndex, this.Id).InsertElement(propertyName, elementIndex, newElement))
                {
                    this.LayerListElementsChanged?.Invoke(this,
                        new StratabaseListElementsChangedEventArgs
                        {
                            ItemId = this.Id,
                            PropertyName = propertyName,
                            LayerIndex = overrideLayerIndex,
                            ElementIndex = elementIndex,
                            Element = newElement,
                            WasElementAdded = true,
                        }
                    );

                    return true;
                }

                return false;
            }

            public bool AddElementIntoBaselineList (string propertyName, object newElement)
            {
                if (this.SB.GetBaselinePropertyBagFor(this.Id).AddElement(propertyName, newElement, out int elementIndex))
                {
                    this.LayerListElementsChanged?.Invoke(this,
                        new StratabaseListElementsChangedEventArgs
                        {
                            ItemId = this.Id,
                            PropertyName = propertyName,
                            ElementIndex = elementIndex,
                            Element = newElement,
                            WasElementAdded = true,
                        }
                    );

                    return true;
                }

                return false;
            }

            public bool AddElementIntoOverrideList (int overrideLayerIndex, string propertyName, object newElement)
            {
                if (this.SB.GetOverridePropertyBagFor(overrideLayerIndex, this.Id).AddElement(propertyName, newElement, out int elementIndex))
                {
                    this.LayerListElementsChanged?.Invoke(this,
                        new StratabaseListElementsChangedEventArgs
                        {
                            ItemId = this.Id,
                            PropertyName = propertyName,
                            LayerIndex = overrideLayerIndex,
                            ElementIndex = elementIndex,
                            Element = newElement,
                            WasElementAdded = true,
                        }
                    );

                    return true;
                }

                return false;
            }

            public bool RemoveElementFromBaselineList (string propertyName, int elementIndex)
            {
                if (this.SB.GetBaselinePropertyBagFor(this.Id).RemoveElementAt(propertyName, elementIndex, out object removedElement))
                {
                    this.LayerListElementsChanged?.Invoke(this,
                        new StratabaseListElementsChangedEventArgs
                        {
                            ItemId = this.Id,
                            PropertyName = propertyName,
                            ElementIndex = elementIndex,
                            Element = removedElement,
                            WasElementAdded = false,
                        }
                    );

                    return true;
                }

                return false;
            }

            public bool RemoveElementFromOverrideLayerList (int overrideLayerIndex, string propertyName, int elementIndex)
            {
                if (this.SB.GetOverridePropertyBagFor(overrideLayerIndex, this.Id).RemoveElementAt(propertyName, elementIndex, out object removedElement))
                {
                    this.LayerListElementsChanged?.Invoke(this,
                        new StratabaseListElementsChangedEventArgs
                        {
                            ItemId = this.Id,
                            PropertyName = propertyName,
                            LayerIndex = overrideLayerIndex,
                            ElementIndex = elementIndex,
                            Element = removedElement,
                            WasElementAdded = false,
                        }
                    );

                    return true;
                }

                return false;
            }

            public void RemoveAllElementsInBaselineList (string propertyName)
            {
                this.SB.GetBaselinePropertyBagFor(this.Id).ClearListElements(propertyName);
                this.LayerListElementsCleared?.Invoke(this,
                    new StratabaseChangeEventArgs
                    {
                        ItemId = this.Id,
                        PropertyName = propertyName,
                    }
                );
            }

            public void RemoveAllElementsInOverrideLayerList (int overrideLayerIndex, string propertyName)
            {
                this.SB.GetOverridePropertyBagFor(overrideLayerIndex, this.Id).ClearListElements(propertyName);
                this.LayerListElementsCleared?.Invoke(this,
                    new StratabaseChangeEventArgs
                    {
                        ItemId = this.Id,
                        LayerIndex = overrideLayerIndex,
                        PropertyName = propertyName,
                    }
                );
            }

            // Each reset sets a copy of the whole source list, the way the list access's resets do, so the target layer gets a
            //  list even when it held none, and access objects and the store's events hear of it like any other set. With no
            //  list in the source there is nothing to copy, and the target is left as it was.

            public void ResetListLayerByCopyingElements (int overrideLayerToCopyFrom, int overrideLayerToCopyTo, string propertyName)
            {
                if (this.TryCopyStoredList(overrideLayerToCopyFrom, propertyName, out object listCopy))
                {
                    this.SetOverrideValue(overrideLayerToCopyTo, propertyName, listCopy);
                }
            }

            public void ResetListLayerByCopyingElementsFromBaseline (int overrideLayerToCopyTo, string propertyName)
            {
                if (this.TryCopyStoredList(kActiveLayerBaseline, propertyName, out object listCopy))
                {
                    this.SetOverrideValue(overrideLayerToCopyTo, propertyName, listCopy);
                }
            }

            public void ResetBaselineByCopyingElementsFrom (int overrideLayerToCopyFrom, string propertyName)
            {
                if (this.TryCopyStoredList(overrideLayerToCopyFrom, propertyName, out object listCopy))
                {
                    this.SetBaselineValue(propertyName, listCopy);
                }
            }

            private bool TryCopyStoredList (int layerIndex, string propertyName, out object listCopy)
            {
                if (this.SB.TryReadStored(layerIndex, this.Id, propertyName, out IList storedList) && storedList != null)
                {
                    listCopy = DetachStoreEditedValue(storedList);
                    return true;
                }

                listCopy = null;
                return false;
            }

            // ------------- Get Value ----------------

            public bool TryGetBaselineValue<T> (string property, out T value)
            {
                return this.SB.TryReadStored(kActiveLayerBaseline, this.Id, property, out value);
            }

            public bool SearchForFirstSetValue<T> (int layerStartIndex, string property, out T value)
            {
                // Only the first layer holding the property is read, since that is the effective value. One that is not a T
                //  reads as unset, rather than letting a lower layer's value show through from under it.
                if (this.SearchForFirstOverrideLayerIndexSet(layerStartIndex, property, out int overrideLayerIndex))
                {
                    return this.TryGetOverrideValue(overrideLayerIndex, property, out value);
                }

                return this.TryGetBaselineValue(property, out value);
            }

            public bool SearchForFirstOverrideLayerIndexSet (int layerStartIndex, string property, out int overrideLayerIndex)
            {
                int layer = layerStartIndex;
                while (layer >= 0)
                {
                    if (this.HasOverrideValueSet(layer, property))
                    {
                        overrideLayerIndex = layer;
                        return true;
                    }

                    --layer;
                }

                overrideLayerIndex = -2;
                return false;
            }

            public bool TryGetOverrideValue<T> (int layerIndex, string property, out T value)
            {
                return this.SB.TryReadStored(layerIndex, this.Id, property, out value);
            }

            public bool HasBaselineValueSet (string property)
            {
                return this.SB.m_baselineStorageLayer.TryGetValue(this.Id, out PseudoPropertyBag propertyBag)
                        && propertyBag.ContainsKey(property);
            }

            public int GetElementCountFromBaseline (string property)
            {
                return this.SB.CountStoredElements(kActiveLayerBaseline, this.Id, property);
            }

            public int GetElementCountFromOverrideLayer (int layerIndex, string property)
            {
                return this.SB.CountStoredElements(layerIndex, this.Id, property);
            }

            public bool TryGetBaselineElementValue<T> (string property, int elementIndex, out T value)
            {
                return this.SB.TryReadStoredElement(kActiveLayerBaseline, this.Id, property, elementIndex, out value);
            }


            public bool TryGetOverrideElementValue<T> (int layerIndex, string property, int elementIndex, out T value)
            {
                return this.SB.TryReadStoredElement(layerIndex, this.Id, property, elementIndex, out value);
            }

            public bool HasOverrideValueSet (int layerIndex, string property)
            {
                return this.SB.m_overrideStorageLayers[layerIndex].TryGetValue(this.Id, out PseudoPropertyBag propertyBag)
                        && propertyBag.ContainsKey(property);
            }

            public void ClearAll (bool notifyOfRemovals = true)
            {
                this.SB.m_baselineStorageLayer.Remove(this.Id);
                foreach (Stratum stratum in this.SB.m_overrideStorageLayers)
                {
                    stratum.Remove(this.Id);
                }

                // One event for the whole id, with an empty property name, raised once the values are gone. Access objects
                //  always hear it, since they cache what is set and would otherwise keep reporting values that are gone.
                //  notifyOfRemovals only decides whether the store-wide events go out, the same as an import's notifyOfChanges.
                this.LayerDataRemoved?.Invoke(this,
                    new StratabasePropertyChangeEventArgs
                    {
                        ItemId = this.Id,
                        PropertyName = String.Empty,
                        SuppressStoreEvents = !notifyOfRemovals,
                    }
                );

                // Only after the event, so listeners heard the clear through this manager. A manager an access object still holds
                //  is never released: dropping it would leave that access on a manager the store no longer routes through, and the
                //  next write would go to a new one it never hears from.
                this.SB.ReleaseAccessManagerIfUnused(this);
            }

            /// <summary>
            /// Called by a property access object as it attaches to this manager
            /// </summary>
            public void HandleAccessAttached () => ++m_accessObjectCount;

            /// <summary>
            /// Called by a property access object as it is disposed. The manager is released once nothing else is attached and its
            /// id holds no value.
            /// </summary>
            public void HandleAccessWithdrawn ()
            {
                --m_accessObjectCount;
                this.SB.ReleaseAccessManagerIfUnused(this);
            }
        }

        internal class PseudoPropertyBag
        {
            private readonly Stratabase m_stratabase;
            internal readonly Dictionary<string, object> m_storage;
            private readonly Dictionary<string, Type> m_propertyListElementTypeRestriction = new Dictionary<string, Type>();

            // The elements an indexed list had before it was stored shorter. Nothing in the saved json says how long a list is, so
            //  this lasts as long as the store does, and a store loaded from json has none. Most objects never have one, so it is
            //  null until there is something in it.
            private HashSet<string> m_elementsPastTheEnd;

            public PseudoPropertyBag (Stratabase stratabase)
            {
                m_stratabase = stratabase;
                m_storage = new Dictionary<string, object>();
            }

            public PseudoPropertyBag (Stratabase stratabase, Dictionary<string, object> storage)
            {
                m_stratabase = stratabase;
                m_storage = storage;

                // Only for the lists the store edits in place. Any other IList (an array, an ArrayList) is one stored value, and may
                //  have no generic argument to read an element type from.
                foreach (KeyValuePair<string,object> kvps in m_storage.Where(kvp => kvp.Value is IList && IsStoreEditedListType(kvp.Value.GetType())))
                {
                    m_propertyListElementTypeRestriction[kvps.Key] = kvps.Value.GetType().GetGenericArguments()[0];
                }
            }

            // ==========================[ Properties ]===================================
            public IEnumerable<string> Keys => m_storage.Keys;

            /// <summary>
            /// Holds no value and no established list element type, so dropping it loses nothing
            /// </summary>
            public bool IsEmpty => m_storage.Count == 0 && m_propertyListElementTypeRestriction.Count == 0;

            // ==========================[ Retrieval Methods ]=============================
            public bool TryGetValue (string propertyName, out object value) => this.m_storage.TryGetValue(propertyName, out value);
            public bool TryGetValue<T> (string propertyName, out T value)
            {
                if (this.TryGetValue(propertyName, out object objValue))
                {
                    return TryReadStoredAs(objValue, out value);
                }

                value = default;
                return false;
            }

            public bool TryGetElementValue (string propertyName, int elementIndex, out object value)
            {
                return this.TryGetElementValue<object>(propertyName, elementIndex, out value);
            }

            public bool TryGetElementValue<T> (string propertyName, int elementIndex, out T value)
            {
                if (m_storage.TryGetValue(propertyName, out object listObj)
                    && listObj is IList list
                    && elementIndex >= 0
                    && elementIndex < list.Count)
                {
                    return TryReadStoredAs(list[elementIndex], out value);
                }

                value = default;
                return false;
            }

            public bool PullValueOut (string propertyName, out object oldValue)
            {
                if (m_storage.TryGetValue(propertyName, out oldValue))
                {
                    return m_storage.Remove(propertyName);
                }

                return false;
            }

            /// <summary>Whether the property is an element its indexed list no longer has</summary>
            public bool IsPastIndexedListEnd (string propertyName) => m_elementsPastTheEnd?.Contains(propertyName) == true;

            // ==========================[ Modifier Methods ]=============================

            /// <summary>Notes that an indexed list has only so many elements now, whatever is stored for it past that</summary>
            public void NoteIndexedListLength (string listPropertyName, int length)
            {
                foreach (string name in m_storage.Keys)
                {
                    if (TryParseElementName(name, out string listName, out int index) && (listName == listPropertyName) && (index >= length))
                    {
                        m_elementsPastTheEnd ??= new HashSet<string>();
                        m_elementsPastTheEnd.Add(name);
                    }
                }
            }

            /// <summary>Notes that an element was set, which puts it back in its indexed list whether or not that changes its value</summary>
            public void NoteElementSet (string propertyName) => m_elementsPastTheEnd?.Remove(propertyName);

            public bool SetValue (string propertyName, object newValue, out object oldValue)
            {
                this.NoteElementSet(propertyName);

                if (!m_storage.TryGetValue(propertyName, out oldValue))
                {
                    m_storage.Add(propertyName, newValue);
                    return true;
                }
                else if (!m_stratabase.ValueEqualityTester(oldValue, newValue))
                {
                    m_storage[propertyName] = newValue;
                    return true;
                }

                return false;
            }

            public bool EnsureListElementsOfType(string propertyName, Type targetElementType, bool clearIfIncorrectElementsExist)
            {
                if (!m_propertyListElementTypeRestriction.TryGetValue(propertyName, out Type currentElementType))
                {
                    // It's fully non-established, establish it and move on
                    m_propertyListElementTypeRestriction[propertyName] = targetElementType;
                    return true;
                }

                if (currentElementType == targetElementType)
                {
                    // It's already correct, no need to do more
                    return true;
                }

                if (!m_storage.TryGetValue(propertyName, out object stored))
                {
                    // A type was established but no list was ever made of it, so there is nothing to convert
                    m_propertyListElementTypeRestriction[propertyName] = targetElementType;
                    return true;
                }

                if (stored is IList listTracker)
                {
                    // The list itself says what it holds. The type on record can be out of date: a whole list of another type may
                    //  have been set since.
                    if (IsStoreEditedListType(listTracker.GetType()))
                    {
                        currentElementType = listTracker.GetType().GenericTypeArguments[0];
                    }

                    if (currentElementType == targetElementType)
                    {
                        // Everything is right!
                        return true;
                    }

                    Logger.LogInfo($"{nameof(Stratabase)}::{propertyName} - attempting to ensure list elements of type {targetElementType.Name} - existing storage had a different element type {currentElementType.Name} instead!");

                    if (listTracker.Count == 0)
                    {
                        // It wan't right - but that's ok because it was empty anyway
                        _StartOver();
                        return true;
                    }

                    if (currentElementType.IsAssignableTo(targetElementType))
                    {
                        // It wasn't right - but it's still ok because the element type was of one castable to the new type. The
                        //  type on record stays the narrower one: with the wider type there, the next add from a list access of
                        //  the narrower type would find a mismatch and clear the list.
                        Logger.LogInfo($"{nameof(Stratabase)}::{propertyName} - target type is assignable from existing type - so reallocating the list and keeping the elements");
                        m_storage.Remove(propertyName);
                        IList newList = _DoListCreation();
                        newList.AddEach(listTracker);
                        return true;
                    }

                    if (clearIfIncorrectElementsExist)
                    {
                        // Everything is not right, but we got the go ahead to wipe it all out and start over
                        _StartOver();
                        return true;
                    }
                    else
                    {
                        // Everything is not right, and we can't start over :(
                        return false;
                    }
                }
                else
                {
                    Logger.LogInfo($"{nameof(Stratabase)}::{propertyName} - attempting to ensure list elements of type {targetElementType.Name} - existing storage was not a list at all! Overwriting to be a list.");
                    _StartOver();
                    return true;
                }

                void _StartOver ()
                {
                    // The new type has to go on record too, or the next add finds the old one, takes the list for the wrong
                    //  type, and wipes what the last add put in it
                    m_storage.Remove(propertyName);
                    m_propertyListElementTypeRestriction[propertyName] = targetElementType;
                    _DoListCreation();
                }

                IList _DoListCreation ()
                {
                    IList _listTracker = StrataListElementType.For(targetElementType).CreateList();
                    m_storage.Add(propertyName, _listTracker);
                    return _listTracker;
                }
            }

            public bool InsertElement (string propertyName, int elementIndex, object newElement)
            {
                if (!m_storage.TryGetValue(propertyName, out object listTrackerObj) || listTrackerObj is not IList listTracker)
                {
                    Type elementType = null;
                    if (m_propertyListElementTypeRestriction.TryGetValue(propertyName, out Type restrictedType))
                    {
                        elementType = restrictedType;
                    }
                    else if (newElement != null)
                    {
                        elementType = newElement.GetType();
                        m_propertyListElementTypeRestriction[propertyName] = elementType;
                    }

                    // We couldn't establish a valid element type
                    if (elementType == null)
                    {
                        return false;
                    }

                    listTracker = StrataListElementType.For(elementType).CreateList();
                    m_storage.Add(propertyName, listTracker);
                }

                if (elementIndex == -1)
                {
                    elementIndex = listTracker.Count - 1;
                }

                if (listTracker.Count < elementIndex || elementIndex < 0)
                {
                    return false;
                }

                listTracker.Insert(elementIndex, newElement);
                return true;
            }

            public bool AddElement (string propertyName, object newElement, out int newElementIndex)
            {
                if (!m_storage.TryGetValue(propertyName, out object listTrackerObj) || !(listTrackerObj is IList listTracker))
                {
                    if (newElement == null)
                    {
                        newElementIndex = -1;
                        return false;
                    }

                    // The list is of the element type set for the property, as InsertElement makes it, and only of the
                    //  element's own type when none is set. A list access of a base class whose first add is derived
                    //  would otherwise store a list of the derived type, which it can't read back as its own.
                    if (!m_propertyListElementTypeRestriction.TryGetValue(propertyName, out Type elementType) || elementType == null)
                    {
                        elementType = newElement.GetType();
                        m_propertyListElementTypeRestriction[propertyName] = elementType;
                    }

                    listTracker = StrataListElementType.For(elementType).CreateList();
                    m_storage.Add(propertyName, listTracker);
                }

                newElementIndex = listTracker.Count;
                listTracker.Insert(newElementIndex, newElement);
                return true;
            }

            public bool RemoveElementAt (string propertyName, int elementIndex, out object element)
            {
                if (m_storage.TryGetValue(propertyName, out object listTrackerObj)
                    && listTrackerObj is IList listTracker
                    && elementIndex >= 0
                    && elementIndex < listTracker.Count)
                {
                    element = listTracker[elementIndex];
                    listTracker.RemoveAt(elementIndex);
                    return true;
                }

                element = null;
                return false;
            }

            public void ClearListElements (string propertyName)
            {
                if (m_storage.TryGetValue(propertyName, out object listTrackerObj) && listTrackerObj is IList listTracker)
                {
                    listTracker.Clear();
                }
            }

            // ==========================[ Search Methods Methods ]=============================

            public bool ContainsKey (string property) => m_storage.ContainsKey(property);

        }

        private class Stratum : Dictionary<Guid, PseudoPropertyBag> { }
    }
}
