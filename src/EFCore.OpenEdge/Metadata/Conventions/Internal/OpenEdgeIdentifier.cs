using System;
using System.Collections.Generic;
using System.Globalization;

namespace EntityFrameworkCore.OpenEdge.Metadata.Conventions.Internal
{
    /// <summary>Reserves a unique generated SQL identifier within the OpenEdge name limit.</summary>
    internal static class OpenEdgeIdentifier
    {
        internal const int MAX_LENGTH = 32;

        internal static string ReserveName(string name, HashSet<string> names, int limit)
        {
            for (int index = 1; ; index++)
            {
                string suffix = "_" + index.ToString(CultureInfo.InvariantCulture);
                int length = Math.Min(name.Length, limit - suffix.Length);
                string candidate = name[..length] + suffix;
                if (names.Add(candidate))
                {
                    return candidate;
                }
            }
        }
    }
}
