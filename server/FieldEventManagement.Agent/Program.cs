using Carter;
using FieldEventManagement.Agent.Configuration;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddProblemDetails();
builder.Services.AddCarter();
builder.Services.AddOptions<DeliveryOptions>().BindConfiguration(DeliveryOptions.SectionName)
    .Validate(DeliveryOptions.IsValid, "Delivery settings require HTTPS, a supported transport, positive limits and a lease longer than its timeout.")
    .ValidateOnStart();

var app = builder.Build();
app.UseExceptionHandler();
app.UseHttpsRedirection();
app.MapCarter();
app.Run();

public partial class Program;
