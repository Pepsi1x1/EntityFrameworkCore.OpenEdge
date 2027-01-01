using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;

namespace EntityFrameworkCore.OpenEdge.Storage;

/// <summary>Generates the optional Java function that patches a bounded JSON document in OpenEdge SQL.</summary>
public static class OpenEdgeJsonUpdateFunctions
{
    /// <summary>The SQL function for typed JSON replacements.</summary>
    public const string FUNCTION_NAME = "EF_JSON_SET";

    /// <summary>Generates one CREATE FUNCTION command for the owner of the mapped JSON column.</summary>
    public static string CreateSql(string schema)
    {
        string name = OpenEdgeFunctionName.Qualify(schema, FUNCTION_NAME);
        int size = OpenEdgeTypeMappingSource.VARCHAR_MAX_SIZE;
        return $"""
            CREATE FUNCTION {name} (doc VARCHAR({OpenEdgeJsonFunctions.MAX_DOCUMENT_LENGTH}), pointer VARCHAR({size}),
                kind VARCHAR(1), replacement VARCHAR({size}), capacity INTEGER)
            RETURN VARCHAR({OpenEdgeJsonFunctions.MAX_DOCUMENT_LENGTH})
            BEGIN
            {FUNCTION_BODY}
            END
            """;
    }

    /// <summary>Generates the DROP FUNCTION command for an installed JSON setter.</summary>
    public static string DropSql(string schema)
        => $"DROP FUNCTION {OpenEdgeFunctionName.Qualify(schema, FUNCTION_NAME)}";

    // A Java null can terminate the SQL worker. SQL guards all nullable arguments.
    // Reject malformed or oversized inputs instead of returning a partial document.
    private const string FUNCTION_BODY = """
        final int MAX_DEPTH = 128;
        final IllegalArgumentException invalid = new IllegalArgumentException("Invalid JSON document, value or path");
        if (doc == null || pointer == null || kind == null || replacement == null) throw invalid;
        boolean template = kind.equals("T");
        String[] widths = new String[] { "0" };
        if (template) widths = replacement.split(",", -1);
        if (widths.length > 18) throw invalid;
        String working = doc;
        int offset = 0;
        for (int patch = 0; patch < widths.length; patch++) {
            String path = pointer;
            if (widths.length > 1) {
                int split = pointer.indexOf(':', offset);
                if (split < offset) throw invalid;
                int size = Integer.parseInt(pointer.substring(offset, split));
                offset = split + 1;
                if (size <= 0 || size > pointer.length() - offset) throw invalid;
                path = pointer.substring(offset, offset + size);
                offset += size;
            }
            if (!path.startsWith("/")) throw invalid;
            String[] parts = path.substring(1).split("/", -1);
            if (parts.length > MAX_DEPTH) throw invalid;
            for (int i = 0; i < parts.length; i++) {
                String part = parts[i];
                if (part.startsWith("P")) {
                    if (part.replace("~0", "").replace("~1", "").contains("~")) throw invalid;
                    parts[i] = part.replace("~1", "/").replace("~0", "~");
                } else if (!part.matches("I(0|[1-9][0-9]*+)")) throw invalid;
            }

            // Escape string values and a possibly absent final property name.
            // Keep the output ASCII for characters that depend on the SQL code page.
            String leaf = parts[parts.length - 1];
            String property = null;
            String token = replacement;
            for (int pass = 0; pass < 2; pass++) {
                if (pass == 0 && !kind.equals("S") || pass == 1 && !leaf.startsWith("P")) continue;
                String text = replacement;
                if (pass == 1) text = leaf.substring(1);
                StringBuilder quoted = new StringBuilder();
                quoted.append((char)34);
                for (int i = 0; i < text.length(); i++) {
                    char ch = text.charAt(i);
                    if (ch < 32 || ch > 126) {
                        quoted.append((char)92).append('u');
                        for (int shift = 12; shift >= 0; shift -= 4) quoted.append(Character.forDigit((ch >> shift) & 15, 16));
                    } else {
                        if (ch == 34 || ch == 92) quoted.append((char)92);
                        quoted.append(ch);
                    }
                }
                quoted.append((char)34);
                if (pass == 0) token = quoted.toString();
                else property = quoted.toString();
            }

            // An inline question mark is interpreted as an ODBC parameter.
            final String opt = Character.toString((char)63);
            final String number = "-" + opt + "(0|[1-9][0-9]*+)([.][0-9]++)" + opt + "([Ee][+-]" + opt + "[0-9]++)" + opt;
            if (template) token = Character.toString((char)(31 - patch));
            else if (kind.equals("Z")) token = "null";
            else if (kind.equals("B")) {
                String flag = replacement.trim();
                if (flag.equals("1") || flag.equalsIgnoreCase("true")) token = "true";
                else if (flag.equals("0") || flag.equalsIgnoreCase("false")) token = "false";
                else throw invalid;
            } else if (kind.equals("N")) {
                token = replacement.trim();
                if (token.startsWith(".")) token = "0" + token;
                if (token.startsWith("-.")) token = "-0" + token.substring(1);
                if (!token.matches(number)) throw invalid;
            } else if (!kind.equals("S") && !kind.equals("J")) throw invalid;

            // Validate a raw structural replacement first, then locate exactly one
            // target in the original document. Never reserialize sibling properties.
            final int VALUE = 0, FIRST = 1, KEY = 2, COLON = 3, AFTER = 4;
            int start = -1, finish = -1, insertion = -1;
            boolean comma = false;
            int first = 1;
            if (kind.equals("J")) first = 0;
            for (int pass = first; pass < 2; pass++) {
                String input = working;
                if (pass == 0) input = token;
                int length = input.length(), cursor = 0, depth = 0, state = VALUE;
                int[] counts = new int[MAX_DEPTH];
                boolean[] objects = new boolean[MAX_DEPTH];
                boolean[] selected = new boolean[MAX_DEPTH + 1];
                boolean[] found = new boolean[MAX_DEPTH];
                selected[0] = pass == 1;
                while (true) {
                    if (state == AFTER && selected[depth] && depth == parts.length) finish = cursor;
                    while (cursor < length) {
                        char blank = input.charAt(cursor);
                        if (blank != ' ' && blank != 9 && blank != 10 && blank != 13) break;
                        cursor++;
                    }
                    if (state == AFTER && depth == 0) {
                        if (cursor != length) throw invalid;
                        break;
                    }
                    if (cursor == length) throw invalid;
                    char c = input.charAt(cursor);
                    int parent = depth - 1;
                    if (state == FIRST || state == AFTER) {
                        if (objects[parent] && c == '}' || !objects[parent] && c == ']') {
                            if (objects[parent] && selected[parent] && depth == parts.length && !found[parent] && property != null) {
                                insertion = cursor;
                                comma = counts[parent] > 0;
                            }
                            depth--;
                            cursor++;
                            state = AFTER;
                            continue;
                        }
                        if (state == AFTER) {
                            if (c != ',') throw invalid;
                            cursor++;
                        }
                        state = VALUE;
                        if (objects[parent]) state = KEY;
                        continue;
                    }
                    if (state == COLON) {
                        if (c != ':') throw invalid;
                        cursor++;
                        state = VALUE;
                        continue;
                    }
                    if (state == VALUE && depth > 0) {
                        if (!objects[parent]) {
                            selected[depth] = selected[parent] && parent < parts.length && parts[parent].equals("I" + counts[parent]);
                        }
                        counts[parent]++;
                        if (selected[depth] && depth == parts.length) {
                            if (start >= 0) throw invalid;
                            start = cursor;
                        }
                    }
                    // A previous edit may have placed a marker here. The first
                    // pass accepts no raw markers anywhere in the JSON document.
                    if (state == VALUE && template && c <= 31 && c > 31 - patch) {
                        cursor++;
                        state = AFTER;
                        continue;
                    }
                    if (c == 34) {
                        cursor++;
                        StringBuilder decoded = new StringBuilder();
                        boolean closed = false;
                        while (cursor < length) {
                            char ch = input.charAt(cursor++);
                            if (ch == 34) { closed = true; break; }
                            if (ch < 32) throw invalid;
                            if (ch == 92) {
                                if (cursor == length) throw invalid;
                                ch = input.charAt(cursor++);
                                switch (ch) {
                                    case 34: case '/': case 92: break;
                                    case 'b': ch = 8; break;
                                    case 'f': ch = 12; break;
                                    case 'n': ch = 10; break;
                                    case 'r': ch = 13; break;
                                    case 't': ch = 9; break;
                                    case 'u':
                                        int code = 0;
                                        for (int i = 0; i < 4; i++) {
                                            if (cursor == length) throw invalid;
                                            char hex = input.charAt(cursor++);
                                            int digit = Character.digit(hex, 16);
                                            if (hex > 127 || digit < 0) throw invalid;
                                            code = 16 * code + digit;
                                        }
                                        ch = (char)code;
                                        break;
                                    default: throw invalid;
                                }
                            }
                            decoded.append(ch);
                        }
                        if (!closed) throw invalid;
                        if (state == KEY) {
                            boolean match = selected[parent] && parent < parts.length && parts[parent].equals("P" + decoded);
                            if (match && found[parent]) throw invalid;
                            if (match) found[parent] = true;
                            selected[depth] = match;
                            state = COLON;
                        } else state = AFTER;
                        continue;
                    }
                    if (state != VALUE) throw invalid;
                    if (c == '{' || c == '[') {
                        if (depth >= MAX_DEPTH || pass == 0 && depth + parts.length >= MAX_DEPTH) throw invalid;
                        objects[depth] = c == '{';
                        counts[depth] = 0;
                        found[depth] = false;
                        cursor++;
                        depth++;
                        state = FIRST;
                        continue;
                    }
                    int begin = cursor;
                    while (cursor < length) {
                        char ch = input.charAt(cursor);
                        if (ch == ',' || ch == '}' || ch == ']' || ch <= 32) break;
                        cursor++;
                    }
                    String literal = input.substring(begin, cursor);
                    if (!literal.equals("true") && !literal.equals("false") && !literal.equals("null") && !literal.matches(number)) throw invalid;
                    state = AFTER;
                }
            }

            if (start >= 0) working = working.substring(0, start) + token + working.substring(finish);
            else if (insertion >= 0) {
                if (comma) property = "," + property;
                working = working.substring(0, insertion) + property + ":" + token + working.substring(insertion);
            }
        }

        // The encoded replacements are bound separately by SQL. Check the
        // final width here before returning any template to the SQL worker.
        if (widths.length > 1 && offset != pointer.length()) throw invalid;
        int bytes = working.getBytes(java.nio.charset.StandardCharsets.UTF_8).length;
        if (template) {
            for (int i = 0; i < widths.length; i++) {
                int size = Integer.parseInt(widths[i]);
                if (size <= 0 || size > 31994) throw invalid;
                if (working.indexOf((char)(31 - i)) >= 0) bytes += size - 1;
            }
        }
        if (bytes > capacity || bytes > 31994) {
            throw new IllegalArgumentException("JSON update exceeds the mapped VARCHAR width");
        }
        return working;
        """;
}
