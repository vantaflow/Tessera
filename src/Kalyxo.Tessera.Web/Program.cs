using Kalyxo.Tessera.Web;

var app = TesseraApp.Build(TesseraOptions.FromEnvironment());
await app.RunAsync();
