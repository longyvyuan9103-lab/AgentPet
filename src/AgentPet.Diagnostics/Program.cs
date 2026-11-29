using AgentPet.Diagnostics;

Environment.ExitCode = await DiagnosticsRunner.RunAsync(
    args,
    Console.Out,
    Console.Error);
