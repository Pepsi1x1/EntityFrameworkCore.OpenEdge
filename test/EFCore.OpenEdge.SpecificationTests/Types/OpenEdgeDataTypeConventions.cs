using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EFCore.OpenEdge.SpecificationTests.Types
{
    internal static class OpenEdgeDataTypeConventions
    {
        internal static void Configure(ModelConfigurationBuilder configurationBuilder)
        {
            // OpenEdge TIME stores whole seconds. The specification requires exact sub-second values.
            configurationBuilder.Properties<TimeSpan>().HaveConversion<TimeSpanToTicksConverter>();
            configurationBuilder.Properties<TimeOnly>().HaveConversion<TimeOnlyToTicksConverter>();
        }
    }
}
