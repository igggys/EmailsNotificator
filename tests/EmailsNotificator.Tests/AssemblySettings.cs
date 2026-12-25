// Visual Studio may combine tests from two discoveries. xUnit then treats one collection as two and runs
// them at the same time: two API instances share the static Serilog logger, and one of them fails to start.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
