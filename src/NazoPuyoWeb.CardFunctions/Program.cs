using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NazoPuyoWeb.CardCore;

var host=new HostBuilder().ConfigureFunctionsWorkerDefaults().ConfigureServices(services =>
{
    // No customer-provided host or redirect target may be used. Missing
    // production configuration fails closed at startup.
    string card=Environment.GetEnvironmentVariable("CARD_PUBLIC_BASE_URL")
        ??throw new InvalidOperationException("CARD_PUBLIC_BASE_URL is required");
    string play=Environment.GetEnvironmentVariable("CARD_PLAY_BASE_URL")
        ??"https://64labo.github.io/NazoPuyoWeb-Pages/";
    bool local=string.Equals(Environment.GetEnvironmentVariable("AZURE_FUNCTIONS_ENVIRONMENT"),"Development",StringComparison.Ordinal);
    services.AddSingleton(new CardService(card,play,local));
}).Build();
host.Run();
