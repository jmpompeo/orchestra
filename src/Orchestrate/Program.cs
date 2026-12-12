using Orchestrate.Cli;

// kept from previous implementation: the console encoding is left alone. on windows redirected output uses the
// oem code page, as the previous release did, so output bytes (non-ascii paths included) did not change

// first ctrl+c cancels and lets the current step finish; the second one kills the process
using var cancel = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    if (cancel.IsCancellationRequested)
    {
        return;
    }

    e.Cancel = true;
    cancel.Cancel();
};

return (int)await new OrchestrateApp(CliEnvironment.FromProcess(), cancel.Token).RunAsync(args);
