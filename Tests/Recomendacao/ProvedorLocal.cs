using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

internal sealed class ProvedorLocal(WebApplication app) : IAsyncDisposable
{
    public string Endpoint => app.Urls.Single() + "/responder";
    public int Chamadas { get; private set; }
    public string? Mensagem { get; private set; }
    public JsonObject? Contexto { get; private set; }
    public Func<JsonArray, string> Escolher { get; set; } = candidatas => Resposta(candidatas[0]!);
    public Func<Task>? AntesDeResponder { get; set; }
    public bool Indisponivel { get; set; }

    public static async Task<ProvedorLocal> IniciarAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        var provedor = new ProvedorLocal(app);
        app.MapPost("/responder", provedor.ResponderAsync);
        await app.StartAsync();
        return provedor;
    }

    private async Task<IResult> ResponderAsync(HttpRequest request)
    {
        Chamadas++;
        if (request.Headers.Authorization != "Bearer token-ficticio-local")
        {
            return Results.Unauthorized();
        }

        using var corpo = await JsonDocument.ParseAsync(request.Body);
        Mensagem = corpo.RootElement.GetProperty("input").GetString()!;
        Contexto = null;
        if (Indisponivel)
        {
            return Results.StatusCode(503);
        }

        const string perguntaExistente = "Teste isolado do Lume";
        var texto = "Resposta fictícia";
        if (Mensagem != perguntaExistente)
        {
            var indiceJson = Mensagem.IndexOf("\n{", StringComparison.Ordinal);
            Contexto = JsonNode.Parse(Mensagem[(indiceJson + 1)..])!.AsObject();
            texto = Escolher(Contexto["candidatas"]!.AsArray());
        }

        if (AntesDeResponder is not null)
        {
            await AntesDeResponder();
        }

        return Results.Json(new
        {
            status = "completed",
            output = new[] { new
            {
                type = "message",
                content = new[] { new { type = "output_text", text = texto } }
            } }
        });
    }

    public static string Resposta(JsonNode candidata) =>
        new JsonObject
        {
            ["referencia"] = candidata["referencia"]!.GetValue<string>(),
            ["justificativa"] = candidata["justificativa"]!.GetValue<string>()
        }.ToJsonString();

    public ValueTask DisposeAsync() => app.DisposeAsync();
}
