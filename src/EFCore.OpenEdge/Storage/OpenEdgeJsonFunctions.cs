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
    /// Rank requests @A, @D or @N followed by an optional :operator:integer and
    /// /index return the one-based position of a nullable Int32 array element
    /// in ascending, descending or original order. Absent elements return zero.
    /// A leading ^ returns 1 followed by a bit per array element. A set bit
    /// marks the first occurrence of a structurally equal JSON value.
    /// ^C:depth followed by a pointer counts structurally distinct subtrees
    /// projected from array elements. Null and missing projections form one group.
    /// A leading + requests path existence with P-prefixed property names and
    /// I-prefixed indices. Present values including JSON null return 11, missing paths return 10.
    /// $MX:outer:inner and $MN:outer:inner sum the maximum or minimum integer
    /// per inner array. Both depths count property and array segments from zero.
    /// The result is a presence marker followed by the signed sum, including zero.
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
        if (doc == null || pointer == null) return "0";
        boolean maximum = pointer.startsWith("$MX:");
        boolean nested = maximum || pointer.startsWith("$MN:");
        boolean projected = pointer.startsWith("^C:");
        final String MISSING;
        if (nested || projected) MISSING = "10";
        else MISSING = "0";
        int outerDepth = -1;
        long extreme = 0;
        boolean hasValue = false;
        java.math.BigInteger total = java.math.BigInteger.ZERO;
        final int MAX_DEPTH = 128;
        int count = 0;
        boolean measure = pointer.startsWith("#");
        boolean distinct = pointer.startsWith("^");
        boolean exists = pointer.startsWith("+");
        boolean found = false;
        int offset = 0;
        if (measure || distinct || exists) offset++;
        int arrayLength = 0;
        int arrayDepth = -1;
        int matches = 0;
        long threshold = 0;
        String comparison = "";
        // A ranked primitive lookup needs only the target and a count. The
        // ordinary parser below still validates every byte of the document.
        boolean rank = pointer.startsWith("@");
        int targetIndex = -1;
        long target = Long.MIN_VALUE;
        char order = 'N';
        if (rank) {
            int slash = pointer.indexOf('/');
            if (slash < 2 || (slash != 2 && (slash < 7 || pointer.charAt(2) != ':' || pointer.charAt(5) != ':'))) return MISSING;
            order = pointer.charAt(1);
            if (order != 'A' && order != 'D' && order != 'N') return MISSING;
            try {
                targetIndex = Integer.parseInt(pointer.substring(slash + 1).trim());
                // Reject positions beyond even a dense array of single digits
                // before allocating the parser stack.
                if (targetIndex < 0 || targetIndex >= (doc.length() - 1) / 2) return MISSING;
                if (slash != 2) {
                    comparison = pointer.substring(3, 5);
                    threshold = Integer.parseInt(pointer.substring(6, slash).trim());
                }
                int start = doc.indexOf('[') + 1;
                if (start == 0) return MISSING;
                for (int i = 0; i < targetIndex; i++) {
                    start = doc.indexOf(',', start) + 1;
                    if (start == 0) return MISSING;
                }
                int end = doc.indexOf(',', start);
                if (end < 0) end = doc.indexOf(']', start);
                if (end <= start) return MISSING;
                String text = doc.substring(start, end).trim();
                if (!text.equals("null")) target = Integer.parseInt(text);
            } catch (NumberFormatException invalid) {
                return MISSING;
            }
            arrayDepth = 0;
            offset = pointer.length();
        }
        String[] tokens = new String[MAX_DEPTH];
        int projectDepth = -1;
        if (projected) {
            offset = pointer.indexOf('/');
            if (offset < 4) return MISSING;
            try {
                projectDepth = Integer.parseInt(pointer.substring(3, offset));
            } catch (NumberFormatException invalid) {
                return MISSING;
            }
        }
        if (pointer.startsWith("!") || nested) {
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
            if (nested) {
                if (threshold <= arrayDepth + 1 || threshold >= MAX_DEPTH) return MISSING;
                outerDepth = arrayDepth;
                arrayDepth = (int)threshold;
            }
            offset = slash;
        }
        while (offset < pointer.length()) {
            // Leave a wildcard slot for every selected array.
            if (count == outerDepth) count++;
            if (count == arrayDepth) count++;
            if (pointer.charAt(offset++) != '/' || count >= MAX_DEPTH) return MISSING;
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

        java.util.List<String> projection = null;
        if (projected) {
            if (projectDepth < 0 || projectDepth >= count || count == MAX_DEPTH) return MISSING;
            projection = java.util.Arrays.asList(tokens).subList(projectDepth, count);
            count = projectDepth;
        }
        if (rank) count = 1;
        else if (arrayDepth >= count) return MISSING;

        final int VALUE = 0, FIRST = 1, KEY = 2, COLON = 3, AFTER = 4;
        int state = VALUE;
        int depth = 0;
        int[] starts = new int[MAX_DEPTH];
        int[] indices = new int[MAX_DEPTH];
        boolean[] objects = new boolean[MAX_DEPTH];
        boolean[] matched = new boolean[MAX_DEPTH];
        boolean[] selected = new boolean[MAX_DEPTH + 1];
        selected[0] = true;
        // Compare JSON trees as maps from paths to typed values. Object
        // keys are strings, array indices are integers. A container marker
        // preserves empty objects and arrays without recursive comparisons.
        StringBuilder mask = null;
        java.util.Set<Object> seen = null;
        java.util.List<Object> relative = null;
        java.util.Map<java.util.List<Object>, Object> element = null;
        Object component = null;
        if (distinct) {
            mask = new StringBuilder("1");
            seen = new java.util.HashSet<Object>();
            relative = new java.util.ArrayList<Object>();
        }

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
                if (cursor == length && nested) return "1" + total.toString();
                if (cursor == length && arrayDepth >= 0) return Integer.toString(matches);
                if (cursor == length && measure) return Integer.toString(arrayLength);
                if (cursor == length && projected) return "1" + Integer.toString(seen.size());
                if (cursor == length && distinct) return mask.toString();
                if (cursor == length && exists) {
                    if (found) return "11";
                    return "10";
                }
                if (cursor == length && result != null) return "1" + result;
                return MISSING;
            }
            if (cursor == length) return MISSING;
            char c = doc.charAt(cursor);

            if (state == FIRST || state == AFTER) {
                int parent = depth - 1;
                if (state == AFTER && element != null) {
                    element.put(new java.util.ArrayList<Object>(relative), component);
                    component = null;
                    if (parent == count) {
                        if (projected) {
                            // Compare only the projected subtree. Missing and
                            // explicit null are both SQL NULL. Empty containers
                            // keep their typed marker, distinct from NULL.
                            if (element.get(projection) == null) element.clear();
                            java.util.Iterator<java.util.List<Object>> keys = element.keySet().iterator();
                            while (keys.hasNext()) {
                                java.util.List<Object> path = keys.next();
                                if (path.size() < projection.size()
                                    || !projection.equals(path.subList(0, projection.size()))) keys.remove();
                            }
                            seen.add(element);
                        } else if (seen.add(element)) mask.append('1');
                        else mask.append('0');
                        element = null;
                    } else {
                        relative.remove(relative.size() - 1);
                    }
                }
                if ((objects[parent] && c == '}') || (!objects[parent] && c == ']')) {
                    cursor++;
                    depth--;
                    if (element != null) {
                        if (objects[depth]) component = java.util.Collections.emptyMap();
                        else component = java.util.Collections.emptyList();
                    }
                    if (nested && selected[depth] && depth == arrayDepth && !objects[depth] && hasValue) {
                        total = total.add(java.math.BigInteger.valueOf(extreme));
                        hasValue = false;
                    }
                    if (selected[depth] && depth == count) {
                        if (measure && !objects[depth]) arrayLength = indices[depth];
                        if (!measure && !distinct && arrayDepth < 0) result = doc.substring(starts[depth], cursor);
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
                    if (distinct && selected[parent] && parent == count) {
                        element = new java.util.HashMap<java.util.List<Object>, Object>();
                    } else if (element != null) {
                        relative.add(Integer.valueOf(indices[parent]));
                    }
                    if (exists) {
                        selected[depth] = selected[parent] && parent < count
                            && tokens[parent].equals("I" + Integer.toString(indices[parent]));
                    } else {
                        selected[depth] = selected[parent] && parent < count
                            && (parent == arrayDepth || parent == outerDepth || tokens[parent].equals(Integer.toString(indices[parent])));
                    }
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

            // Presence is independent of the value, including JSON null.
            if (exists && state == VALUE && selected[depth] && depth == count) found = true;
            if (rank && ((depth == 0 && c != '[') || (depth != 0 && (c == '[' || c == (char)123
                || c == (char)34 || c == 't' || c == 'f')))) return MISSING;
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
                    if (element != null) {
                        relative.add(decoded.toString());
                        if (element.containsKey(relative)) return MISSING;
                    }
                    boolean match = selected[parent] && parent < count && parent != arrayDepth && parent != outerDepth;
                    if (match) {
                        if (exists) match = tokens[parent].equals("P" + decoded.toString());
                        else match = tokens[parent].equals(decoded.toString());
                    }
                    if (match && matched[parent]) return MISSING;
                    if (match) matched[parent] = true;
                    selected[depth] = match;
                    state = COLON;
                } else {
                    if (element != null) component = decoded.toString();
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
            long value = Long.MIN_VALUE;
            boolean number = false;
            if (doc.startsWith("true", cursor)) {
                cursor += 4;
                if (element != null) component = Boolean.TRUE;
                if (capture) result = "1";
            } else if (doc.startsWith("false", cursor)) {
                cursor += 5;
                if (element != null) component = Boolean.FALSE;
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
                if (element != null) {
                    try {
                        component = new java.math.BigDecimal(doc.substring(start, cursor)).stripTrailingZeros();
                    } catch (NumberFormatException invalid) {
                        return MISSING;
                    } catch (ArithmeticException overflow) {
                        return MISSING;
                    }
                }
                if (capture && arrayDepth >= 0) {
                    try {
                        value = Long.parseLong(doc.substring(start, cursor));
                    } catch (NumberFormatException invalid) {
                        return MISSING;
                    }
                    if (rank && (value < Integer.MIN_VALUE || value > Integer.MAX_VALUE)) return MISSING;
                    number = true;
                } else if (capture) {
                    result = doc.substring(start, cursor);
                }
            }
            if (capture && nested) {
                if (number && (!hasValue || (maximum && value > extreme) || (!maximum && value < extreme))) {
                    extreme = value;
                    hasValue = true;
                }
            } else if (capture && arrayDepth >= 0) {
                boolean included = rank && comparison.length() == 0 || (number
                    && ((comparison.equals("EQ") && value == threshold)
                    || (comparison.equals("NE") && value != threshold)
                    || (comparison.equals("GT") && value > threshold)
                    || (comparison.equals("GE") && value >= threshold)
                    || (comparison.equals("LT") && value < threshold)
                    || (comparison.equals("LE") && value <= threshold)));
                if (rank) {
                    int position = indices[0] - 1;
                    if (!included && position == targetIndex) return MISSING;
                    // The sentinel sorts NULL below every Int32. Equal values
                    // retain source order to preserve their multiplicities.
                    boolean preceding = position <= targetIndex;
                    if (order == 'A' && value != target) preceding = value < target;
                    if (order == 'D' && value != target) preceding = value > target;
                    if (included && preceding) matches++;
                } else if (included) {
                    matches++;
                }
            }
            state = AFTER;
        }
        """;
}
