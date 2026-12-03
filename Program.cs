using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using TestApp;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
// OSM ロジック（あなたのクラステン）をサービスとして登録
builder.Services.AddScoped<RouteService>();
builder.Services.AddScoped<DemTile>();
builder.Services.AddScoped<Calculate>();


await builder.Build().RunAsync();

