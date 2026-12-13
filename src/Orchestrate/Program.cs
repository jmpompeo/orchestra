using Orchestrate.Cli;

// the console encoding is left alone. redirected output gets its own UTF-8 writers in CliEnvironment, and a terminal
// already shows Unicode

// no CancelKeyPress handler: ctrl+c kills the process on the first press, as the previous release did
return (int)await new OrchestrateApp(CliEnvironment.FromProcess(), CancellationToken.None).RunAsync(args);
