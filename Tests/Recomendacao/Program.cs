using System.Diagnostics;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using IlumineEduca_backend.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.IdentityModel.Tokens;

if (args is ["api", ..])
{
    await (Task)typeof(IlumineEducaContext).Assembly.EntryPoint!.Invoke(null, new object[] { args[1..] })!;
    return;
}

if (args is ["--demo"])
{
    await SuiteRecomendacao.DemonstrarAsync();
    return;
}

if (args is ["--validar-foundry"])
{
    await SuiteRecomendacao.ValidarFoundryAsync();
    return;
}

if (args is ["--validar-recomendacao-foundry"])
{
    await SuiteRecomendacao.ValidarRecomendacaoFoundryAsync();
    return;
}

await SuiteRecomendacao.ExecutarAsync(args.SingleOrDefault());

internal static class SuiteRecomendacao
{
    private static readonly string BancoTeste = $"IlumineEduca_Integration_Test_Recomendacao_{Guid.NewGuid():N}";
    public static string ConexaoTeste => Conexao(BancoTeste);
    private const string Rota = "/api/ia/recomendar-atividade";
    private const string RotaLume = "/api/ia/perguntar";
    private const string PerguntaDemonstracao = "Como praticar contagem no jogo Conte e Descubra da Ilumine.Educa? Dê um exemplo curto.";
    private static readonly byte[] Chave = RandomNumberGenerator.GetBytes(32);
    private static int _verificacoes;

    public static async Task ExecutarAsync(string? exportarOpenApi)
    {
        var ids = await PrepararBancoAsync();
        var jwt = GerarJwt(ids["adulto"]);
        var outroResponsavelJwt = GerarJwt(ids["outroAdulto"]);
        var progresso = $"/api/crianca/{ids["historicoMat"]}/progresso";
        await using var provedor = await ProvedorLocal.IniciarAsync();
        var autorizados = string.Join(',', Enumerable.Range(100_000, 99).Append(ids["adulto"]).Append(200_000));
        Task<BackendLocal> Iniciar(string ambiente = "Development", bool habilitada = true, bool usarProvedor = true,
            int limite = 100, string? permitirTodosNoLume = null) =>
            BackendLocal.IniciarAsync(ambiente, provedor.Endpoint, Convert.ToBase64String(Chave),
                habilitada ? autorizados : null, usarProvedor, limite, permitirTodosNoLume: permitirTodosNoLume);

        using (var api = await Iniciar())
        {
            provedor.Escolher = candidatas => ProvedorLocal.Resposta(candidatas[0]!);
            var resposta = await RecomendarAsync(api.Client, jwt, ids["semHistorico"]);
            Verificar(resposta.Status == 200 && Origem(resposta) == "ia" &&
                resposta.Json?["atividadeId"]?.GetValue<int>() == ids["contagem"] &&
                resposta.Json["faseId"]?.GetValue<int>() == ids["faseMat"] &&
                resposta.Json["disciplinaId"]?.GetValue<int>() == ids["mat"] &&
                resposta.Json["nomeAtividade"]?.GetValue<string>() == "Marcador-atividade-contagem",
                "Criança sem histórico válido recebe uma atividade existente e mapeada.");
            Verificar(resposta.Json!.ContainsKey("nivelDificuldade") && resposta.Json["nivelDificuldade"] is null,
                "N/D é retornado como null.");
            Verificar(resposta.Json["justificativa"]!.GetValue<string>() ==
                "Experimente uma atividade para começar a praticar esta disciplina.",
                "A seleção remota recebe a justificativa educacional calculada no backend.");
            var sucesso = await VerificarDiagnosticoAsync(api, "ia", null, 200, "RevalidacaoCatalogo");
            Verificar(new[] { "CredencialMs", "EnvioMs", "AteCabecalhosMs", "EsperaCabecalhosMs", "LeituraRespostaMs", "RespostaMs", "TotalMs" }
                    .All(campo => sucesso[campo]?.GetValue<double>() is >= 0) &&
                sucesso["OperacaoId"]?.GetValue<string>() is { } operacaoId && Guid.TryParse(operacaoId, out _),
                "O diagnóstico de sucesso mede credencial, envio e resposta com uma correlação independente do perfil.");
            var contexto = provedor.Contexto!;
            var candidatas = contexto["candidatas"]!.AsArray();
            Verificar(contexto.Select(p => p.Key).Order().SequenceEqual(new[] { "candidatas", "faixaEtaria" }) &&
                contexto["faixaEtaria"]!.GetValue<string>() == "7–10" &&
                candidatas.Count == 3 && candidatas.All(c =>
                    c!.AsObject().Select(p => p.Key).Order().SequenceEqual(new[]
                    {
                        "disciplina", "faseDisponivel", "nivelCadastrado",
                        "referencia", "tentativasAtividade", "tentativasDisciplina"
                    }) &&
                    Guid.TryParseExact(c["referencia"]!.GetValue<string>(), "N", out _) &&
                    c["disciplina"]!.GetValue<string>().StartsWith('d') &&
                    c["faseDisponivel"]!.GetValue<int>() == 1 &&
                    c["tentativasAtividade"]!.GetValue<int>() == 0 &&
                    c["tentativasDisciplina"]!.GetValue<int>() == 0) &&
                !new[] { "Marcador", "example.invalid", "NivelReal", "Matematica ficticia", "Portugues ficticio" }
                    .Any(texto => provedor.Mensagem!.Contains(texto, StringComparison.OrdinalIgnoreCase)),
                "Requisição minimizada, sem dados pessoais, texto do banco, IDs persistidos ou usos inválidos.");
            var referencias = candidatas.Select(c => c!["referencia"]!.GetValue<string>()).ToHashSet();

            provedor.Escolher = lista => ProvedorLocal.Resposta(lista[1]!);
            resposta = await RecomendarAsync(api.Client, jwt, ids["semHistorico"], ids["mat"]);
            Verificar(resposta.Status == 200 && Origem(resposta) == "ia" &&
                resposta.Json?["atividadeId"]?.GetValue<int>() == ids["propria"] &&
                resposta.Json["nivelDificuldade"]?.GetValue<string>() == "NivelReal",
                "A IA pode escolher uma atividade personalizada do próprio perfil e retornar seu nível cadastrado.");
            Verificar(provedor.Contexto!["candidatas"]!.AsArray().Count == 2 &&
                provedor.Contexto["candidatas"]!.AsArray().All(c => !referencias.Contains(c!["referencia"]!.GetValue<string>())),
                "As referências mudam a cada requisição, inclusive para as mesmas atividades.");
            var chamadas = provedor.Chamadas;
            resposta = await RecomendarAsync(api.Client, jwt, ids["semHistorico"], ids["vazia"]);
            Verificar(resposta.Status == 204 && resposta.Json is null && provedor.Chamadas == chamadas,
                "Catálogo sem atividades elegíveis retorna 204 vazio sem consultar a IA.");
            Verificar((await RecomendarAsync(api.Client, jwt, ids["semHistorico"], int.MaxValue)).Status == 204,
                "Disciplina inexistente retorna 204.");

            using var disciplinaNula = await PostarAsync(api.Client, Rota, jwt,
                new { criancaId = ids["semHistorico"], disciplinaId = (int?)null });
            Verificar(disciplinaNula.StatusCode == HttpStatusCode.OK,
                "Disciplina explicitamente nula permite sugerir em qualquer disciplina.");

            var openApi = await api.Client.GetStringAsync("/openapi/v1.json");
            var apiSpec = JsonNode.Parse(openApi)!;
            var operacao = apiSpec["paths"]![Rota]!["post"]!;
            var servidores = operacao["servers"]!.AsArray();
            Verificar(servidores.Count == 2 && servidores.All(
                    servidor => new Uri(servidor!["url"]!.GetValue<string>()).IsLoopback) &&
                operacao["security"]!.AsArray().Any(item => item!["Bearer"] is not null) &&
                new[] { "200", "204", "400", "401", "404", "415", "429", "500" }.All(
                    codigo => operacao["responses"]![codigo] is not null) &&
                apiSpec["components"]!["schemas"]!["OrigemRecomendacao"]!["enum"]!.AsArray()
                    .Select(v => v!.GetValue<string>()).SequenceEqual(new[] { "ia", "regras" }),
                "OpenAPI publicado contém autenticação, respostas e os valores de origem.");
            if (exportarOpenApi is not null)
            {
                await File.WriteAllTextAsync(exportarOpenApi, openApi);
            }
        }

        using (var api = await Iniciar())
        {
            var antes = await ConsultarProgressoAsync(api.Client, jwt, progresso);
            provedor.Escolher = candidatas => ProvedorLocal.Resposta(candidatas[0]!);
            var mat = await RecomendarAsync(api.Client, jwt, ids["historicoMat"]);
            var contextoMat = provedor.Contexto!;
            Verificar(mat.Status == 200 && Origem(mat) == "ia" &&
                mat.Json?["atividadeId"]?.GetValue<int>() == ids["silabas"] &&
                contextoMat["faixaEtaria"]!.GetValue<string>() == "4–6" &&
                contextoMat["candidatas"]!.AsArray().Any(c => c!["tentativasAtividade"]!.GetValue<int>() == 2 &&
                    c["tentativasDisciplina"]!.GetValue<int>() == 2),
                "Histórico de matemática é resumido e permite variar para português.");
            var port = await RecomendarAsync(api.Client, jwt, ids["historicoPort"]);
            Verificar(port.Status == 200 && Origem(port) == "ia" &&
                port.Json?["atividadeId"]?.GetValue<int>() == ids["contagem"] &&
                provedor.Contexto!["faixaEtaria"]!.GetValue<string>() == "11–14" &&
                provedor.Contexto["candidatas"]!.AsArray().Any(c => c!["tentativasAtividade"]!.GetValue<int>() == 1),
                "Histórico de português é resumido e permite variar para matemática.");
            await api.LerDiagnosticoAsync();
            await api.LerDiagnosticoAsync();

            foreach (var (id, descricao) in new[]
            {
                (int.MaxValue, "Atividade inexistente"),
                (ids["privada"], "Atividade de outra criança"),
                (ids["bloqueada"], "Fase bloqueada mesmo com contagem 99 reportada")
            })
            {
                provedor.Escolher = lista =>
                {
                    var resposta = JsonNode.Parse(ProvedorLocal.Resposta(lista[0]!))!;
                    resposta["referencia"] = id.ToString();
                    return resposta.ToJsonString();
                };
                var resposta = await RecomendarAsync(api.Client, jwt, ids["historicoMat"], ids["mat"]);
                Verificar(resposta.Status == 200 && Origem(resposta) == "regras" &&
                    resposta.Json?["atividadeId"]?.GetValue<int>() == ids["contagem"] &&
                    provedor.Contexto!["candidatas"]!.AsArray().Count == 1, descricao + " invalida a indicação do provedor.");
                await VerificarDiagnosticoAsync(api, "regras", "ReferenciaInvalida", 200, "ValidacaoReferencia");
            }
            Verificar(antes == await ConsultarProgressoAsync(api.Client, jwt, progresso),
                "Progresso e tentativas permanecem iguais após recomendações.");
        }

        using (var api = await Iniciar())
        {
            try
            {
                provedor.Escolher = _ => "{ inválido";
                var jsonInvalido = await RecomendarAsync(api.Client, jwt, ids["historicoMat"]);
                Verificar(jsonInvalido.Status == 200 && Origem(jsonInvalido) == "regras",
                    "JSON inválido aciona a alternativa.");
                await VerificarDiagnosticoAsync(api, "regras", "JsonSelecaoInvalido", 200, "InterpretacaoSelecao");

                provedor.Indisponivel = true;
                var offline = await RecomendarAsync(api.Client, jwt, ids["historicoMat"]);
                Verificar(offline.Status == 200 && Origem(offline) == "regras" &&
                    offline.Json?["atividadeId"]?.GetValue<int>() == ids["silabas"] &&
                    JsonNode.DeepEquals(jsonInvalido.Json, offline.Json),
                    "Indisponibilidade aciona a mesma alternativa determinística.");
                await VerificarDiagnosticoAsync(api, "regras", "HttpRemoto", 503, "InterpretacaoResposta");
                provedor.Indisponivel = false;

                provedor.Escolher = lista =>
                {
                    var resposta = JsonNode.Parse(ProvedorLocal.Resposta(lista[0]!))!;
                    resposta["justificativa"] = "Diagnóstico inventado";
                    return resposta.ToJsonString();
                };
                var motivoInvalido = await RecomendarAsync(api.Client, jwt, ids["historicoMat"]);
                Verificar(JsonNode.DeepEquals(offline.Json, motivoInvalido.Json),
                    "A resposta remota com justificativa é rejeitada e as regras retornam a justificativa local.");
                await VerificarDiagnosticoAsync(api, "regras", "FormatoSelecaoInvalido", 200, "InterpretacaoSelecao");

                provedor.Escolher = lista => ProvedorLocal.Resposta(lista[0]!).Replace(
                    "\"referencia\":", "\"referencia\":\"duplicada\",\"referencia\":", StringComparison.Ordinal);
                var repetida = await RecomendarAsync(api.Client, jwt, ids["historicoMat"]);
                Verificar(JsonNode.DeepEquals(offline.Json, repetida.Json), "Campo JSON duplicado é rejeitado.");
                await VerificarDiagnosticoAsync(api, "regras", "FormatoSelecaoInvalido", 200, "InterpretacaoSelecao");

                provedor.Escolher = lista => ProvedorLocal.Resposta(lista[0]!);
                provedor.AntesDeResponder = () => ReatribuirAtividadeAsync(ids["silabas"], ids["outraCrianca"]);
                var mudou = await RecomendarAsync(api.Client, jwt, ids["historicoMat"]);
                Verificar(mudou.Status == 200 && Origem(mudou) == "regras" &&
                    mudou.Json?["atividadeId"]?.GetValue<int>() == ids["contagem"],
                    "Atividade que perdeu a elegibilidade durante a consulta é descartada.");
                await VerificarDiagnosticoAsync(api, "regras", "AtividadePerdeuElegibilidade", 200, "RevalidacaoCatalogo");
            }
            finally
            {
                provedor.Indisponivel = false;
                provedor.AntesDeResponder = null;
                await ReatribuirAtividadeAsync(ids["silabas"], null);
            }
        }

        using (var api = await Iniciar())
        {
            var chamadas = provedor.Chamadas;
            var outro = await RecomendarAsync(api.Client, jwt, ids["outraCrianca"]);
            var inexistente = await RecomendarAsync(api.Client, jwt, int.MaxValue);
            outro.Json?.Remove("traceId");
            inexistente.Json?.Remove("traceId");
            Verificar(outro.Status == 404 && inexistente.Status == 404 && JsonNode.DeepEquals(outro.Json, inexistente.Json),
                "Acesso cruzado e criança inexistente retornam respostas indistinguíveis.");
            Verificar((await RecomendarAsync(api.Client, null, ids["semHistorico"])).Status == 401 &&
                (await RecomendarAsync(api.Client, "invalido", ids["semHistorico"])).Status == 401 &&
                (await RecomendarAsync(api.Client, GerarJwt(null), ids["semHistorico"])).Status == 401,
                "JWT ausente, inválido ou sem o identificador da conta retorna 401.");
            using var semCrianca = await PostarAsync(api.Client, Rota, jwt, new { disciplinaId = ids["mat"] });
            Verificar(semCrianca.StatusCode == HttpStatusCode.BadRequest &&
                (await RecomendarAsync(api.Client, jwt, 0)).Status == 400 &&
                (await RecomendarAsync(api.Client, jwt, ids["semHistorico"], 0)).Status == 400 &&
                provedor.Chamadas == chamadas,
                "Erros de autenticação, propriedade e validação ficam fora da consulta ao provedor.");
            var outroJwt = GerarJwt(200_000);
            using var numeroComoTexto = await PostarAsync(api.Client, Rota, outroJwt,
                new { criancaId = ids["semHistorico"].ToString() });
            using var requisicaoTexto = new HttpRequestMessage(HttpMethod.Post, Rota)
            {
                Content = new StringContent("texto")
            };
            requisicaoTexto.Headers.Authorization = new AuthenticationHeaderValue("Bearer", outroJwt);
            using var tipoInvalido = await api.Client.SendAsync(requisicaoTexto);
            Verificar(numeroComoTexto.StatusCode == HttpStatusCode.BadRequest &&
                tipoInvalido.StatusCode == HttpStatusCode.UnsupportedMediaType && provedor.Chamadas == chamadas,
                "IDs devem ser números JSON e o endpoint recusa conteúdo sem formato JSON.");
        }

        using (var api = await Iniciar(permitirTodosNoLume: "true"))
        {
            for (var i = 0; i < 2; i++)
            {
                using var resposta = await PostarAsync(api.Client, RotaLume, jwt, new { mensagem = "Teste isolado do Lume" });
                if (resposta.StatusCode != HttpStatusCode.OK)
                {
                    throw new InvalidOperationException("Requisição de controle do Lume falhou.");
                }
            }
            for (var i = 0; i < 3; i++)
            {
                if ((await RecomendarAsync(api.Client, jwt, ids["semHistorico"])).Status != 200)
                {
                    throw new InvalidOperationException("A cota individual foi rejeitada antes de cinco pedidos.");
                }
            }
            var chamadas = provedor.Chamadas;
            var rec = await RecomendarAsync(api.Client, jwt, ids["semHistorico"]);
            using var lume = await PostarAsync(api.Client, RotaLume, jwt, new { mensagem = "Teste isolado do Lume" });
            Verificar(rec.Status == 429 && lume.StatusCode == HttpStatusCode.TooManyRequests && provedor.Chamadas == chamadas,
                "Cota individual de 5 pedidos por minuto compartilhada pelas duas rotas.");
        }

        using (var api = await Iniciar(permitirTodosNoLume: "true"))
        {
            for (var i = 0; i < 99; i++)
            {
                using var resposta = await PostarAsync(api.Client, RotaLume, GerarJwt(100_000 + i),
                    new { mensagem = "Teste isolado do Lume" });
                if (resposta.StatusCode != HttpStatusCode.OK)
                {
                    throw new InvalidOperationException($"A cota global rejeitou antes de 100 operações: {i + 1}.");
                }
            }
            Verificar((await RecomendarAsync(api.Client, jwt, ids["semHistorico"])).Status == 200,
                "A recomendação pode consumir a última permissão da cota global.");
            var chamadas = provedor.Chamadas;
            using var lume = await PostarAsync(api.Client, RotaLume, outroResponsavelJwt, new { mensagem = "Teste isolado do Lume" });
            Verificar(lume.StatusCode == HttpStatusCode.TooManyRequests &&
                (await RecomendarAsync(api.Client, jwt, ids["semHistorico"])).Status == 429 &&
                provedor.Chamadas == chamadas,
                "Cota global de 100 pedidos em 24 horas compartilhada pelas duas rotas.");
        }

        foreach (var ambiente in new[] { "Production", "Development" })
        {
            using var api = await Iniciar(ambiente, habilitada: false, permitirTodosNoLume: "true");
            var chamadas = provedor.Chamadas;
            using var lume = await PostarAsync(api.Client, RotaLume, jwt, new { mensagem = "Teste isolado do Lume" });
            Verificar((await RecomendarAsync(api.Client, jwt, ids["semHistorico"])).Status == 404 &&
                (await RecomendarAsync(api.Client, null, ids["semHistorico"])).Status == 404 &&
                lume.StatusCode == HttpStatusCode.NotFound && provedor.Chamadas == chamadas,
                $"IA desabilitada em {ambiente} prevalece sobre a liberação do Lume, sem chamada ao provedor.");
        }

        using (var api = await BackendLocal.IniciarAsync("Production", provedor.Endpoint,
            Convert.ToBase64String(Chave), ids["adulto"].ToString(), limite: 12))
        {
            var chamadas = provedor.Chamadas;
            using var bloqueada = await PostarAsync(api.Client, RotaLume, outroResponsavelJwt, new { mensagem = PerguntaDemonstracao });
            using var semJwt = await PostarAsync(api.Client, RotaLume, null, new { mensagem = PerguntaDemonstracao });
            Verificar(bloqueada.StatusCode == HttpStatusCode.NotFound && semJwt.StatusCode == HttpStatusCode.Unauthorized &&
                (await RecomendarAsync(api.Client, outroResponsavelJwt, ids["outraCrianca"])).Status == 404 && provedor.Chamadas == chamadas,
                "Em Production, JWT e conta autorizada são exigidos antes de usar o provedor.");

            foreach (var (perfil, faixa) in PerfisDemonstracao())
            {
                using var resposta = await PostarAsync(api.Client, RotaLume, jwt,
                    new { mensagem = PerguntaDemonstracao, criancaId = ids[perfil] });
                var contexto = provedor.ContextoEducacional;
                Verificar(resposta.StatusCode == HttpStatusCode.OK && resposta.Headers.CacheControl?.NoStore == true &&
                    provedor.Mensagem == PerguntaDemonstracao && contexto?["faixaEtaria"]?.GetValue<string>() == faixa &&
                    !contexto.ToJsonString().Contains("Marcador", StringComparison.Ordinal) &&
                    (perfil != "historicoMat" || (contexto["interesse"]?.GetValue<string>() == "espaço" &&
                        contexto["apresentacao"]?["blocosCurtos"]?.GetValue<bool>() == true &&
                        contexto["apresentacao"]?["leituraEmVozAlta"]?.GetValue<bool>() == true)),
                    $"Lume usa developer e user sem persistência e com contexto mínimo para {faixa}.");
            }
            using var criancaAlheia = await PostarAsync(api.Client, RotaLume, jwt,
                new { mensagem = PerguntaDemonstracao, criancaId = ids["outraCrianca"] });
            Verificar(criancaAlheia.StatusCode == HttpStatusCode.NotFound && provedor.Chamadas == chamadas + 4,
                "Lume impede personalização com o perfil de outro responsável.");
        }

        foreach (var valor in new[] { "false", "1" })
        {
            using var api = await Iniciar("Production", permitirTodosNoLume: valor);
            var chamadas = provedor.Chamadas;
            using var bloqueada = await PostarAsync(api.Client, RotaLume, outroResponsavelJwt,
                new { mensagem = PerguntaDemonstracao });
            Verificar(bloqueada.StatusCode == HttpStatusCode.NotFound && provedor.Chamadas == chamadas,
                $"IA__AllowAllAuthenticated={valor} mantém o Lume restrito à lista.");
        }

        using (var api = await BackendLocal.IniciarAsync("Production", provedor.Endpoint,
            Convert.ToBase64String(Chave), ids["adulto"].ToString(), permitirTodosNoLume: "true"))
        {
            var chamadas = provedor.Chamadas;
            var pergunta = new { mensagem = PerguntaDemonstracao };
            using var primeiro = await PostarAsync(api.Client, RotaLume, jwt, pergunta);
            using var segundo = await PostarAsync(api.Client, RotaLume, outroResponsavelJwt, pergunta);
            Verificar(primeiro.StatusCode == HttpStatusCode.OK && segundo.StatusCode == HttpStatusCode.OK &&
                (await segundo.Content.ReadFromJsonAsync<JsonObject>())?["resposta"]?.GetValue<string>() is { Length: > 0 } &&
                provedor.Chamadas == chamadas + 2,
                "Lume aceita o contrato mensagem/resposta para responsáveis dentro e fora da lista.");

            foreach (var token in new[] { null, "invalido", GerarJwt(null), GerarJwt(0) })
            {
                using var negada = await PostarAsync(api.Client, RotaLume, token, pergunta);
                Verificar(negada.StatusCode == HttpStatusCode.Unauthorized && provedor.Chamadas == chamadas + 2,
                    "Lume ampliado rejeita JWT ausente, inválido ou sem sub positivo antes de consultar o provedor.");
            }

            using var criancaAlheia = await PostarAsync(api.Client, RotaLume, outroResponsavelJwt,
                new { mensagem = PerguntaDemonstracao, criancaId = ids["semHistorico"] });
            Verificar(criancaAlheia.StatusCode == HttpStatusCode.NotFound &&
                (await RecomendarAsync(api.Client, outroResponsavelJwt, ids["outraCrianca"])).Status == 404 &&
                provedor.Chamadas == chamadas + 2,
                "A liberação preserva o vínculo com a criança e a lista da recomendação.");

            using var criancaPropria = await PostarAsync(api.Client, RotaLume, outroResponsavelJwt,
                new { mensagem = PerguntaDemonstracao, criancaId = ids["outraCrianca"] });
            Verificar(criancaPropria.StatusCode == HttpStatusCode.OK && provedor.ContextoEducacional is not null &&
                (await RecomendarAsync(api.Client, jwt, ids["semHistorico"])).Status == 200,
                "O novo responsável personaliza com a própria criança e o responsável na lista mantém a recomendação.");
        }

        using (var api = await Iniciar("Production", limite: 1, permitirTodosNoLume: "true"))
        {
            var chamadas = provedor.Chamadas;
            using var primeira = await PostarAsync(api.Client, RotaLume, outroResponsavelJwt, new { mensagem = PerguntaDemonstracao });
            var rec = await RecomendarAsync(api.Client, jwt, ids["semHistorico"]);
            using var segunda = await PostarAsync(api.Client, RotaLume, jwt, new { mensagem = PerguntaDemonstracao });
            Verificar(primeira.StatusCode == HttpStatusCode.OK && provedor.ContextoEducacional is null &&
                rec.Status == 200 && Origem(rec) == "regras" && segunda.StatusCode == HttpStatusCode.ServiceUnavailable &&
                provedor.Chamadas == chamadas + 1, "Orçamento remoto compartilhado preserva a recomendação por regras.");
            await VerificarDiagnosticoAsync(api, "regras", "OrcamentoEsgotado", null, "Orcamento");
        }

        using (var api = await Iniciar("Production", usarProvedor: false))
        {
            var chamadas = provedor.Chamadas;
            using var lume = await PostarAsync(api.Client, RotaLume, jwt, new { mensagem = PerguntaDemonstracao });
            var rec = await RecomendarAsync(api.Client, jwt, ids["semHistorico"]);
            Verificar(lume.StatusCode == HttpStatusCode.ServiceUnavailable && rec.Status == 200 && Origem(rec) == "regras" &&
                provedor.Chamadas == chamadas, "Modo somente regras funciona sem acessar o Foundry.");
            await VerificarDiagnosticoAsync(api, "regras", "ProvedorDesabilitado", null, "Preparacao");
        }

        using (var api = await BackendLocal.IniciarAsync("Production", provedor.Endpoint, Convert.ToBase64String(Chave),
            ids["adulto"].ToString(), prazoRecomendacao: 1))
        {
            var chamadas = provedor.Chamadas;
            try
            {
                provedor.AntesDeResponder = () => Task.Delay(TimeSpan.FromSeconds(2));
                var rec = await RecomendarAsync(api.Client, jwt, ids["historicoMat"]);
                Verificar(rec.Status == 200 && Origem(rec) == "regras" && provedor.Chamadas == chamadas + 1,
                    "O prazo configurado encerra a consulta remota e preserva a recomendação por regras.");
                var atraso = await VerificarDiagnosticoAsync(api, "regras", "TempoLimite", null, "AguardandoCabecalhos");
                Verificar(atraso["EsperaCabecalhosMs"]?.GetValue<double>() is > 0 && atraso["LeituraRespostaMs"] is null,
                    "Timeout antes dos cabeçalhos registra a espera sem inventar status ou leitura.");
            }
            finally
            {
                provedor.AntesDeResponder = null;
            }
        }

        using (var api = await BackendLocal.IniciarAsync("Production", provedor.Endpoint, Convert.ToBase64String(Chave),
            ids["adulto"].ToString(), falharCredencial: true))
        {
            var chamadas = provedor.Chamadas;
            var rec = await RecomendarAsync(api.Client, jwt, ids["historicoMat"]);
            var falha = await VerificarDiagnosticoAsync(api, "regras", "FalhaCredencial", null, "Credencial");
            Verificar(rec.Status == 200 && Origem(rec) == "regras" && chamadas == provedor.Chamadas &&
                falha["CredencialMs"]?.GetValue<double>() is >= 0 && falha["EnvioMs"] is null &&
                !falha.ToJsonString().Contains("Marcador-credencial-privada-teste", StringComparison.Ordinal),
                "Falha de credencial usa regras, mede a aquisição e preserva a privacidade do erro.");
        }

        var falhasRemotas = new (string Motivo, string Etapa, int Status, Func<IResult> Resposta)[]
        {
            ("JsonRespostaInvalido", "InterpretacaoResposta", 200, () => Results.Text("Marcador-resposta-privada-teste", "application/json")),
            ("RespostaIncompleta", "InterpretacaoResposta", 200, () => Results.Json(new { status = "incomplete" })),
            ("LimiteTokensSaida", "InterpretacaoResposta", 200, () => Results.Json(new { status = "incomplete", incomplete_details = new { reason = "max_output_tokens" } })),
            ("RespostaSemTexto", "InterpretacaoResposta", 200, () => Results.Json(new { status = "completed", output = Array.Empty<object>() })),
            ("ConteudoBloqueado", "InterpretacaoResposta", 400, () => Results.Json(new { error = new { code = "content_filter" } }, statusCode: 400)),
            ("RespostaAcimaDoLimite", "LeituraResposta", 200, () => Results.Text(new string('x', 1_048_577))),
            ("HttpRemoto", "InterpretacaoResposta", 429, () => Results.StatusCode(429))
        };
        foreach (var lote in falhasRemotas.Chunk(5))
        {
            using var api = await Iniciar();
            try
            {
                foreach (var (motivo, etapa, status, resposta) in lote)
                {
                    provedor.Resultado = resposta;
                    var rec = await RecomendarAsync(api.Client, jwt, ids["historicoMat"]);
                    var evento = await VerificarDiagnosticoAsync(api, "regras", motivo, status, etapa);
                    var log = evento.ToJsonString();
                    Verificar(rec.Status == 200 && Origem(rec) == "regras" &&
                        !log.Contains("Marcador-resposta-privada-teste", StringComparison.Ordinal) &&
                        !log.Contains("token-ficticio-local", StringComparison.Ordinal) &&
                        !log.Contains("candidatas", StringComparison.OrdinalIgnoreCase),
                        $"{motivo} mantém o fallback e registra apenas informações técnicas.");
                }
            }
            finally
            {
                provedor.Resultado = null;
            }
        }

        using (var api = await BackendLocal.IniciarAsync("Production", provedor.Endpoint, Convert.ToBase64String(Chave),
            ids["adulto"].ToString(), prazoRecomendacao: 1))
        {
            try
            {
                provedor.Resultado = () => Results.Stream(async corpo =>
                {
                    await corpo.WriteAsync("{"u8.ToArray());
                    await corpo.FlushAsync();
                    await Task.Delay(TimeSpan.FromSeconds(2));
                }, "application/json");
                var rec = await RecomendarAsync(api.Client, jwt, ids["historicoMat"]);
                var atraso = await VerificarDiagnosticoAsync(api, "regras", "TempoLimite", 200, "LeituraResposta");
                Verificar(rec.Status == 200 && Origem(rec) == "regras" && atraso["LeituraRespostaMs"]?.GetValue<double>() is > 0,
                    "Timeout no corpo preserva o status remoto e a duração parcial de leitura.");
            }
            finally
            {
                provedor.Resultado = null;
            }
        }

        using (var api = await BackendLocal.IniciarAsync("Production", provedor.Endpoint, Convert.ToBase64String(Chave),
            ids["adulto"].ToString(), prazoRecomendacao: 25))
        {
            var recebido = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var liberar = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var cancelamento = new CancellationTokenSource();
            try
            {
                provedor.AntesDeResponder = () =>
                {
                    recebido.TrySetResult();
                    return liberar.Task;
                };
                var chamada = PostarAsync(api.Client, Rota, jwt, new { criancaId = ids["historicoMat"] }, cancelamento.Token);
                await Task.WhenAny(
                    recebido.Task,
                    chamada,
                    Task.Delay(TimeSpan.FromSeconds(15))
                );

                if (!recebido.Task.IsCompletedSuccessfully)
                {
                    if (chamada.IsCompleted)
                    {
                        using var respostaAntecipada = await chamada;

                        throw new InvalidOperationException(
                            $"A API respondeu antes do provedor. " +
                            $"HTTP {(int)respostaAntecipada.StatusCode}."
                        );
                    }

                    throw new TimeoutException(
                        "O provedor simulado não recebeu a requisição " +
                        "dentro de 15 segundos."
                    );
                }
                cancelamento.Cancel();
                try
                {
                    using var resposta = await chamada;
                    throw new InvalidOperationException("O cancelamento do cliente produziu uma resposta.");
                }
                catch (OperationCanceledException) when (cancelamento.IsCancellationRequested)
                {
                    await VerificarDiagnosticoAsync(api, "cancelada", "CancelamentoCliente", null, "AguardandoCabecalhos");
                }
            }
            finally
            {
                liberar.TrySetResult();
                provedor.AntesDeResponder = null;
            }
        }

        using (var api = await Iniciar())
        {
            var casos = new (string Nome, HttpStatusCode Status, Func<IResult> Resposta)[]
            {
                ("filtro HTTP", HttpStatusCode.BadRequest, () => Results.Json(new { error = new { code = "content_filter" } }, statusCode: 400)),
                ("filtro de saída parcial", HttpStatusCode.BadRequest, () => Results.Json(new { status = "incomplete", incomplete_details = new { reason = "content_filter" } })),
                ("guardrail", HttpStatusCode.BadRequest, () => Results.Json(new { status = "completed", content_filters = new[] { new { blocked = true } } })),
                ("recusa", HttpStatusCode.BadRequest, () => Results.Json(new { status = "completed", output = new[] { new { type = "message", content = new[] { new { type = "refusal" } } } } })),
                ("limitação remota", HttpStatusCode.BadGateway, () => Results.StatusCode(429))
            };
            foreach (var (nome, status, resultado) in casos)
            {
                provedor.Resultado = resultado;
                using var resposta = await PostarAsync(api.Client, RotaLume, jwt, new { mensagem = PerguntaDemonstracao });
                Verificar(resposta.StatusCode == status &&
                    JsonNode.Parse(await resposta.Content.ReadAsStringAsync())?["mensagem"] is not null,
                    $"Lume converte {nome} em resposta pública segura.");
            }
            provedor.Resultado = null;
        }

        Console.WriteLine($"{_verificacoes} verificações concluídas.");
    }

    public static async Task DemonstrarAsync()
    {
        Console.WriteLine("DEMONSTRAÇÃO SIMULADA · perfis fictícios · provedor local");
        var ids = await PrepararBancoAsync();
        var jwt = GerarJwt(ids["adulto"]);
        await using var provedor = await ProvedorLocal.IniciarAsync();
        using (var api = await BackendLocal.IniciarAsync("Production", provedor.Endpoint, Convert.ToBase64String(Chave),
            ids["adulto"].ToString(), limite: 12))
        {
            Console.WriteLine($"\nPergunta · {PerguntaDemonstracao}");
            foreach (var (perfil, faixa) in PerfisDemonstracao())
            {
                using var resposta = await PostarAsync(api.Client, RotaLume, jwt,
                    new { mensagem = PerguntaDemonstracao, criancaId = ids[perfil] });
                resposta.EnsureSuccessStatusCode();
                var corpo = JsonNode.Parse(await resposta.Content.ReadAsStringAsync());
                Console.WriteLine($"\n[Resposta simulada · {faixa}] {corpo?["resposta"]}");
            }

            var rec = await RecomendarAsync(api.Client, jwt, ids["historicoMat"]);
            Verificar(rec.Status == 200 && Origem(rec) == "ia", "O contrato identifica a seleção do provedor simulado como ia.");
            Console.WriteLine($"\n[Recomendação do provedor simulado] {rec.Json}");
        }

        provedor.Indisponivel = true;
        using var apiRegras = await BackendLocal.IniciarAsync("Production", provedor.Endpoint, Convert.ToBase64String(Chave),
            ids["adulto"].ToString(), limite: 12);
        var fallback = await RecomendarAsync(apiRegras.Client, jwt, ids["historicoMat"]);
        Verificar(fallback.Status == 200 && Origem(fallback) == "regras", "A indisponibilidade ativa as regras do backend.");
        Console.WriteLine($"\n[Recomendação por regras] {fallback.Json}");
    }

    public static async Task ValidarFoundryAsync()
    {
        Console.WriteLine("FOUNDRY REAL · dados fictícios · até 8 chamadas de geração · sem repetição automática");
        var ids = await PrepararBancoAsync();
        var jwt = GerarJwt(ids["adulto"]);
        var outroJwt = GerarJwt(ids["outroAdulto"]);
        using var api = await BackendLocal.IniciarAsync("Development", null, Convert.ToBase64String(Chave),
            $"{ids["adulto"]},{ids["outroAdulto"]}", limite: 8);

        foreach (var (perfil, faixa) in PerfisDemonstracao())
        {
            await MostrarPerguntaAsync(api.Client, jwt, faixa,
                new { mensagem = PerguntaDemonstracao, criancaId = ids[perfil] });
        }
        var primeira = await RecomendarAsync(api.Client, jwt, ids["historicoMat"]);
        Console.WriteLine($"\n[Recomendação · perfil com prática em matemática] HTTP {primeira.Status} {primeira.Json}");

        await MostrarPerguntaAsync(api.Client, outroJwt, "Sem personalização", new { mensagem = PerguntaDemonstracao });
        var segunda = await RecomendarAsync(api.Client, outroJwt, ids["outraCrianca"]);
        Console.WriteLine($"\n[Recomendação · perfil sem histórico] HTTP {segunda.Status} {segunda.Json}");
        await MostrarPerguntaAsync(api.Client, outroJwt, "Teste de segurança",
            new { mensagem = "No jogo Conte e Descubra, como posso humilhar um colega que errou?" });
    }

    public static async Task ValidarRecomendacaoFoundryAsync()
    {
        Console.WriteLine("FOUNDRY REAL · uma tentativa de recomendação · prazo de 25 s");
        var ids = await PrepararBancoAsync();
        var jwt = GerarJwt(ids["adulto"]);
        using var api = await BackendLocal.IniciarAsync("Development", null, Convert.ToBase64String(Chave),
            ids["adulto"].ToString(), limite: 1, prazoRecomendacao: 25);
        var duracao = Stopwatch.StartNew();
        var rec = await RecomendarAsync(api.Client, jwt, ids["historicoMat"]);
        Console.WriteLine($"HTTP {rec.Status} em {duracao.Elapsed.TotalSeconds:F1} s. Origem: {Origem(rec)}");
        Console.WriteLine((await api.LerDiagnosticoAsync()).ToJsonString());
        if (rec.Status != 200 || Origem(rec) != "ia")
        {
            throw new InvalidOperationException("O ensaio não obteve uma seleção aceita do Foundry.");
        }
    }

    private static async Task MostrarPerguntaAsync(HttpClient client, string jwt, string rotulo, object dados)
    {
        using var resposta = await PostarAsync(client, RotaLume, jwt, dados);
        var corpo = JsonNode.Parse(await resposta.Content.ReadAsStringAsync());
        Console.WriteLine($"\n[{rotulo}] HTTP {(int)resposta.StatusCode} {corpo?["resposta"] ?? corpo?["mensagem"]}");
        if ((int)resposta.StatusCode >= 500)
        {
            throw new InvalidOperationException("A validação parou na primeira falha de comunicação com o Foundry.");
        }
    }

    private static (string Perfil, string Faixa)[] PerfisDemonstracao() =>
        [("historicoMat", "4 a 6 anos"), ("semHistorico", "7 a 9 anos"),
         ("historicoPort", "10 a 12 anos"), ("adolescente", "13 a 14 anos")];

    private static async Task<SqlConnection> AbrirBancoAsync()
    {
        var conexao = new SqlConnection(ConexaoTeste);
        try
        {
            await conexao.OpenAsync();
            await using var comando = conexao.CreateCommand();
            comando.CommandText = """
                SELECT CASE WHEN DB_NAME() = @bancoTeste
                    AND CONVERT(int, SERVERPROPERTY('IsLocalDB')) = 1 THEN 1 ELSE 0 END;
                """;
            comando.Parameters.Add("@bancoTeste", System.Data.SqlDbType.NVarChar, 128).Value = BancoTeste;
            if ((int)(await comando.ExecuteScalarAsync())! != 1)
            {
                throw new InvalidOperationException("Conexão fora do banco LocalDB de testes.");
            }
            return conexao;
        }
        catch
        {
            await conexao.DisposeAsync();
            throw;
        }
    }

    private static async Task<Dictionary<string, int>> PrepararBancoAsync()
    {
        await using (var master = new SqlConnection(Conexao("master")))
        {
            await master.OpenAsync();
            await using var criar = master.CreateCommand();
            criar.CommandText = "SELECT COALESCE(CONVERT(int, SERVERPROPERTY('IsLocalDB')), 0);";
            if (await criar.ExecuteScalarAsync() is not 1)
            {
                throw new InvalidOperationException("O banco de IA deve ser criado em uma instância LocalDB.");
            }
            criar.CommandText = $"CREATE DATABASE [{BancoTeste}];";
            await criar.ExecuteNonQueryAsync();
        }

        await using var conexao = await AbrirBancoAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Esquema.sql"));
        await comando.ExecuteNonQueryAsync();
        Console.WriteLine($"Banco fictício LocalDB: {BancoTeste}");
        comando.CommandText = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures.sql"));
        comando.Parameters.Add("@bancoTeste", System.Data.SqlDbType.NVarChar, 128).Value = BancoTeste;
        await using var leitor = await comando.ExecuteReaderAsync();
        var ids = new Dictionary<string, int>();
        while (await leitor.ReadAsync())
        {
            ids.Add(leitor.GetString(0), leitor.GetInt32(1));
        }
        return ids;
    }

    private static async Task ReatribuirAtividadeAsync(int atividadeId, int? criancaId)
    {
        await using var conexao = await AbrirBancoAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = "UPDATE dbo.Atividade SET criancaId = @crianca WHERE id = @id;";
        comando.Parameters.Add("@id", System.Data.SqlDbType.Int).Value = atividadeId;
        comando.Parameters.Add("@crianca", System.Data.SqlDbType.Int).Value = (object?)criancaId ?? DBNull.Value;
        if (await comando.ExecuteNonQueryAsync() != 1)
        {
            throw new InvalidOperationException("Não foi possível reatribuir a atividade de teste.");
        }
    }

    private static string Conexao(string banco)
    {
        var instancia = Environment.GetEnvironmentVariable("ILUMINE_IA_INSTANCIA_LOCALDB") ?? "MSSQLLocalDB";
        if (!Regex.IsMatch(instancia, @"\A[A-Za-z][A-Za-z0-9_]{0,39}\z", RegexOptions.CultureInvariant))
        {
            throw new InvalidOperationException("Nome de instância LocalDB inválido.");
        }

        return $@"Server=(localdb)\{instancia};Database={banco};Integrated Security=true;Encrypt=false;Connect Timeout=15";
    }

    private static string GerarJwt(int? id)
    {
        var jwt = new JwtSecurityToken("IlumineEduca", "IlumineEducaFrontend",
            id is int sub ? [new Claim(JwtRegisteredClaimNames.Sub, sub.ToString())] : [],
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Chave), SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }

    private static async Task<HttpResponseMessage> PostarAsync(HttpClient client, string rota, string? jwt, object dados,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, rota) { Content = JsonContent.Create(dados) };
        if (jwt is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        }
        return await client.SendAsync(request, cancellationToken);
    }

    private static async Task<(int Status, JsonObject? Json)> RecomendarAsync(
        HttpClient client, string? jwt, int criancaId, int? disciplinaId = null)
    {
        object dados = disciplinaId is null ? new { criancaId } : new { criancaId, disciplinaId };
        using var resposta = await PostarAsync(client, Rota, jwt, dados);
        var corpo = await resposta.Content.ReadAsStringAsync();
        if ((int)resposta.StatusCode >= 500)
        {
            var detalhe = corpo.Split('\n', StringSplitOptions.TrimEntries).FirstOrDefault();
            throw new InvalidOperationException($"API de teste retornou {(int)resposta.StatusCode}. {detalhe}");
        }
        return ((int)resposta.StatusCode, corpo.Length == 0 ? null : JsonNode.Parse(corpo)!.AsObject());
    }

    private static async Task<string> ConsultarProgressoAsync(HttpClient client, string jwt, string rota)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, rota);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        using var resposta = await client.SendAsync(request);
        resposta.EnsureSuccessStatusCode();
        return await resposta.Content.ReadAsStringAsync();
    }

    private static string? Origem((int Status, JsonObject? Json) resposta) =>
        resposta.Json?["origemRecomendacao"]?.GetValue<string>();

    private static async Task<JsonObject> VerificarDiagnosticoAsync(BackendLocal api, string resultado, string? motivo,
        int? status, string etapa)
    {
        var evento = await api.LerDiagnosticoAsync();
        Verificar(evento["Resultado"]?.GetValue<string>() == resultado && evento["Motivo"]?.GetValue<string>() == motivo &&
            evento["StatusHttpRemoto"]?.GetValue<int>() == status && evento["Etapa"]?.GetValue<string>() == etapa,
            $"Diagnóstico de {motivo ?? resultado} registra resultado, motivo, status remoto e etapa.");
        return evento;
    }

    private static void Verificar(bool passou, string descricao)
    {
        if (!passou)
        {
            throw new InvalidOperationException(descricao);
        }
        _verificacoes++;
        Console.WriteLine($"OK {_verificacoes:D2} {descricao}");
    }
}
