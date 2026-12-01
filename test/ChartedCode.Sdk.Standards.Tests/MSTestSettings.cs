// Each test builds its own consumer project in its own temporary folder, so tests can run in parallel.
[assembly: Parallelize(Scope = ExecutionScope.MethodLevel)]
