using Xunit.Sdk;
using Xunit.v3;

// OpenEdge serializes schema changes. Test classes share a disposable SQL broker.
[assembly: Parallelization(Mode = ParallelMode.None)]
