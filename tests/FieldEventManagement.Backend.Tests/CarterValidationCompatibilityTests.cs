using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Carter;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FieldEventManagement.Backend.Tests;

public sealed class CarterValidationCompatibilityTests
{
    [Theory]
    [InlineData("Sensor alert", HttpStatusCode.OK)]
    [InlineData("", HttpStatusCode.BadRequest)]
    public async Task CarterUsesFluentValidationAndReturnsProblemDetails(string title, HttpStatusCode expected)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["AllowedHosts"] = "localhost";
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        builder.Services.AddCarter(configurator: options => options.WithModule<ValidationProbe>());
        builder.Services.AddScoped<IValidator<ProbeInput>, ProbeValidator>();
        await using var app = builder.Build();
        app.MapCarter();
        await app.StartAsync(CancellationToken.None);
        using var client = app.GetTestClient();
        client.BaseAddress = new Uri("https://localhost");
        using var response = await client.PostAsJsonAsync("/validation-probe", new ProbeInput(title), CancellationToken.None);
        Assert.Equal(expected, response.StatusCode);
        if (expected == HttpStatusCode.BadRequest)
        {
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(CancellationToken.None));
            Assert.True(body.RootElement.GetProperty("errors").TryGetProperty(nameof(ProbeInput.Title), out _));
        }
    }

    public sealed record ProbeInput(string Title);

    public sealed class ProbeValidator : AbstractValidator<ProbeInput>
    {
        public ProbeValidator() => RuleFor(input => input.Title).NotEmpty();
    }

    public sealed class ValidationProbe : ICarterModule
    {
        public void AddRoutes(IEndpointRouteBuilder app) => app.MapPost("/validation-probe", ValidateAsync);

        private static async Task<IResult> ValidateAsync(ProbeInput input, IValidator<ProbeInput> validator, CancellationToken cancellationToken)
        {
            var result = await validator.ValidateAsync(input, cancellationToken);
            return result.IsValid ? TypedResults.Ok(input) : TypedResults.ValidationProblem(result.ToDictionary());
        }
    }
}
