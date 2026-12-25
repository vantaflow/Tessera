using Kalyxo.Tessera.Web;

var options = TesseraOptions.FromEnvironment();
if (args.Length > 0)
    return KeyCommands.Run(args, options, Environment.IsPrivilegedProcess, Console.Out, Console.Error);

await TesseraApp.Build(options).RunAsync();
return 0;
