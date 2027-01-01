using Altyapi;
using Cekirdek;
using Cekirdek.Servisler;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Uygulama;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});

builder.ConfigureContainer(new DefaultServiceProviderFactory(new ServiceProviderOptions
{
    ValidateScopes = true,
    ValidateOnBuild = true,
}));

builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole(o => o.SingleLine = true);

builder.Services.Configure<DepoAyarlari>(builder.Configuration.GetSection("Depo"));
builder.Services.Configure<OtoparkAyarlari>(builder.Configuration.GetSection("Otopark"));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(typeof(IDepo<>), typeof(JsonDepo<>));
builder.Services.AddSingleton<IDenetimKuyrugu>(sp => new DenetimKanali(sp.GetRequiredService<TimeProvider>()));
builder.Services.AddSingleton<DenetimServisi>();
builder.Services.AddHostedService<DenetimArkaPlanServisi>();
builder.Services.AddSingleton<ParkYeriServisi>();
builder.Services.AddSingleton<IUcretStratejisi, StandartTarifeStratejisi>();
builder.Services.AddSingleton<UcretlendirmeServisi>();
builder.Services.AddSingleton<OdemeServisi>();
builder.Services.AddSingleton<AbonelikServisi>();
builder.Services.AddSingleton<BiletServisi>();
builder.Services.AddSingleton<Menu>();

using var host = builder.Build();

using var iptal = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    iptal.Cancel();
};

await host.StartAsync(iptal.Token);

try
{
    await host.Services.GetRequiredService<Menu>().CalistirAsync(iptal.Token);
}
finally
{
    host.Services.GetRequiredService<IDenetimKuyrugu>().Tamamla();
    await host.StopAsync(CancellationToken.None);
}
