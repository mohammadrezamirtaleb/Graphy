using Xunit;

// Timing budgets require exclusive execution within the performance test process.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
