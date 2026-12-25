using Kalyxo.Tessera.Web;

var options = TesseraOptions.FromEnvironment();
if (args is ["version"])
{
    Console.WriteLine(TesseraApp.Version);
    return 0;
}

if (args.Length > 0)
    return KeyCommands.Run(args, options, Environment.IsPrivilegedProcess, Console.Out, Console.Error, Console.In);

await TesseraApp.Build(options).RunAsync();
return 0;
