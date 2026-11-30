using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using IlumineEduca_backend.Data;
using Microsoft.Data.SqlClient;
using Microsoft.IdentityModel.Tokens;

if (args is ["api", ..])
{
    await (Task)typeof(IlumineEducaContext).Assembly.EntryPoint!.Invoke(null, new object[] { args[1..] })!;
    return;
}

await SuiteRecomendacao.ExecutarAsync(args.SingleOrDefault());

internal static class SuiteRecomendacao
{
    private static readonly string BancoTeste = LerNomeBancoTeste();
    public static readonly string ConexaoTeste = $@"Server=(localdb)\MSSQLLocalDB;Database={BancoTeste};Integrated Security=true;Encrypt=false;Connect Timeout=5";
    private const string Rota = "/api/ia/recomendar-atividade";
    private const string RotaLume = "/api/ia/perguntar";
    private static readonly byte[] Chave = RandomNumberGenerator.GetBytes(32);
    private static int _verificacoes;

    public static async Task ExecutarAsync(string? exportarOpenApi)
    {
        var ids = await PrepararBancoAsync();
        var jwt = GerarJwt(ids["adulto"]);
        var progresso = $"/api/crianca/{ids["historicoMat"]}/progresso";
        await using var provedor = await ProvedorLocal.IniciarAsync();
        Task<BackendLocal> Iniciar(string ambiente = "Development") =>
            BackendLocal.IniciarAsync(ambiente, provedor.Endpoint, Convert.ToBase64String(Chave));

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
                "A IA usa a justificativa educacional aprovada.");
            var contexto = provedor.Contexto!;
            var candidatas = contexto["candidatas"]!.AsArray();
            Verificar(contexto.Select(p => p.Key).Order().SequenceEqual(new[] { "candidatas", "faixaEtaria" }) &&
                contexto["faixaEtaria"]!.GetValue<string>() == "7–10" &&
                candidatas.Count == 3 && candidatas.All(c =>
                    c!.AsObject().Select(p => p.Key).Order().SequenceEqual(new[]
                    {
                        "disciplina", "faseDisponivel", "justificativa", "nivelCadastrado",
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

                provedor.Indisponivel = true;
                var offline = await RecomendarAsync(api.Client, jwt, ids["historicoMat"]);
                Verificar(offline.Status == 200 && Origem(offline) == "regras" &&
                    offline.Json?["atividadeId"]?.GetValue<int>() == ids["silabas"] &&
                    JsonNode.DeepEquals(jsonInvalido.Json, offline.Json),
                    "Indisponibilidade aciona a mesma alternativa determinística.");
                provedor.Indisponivel = false;

                provedor.Escolher = lista =>
                {
                    var resposta = JsonNode.Parse(ProvedorLocal.Resposta(lista[0]!))!;
                    resposta["justificativa"] = "Diagnóstico inventado";
                    return resposta.ToJsonString();
                };
                var motivoInvalido = await RecomendarAsync(api.Client, jwt, ids["historicoMat"]);
                Verificar(JsonNode.DeepEquals(offline.Json, motivoInvalido.Json),
                    "Justificativa não aprovada é rejeitada.");

                provedor.Escolher = lista => ProvedorLocal.Resposta(lista[0]!).Replace(
                    "\"referencia\":", "\"referencia\":\"duplicada\",\"referencia\":", StringComparison.Ordinal);
                var repetida = await RecomendarAsync(api.Client, jwt, ids["historicoMat"]);
                Verificar(JsonNode.DeepEquals(offline.Json, repetida.Json), "Campo JSON duplicado é rejeitado.");

                provedor.Escolher = lista => ProvedorLocal.Resposta(lista[0]!);
                provedor.AntesDeResponder = () => ReatribuirAtividadeAsync(ids["silabas"], ids["outraCrianca"]);
                var mudou = await RecomendarAsync(api.Client, jwt, ids["historicoMat"]);
                Verificar(mudou.Status == 200 && Origem(mudou) == "regras" &&
                    mudou.Json?["atividadeId"]?.GetValue<int>() == ids["contagem"],
                    "Atividade que perdeu a elegibilidade durante a consulta é descartada.");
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

        using (var api = await Iniciar())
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

        using (var api = await Iniciar())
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
            using var lume = await PostarAsync(api.Client, RotaLume, GerarJwt(200_000), new { mensagem = "Teste isolado do Lume" });
            Verificar(lume.StatusCode == HttpStatusCode.TooManyRequests &&
                (await RecomendarAsync(api.Client, jwt, ids["semHistorico"])).Status == 429 &&
                provedor.Chamadas == chamadas,
                "Cota global de 100 pedidos em 24 horas compartilhada pelas duas rotas.");
        }

        using (var api = await Iniciar("Production"))
        {
            var chamadas = provedor.Chamadas;
            Verificar((await RecomendarAsync(api.Client, jwt, ids["semHistorico"])).Status == 404 &&
                (await RecomendarAsync(api.Client, null, ids["semHistorico"])).Status == 404 &&
                provedor.Chamadas == chamadas,
                "Rota ausente em Production com ou sem JWT, inclusive para recomendações por regras.");
        }

        Console.WriteLine($"{_verificacoes} verificações concluídas.");
    }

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
        await using var conexao = await AbrirBancoAsync();
        await using var comando = conexao.CreateCommand();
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

    private static string LerNomeBancoTeste()
    {
        var nome = Environment.GetEnvironmentVariable("ILUMINE_RECOMENDACAO_BANCO_TESTE") ?? "IlumineEduca_Recomendacao_Test";
        if (nome != "IlumineEduca_Recomendacao_Test" &&
            !Regex.IsMatch(nome, @"\AIlumineEduca_Integration_Test_Recomendacao(?:_[0-9a-f]{32})?\z", RegexOptions.CultureInvariant))
        {
            throw new InvalidOperationException("Nome de banco de integração da recomendação inválido.");
        }

        return nome;
    }

    private static string GerarJwt(int? id)
    {
        var jwt = new JwtSecurityToken("IlumineEduca", "IlumineEducaFrontend",
            id is int sub ? [new Claim(JwtRegisteredClaimNames.Sub, sub.ToString())] : [],
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Chave), SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }

    private static async Task<HttpResponseMessage> PostarAsync(HttpClient client, string rota, string? jwt, object dados)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, rota) { Content = JsonContent.Create(dados) };
        if (jwt is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        }
        return await client.SendAsync(request);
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
