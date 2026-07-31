using ConsoleApp5;

string siteDirectory = Path.GetFullPath("site");

if (!Directory.Exists(siteDirectory))
{
    siteDirectory = Path.Combine(AppContext.BaseDirectory, "site");
}

DumbHttpServer server = new();
await server.RunAsync(siteDirectory, 7777);
