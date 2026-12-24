namespace AJut.Text.AJson
{
    using System;
    using System.Collections;
    using System.Collections.Generic;

    /// <summary>
    /// V2 builder for constructing json programmatically (no parsing involved). Walks an
    /// in-memory tree of builder nodes and emits a JsonValue tree at <see cref="Finalize"/>
    /// time. No text coherence machinery - serialization happens via <see cref="JsonWriter"/>
    /// when something asks for ToString.
    /// </summary>
    public sealed class JsonBuilder
    {
        private string m_value;
        private bool m_isDocumentProperty;

        // Set on a value builder that is json's null literal: a null property value, array item, or value built on its own
        private bool m_isNull;

        // Only the root's is used: what the build could not write, for Finalize to put on its Json
        private List<string> m_errors;

        // ===============================[ Construction ]===========================
        internal JsonBuilder (JsonBuilderSettings settings)
        {
            this.Key = String.Empty;
            this.BuilderSettings = settings ?? JsonBuilderSettings.Default;
            this.Children = new List<JsonBuilder>();
            this.ArrayIndex = -1;
        }

        internal JsonBuilder (JsonBuilder parent) : this(parent.BuilderSettings)
        {
            this.Parent = parent;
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

                    this.Children.Add(child);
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
                    bool isArray = (arrayValue is IEnumerable) && !JsonHelper.IsWrittenAsOneOfItsProperties(arrayValue.GetType());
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
            if (root.m_errors != null)
            {
                foreach (string error in root.m_errors)
                {
                    output.AddError(error);
                }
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
        /// Notes something the build could not write. It is kept on the root builder, and <see cref="Finalize"/> puts it on the
        /// <see cref="Json"/> it makes, so a value left out of the json is reported rather than missing quietly.
        /// </summary>
        internal void AddError (string error)
        {
            JsonBuilder root = this.FindRoot();
            if (root.m_errors == null)
            {
                root.m_errors = new List<string>();
            }

            root.m_errors.Add(error);
        }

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
        /// How many things the build has noted it could not write so far (see <see cref="AddError"/>), so a writer can tell
        /// whether what it just wrote went in whole
        /// </summary>
        internal int ErrorCount => this.FindRoot().m_errors?.Count ?? 0;

        internal JsonValue BuildJsonValue ()
        {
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
    }
}
