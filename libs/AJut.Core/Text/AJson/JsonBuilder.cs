namespace AJut.Text.AJson
{
    using System;
    using System.Collections;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;

    /// <summary>
    /// V2 builder for constructing json programmatically (no parsing involved). Walks an
    /// in-memory tree of builder nodes and emits a JsonValue tree at <see cref="Finalize"/>
    /// time. No text coherence machinery - serialization happens via <see cref="JsonWriter"/>
    /// when something asks for ToString.
    /// </summary>
    public sealed class JsonBuilder
    {
        /// <summary>
        /// How many values one build leaves out for holding themselves or nesting too deep before it stops writing nested values.
        /// It is far more than a tree whose items each hold their parent comes to. What it stops is objects that all hold each
        /// other: every path through them is a different one, and following each to its end would never finish.
        /// </summary>
        private const int kMaxValuesLeftOut = 100_000;

        // What has already been logged as left out (see LeaveOutAndReport), so each is logged once
        private static readonly ConcurrentDictionary<string, byte> g_loggedAsLeftOut = new ConcurrentDictionary<string, byte>();

        private readonly BuildState m_build;
        private string m_value;
        private bool m_isDocumentProperty;

        // Set on a value builder that is json's null literal: a null property value, array item, or value built on its own
        private bool m_isNull;

        // ===============================[ Construction ]===========================
        internal JsonBuilder (JsonBuilderSettings settings) : this(settings, new BuildState())
        {
        }

        internal JsonBuilder (JsonBuilder parent) : this(parent.BuilderSettings, parent.m_build)
        {
            this.Parent = parent;
        }

        private JsonBuilder (JsonBuilderSettings settings, BuildState build)
        {
            m_build = build;
            this.Key = String.Empty;
            this.BuilderSettings = settings ?? JsonBuilderSettings.Default;
            this.Children = new List<JsonBuilder>();
            this.ArrayIndex = -1;
        }

        /// <summary>
        /// Root value builder constructor - converts the provided instance into a builder tree.
        /// </summary>
        internal JsonBuilder (JsonBuilderSettings settings, object value) : this(settings)
        {
            // Scalars start as a value; a complex object or array has to hold off so
            // FillOutJsonBuilderForObject can StartDocument / StartArray on it. Flagging IsValue
            // unconditionally here was the "start a document inside a value" bug.
            this.IsValue = value == null || JsonHelper.IsValueData(value, this.BuilderSettings);

            // A null is json's null literal. A value with no text is written as nothing at all: a key with nothing after
            //  it, which a read drops, or an empty array slot.
            m_isNull = value == null;
            JsonHelper.FillOutJsonBuilderForObject(value, this);
        }

        // ===============================[ Properties ]===========================
        public JsonBuilderSettings BuilderSettings { get; set; }

        public JsonBuilder Parent { get; private set; }

        public List<JsonBuilder> Children { get; private set; }

        public int ArrayIndex { get; private set; }

        /// <summary>
        /// Set if this builder represents a document key/value pair entry.
        /// </summary>
        public string Key { get; set; }

        /// <summary>
        /// Set if this builder represents a document key/value pair entry - the value side of the pair.
        /// </summary>
        public JsonBuilder DocumentKVPValue { get; internal set; }

        public bool IsUnset => !this.IsDocument && !this.IsArray && !this.IsValue;
        public bool IsDocument { get; private set; }
        public bool IsArray { get; private set; }
        public bool IsValue { get; private set; }

        /// <summary>
        /// Set if this builder is a document key/value pair entry: one <see cref="StartProperty"/> or <see cref="AddProperty"/>
        /// made, or one given a <see cref="Key"/>. An empty string is a valid key, so a pair made under one is still a pair, and
        /// puts its value in <see cref="DocumentKVPValue"/> like any other; going by the key alone left it out of its document.
        /// </summary>
        public bool IsDocumentKVP => m_isDocumentProperty || (this.Key != String.Empty);
        public bool IsArrayItem => this.ArrayIndex != -1;

        public string Value
        {
            get => m_value;
            set
            {
                if (m_value != value)
                {
                    m_value = value;
                    this.IsValue = true;
                }
            }
        }

        public bool IsValueUsualQuoteTarget { get; set; }

        /// <summary>
        /// Get-only members to write on top of the defaults of the value written into this builder, from a
        /// <see cref="JsonIncludeReadOnlyInWriteAttribute"/> on the member that holds it. Null when there are none.
        /// </summary>
        internal ReadOnlyWriteIncludes ReadOnlyIncludes { get; set; }

        /// <summary>
        /// Whether the value meant for this builder was left out of the build (see <see cref="TryBeginWriting"/>), so whatever
        /// made the builder can leave out the entry too, or write a null where the entry has to stay
        /// </summary>
        internal bool IsLeftOut { get; private set; }

        // ===============================[ Public Interface Methods ]===========================
        public JsonBuilder StartProperty (string propertyName)
        {
            if (this.IsUnset)
            {
                this.IsDocument = true;
            }

            if (this.IsDocument)
            {
                JsonBuilder child = new JsonBuilder(this);
                child.Key = propertyName;
                child.m_isDocumentProperty = true;
                this.Children.Add(child);
                return child;
            }

            throw new InvalidOperationException("StartProperty can only be called on a document builder");
        }

        public JsonBuilder StartDocument ()
        {
            if (this.IsArray)
            {
                JsonBuilder arrayItem = new JsonBuilder(this);
                arrayItem.ArrayIndex = this.Children.Count;
                arrayItem.IsDocument = true;
                this.Children.Add(arrayItem);
                return arrayItem;
            }
            if (this.IsDocument)
            {
                throw new InvalidOperationException("Tried to start a document inside a document, did you mean to use AddProperty?");
            }
            if (this.IsValue)
            {
                throw new InvalidOperationException("Tried to start a document inside a value");
            }

            if (this.IsDocumentKVP)
            {
                this.DocumentKVPValue = new JsonBuilder(this);
                this.DocumentKVPValue.IsDocument = true;
                return this.DocumentKVPValue;
            }

            this.IsDocument = true;
            return this;
        }

        public JsonBuilder StartArray ()
        {
            if (this.IsArray)
            {
                JsonBuilder arrayItem = new JsonBuilder(this);
                arrayItem.ArrayIndex = this.Children.Count;
                arrayItem.IsArray = true;
                this.Children.Add(arrayItem);
                return arrayItem;
            }
            if (this.IsDocument)
            {
                throw new InvalidOperationException("Tried to start an array inside a document, did you mean to use AddProperty?");
            }
            if (this.IsValue)
            {
                throw new InvalidOperationException("Tried to start an array inside a value");
            }

            if (this.IsDocumentKVP)
            {
                this.DocumentKVPValue = new JsonBuilder(this);
                this.DocumentKVPValue.IsArray = true;
                return this.DocumentKVPValue;
            }

            this.IsArray = true;
            return this;
        }

        /// <summary>
        /// Adds a property to this document, its value written the way its type is. A null is left out.
        /// </summary>
        /// <param name="propertyName">The key</param>
        /// <param name="propertyValue">The value</param>
        /// <param name="isUsuallyQuoted">
        /// False to write bare a single value that is usually quoted, such as a string already holding a number's text. That text
        /// goes in as it is, so it has to be json by itself. True leaves it to the value's type, which writes a number or a bool
        /// bare.
        /// </param>
        public JsonBuilder AddProperty (string propertyName, object propertyValue, bool isUsuallyQuoted = true)
        {
            if (this.IsDocument)
            {
                if (propertyValue != null)
                {
                    JsonBuilder child = new JsonBuilder(this);
                    child.Key = propertyName;
                    child.m_isDocumentProperty = true;
                    child.DocumentKVPValue = new JsonBuilder(child);
                    child.DocumentKVPValue.IsValueUsualQuoteTarget = isUsuallyQuoted;

                    // Only a scalar starts as a value. A document or array has to start unset so
                    //  FillOutJsonBuilderForObject can StartDocument or StartArray on it, the same
                    //  rule as the root value-builder constructor.
                    child.DocumentKVPValue.IsValue = JsonHelper.IsValueData(propertyValue, this.BuilderSettings);
                    JsonHelper.FillOutJsonBuilderForObject(propertyValue, child.DocumentKVPValue);

                    // Whatever wrote the value usually chose its quotes. False takes them off, but only for a type that is usually
                    //  quoted: generated code passes false for every number, and a converter registered for one may have written
                    //  text that needs its quotes.
                    if (!isUsuallyQuoted && child.DocumentKVPValue.IsValue && JsonHelper.IsUsuallyQuotedFor(propertyValue.GetType()))
                    {
                        child.DocumentKVPValue.IsValueUsualQuoteTarget = false;
                    }

                    if (!child.DocumentKVPValue.IsLeftOut)
                    {
                        this.Children.Add(child);
                    }
                }
                return this;
            }

            throw new InvalidOperationException("AddProperty can only be called on documents");
        }

        /// <summary>
        /// Adds an item to this array: a scalar as a value, null as json's null literal, and a document or an array the way
        /// <see cref="JsonHelper.FillOutJsonBuilderForObject"/> writes one
        /// </summary>
        public JsonBuilder AddArrayItem (object arrayValue)
        {
            if (this.IsArray)
            {
                // A document or an array goes in the way the array loop in FillOutJsonBuilderForObject
                //  puts one in. Only a scalar (or null) is added as a value.
                if (arrayValue != null && !JsonHelper.IsValueData(arrayValue, this.BuilderSettings))
                {
                    bool isArray = (arrayValue is IEnumerable)
                        && !(arrayValue is JsonDocument)
                        && !JsonHelper.IsWrittenAsOneOfItsProperties(arrayValue.GetType());
                    JsonBuilder container = isArray ? this : this.StartDocument();
                    JsonHelper.FillOutJsonBuilderForObject(arrayValue, container);
                    return this;
                }

                // A null keeps its slot as the null literal, rather than a value with no text, which is written as nothing
                JsonBuilder child = new JsonBuilder(this);
                child.IsValue = true;
                child.m_isNull = arrayValue == null;
                JsonHelper.FillOutJsonBuilderForObject(arrayValue, child);

                this.Children.Add(child);
                return this;
            }

            throw new InvalidOperationException("AddArrayItem can only be called on an array");
        }

        public JsonBuilder GetParent ()
        {
            JsonBuilder target = this.Parent;
            if (target == null)
            {
                return null;
            }
            if (target.IsDocumentKVP)
            {
                target = target.Parent;
            }
            return target;
        }

        public JsonBuilder End () => this.GetParent() ?? this;

        public JsonBuilder FindRoot ()
        {
            JsonBuilder target = this.GetParent() ?? this;
            while (true)
            {
                JsonBuilder next = target.GetParent();
                if (next == null)
                {
                    break;
                }
                target = next;
            }
            return target;
        }

        public Json Finalize ()
        {
            JsonBuilder root = this.FindRoot();
            JsonValue data = root.BuildJsonValue();

            // The settings go with the json, so its text is written with their formatting and their version marker switch
            Json output = new Json();
            output.Data = data;
            output.AJsonVersion = JsonHelper.kCurrentAJsonVersion;
            output.BuiltWith = root.BuilderSettings;
            foreach (string error in m_build.Errors)
            {
                output.AddError(error);
            }

            return output;
        }

        // ===============================[ Helper Methods ]===========================
        /// <summary>
        /// Whether this is an array's item that was started as a document and has nothing written into it yet
        /// </summary>
        internal bool IsUnwrittenDocumentItem => this.IsArrayItem && this.IsDocument && (this.Children.Count == 0);

        /// <summary>
        /// Takes back the choice of a document for an array's item with nothing written into it yet (see
        /// <see cref="IsUnwrittenDocumentItem"/>), so it can be a single value or an array instead. It keeps its place in the
        /// array.
        /// </summary>
        internal void ReleaseUnwrittenDocumentItem () => this.IsDocument = false;

        /// <summary>
        /// Makes this value builder json's null literal, whatever text it holds
        /// </summary>
        internal void MarkAsNull () => m_isNull = true;

        /// <summary>
        /// Notes something the build could not write. It is kept for the whole build, and <see cref="Finalize"/> puts it on the
        /// <see cref="Json"/> it makes, so a value left out of the json is reported rather than missing quietly.
        /// </summary>
        internal void AddError (string error) => m_build.Errors.Add(error);

        /// <summary>
        /// Asks to write <paramref name="source"/> into this builder. Objects can hold each other in a loop, or nest deeper than
        /// the thread's stack can follow, and either would end the process, so a value that is still being written further up, or
        /// one too deep to follow, is left out and reported instead.
        /// </summary>
        /// <param name="isTracked">True when <see cref="EndWriting"/> has to be called once it is written</param>
        /// <returns>False when it has been left out, and there is nothing to write</returns>
        internal bool TryBeginWriting (object source, out bool isTracked)
        {
            isTracked = false;

            // A single value holds nothing
            if (this.IsValue)
            {
                return true;
            }

            // The runtime is asked, rather than counting levels. How many fit depends on the thread, and on how much of the
            //  stack each converter and generated serializer along the way takes.
            if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            {
                this.LeaveOutAndReport($"'{source.GetType().FullName}' is nested too deep to write, so it is left out, along with everything below it.");
                return false;
            }

            if (m_build.LeftOutCount >= kMaxValuesLeftOut && !JsonHelper.IsValueData(source, this.BuilderSettings))
            {
                this.LeaveOutAndReport($"{kMaxValuesLeftOut} values were left out for holding themselves or for being nested too deep, so no nested value is written after that.");
                return false;
            }

            // A boxed struct is a new object each time it is boxed, and a string holds nothing
            if (source is ValueType || source is string)
            {
                return true;
            }

            isTracked = m_build.BeingWritten.Add(source);
            if (!isTracked)
            {
                this.LeaveOutAndReport($"'{source.GetType().FullName}' holds itself, directly or through something it holds, so it is left out where it comes around again. Mark the member that leads back to it (a Parent, say) with [JsonIgnore].");
            }

            return isTracked;
        }

        /// <summary>
        /// Says <paramref name="source"/> is written, so it can be written again elsewhere in the build: an object held in two
        /// places is not one that holds itself
        /// </summary>
        internal void EndWriting (object source) => m_build.BeingWritten.Remove(source);

        /// <summary>
        /// Adds a property whose value is json's null literal (<see cref="JsonValue.CreateNull"/>). <see cref="AddProperty"/>
        /// leaves a null out instead, the way a null member is left out; this is for where a null has to be written.
        /// </summary>
        internal JsonBuilder AddNullProperty (string propertyName)
        {
            if (!this.IsDocument)
            {
                throw new InvalidOperationException("AddNullProperty can only be called on documents");
            }

            JsonBuilder child = new JsonBuilder(this);
            child.Key = propertyName;
            child.m_isDocumentProperty = true;
            child.DocumentKVPValue = new JsonBuilder(child);
            child.DocumentKVPValue.IsValue = true;
            child.DocumentKVPValue.m_isNull = true;
            this.Children.Add(child);
            return this;
        }

        /// <summary>
        /// How many things the build could not write so far (see <see cref="AddError"/> and <see cref="TryBeginWriting"/>), so a
        /// writer can tell whether what it just wrote went in whole
        /// </summary>
        internal int ErrorCount => m_build.Errors.Count + m_build.LeftOutCount;

        internal JsonValue BuildJsonValue ()
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            if (this.IsDocument)
            {
                JsonDocument doc = new JsonDocument(this.Children.Count);
                foreach (JsonBuilder child in this.Children)
                {
                    if (child.DocumentKVPValue == null)
                    {
                        continue;
                    }

                    JsonValue childValue = child.DocumentKVPValue.BuildJsonValue();
                    doc.Add(child.Key, childValue);
                }
                return doc;
            }

            if (this.IsArray)
            {
                JsonArray arr = new JsonArray(this.Children.Count);
                foreach (JsonBuilder child in this.Children)
                {
                    JsonValue childValue = child.BuildJsonValue();
                    arr.Add(childValue);
                }
                return arr;
            }

            if (this.IsValue)
            {
                return m_isNull ? JsonValue.CreateNull() : new JsonValue(this.Value, isQuoted: this.IsValueUsualQuoteTarget);
            }

            // Empty / unset builder - represent as an empty value rather than throwing.
            return new JsonValue(String.Empty, isQuoted: false);
        }

        /// <summary>
        /// Leaves out the value meant for this builder, and reports why once per build, however many times it comes up. It is
        /// logged too, since a caller that only wants the text never looks at the errors.
        /// </summary>
        private void LeaveOutAndReport (string reason)
        {
            ++m_build.LeftOutCount;
            if (m_build.ReportedAsLeftOut.Add(reason))
            {
                this.AddError(reason);
                if (g_loggedAsLeftOut.TryAdd(reason, 0))
                {
                    Logger.LogError($"[AJson] {reason}");
                }
            }

            this.LeaveOut();
        }

        /// <summary>
        /// Leaves out the value meant for this builder. A property goes with its value. An array's item is written as null, so
        /// every item after it keeps its index.
        /// </summary>
        private void LeaveOut ()
        {
            // An array in an array is handed the outer one to start itself in
            if (this.IsArray)
            {
                this.AddArrayItem(null);
                return;
            }

            if (this.IsArrayItem)
            {
                this.IsDocument = false;
                this.IsValue = true;
                m_isNull = true;
                return;
            }

            this.IsLeftOut = true;
            if (!m_isDocumentProperty)
            {
                return;
            }

            // It is almost always the last one added, and looking for it from the front adds up over a long dictionary
            JsonBuilder document = this.Parent;
            int lastIndex = document.Children.Count - 1;
            if (lastIndex >= 0 && document.Children[lastIndex] == this)
            {
                document.Children.RemoveAt(lastIndex);
            }
            else
            {
                document.Children.Remove(this);
            }

            // A [JsonRuntimeTypeEval] wrapper with a type id and no value would read back as an empty instance, so it goes too
            bool isWrapperValue = this.Key == JsonDocument.kRuntimeTypeEvalValue
                && document.Children.Count == 1
                && document.Children[0].Key == JsonDocument.kTypeIndicator
                && document.Parent?.DocumentKVPValue == document;
            if (isWrapperValue)
            {
                document.Parent.DocumentKVPValue = null;
                document.Parent.LeaveOut();
            }
        }

        // ===============================[ Subclasses/structs ]===========================
        /// <summary>
        /// What every builder in one build shares
        /// </summary>
        private sealed class BuildState
        {
            /// <summary>
            /// What the build could not write, for <see cref="Finalize"/> to put on its <see cref="Json"/>
            /// </summary>
            public List<string> Errors { get; } = new List<string>();

            /// <summary>
            /// The objects being written right now, each one held by the one before it
            /// </summary>
            public HashSet<object> BeingWritten { get; } = new HashSet<object>(ReferenceEqualityComparer.Instance);

            public HashSet<string> ReportedAsLeftOut { get; } = new HashSet<string>();

            /// <summary>
            /// How many values were left out for holding themselves or nesting too deep
            /// </summary>
            public int LeftOutCount { get; set; }
        }
    }
}
