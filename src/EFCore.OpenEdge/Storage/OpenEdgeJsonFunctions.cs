using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;

namespace EntityFrameworkCore.OpenEdge.Storage;

/// <summary>Generates DDL for the optional OpenEdge SQL JSON lookup function on bounded VARCHAR data.</summary>
public static class OpenEdgeJsonFunctions
{
    /// <summary>The SQL name of the JSON lookup function.</summary>
    public const string FUNCTION_NAME = "EF_JSON_TOKEN";

    /// <summary>Leaves one byte for the result's presence marker.</summary>
    public const int MAX_DOCUMENT_LENGTH = OpenEdgeTypeMappingSource.VARCHAR_MAX_SIZE - 1;

    /// <summary>
    /// Creates the SQL statement that installs a Java function accepting a JSON document and an RFC 6901
    /// pointer. Strings are decoded, booleans become 1 or 0, and numbers and containers retain their JSON text.
    /// The native SQL worker can exit when Java returns a null reference. The function
    /// returns 0 for missing, null or malformed values and prefixes present values with 1.
    /// The provider removes the marker and restores SQL NULL before applying the mapped type.
    /// A leading # requests the length of the array at the following pointer. This mode
    /// returns a plain decimal count, or zero for an absent or non-array target.
    /// The provider also uses !operator:depth:integer followed by the pointer
    /// to count matching integer properties at a specific array depth.
    /// </summary>
    /// <param name="schema">The unquoted SQL owner of the function.</param>
    /// <returns>DDL for direct execution as command text on a Java-enabled SQL broker.</returns>
    public static string CreateSql(string schema)
    {
        string function = OpenEdgeFunctionName.Qualify(schema, FUNCTION_NAME);
        string type = $"VARCHAR({OpenEdgeTypeMappingSource.VARCHAR_MAX_SIZE})";
        return $"""
            CREATE FUNCTION {function} (doc VARCHAR({MAX_DOCUMENT_LENGTH}), pointer {type})
            RETURN {type}
            BEGIN
            {FUNCTION_BODY}
            END
            """;
    }

    /// <summary>Creates the SQL statement that removes the JSON lookup function.</summary>
    /// <param name="schema">The unquoted SQL owner of the function.</param>
    /// <returns>DDL for direct execution as command text.</returns>
    public static string DropSql(string schema)
    {
        string function = OpenEdgeFunctionName.Qualify(schema, FUNCTION_NAME);
        return $"DROP FUNCTION {function}";
    }

    // The OpenEdge Java cache loads the function itself but cannot resolve a local helper
    // class. Keep all parser state in this invocation, with one stack entry per open container.
    private const string FUNCTION_BODY = """
        final String MISSING = "0";
        if (doc == null || pointer == null) return MISSING;
        final int MAX_DEPTH = 128;
        String[] tokens = new String[MAX_DEPTH];
        int count = 0;
        boolean measure = pointer.startsWith("#");
        int offset = 0;
        if (measure) offset++;
        int arrayLength = 0;
        int arrayDepth = -1;
        int matches = 0;
        long threshold = 0;
        String comparison = "";
        if (pointer.startsWith("!")) {
            int colon = pointer.indexOf(':', 4);
            int slash = pointer.indexOf('/');
            if (colon < 5 || slash <= colon || pointer.charAt(3) != ':') return MISSING;
            comparison = pointer.substring(1, 3);
            try {
                arrayDepth = Integer.parseInt(pointer.substring(4, colon));
                threshold = Long.parseLong(pointer.substring(colon + 1, slash).trim());
            } catch (NumberFormatException invalid) {
                return MISSING;
            }
            if (arrayDepth < 0 || arrayDepth >= MAX_DEPTH) return MISSING;
            offset = slash;
        }
        while (offset < pointer.length()) {
            if (pointer.charAt(offset++) != '/' || count == MAX_DEPTH) return MISSING;
            StringBuilder token = new StringBuilder();
            while (offset < pointer.length() && pointer.charAt(offset) != '/') {
                char c = pointer.charAt(offset++);
                if (c == '~') {
                    if (offset == pointer.length()) return MISSING;
                    char escape = pointer.charAt(offset++);
                    if (escape == '0') c = '~';
                    else if (escape == '1') c = '/';
                    else return MISSING;
                }
                token.append(c);
            }
            tokens[count++] = token.toString();
        }

        if (arrayDepth >= 0) {
            if (arrayDepth >= count || count == MAX_DEPTH) return MISSING;
            // Reserve one path segment for all elements of the selected array.
            for (int token = count; token > arrayDepth; token--) tokens[token] = tokens[token - 1];
            tokens[arrayDepth] = null;
            count++;
        }

        final int VALUE = 0, FIRST = 1, KEY = 2, COLON = 3, AFTER = 4;
        int state = VALUE;
        int depth = 0;
        int[] starts = new int[MAX_DEPTH];
        int[] indices = new int[MAX_DEPTH];
        boolean[] objects = new boolean[MAX_DEPTH];
        boolean[] matched = new boolean[MAX_DEPTH];
        boolean[] selected = new boolean[MAX_DEPTH + 1];
        selected[0] = true;
        int cursor = 0;
        int length = doc.length();
        String result = null;
        while (true) {
            while (cursor < length) {
                char space = doc.charAt(cursor);
                if (space != ' ' && space != 9 && space != 10 && space != 13) break;
                cursor++;
            }
            if (state == AFTER && depth == 0) {
                if (cursor == length && arrayDepth >= 0) return Integer.toString(matches);
                if (cursor == length && measure) return Integer.toString(arrayLength);
                if (cursor == length && result != null) return "1" + result;
                return MISSING;
            }
            if (cursor == length) return MISSING;
            char c = doc.charAt(cursor);

            if (state == FIRST || state == AFTER) {
                int parent = depth - 1;
                if ((objects[parent] && c == '}') || (!objects[parent] && c == ']')) {
                    cursor++;
                    depth--;
                    if (selected[depth] && depth == count) {
                        if (measure && !objects[depth]) arrayLength = indices[depth];
                        if (!measure && arrayDepth < 0) result = doc.substring(starts[depth], cursor);
                    }
                    state = AFTER;
                    continue;
                }
                if (state == AFTER) {
                    if (c != ',') return MISSING;
                    cursor++;
                }
                if (objects[parent]) {
                    state = KEY;
                } else {
                    selected[depth] = selected[parent] && parent < count
                        && (parent == arrayDepth || tokens[parent].equals(Integer.toString(indices[parent])));
                    indices[parent]++;
                    state = VALUE;
                }
                continue;
            }

            if (state == COLON) {
                if (c != ':') return MISSING;
                cursor++;
                state = VALUE;
                continue;
            }

            if (c == (char)34) {
                cursor++;
                StringBuilder decoded = new StringBuilder();
                boolean closed = false;
                while (cursor < length) {
                    char ch = doc.charAt(cursor++);
                    if (ch == (char)34) {
                        closed = true;
                        break;
                    }
                    if (ch < 32) return MISSING;
                    if (ch == 92) {
                        if (cursor == length) return MISSING;
                        ch = doc.charAt(cursor++);
                        switch (ch) {
                            case (char)34: case '/': case 92: break;
                            case 'b': ch = 8; break;
                            case 'f': ch = 12; break;
                            case 'n': ch = 10; break;
                            case 'r': ch = 13; break;
                            case 't': ch = 9; break;
                            case 'u':
                                if (length - cursor < 4) return MISSING;
                                int code = 0;
                                for (int i = 0; i < 4; i++) {
                                    char hex = doc.charAt(cursor++);
                                    if (hex > 127) return MISSING;
                                    int digit = Character.digit(hex, 16);
                                    if (digit < 0) return MISSING;
                                    code = code * 16 + digit;
                                }
                                ch = (char)code;
                                break;
                            default: return MISSING;
                        }
                    }
                    decoded.append(ch);
                }
                if (!closed) return MISSING;
                if (state == KEY) {
                    int parent = depth - 1;
                    boolean match = selected[parent] && parent < count && parent != arrayDepth
                        && tokens[parent].equals(decoded.toString());
                    if (match && matched[parent]) return MISSING;
                    if (match) matched[parent] = true;
                    selected[depth] = match;
                    state = COLON;
                } else {
                    if (selected[depth] && depth == count) result = decoded.toString();
                    state = AFTER;
                }
                continue;
            }

            if (state != VALUE) return MISSING;
            if (c == '{' || c == '[') {
                if (depth == MAX_DEPTH) return MISSING;
                starts[depth] = cursor++;
                indices[depth] = 0;
                objects[depth] = c == '{';
                matched[depth] = false;
                depth++;
                state = FIRST;
                continue;
            }

            boolean capture = selected[depth] && depth == count;
            if (doc.startsWith("true", cursor)) {
                cursor += 4;
                if (capture) result = "1";
            } else if (doc.startsWith("false", cursor)) {
                cursor += 5;
                if (capture) result = "0";
            } else if (doc.startsWith("null", cursor)) {
                cursor += 4;
            } else {
                int start = cursor;
                if (c == '-') cursor++;
                if (cursor == length) return MISSING;
                for (int part = 0; part < 3; part++) {
                    if (part == 0 && doc.charAt(cursor) == '0') {
                        cursor++;
                        continue;
                    }
                    if (part == 1) {
                        if (cursor == length || doc.charAt(cursor) != '.') continue;
                        cursor++;
                    }
                    if (part == 2) {
                        if (cursor == length || (doc.charAt(cursor) != 'e' && doc.charAt(cursor) != 'E')) break;
                        cursor++;
                        if (cursor < length && (doc.charAt(cursor) == '-' || doc.charAt(cursor) == '+')) cursor++;
                    }
                    int digits = cursor;
                    while (cursor < length && doc.charAt(cursor) >= '0' && doc.charAt(cursor) <= '9') cursor++;
                    if (digits == cursor) return MISSING;
                }
                if (capture && arrayDepth >= 0) {
                    long value;
                    try {
                        value = Long.parseLong(doc.substring(start, cursor));
                    } catch (NumberFormatException invalid) {
                        return MISSING;
                    }
                    if ((comparison.equals("EQ") && value == threshold)
                        || (comparison.equals("NE") && value != threshold)
                        || (comparison.equals("GT") && value > threshold)
                        || (comparison.equals("GE") && value >= threshold)
                        || (comparison.equals("LT") && value < threshold)
                        || (comparison.equals("LE") && value <= threshold)) matches++;
                } else if (capture) {
                    result = doc.substring(start, cursor);
                }
            }
            state = AFTER;
        }
        """;
}
