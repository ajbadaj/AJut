// V2 writer - tree to text. Produces a string by walking JsonValue/JsonDocument/JsonArray
// and emitting JSON. Pretty-print and compact-print are both controlled by JsonBuilderSettings.
namespace AJut.Text.AJson
{
    using System;
    using System.Globalization;
    using System.Runtime.CompilerServices;
    using System.Text;

    internal static class JsonWriter
    {
        private static readonly JsonBuilderSettings g_defaultCompact = JsonBuilderSettings.BuildMinifiedSettings();

        /// <summary>
        /// Writes <paramref name="root"/> as text, formatted by <paramref name="settings"/>, or by
        /// <see cref="JsonBuilderSettings.Default"/> when null. An <paramref name="ajsonVersion"/>
        /// above 0 is written as the version marker, the first key of a root document.
        /// </summary>
        public static string Write (JsonValue root, JsonBuilderSettings settings = null, int ajsonVersion = 0)
        {
            settings = settings ?? JsonBuilderSettings.Default;
            StringBuilder sb = new StringBuilder(EstimateSize(root));
            if (ajsonVersion > 0 && root is JsonDocument rootDocument)
            {
                WriteDocument(sb, rootDocument, 0, settings, ajsonVersion);
            }
            else
            {
                WriteValue(sb, root, 0, settings);
            }

            return sb.ToString();
        }

        public static string WriteCompact (JsonValue root)
        {
            return Write(root, g_defaultCompact);
        }

        // ===============================[ Helper Methods ]===========================
        private static int EstimateSize (JsonValue value)
        {
            if (value == null)
            {
                return 16;
            }
            if (value.IsValue)
            {
                return (value.StringValue?.Length ?? 0) + 4;
            }
            // Documents/arrays - cheap heuristic. The StringBuilder grows as needed anyway.
            return 256;
        }

        private static void WriteValue (StringBuilder sb, JsonValue value, int currentTabbing, JsonBuilderSettings settings)
        {
            // Json nested deeper than the stack can follow throws here, which a caller can catch. Overflowing the stack can't be.
            RuntimeHelpers.EnsureSufficientExecutionStack();

            if (value == null)
            {
                sb.Append("null");
                return;
            }

            if (value.IsDocument)
            {
                WriteDocument(sb, (JsonDocument)value, currentTabbing, settings);
                return;
            }

            if (value.IsArray)
            {
                WriteArray(sb, (JsonArray)value, currentTabbing, settings);
                return;
            }

            WriteSimpleValue(sb, value, settings);
        }

        private static void WriteDocument (StringBuilder sb, JsonDocument doc, int currentTabbing, JsonBuilderSettings settings, int ajsonVersion = 0)
        {
            sb.Append('{');
            ++currentTabbing;

            int count = doc.Count;
            if (ajsonVersion > 0)
            {
                MakeNewline(sb, currentTabbing, settings);
                WritePropertyHeading(sb, JsonDocument.kAJsonVersionIndicator, settings);
                sb.Append(ajsonVersion.ToString(CultureInfo.InvariantCulture));
                if (count > 0)
                {
                    sb.Append(',');
                }
            }

            for (int i = 0; i < count; ++i)
            {
                MakeNewline(sb, currentTabbing, settings);

                string key = doc.KeyAt(i);
                JsonValue child = doc.ValueAt(i);

                WritePropertyHeading(sb, key, settings);
                WriteValue(sb, child, currentTabbing, settings);

                if (i < count - 1)
                {
                    sb.Append(',');
                }
            }

            --currentTabbing;
            if (count > 0 || ajsonVersion > 0)
            {
                MakeNewline(sb, currentTabbing, settings);
            }

            sb.Append('}');
        }

        private static void WriteArray (StringBuilder sb, JsonArray array, int currentTabbing, JsonBuilderSettings settings)
        {
            sb.Append('[');
            ++currentTabbing;

            int count = array.Count;
            for (int i = 0; i < count; ++i)
            {
                MakeNewline(sb, currentTabbing, settings);
                WriteValue(sb, array[i], currentTabbing, settings);

                if (i < count - 1)
                {
                    sb.Append(',');
                }
            }

            --currentTabbing;
            if (count > 0)
            {
                MakeNewline(sb, currentTabbing, settings);
            }

            sb.Append(']');
        }

        private static void WriteSimpleValue (StringBuilder sb, JsonValue value, JsonBuilderSettings settings)
        {
            // Json's null literal is never quoted, whatever the settings say: quoted, it's the string "null"
            if (value.IsNull)
            {
                sb.Append(JsonValue.kNullText);
                return;
            }

            string raw = value.StringValue;
            if (raw == null)
            {
                return;
            }

            bool quote = settings.PropertyValueQuoting == ePropertyValueQuoting.QuoteAll
                      || (settings.PropertyValueQuoting == ePropertyValueQuoting.QuoteAnyUsuallyQuotedItem && value.IsQuoted);

            // The tree holds strings unescaped, so a quoted value is escaped here, on its way into
            //  text. An unquoted value goes out as it is.
            if (quote)
            {
                sb.Append(settings.PropertyValueQuoteChars);
                JsonStringEscaping.AppendEscaped(sb, raw, settings.PropertyValueQuoteChars);
                sb.Append(settings.PropertyValueQuoteChars);
            }
            else
            {
                sb.Append(raw);
            }
        }

        internal static void WritePropertyHeading (StringBuilder sb, string propName, JsonBuilderSettings settings)
        {
            if (settings.QuotePropertyNames)
            {
                sb.Append(settings.PropertyNameQuoteChars);
                JsonStringEscaping.AppendEscaped(sb, propName, settings.PropertyNameQuoteChars);
                sb.Append(settings.PropertyNameQuoteChars);
            }
            else
            {
                sb.Append(propName);
            }

            sb.Append(settings.SpacingAroundPropertyIndicators);
            sb.Append(':');
            sb.Append(settings.SpacingAroundPropertyIndicators);
        }

        internal static void MakeNewline (StringBuilder sb, int currentTabbing, JsonBuilderSettings settings)
        {
            if (!String.IsNullOrEmpty(settings.Newline))
            {
                sb.Append(settings.Newline);
            }

            if (!String.IsNullOrEmpty(settings.Tabbing))
            {
                for (int t = 0; t < currentTabbing; ++t)
                {
                    sb.Append(settings.Tabbing);
                }
            }
        }
    }
}
