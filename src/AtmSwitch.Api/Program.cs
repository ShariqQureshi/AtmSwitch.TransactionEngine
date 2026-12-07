using AtmSwitch.Api.Adapters;
using AtmSwitch.Core.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = "AtmSwitch Transaction Engine",
        Version = "v1",
        Description = "Self-service ATM switch simulator supporting QR cash withdrawal, biometric auth, and automatic core-banking reversals."
    });
});
builder.Services.AddSingleton<ICoreBankingAdapter, SimulatedCoreBankingAdapter>();
builder.Services.AddSingleton<IBiometricMatcher, SimulatedBiometricMatcher>();
builder.Services.AddSingleton<AtmTransactionCoordinator>();
builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();
app.MapControllers();
app.MapHealthChecks("/health");

app.Run();
