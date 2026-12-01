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
    public JsonObject? ContextoEducacional { get; private set; }
    public Func<JsonArray, string> Escolher { get; set; } = candidatas => Resposta(candidatas[0]!);
    public Func<Task>? AntesDeResponder { get; set; }
    public Func<IResult>? Resultado { get; set; }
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
        var raiz = corpo.RootElement;
        if (raiz.GetProperty("store").GetBoolean() || raiz.GetProperty("stream").GetBoolean() ||
            raiz.GetProperty("max_output_tokens").GetInt32() != 400 || raiz.GetProperty("tool_choice").GetString() != "none" ||
            raiz.TryGetProperty("conversation", out _) || raiz.TryGetProperty("previous_response_id", out _) ||
            raiz.TryGetProperty("text", out _))
        {
            return Results.BadRequest();
        }

        var entrada = raiz.GetProperty("input");
        Contexto = null;
        ContextoEducacional = null;
        if (entrada.ValueKind == JsonValueKind.Array)
        {
            if (entrada.GetArrayLength() != 2 || entrada.EnumerateArray().Any(item =>
                item.GetProperty("type").GetString() != "message" ||
                item.GetProperty("content")[0].GetProperty("type").GetString() != "input_text") ||
                entrada[0].GetProperty("role").GetString() != "developer" ||
                entrada[1].GetProperty("role").GetString() != "user")
            {
                return Results.BadRequest();
            }
            var orientacoes = entrada[0].GetProperty("content")[0].GetProperty("text").GetString()!;
            Mensagem = entrada[1].GetProperty("content")[0].GetProperty("text").GetString()!;
            if (orientacoes.StartsWith("Selecione uma atividade educacional", StringComparison.Ordinal))
            {
                if (!orientacoes.Contains("\"referencia\"", StringComparison.Ordinal) ||
                    orientacoes.Contains("justificativa", StringComparison.Ordinal))
                {
                    return Results.BadRequest();
                }
                Contexto = JsonNode.Parse(Mensagem)!.AsObject();
            }
            else
            {
                ContextoEducacional = JsonNode.Parse(orientacoes[(orientacoes.IndexOf("\n{", StringComparison.Ordinal) + 1)..])!.AsObject();
            }
        }
        else
        {
            Mensagem = entrada.GetString()!;
        }

        if (Resultado is not null)
        {
            return Resultado();
        }
        if (Indisponivel)
        {
            return Results.StatusCode(503);
        }

        var texto = ContextoEducacional?["faixaEtaria"]?.GetValue<string>() switch
        {
            "4 a 6 anos" => "Imagine três estrelas. Aponte para uma estrela de cada vez e diga: um, dois, três. Quantas estrelas você contou?",
            "7 a 9 anos" => "Conte cada figura uma vez. Se vir 4 círculos e 3 quadrados, conte os círculos primeiro e continue pelos quadrados: 5, 6, 7.",
            "10 a 12 anos" => "Organize as figuras em grupos para contar mais rápido. Em três grupos com quatro figuras cada, some 4 + 4 + 4 e confira se o total é 12.",
            "13 a 14 anos" => "Compare dois métodos de contagem. Em uma grade de 4 linhas com 6 figuras cada, conte por linhas e confira por colunas. As duas ordens devem produzir o mesmo total, 24.",
            _ => "Resposta fictícia"
        };
        if (Contexto is not null)
        {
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
            ["referencia"] = candidata["referencia"]!.GetValue<string>()
        }.ToJsonString();

    public ValueTask DisposeAsync() => app.DisposeAsync();
}
