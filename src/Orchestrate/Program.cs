using Orchestrate.Cli;

// kept from previous implementation: the console encoding is left alone. on windows redirected output uses the
// oem code page, as the previous release did, so output bytes (non-ascii paths included) did not change

// no CancelKeyPress handler: ctrl+c kills the process on the first press, as the previous release did
return (int)await new OrchestrateApp(CliEnvironment.FromProcess(), CancellationToken.None).RunAsync(args);
