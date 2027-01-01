using System;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Types
{
    /// <summary>Runs EF Core's ConvertToProviderTypes specification against OpenEdge.</summary>
    public sealed class ConvertToProviderTypesOpenEdgeTest(ConvertToProviderTypesOpenEdgeTest.ConvertToProviderTypesOpenEdgeFixture fixture)
        : ConvertToProviderTypesTestBase<ConvertToProviderTypesOpenEdgeTest.ConvertToProviderTypesOpenEdgeFixture>(fixture)
    {
        /// <summary>Configures the OpenEdge test database for this specification.</summary>
        public sealed class ConvertToProviderTypesOpenEdgeFixture : ConvertToProviderTypesFixtureBase
        {
            protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

            public override bool StrictEquality => true;
            public override int IntegerPrecision => 64;
            public override bool SupportsAnsi => true;
            public override bool SupportsUnicodeToAnsiConversion => false;
            public override bool SupportsLargeStringComparisons => true;
            public override bool SupportsBinaryKeys => true;
            public override bool SupportsDecimalComparisons => true;
            public override DateTime DefaultDateTime => DateTime.MinValue;
            public override bool PreservesDateTimeKind => false;

            protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
            {
                base.ConfigureConventions(configurationBuilder);
                OpenEdgeDataTypeConventions.Configure(configurationBuilder);
            }
        }
    }
}
