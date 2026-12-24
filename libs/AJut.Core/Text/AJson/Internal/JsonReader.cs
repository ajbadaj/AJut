// V2 reader (Pass 2 of the two-pass parse). Operates separator-to-separator over the
// SeparatorIndex output and the original char span. Errors-or-value contract: never
// throws on bad input; the returned Json carries any errors and whatever partial
// structure could be built before the failure.
namespace AJut.Text.AJson
{
    using System;
    using System.Globalization;
    using System.Runtime.CompilerServices;

    internal static class JsonReader
    {
        private const int kBracketKindMask =
            (1 << (int)eSeparatorKind.OpenBrace) | (1 << (int)eSeparatorKind.OpenBracket);

        // Everything but newlines and single quotes, which the indexer also records
        private const int kStructureKindMask =
            (1 << (int)eSeparatorKind.OpenBrace) | (1 << (int)eSeparatorKind.CloseBrace)
            | (1 << (int)eSeparatorKind.OpenBracket) | (1 << (int)eSeparatorKind.CloseBracket)
            | (1 << (int)eSeparatorKind.Colon) | (1 << (int)eSeparatorKind.Comma)
            | (1 << (int)eSeparatorKind.Quote);

        // The first AJson version whose strings are escaped to the JSON spec. Text below it put
        //  every backslash out raw.
        private const int kFirstVersionWithEscapedStrings = 2;

        public static Json Parse (ReadOnlySpan<char> text, ParserRules rules)
        {
            if (text.Length == 0)
            {
                Json empty = new Json();
                empty.AddError("Empty input text");
                return empty;
            }

            rules = rules ?? new ParserRules();
            Json output = ParseWith(text, rules, oldTextQuoteRule: false);

            // Text written before strings were escaped can hold a value ending in a raw backslash,
            //  whose closing quote then reads as escaped and the parse fails. If it failed and a
            //  backslash sits in front of a quote, try once more reading quotes the way that text
            //  needs, and keep the result only if it parses clean. Escaped text always parses on the
            //  first pass, so this never runs for it, and strict mode never reads old text.
            if (output.HasErrors
                && !rules.StrictMode
                && text.IndexOf("\\\"".AsSpan()) != -1)
            {
                Json oldTextOutput = ParseWith(text, rules, oldTextQuoteRule: true);
                if (!oldTextOutput.HasErrors)
                {
                    output = oldTextOutput;
                }
            }

            WarnIfAJsonVersionBelowExpected(output, rules);
            return output;
        }

        // ===============================[ Helper Methods ]===========================

        private static Json ParseWith (ReadOnlySpan<char> text, ParserRules rules, bool oldTextQuoteRule)
        {
            Json output = new Json();
            SeparatorIndex index = null;
            try
            {
                index = new SeparatorIndex(text, rules, oldTextQuoteRule);

                // Strict JSON has no comments, even when the rules configure comment indicators
                if (rules.StrictMode)
                {
                    for (int commentIndex = 0; commentIndex < index.CommentCount; ++commentIndex)
                    {
                        int commentStart = index.CommentStartAt(commentIndex);
                        output.AddError($"Strict mode violation - comment at position {commentStart}");
                    }
                }

                int firstOpen = index.NextOfKinds(0, kBracketKindMask);
                if (firstOpen == -1)
                {
                    // Bare-value case - no brackets at the top level
                    output.Data = ReadBareValue(text, index, rules);
                    return output;
                }

                int markedVersion = 0;
                bool isMarked = text[firstOpen] == '{'
                    && TryReadAJsonVersion(text, index, firstOpen, out markedVersion);
                output.AJsonVersion = markedVersion;

                // How to read strings. Text written before AJson escaped strings has every backslash
                //  raw. Its version marker says so outright, as can the caller with
                //  AssumeAJsonVersion. Otherwise it is told apart by an escape JSON does not have (\U
                //  in C:\Users, say), and one such string anywhere decides it for the whole text,
                //  since a file is written all at once: a string beside it whose backslashes happen
                //  to look like escapes (C:\temp\new) would otherwise come back with a tab and a
                //  newline in it. Valid JSON never has one, so it is never read this way.
                int? readAsVersion = isMarked ? markedVersion : rules.AssumeAJsonVersion;
                bool quotedTextIsOld = IsQuotedTextOld(text, index, readAsVersion);

                if (text[firstOpen] == '{')
                {
                    JsonDocument root = ReadDocument(text, index, output, rules, quotedTextIsOld, firstOpen, out _);
                    if (isMarked)
                    {
                        root.Remove(JsonDocument.kAJsonVersionIndicator);
                    }

                    output.Data = root;
                }
                else
                {
                    output.Data = ReadArray(text, index, output, rules, quotedTextIsOld, firstOpen, out _);
                }

                return output;
            }
            catch (InsufficientExecutionStackException)
            {
                output.AddError("The json is nested too deep to read on this thread's stack");
                return output;
            }
            catch (Exception exc)
            {
                output.AddError("Unexpected parse error: " + exc.Message);
                return output;
            }
            finally
            {
                index?.Dispose();
            }
        }

        // Each document and array inside another is a call inside a call, and text can nest them deeper than the stack can follow.
        //  Overflowing it ends the process, so each call first asks the runtime whether there is room, and the exception it
        //  throws when there isn't is caught in ParseWith. A set number of levels would refuse text that reads fine on a thread
        //  with a bigger stack.
        private static JsonDocument ReadDocument (ReadOnlySpan<char> text, SeparatorIndex index, Json owner, ParserRules rules, bool quotedTextIsOld, int startIndex, out int endIndex)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            JsonDocument doc = new JsonDocument();
            endIndex = -1;

            int searchPos = startIndex + 1;
            int lastStart = startIndex + 1;
            int insideQuoteStart = -1;
            string pendingKey = null;

            // The last comma, while no entry has started after it. Strict mode reports it as a
            //  trailing comma if the document closes first.
            int openCommaPos = -1;

            while (true)
            {
                if (!index.TryNext(searchPos, out int sepPos, out eSeparatorKind sepKind))
                {
                    break;
                }

                bool consumed = true;
                switch (sepKind)
                {
                    case eSeparatorKind.CloseBrace:
                        if (insideQuoteStart != -1)
                        {
                            consumed = false;
                            break;
                        }

                        if (pendingKey != null)
                        {
                            JsonValue tail = ReadUnquotedValue(text, index, lastStart, sepPos - 1);
                            if (tail != null)
                            {
                                if (rules.StrictMode && tail.IsQuoted == false && !LooksLikeJsonLiteralOrNumber(tail.StringValue))
                                {
                                    owner.AddError($"Strict mode violation - unquoted string value '{tail.StringValue}' at position {sepPos}");
                                }
                                doc.Add(pendingKey, tail);
                            }
                            pendingKey = null;
                        }
                        else
                        {
                            CheckStrictTextBeforeClose(
                                text, index, owner, rules,
                                lastStart, sepPos - 1, openCommaPos
                            );
                        }
                        endIndex = sepPos;
                        break;

                    case eSeparatorKind.OpenBrace:
                        {
                            if (insideQuoteStart != -1)
                            {
                                consumed = false;
                                break;
                            }

                            if (pendingKey == null)
                            {
                                owner.AddError($"Document parse error - nested document without preceding key at position {sepPos}");
                                endIndex = sepPos;
                                break;
                            }

                            CheckStrictStrayText(text, index, owner, rules, lastStart, sepPos - 1);
                            openCommaPos = -1;
                            JsonDocument child = ReadDocument(text, index, owner, rules, quotedTextIsOld, sepPos, out int childEnd);
                            if (childEnd == -1)
                            {
                                owner.AddError($"Unterminated nested document starting at position {sepPos}");
                                endIndex = sepPos;
                                break;
                            }

                            doc.Add(pendingKey, child);
                            pendingKey = null;
                            searchPos = childEnd + 1;
                            lastStart = childEnd + 1;
                            continue;
                        }

                    case eSeparatorKind.OpenBracket:
                        {
                            if (insideQuoteStart != -1)
                            {
                                consumed = false;
                                break;
                            }

                            if (pendingKey == null)
                            {
                                owner.AddError($"Array value without preceding key at position {sepPos}");
                                endIndex = sepPos;
                                break;
                            }

                            CheckStrictStrayText(text, index, owner, rules, lastStart, sepPos - 1);
                            openCommaPos = -1;
                            JsonArray childArr = ReadArray(text, index, owner, rules, quotedTextIsOld, sepPos, out int arrEnd);
                            if (arrEnd == -1)
                            {
                                owner.AddError($"Unterminated array starting at position {sepPos}");
                                endIndex = sepPos;
                                break;
                            }

                            doc.Add(pendingKey, childArr);
                            pendingKey = null;
                            searchPos = arrEnd + 1;
                            lastStart = arrEnd + 1;
                            continue;
                        }

                    case eSeparatorKind.Colon:
                        if (insideQuoteStart != -1)
                        {
                            consumed = false;
                            break;
                        }

                        // The chunk between lastStart and sepPos-1 is an unquoted key (lenient).
                        // Strict mode rejects it.
                        {
                            string keyChunk = TrimUnquoted(text, index, lastStart, sepPos - 1);
                            if (keyChunk.Length == 0)
                            {
                                owner.AddError($"Empty key at position {sepPos}");
                                consumed = false;
                                break;
                            }

                            if (rules.StrictMode)
                            {
                                owner.AddError($"Strict mode violation - unquoted key '{keyChunk}' at position {sepPos}");
                            }

                            pendingKey = keyChunk;
                            openCommaPos = -1;
                        }
                        break;

                    case eSeparatorKind.Quote:
                        if (insideQuoteStart == -1)
                        {
                            CheckStrictStrayText(text, index, owner, rules, lastStart, sepPos - 1);
                            openCommaPos = -1;
                            insideQuoteStart = sepPos + 1;
                        }
                        else
                        {
                            // Closing quote. Peek to decide if this quoted chunk is a key or a value.
                            if (TryFindColonAfterKey(text, index, sepPos, out int colonPos))
                            {
                                CheckStrictStrayText(text, index, owner, rules, sepPos + 1, colonPos - 1);
                                pendingKey = ReadQuoted(text, insideQuoteStart, sepPos, quotedTextIsOld);
                                searchPos = colonPos + 1;
                                lastStart = colonPos + 1;
                                insideQuoteStart = -1;
                                continue;
                            }
                            else
                            {
                                if (pendingKey == null)
                                {
                                    owner.AddError($"Quoted value without preceding key at position {sepPos}");
                                    insideQuoteStart = -1;
                                    break;
                                }

                                string strValue = ReadQuoted(text, insideQuoteStart, sepPos, quotedTextIsOld);
                                doc.Add(pendingKey, new JsonValue(strValue, isQuoted: true));
                                pendingKey = null;
                                insideQuoteStart = -1;
                            }
                        }
                        break;

                    case eSeparatorKind.Comma:
                        if (insideQuoteStart != -1)
                        {
                            consumed = false;
                            break;
                        }

                        if (pendingKey != null)
                        {
                            JsonValue endValue = ReadUnquotedValue(text, index, lastStart, sepPos - 1);
                            if (endValue != null)
                            {
                                if (rules.StrictMode && endValue.IsQuoted == false && !LooksLikeJsonLiteralOrNumber(endValue.StringValue))
                                {
                                    owner.AddError($"Strict mode violation - unquoted string value '{endValue.StringValue}' at position {sepPos}");
                                }
                                doc.Add(pendingKey, endValue);
                            }
                            pendingKey = null;
                        }
                        else
                        {
                            CheckStrictStrayText(text, index, owner, rules, lastStart, sepPos - 1);
                        }

                        openCommaPos = sepPos;
                        break;

                    default:
                        consumed = false;
                        break;
                }

                if (endIndex != -1)
                {
                    break;
                }

                if (consumed)
                {
                    lastStart = sepPos + 1;
                }

                searchPos = sepPos + 1;
            }

            if (endIndex == -1)
            {
                owner.AddError($"Unterminated document starting at position {startIndex}");
            }

            return doc;
        }

        private static JsonArray ReadArray (ReadOnlySpan<char> text, SeparatorIndex index, Json owner, ParserRules rules, bool quotedTextIsOld, int startIndex, out int endIndex)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            JsonArray arr = new JsonArray();
            endIndex = -1;

            int searchPos = startIndex + 1;
            int lastStart = startIndex + 1;
            int insideQuoteStart = -1;

            // A key written inside the array, waiting for the value after it (see AddToArray)
            string pendingKey = null;

            // The last comma, while no item has started after it. Strict mode reports it as a
            //  trailing comma if the array closes first.
            int openCommaPos = -1;

            while (true)
            {
                if (!index.TryNext(searchPos, out int sepPos, out eSeparatorKind sepKind))
                {
                    break;
                }

                bool consumed = true;
                switch (sepKind)
                {
                    case eSeparatorKind.CloseBracket:
                        if (insideQuoteStart != -1)
                        {
                            consumed = false;
                            break;
                        }

                        // Trailing unquoted item between last comma and the close bracket.
                        {
                            JsonValue tail = ReadUnquotedValue(text, index, lastStart, sepPos - 1);
                            if (tail != null)
                            {
                                if (rules.StrictMode && tail.IsQuoted == false && !LooksLikeJsonLiteralOrNumber(tail.StringValue))
                                {
                                    owner.AddError($"Strict mode violation - unquoted string array element at position {sepPos}");
                                }
                                AddToArray(arr, ref pendingKey, tail);
                            }
                            else
                            {
                                CheckStrictTextBeforeClose(
                                    text, index, owner, rules,
                                    lastStart, sepPos - 1, openCommaPos
                                );
                            }
                        }
                        endIndex = sepPos;
                        break;

                    case eSeparatorKind.OpenBrace:
                        if (insideQuoteStart != -1)
                        {
                            consumed = false;
                            break;
                        }

                        {
                            CheckStrictStrayText(text, index, owner, rules, lastStart, sepPos - 1);
                            openCommaPos = -1;
                            JsonDocument child = ReadDocument(text, index, owner, rules, quotedTextIsOld, sepPos, out int childEnd);
                            if (childEnd == -1)
                            {
                                owner.AddError($"Unterminated nested document in array at position {sepPos}");
                                endIndex = sepPos;
                                break;
                            }

                            AddToArray(arr, ref pendingKey, child);

                            // Skip past optional comma after nested doc.
                            if (index.TryNext(childEnd + 1, out int peekPos, out eSeparatorKind peekKind)
                                && peekKind == eSeparatorKind.Comma)
                            {
                                CheckStrictStrayText(text, index, owner, rules, childEnd + 1, peekPos - 1);
                                openCommaPos = peekPos;
                                searchPos = peekPos + 1;
                                lastStart = peekPos + 1;
                            }
                            else
                            {
                                searchPos = childEnd + 1;
                                lastStart = childEnd + 1;
                            }
                            continue;
                        }

                    case eSeparatorKind.OpenBracket:
                        if (insideQuoteStart != -1)
                        {
                            consumed = false;
                            break;
                        }

                        {
                            CheckStrictStrayText(text, index, owner, rules, lastStart, sepPos - 1);
                            openCommaPos = -1;
                            JsonArray child = ReadArray(text, index, owner, rules, quotedTextIsOld, sepPos, out int childEnd);
                            if (childEnd == -1)
                            {
                                owner.AddError($"Unterminated nested array in array at position {sepPos}");
                                endIndex = sepPos;
                                break;
                            }

                            AddToArray(arr, ref pendingKey, child);

                            if (index.TryNext(childEnd + 1, out int peekPos, out eSeparatorKind peekKind)
                                && peekKind == eSeparatorKind.Comma)
                            {
                                CheckStrictStrayText(text, index, owner, rules, childEnd + 1, peekPos - 1);
                                openCommaPos = peekPos;
                                searchPos = peekPos + 1;
                                lastStart = peekPos + 1;
                            }
                            else
                            {
                                searchPos = childEnd + 1;
                                lastStart = childEnd + 1;
                            }
                            continue;
                        }

                    case eSeparatorKind.Comma:
                        if (insideQuoteStart != -1)
                        {
                            consumed = false;
                            break;
                        }

                        {
                            JsonValue itemValue = ReadUnquotedValue(text, index, lastStart, sepPos - 1);
                            if (itemValue != null)
                            {
                                if (rules.StrictMode && itemValue.IsQuoted == false && !LooksLikeJsonLiteralOrNumber(itemValue.StringValue))
                                {
                                    owner.AddError($"Strict mode violation - unquoted string array element at position {sepPos}");
                                }
                                AddToArray(arr, ref pendingKey, itemValue);
                            }

                            // A key with nothing after it has no value to go with, and was reported when it was found
                            pendingKey = null;
                        }

                        openCommaPos = sepPos;
                        break;

                    case eSeparatorKind.Colon:
                        if (insideQuoteStart != -1)
                        {
                            consumed = false;
                            break;
                        }

                        // The text in front of it is an unquoted key, read the way a document reads one
                        {
                            string keyChunk = TrimUnquoted(text, index, lastStart, sepPos - 1);
                            if (keyChunk.Length == 0)
                            {
                                owner.AddError($"Empty key at position {sepPos}");
                                consumed = false;
                                break;
                            }

                            ReportKeyInsideArray(owner, keyChunk, sepPos);
                            pendingKey = keyChunk;
                            openCommaPos = -1;
                        }
                        break;

                    case eSeparatorKind.Quote:
                        if (insideQuoteStart != -1)
                        {
                            string strValue = ReadQuoted(text, insideQuoteStart, sepPos, quotedTextIsOld);
                            insideQuoteStart = -1;

                            // A colon right after it makes the quoted text a key, the same as in a document
                            if (TryFindColonAfterKey(text, index, sepPos, out int colonPos))
                            {
                                CheckStrictStrayText(text, index, owner, rules, sepPos + 1, colonPos - 1);
                                ReportKeyInsideArray(owner, strValue, colonPos);
                                pendingKey = strValue;
                                openCommaPos = -1;
                                searchPos = colonPos + 1;
                                lastStart = colonPos + 1;
                                continue;
                            }

                            AddToArray(arr, ref pendingKey, new JsonValue(strValue, isQuoted: true));

                            // Skip past optional comma.
                            if (index.TryNext(sepPos + 1, out int peekPos, out eSeparatorKind peekKind)
                                && peekKind == eSeparatorKind.Comma)
                            {
                                CheckStrictStrayText(text, index, owner, rules, sepPos + 1, peekPos - 1);
                                openCommaPos = peekPos;
                                searchPos = peekPos + 1;
                                lastStart = peekPos + 1;
                                continue;
                            }
                        }
                        else
                        {
                            CheckStrictStrayText(text, index, owner, rules, lastStart, sepPos - 1);
                            openCommaPos = -1;
                            insideQuoteStart = sepPos + 1;
                        }
                        break;

                    default:
                        consumed = false;
                        break;
                }

                if (endIndex != -1)
                {
                    break;
                }

                if (consumed)
                {
                    lastStart = sepPos + 1;
                }

                searchPos = sepPos + 1;
            }

            if (endIndex == -1)
            {
                owner.AddError($"Unterminated array starting at position {startIndex}");
            }

            return arr;
        }

        // Finds the colon that makes the quoted text closing at closingQuotePos a key rather than a value. The colon can be on a
        //  later line, but then only space or a comment can come between: in lenient text with a comma left out,
        //  { "a" : "x" (newline) b : 5 }, the colon belongs to b, and "x" is a's value.
        private static bool TryFindColonAfterKey (ReadOnlySpan<char> text, SeparatorIndex index, int closingQuotePos, out int colonPos)
        {
            if (!index.TryNext(closingQuotePos + 1, out colonPos, out eSeparatorKind kind))
            {
                return false;
            }

            if (kind != eSeparatorKind.Newline)
            {
                return kind == eSeparatorKind.Colon;
            }

            return index.TryNextOfKinds(closingQuotePos + 1, kStructureKindMask, out colonPos, out kind)
                && kind == eSeparatorKind.Colon
                && TrimUnquoted(text, index, closingQuotePos + 1, colonPos - 1).Length == 0;
        }

        // Adds an item read from an array. A key found in the array in front of it (pendingKey) takes the item as its value,
        //  and the two go in as a document holding that one entry: read as a string, or passed over, the key or its value
        //  would be lost, and a string can't hold a nested array or document anyway. Keys in a row are not gathered into one
        //  document, since nothing in the text says which of them belong together.
        private static void AddToArray (JsonArray arr, ref string pendingKey, JsonValue item)
        {
            if (pendingKey == null)
            {
                arr.Add(item);
                return;
            }

            JsonDocument entry = new JsonDocument();
            entry.Add(pendingKey, item);
            arr.Add(entry);
            pendingKey = null;
        }

        // An array holds no keys, so a key written in one is broken structure, not the loose syntax lenient mode forgives
        //  (comments, trailing commas, unquoted strings), and it's reported whichever mode reads it. The read keeps going, and
        //  keeps the key with its value (see AddToArray), so nothing in the text is dropped without a word.
        private static void ReportKeyInsideArray (Json owner, string key, int position)
        {
            owner.AddError($"Key '{key}' inside an array at position {position}: an array holds no keys, so the key and its value are read as a document holding that one entry");
        }

        // The writer puts the version marker as the root document's first key, so that is the only
        //  place it is looked for: an "__ajson" key anywhere else is ordinary data.
        private static bool TryReadAJsonVersion (ReadOnlySpan<char> text, SeparatorIndex index, int rootOpen, out int version)
        {
            version = 0;
            if (!index.TryNextOfKinds(rootOpen + 1, kStructureKindMask, out int keyOpen, out eSeparatorKind kind)
                || kind != eSeparatorKind.Quote
                || TrimUnquoted(text, index, rootOpen + 1, keyOpen - 1).Length != 0)
            {
                return false;
            }

            if (!index.TryNextOfKinds(keyOpen + 1, kStructureKindMask, out int keyClose, out kind)
                || kind != eSeparatorKind.Quote)
            {
                return false;
            }

            ReadOnlySpan<char> key = text.Slice(keyOpen + 1, keyClose - keyOpen - 1);
            if (!key.SequenceEqual(JsonDocument.kAJsonVersionIndicator.AsSpan()))
            {
                return false;
            }

            if (!index.TryNextOfKinds(keyClose + 1, kStructureKindMask, out int colon, out kind)
                || kind != eSeparatorKind.Colon
                || !index.TryNextOfKinds(colon + 1, kStructureKindMask, out int valueEnd, out kind)
                || (kind != eSeparatorKind.Comma && kind != eSeparatorKind.CloseBrace))
            {
                return false;
            }

            string versionText = TrimUnquoted(text, index, colon + 1, valueEnd - 1);
            return int.TryParse(versionText, NumberStyles.None, CultureInfo.InvariantCulture, out version);
        }

        // Warning is off unless the caller asks for it: a reader cannot know whether the writer had
        //  the marker on. Only a root document can carry a marker, so nothing else is warned about.
        private static void WarnIfAJsonVersionBelowExpected (Json output, ParserRules rules)
        {
            int expected = rules.WarnIfAJsonVersionBelow ?? JsonHelper.WarnIfAJsonVersionBelow;
            if (expected <= 0 || output.AJsonVersion >= expected || !(output.Data is JsonDocument))
            {
                return;
            }

            string found = output.AJsonVersion == 0
                ? "no AJson version marker"
                : $"AJson version {output.AJsonVersion}";
            Logger.LogInfo(
                $"[WARNING] AJson read text with {found}, below the expected version {expected}. Text written before "
                + $"AJson version {kFirstVersionWithEscapedStrings} kept its backslashes raw, and can read differently "
                + "than it was written."
            );
        }

        private static bool IsQuotedTextOld (ReadOnlySpan<char> text, SeparatorIndex index, int? readAsVersion)
        {
            return readAsVersion.HasValue
                ? readAsVersion.Value < kFirstVersionWithEscapedStrings
                : text.IndexOf('\\') != -1 && index.AnyQuotedTextHasEscapeJsonLacks(text);
        }

        // A lone value with no document or array around it. A quoted one is a string, so its quotes and escapes come off
        //  the way they do for a quoted value inside a document; anything else is a literal or a number, read unquoted.
        //  Bare text can carry no version marker, so how its strings were escaped is decided as for unmarked text.
        private static JsonValue ReadBareValue (ReadOnlySpan<char> text, SeparatorIndex index, ParserRules rules)
        {
            const int kQuoteKindMask = 1 << (int)eSeparatorKind.Quote;

            int openingQuote = index.NextOfKinds(0, kQuoteKindMask);
            int closingQuote = openingQuote == -1 ? -1 : index.NextOfKinds(openingQuote + 1, kQuoteKindMask);
            if (closingQuote == -1)
            {
                return ReadUnquotedValue(text, index, 0, text.Length - 1);
            }

            bool quotedTextIsOld = IsQuotedTextOld(text, index, rules.AssumeAJsonVersion);
            return new JsonValue(ReadQuoted(text, openingQuote + 1, closingQuote, quotedTextIsOld), isQuoted: true);
        }

        // The inside of a quoted key or value, from just after its opening quote up to (not
        //  including) its closing quote, unescaped: the tree holds strings as they are.
        private static string ReadQuoted (ReadOnlySpan<char> text, int startPos, int closingQuotePos, bool quotedTextIsOld)
        {
            ReadOnlySpan<char> quoted = text.Slice(startPos, closingQuotePos - startPos);
            return quotedTextIsOld
                ? JsonStringEscaping.ReadAsOldText(quoted)
                : JsonStringEscaping.UnescapeLenient(quoted);
        }

        // Trim leading/trailing whitespace and produce a JsonValue, or null if the chunk is empty. An unquoted null is json's
        //  null literal, in a lenient parse as much as a strict one; a quoted "null" never reaches here, and stays the string.
        private static JsonValue ReadUnquotedValue (ReadOnlySpan<char> text, SeparatorIndex index, int startPos, int endPos)
        {
            string raw = TrimUnquoted(text, index, startPos, endPos);
            if (raw.Length == 0)
            {
                return null;
            }

            return (raw == JsonValue.kNullText) ? JsonValue.CreateNull() : new JsonValue(raw, isQuoted: false);
        }

        private static string TrimUnquoted (ReadOnlySpan<char> text, SeparatorIndex index, int startPos, int endPos)
        {
            if (endPos < startPos)
            {
                return String.Empty;
            }

            // The indexer leaves comments out of the separator stream, but an unquoted chunk is
            //  sliced from the original text, so a comment sitting inside it has to come out here.
            //  It is replaced with a space rather than removed: a comment separates the text on
            //  either side of it, as in C and JSON5. Text with no comments takes the plain slice.
            ReadOnlySpan<char> chunk = index.HasCommentWithin(startPos, endPos)
                ? index.SliceWithCommentsAsSpaces(text, startPos, endPos).AsSpan()
                : text.Slice(startPos, endPos - startPos + 1);

            int s = 0;
            int e = chunk.Length - 1;
            while (s <= e && IsWhitespace(chunk[s])) { ++s; }
            while (e >= s && IsWhitespace(chunk[e])) { --e; }

            if (e < s)
            {
                return String.Empty;
            }

            return chunk.Slice(s, e - s + 1).ToString();
        }

        // Strict JSON has only whitespace between its structural markers, keys and values. The
        //  lenient reader passes over text it has no use for (before a quote, around a nested
        //  document, between a value and its comma), which in strict mode would let a comment
        //  through when no comment indicators are configured, or any other stray text.
        private static void CheckStrictStrayText (ReadOnlySpan<char> text, SeparatorIndex index, Json owner, ParserRules rules, int startPos, int endPos)
        {
            if (!rules.StrictMode)
            {
                return;
            }

            string stray = TrimUnquoted(text, index, startPos, endPos);
            if (stray.Length != 0)
            {
                owner.AddError($"Strict mode violation - unexpected text '{stray}' at position {startPos}");
            }
        }

        // At a close brace or bracket with no value left to read: anything in front of it is stray,
        //  and if nothing is, a comma still waiting for its entry is a trailing comma.
        private static void CheckStrictTextBeforeClose (ReadOnlySpan<char> text, SeparatorIndex index, Json owner, ParserRules rules, int startPos, int endPos, int openCommaPos)
        {
            if (!rules.StrictMode)
            {
                return;
            }

            string stray = TrimUnquoted(text, index, startPos, endPos);
            if (stray.Length != 0)
            {
                owner.AddError($"Strict mode violation - unexpected text '{stray}' at position {startPos}");
            }
            else if (openCommaPos != -1)
            {
                owner.AddError($"Strict mode violation - trailing comma at position {openCommaPos}");
            }
        }

        private static bool IsWhitespace (char c)
        {
            return c == ' ' || c == '\t' || c == '\r' || c == '\n';
        }

        private static bool LooksLikeJsonLiteralOrNumber (string s)
        {
            if (String.IsNullOrEmpty(s))
            {
                return true;
            }

            if (s == "true" || s == "false" || s == "null")
            {
                return true;
            }

            char first = s[0];
            return first == '-' || first == '+' || (first >= '0' && first <= '9') || first == '.';
        }
    }
}
