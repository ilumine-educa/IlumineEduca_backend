// Suíte de integração — Catálogo, Dados de Uso e Progresso
// Etapa 2 — branch feature/ia-finalizacao
//
// Isolamento garantido:
//   - SQL Server LocalDB (MSSQLLocalDB ou ILUMINE_IA_INSTANCIA_LOCALDB)
//   - Banco temporário exclusivo, criado e destruído por esta suíte
//   - Backend filho inicia sem IA, sem Foundry, sem User Secrets ativos
//   - Nenhum acesso ao Azure; nenhuma chamada ao Foundry

using System.Data;
using System.Data.SqlTypes;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.Data.SqlClient;

// O backend reutiliza o mesmo executável com o argumento "api".
// A guarda a seguir evita recursão caso este processo seja re-invocado.
if (args is ["api", ..])
{
    await (Task)typeof(IlumineEduca_backend.Data.IlumineEducaContext)
        .Assembly.EntryPoint!.Invoke(null, new object[] { args[1..] })!;
    return;
}

await SuiteCatalogoDadosUso.ExecutarAsync();

// =============================================================================
internal static class SuiteCatalogoDadosUso
{
    // Nome único garantido por GUID — 32 hex minúsculos — satisfaz o padrão
    // IlumineEduca[_]Integration[_]Test[_]% + 32 chars aceito pelo script do catálogo.
    private static readonly string BancoTeste =
        $"IlumineEduca_Integration_Test_{Guid.NewGuid():N}";

    // Identificador exclusivo desta execução, gravado como extended property no banco.
    // Permite distinguir o banco desta execução de qualquer outro banco preexistente
    // com nome semelhante, mesmo que a propriedade já exista com valor diferente.
    private static readonly string MarcaExecucao = Guid.NewGuid().ToString("N");

    private static string ConexaoTeste => Conexao(BancoTeste);

    private static readonly byte[] Chave = RandomNumberGenerator.GetBytes(32);
    private static int _verificacoes;

    // =========================================================================
    // Ponto de entrada
    // =========================================================================
    public static async Task ExecutarAsync()
    {
        // Confirmar LocalDB antes de qualquer operação de banco
        ConfirmarInstanciaLocalDb();

        Console.WriteLine($"Banco de teste LocalDB: {BancoTeste}");

        // CriarEMarcarBancoAsync executa somente CREATE DATABASE + extended property.
        // bancoCriado passa a true antes de PrepararBancoAsync, de modo que qualquer
        // falha no esquema ou no catálogo ainda aciona DestruirBancoAsync.
        var bancoCriado = false;
        try
        {
            await CriarEMarcarBancoAsync();
            bancoCriado = true;
            await PrepararBancoAsync();
            await ExecutarSuiteAsync();
        }
        finally
        {
            if (bancoCriado)
            {
                await DestruirBancoAsync();
            }
        }

        Console.WriteLine($"\n{_verificacoes} verificações concluídas.");
    }

    // =========================================================================
    // Validação da instância LocalDB (antes de criar qualquer banco)
    // =========================================================================
    private static void ConfirmarInstanciaLocalDb()
    {
        var instancia = ObterNomeInstancia();

        // Verificação via consulta SQL — confirma que o servidor em uso é LocalDB
        using var conexao = new SqlConnection(Conexao("master"));
        conexao.Open();
        using var cmd = conexao.CreateCommand();
        cmd.CommandText =
            "SELECT COALESCE(CONVERT(int, SERVERPROPERTY('IsLocalDB')), 0);";
        var ehLocalDb = (int)cmd.ExecuteScalar()! == 1;
        if (!ehLocalDb)
        {
            throw new InvalidOperationException(
                $"A instância '{instancia}' não é uma instância do SQL Server LocalDB. " +
                "Esta suíte só pode executar em LocalDB.");
        }
    }

    private static string ObterNomeInstancia()
    {
        var instancia = Environment.GetEnvironmentVariable(
            "ILUMINE_IA_INSTANCIA_LOCALDB") ?? "MSSQLLocalDB";

        // Validação básica do nome para evitar injeção na string de conexão
        if (!System.Text.RegularExpressions.Regex.IsMatch(
                instancia, @"\A[A-Za-z][A-Za-z0-9_]{0,39}\z",
                System.Text.RegularExpressions.RegexOptions.CultureInvariant))
        {
            throw new InvalidOperationException(
                $"Nome de instância LocalDB inválido: '{instancia}'.");
        }

        return instancia;
    }

    // =========================================================================
    // Etapa 1: CREATE DATABASE + extended property exclusiva desta execução.
    // Retorna sem aplicar esquema ou catálogo — bancoCriado passa a true aqui.
    // =========================================================================
    private static async Task CriarEMarcarBancoAsync()
    {
        await using var master = new SqlConnection(Conexao("master"));
        await master.OpenAsync();

        await using var cmdCriar = master.CreateCommand();
        cmdCriar.CommandText = $"CREATE DATABASE [{BancoTeste}];";
        await cmdCriar.ExecuteNonQueryAsync();

        await using var cmdMarca = master.CreateCommand();
        cmdMarca.CommandText =
            $"EXEC [{BancoTeste}].sys.sp_addextendedproperty " +
            $"@name = N'IlumineEduca.SuiteIntegracao', @value = N'{MarcaExecucao}';";
        await cmdMarca.ExecuteNonQueryAsync();
    }

    // =========================================================================
    // Etapa 2: aplicação do esquema e do catálogo MVP.
    // Chamada após bancoCriado = true; falhas aqui ainda acionam DestruirBancoAsync.
    // =========================================================================
    private static async Task PrepararBancoAsync()
    {
        await using var banco = new SqlConnection(ConexaoTeste);
        await banco.OpenAsync();

        // Confirmar banco correto e LocalDB antes de qualquer escrita
        await using var cmdVerif = banco.CreateCommand();
        cmdVerif.CommandText =
            "SELECT DB_NAME(), COALESCE(CONVERT(int, SERVERPROPERTY('IsLocalDB')), 0);";
        await using var leitorVerif = await cmdVerif.ExecuteReaderAsync();
        await leitorVerif.ReadAsync();
        var nomeReal       = leitorVerif.GetString(0);
        var ehLocalDbBanco = leitorVerif.GetInt32(1) == 1;
        await leitorVerif.CloseAsync();

        if (!nomeReal.Equals(BancoTeste, StringComparison.Ordinal) || !ehLocalDbBanco)
            throw new InvalidOperationException(
                $"Verificação de destino falhou: banco='{nomeReal}', LocalDB={ehLocalDbBanco}.");

        var esquemaSql = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Esquema.sql"));
        await using var cmdEsquema = banco.CreateCommand();
        cmdEsquema.CommandText = esquemaSql;
        await cmdEsquema.ExecuteNonQueryAsync();

        var catalogoSql = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "CatalogoMvp.sql"));
        catalogoSql = catalogoSql
            .Replace("$(BancoEsperado)", BancoTeste)
            .Replace("$(LocalDB)", "1")
            .Replace("$(Aplicar)", "1");

        await using var cmdCatalogo = banco.CreateCommand();
        cmdCatalogo.CommandText = catalogoSql;
        await using var leitor = await cmdCatalogo.ExecuteReaderAsync();

        int discInseridas = 0, fasesInseridas = 0, ativInseridas = 0;
        if (await leitor.ReadAsync())
        {
            discInseridas  = leitor.GetInt32(leitor.GetOrdinal("disciplinasInseridas"));
            fasesInseridas = leitor.GetInt32(leitor.GetOrdinal("fasesInseridas"));
            ativInseridas  = leitor.GetInt32(leitor.GetOrdinal("atividadesInseridas"));
        }

        await leitor.NextResultAsync();
        int linhasMapa = 0;
        while (await leitor.ReadAsync()) linhasMapa++;

        Console.WriteLine(
            $"Catálogo: {discInseridas} disciplinas, {fasesInseridas} fases, " +
            $"{ativInseridas} atividades inseridas. Mapa: {linhasMapa} linhas.");

        if (discInseridas != 2 || fasesInseridas != 8 || ativInseridas != 8)
            throw new InvalidOperationException(
                $"Contagem inesperada no catálogo: " +
                $"{discInseridas} disc, {fasesInseridas} fases, {ativInseridas} ativ. " +
                "Esperado: 2, 8, 8.");
    }

    // =========================================================================
    // Destruição segura do banco temporário
    // =========================================================================
    private static async Task DestruirBancoAsync()
    {
        try
        {
            await using var master = new SqlConnection(Conexao("master"));
            await master.OpenAsync();

            // Tripla confirmação antes do DROP:
            // (a) instância é LocalDB
            // (b) nome do banco coincide exatamente com o criado por esta suíte
            // (c) banco carrega o identificador exclusivo desta execução
            await using var cmdVerif = master.CreateCommand();
            cmdVerif.CommandText = $"""
                SELECT
                    COALESCE(CONVERT(int, SERVERPROPERTY('IsLocalDB')), 0),
                    COALESCE(DB_ID(N'{BancoTeste.Replace("'", "''")}'), 0),
                    COALESCE((
                        SELECT CONVERT(nvarchar(128), value)
                        FROM [{BancoTeste}].sys.extended_properties
                        WHERE class = 0
                          AND name = N'IlumineEduca.SuiteIntegracao'
                    ), N'');
                """;
            await using var leitor = await cmdVerif.ExecuteReaderAsync();
            await leitor.ReadAsync();
            var ehLocalDb   = leitor.GetInt32(0) == 1;
            var bancoExiste = leitor.GetInt32(1) != 0;
            var marcaReal   = leitor.IsDBNull(2) ? "" : leitor.GetString(2);
            var marcaCorreta = string.Equals(marcaReal, MarcaExecucao, StringComparison.Ordinal);
            await leitor.CloseAsync();

            if (!ehLocalDb || !bancoExiste || !marcaCorreta)
            {
                Console.WriteLine(
                    $"[AVISO] Banco '{BancoTeste}' preservado — não foi possível comprovar autoria: " +
                    $"LocalDB={ehLocalDb}, existe={bancoExiste}, marcaCorreta={marcaCorreta}.");
                return;
            }

            await using var cmdDrop = master.CreateCommand();
            cmdDrop.CommandText =
                $"ALTER DATABASE [{BancoTeste}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; " +
                $"DROP DATABASE [{BancoTeste}];";
            await cmdDrop.ExecuteNonQueryAsync();
            Console.WriteLine($"Banco de teste destruído: {BancoTeste}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[AVISO] Falha ao destruir banco de teste: {ex.Message}");
        }
    }

    // =========================================================================
    // Suíte completa
    // =========================================================================
    private static async Task ExecutarSuiteAsync()
    {
        using var api = await IniciarBackendAsync();
        var client = api.Client;

        // =====================================================================
        // BLOCO 1 — Autenticação
        // =====================================================================
        Console.WriteLine("\n--- Bloco 1: Autenticação ---");

        // 1-01. Rota protegida sem JWT → 401
        using var semJwtDisc = await client.GetAsync("/api/disciplina");
        Verificar(semJwtDisc.StatusCode == HttpStatusCode.Unauthorized,
            "Rota protegida (disciplinas) sem JWT retorna 401.");

        // 1-02 a 1-04. Cadastro de responsável fictício
        var emailR1 = $"r1.catalogo.{Guid.NewGuid():N}@example.invalid";
        const string senhaR = "SenhaTesteForte#2026";
        using var respCadastro = await PostarAsync(client, "/api/responsavel/cadastro", null,
            new { nome = "Responsavel Teste Catalogo", email = emailR1, senha = senhaR });
        Verificar(respCadastro.StatusCode == HttpStatusCode.Created,
            "Cadastro de responsável retorna 201.");
        var corpoCadastro = JsonNode.Parse(await respCadastro.Content.ReadAsStringAsync());
        Verificar(corpoCadastro?["id"]?.GetValue<int>() > 0,
            "Cadastro retorna ID positivo do responsável.");

        // 1-05. E-mail duplicado → 409
        using var respDup = await PostarAsync(client, "/api/responsavel/cadastro", null,
            new { nome = "Outro", email = emailR1, senha = senhaR });
        Verificar(respDup.StatusCode == HttpStatusCode.Conflict,
            "E-mail duplicado retorna 409.");

        // 1-06 a 1-08. Login com credenciais válidas
        using var respLogin = await PostarAsync(client, "/api/auth/login", null,
            new { email = emailR1, senha = senhaR });
        Verificar(respLogin.StatusCode == HttpStatusCode.OK,
            "Login retorna 200.");
        var corpoLogin = JsonNode.Parse(await respLogin.Content.ReadAsStringAsync());
        var jwt = corpoLogin?["token"]?.GetValue<string>();
        Verificar(!string.IsNullOrWhiteSpace(jwt),
            "Login retorna token JWT não vazio.");

        // 1-09. Credenciais inválidas → 401
        using var respLoginInv = await PostarAsync(client, "/api/auth/login", null,
            new { email = emailR1, senha = "SenhaErrada#9999" });
        Verificar(respLoginInv.StatusCode == HttpStatusCode.Unauthorized,
            "Credenciais inválidas retornam 401.");

        // 1-10. JWT sintaticamente inválido em rota protegida → 401
        using var respJwtInvalido = await GetAutenticado(client, "/api/disciplina", "jwt.invalido.aqui");
        Verificar(respJwtInvalido.StatusCode == HttpStatusCode.Unauthorized,
            "JWT sintaticamente inválido retorna 401.");

        // Cadastro do segundo responsável (para testes de acesso cruzado — sem verificação própria aqui)
        var emailR2 = $"r2.catalogo.{Guid.NewGuid():N}@example.invalid";
        using var respCad2 = await PostarAsync(client, "/api/responsavel/cadastro", null,
            new { nome = "Outro Responsavel", email = emailR2, senha = senhaR });
        using var respLogin2 = await PostarAsync(client, "/api/auth/login", null,
            new { email = emailR2, senha = senhaR });
        var jwtOutro = JsonNode.Parse(
            await respLogin2.Content.ReadAsStringAsync())?["token"]?.GetValue<string>()!;

        // =====================================================================
        // BLOCO 2 — Perfil infantil e faixa etária
        // =====================================================================
        Console.WriteLine("\n--- Bloco 2: Perfil infantil ---");

        // Referência de hoje em UTC — alinhada com o backend
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);

        // Datas corretas para cada idade exata:
        //   hoje.AddYears(-N) → data de nascimento = exatamente N anos hoje
        //   hoje.AddYears(-N).AddDays(1) → nasceu ontem faz N-1 anos → ainda N-1 anos
        //   hoje.AddYears(-N).AddDays(-1) → nasceu há N anos e 1 dia → tem N anos

        // 2-01 a 2-02. Criança com 8 anos exatos (caso central)
        var nasc8 = hoje.AddYears(-8);          // 8 anos hoje
        using var respC8 = await PostarAsync(client, "/api/crianca", jwt,
            new { nomeCompleto = "Crianca Oito Anos", dataNascimento = nasc8.ToString("yyyy-MM-dd"), tempoIntervalo = "00:15:00" });
        Verificar(respC8.StatusCode == HttpStatusCode.Created,
            "Criança com 8 anos exatos retorna 201.");
        var corpoCrianca = JsonNode.Parse(await respC8.Content.ReadAsStringAsync());
        var criancaId = corpoCrianca?["id"]?.GetValue<int>() ?? 0;
        Verificar(criancaId > 0,
            "Cadastro de criança retorna ID válido.");

        // 2-03. Limite mínimo aceito: 4 anos exatos
        var nasc4 = hoje.AddYears(-4);          // 4 anos hoje
        using var respC4 = await PostarAsync(client, "/api/crianca", jwt,
            new { nomeCompleto = "Crianca Quatro Anos", dataNascimento = nasc4.ToString("yyyy-MM-dd"), tempoIntervalo = "00:15:00" });
        Verificar(respC4.StatusCode == HttpStatusCode.Created,
            "Criança com 4 anos exatos (mínimo) é aceita com 201.");

        // 2-04. Limite máximo aceito: 14 anos exatos
        var nasc14 = hoje.AddYears(-14);        // 14 anos hoje
        using var respC14 = await PostarAsync(client, "/api/crianca", jwt,
            new { nomeCompleto = "Crianca Quatorze Anos", dataNascimento = nasc14.ToString("yyyy-MM-dd"), tempoIntervalo = "00:15:00" });
        Verificar(respC14.StatusCode == HttpStatusCode.Created,
            "Criança com 14 anos exatos (máximo) é aceita com 201.");

        // 2-05. Abaixo do mínimo: 3 anos
        // hoje.AddYears(-4).AddDays(1) → nasceu 1 dia antes de completar 4 anos → idade = 3
        var nasc3 = hoje.AddYears(-4).AddDays(1);
        using var respC3 = await PostarAsync(client, "/api/crianca", jwt,
            new { nomeCompleto = "Crianca Tres Anos", dataNascimento = nasc3.ToString("yyyy-MM-dd"), tempoIntervalo = "00:15:00" });
        Verificar(respC3.StatusCode == HttpStatusCode.BadRequest,
            "Criança com 3 anos (abaixo do mínimo) é recusada com 400.");

        // 2-06. Acima do máximo: 15 anos
        var nasc15 = hoje.AddYears(-15);        // 15 anos hoje
        using var respC15 = await PostarAsync(client, "/api/crianca", jwt,
            new { nomeCompleto = "Crianca Quinze Anos", dataNascimento = nasc15.ToString("yyyy-MM-dd"), tempoIntervalo = "00:15:00" });
        Verificar(respC15.StatusCode == HttpStatusCode.BadRequest,
            "Criança com 15 anos (acima do máximo) é recusada com 400.");

        // 2-07. Criança do segundo responsável (para testes de acesso cruzado)
        using var respCOutro = await PostarAsync(client, "/api/crianca", jwtOutro,
            new { nomeCompleto = "Crianca Outro Resp", dataNascimento = nasc8.ToString("yyyy-MM-dd"), tempoIntervalo = "00:15:00" });
        var criancaOutraId = JsonNode.Parse(
            await respCOutro.Content.ReadAsStringAsync())?["id"]?.GetValue<int>() ?? 0;
        Verificar(criancaOutraId > 0,
            "Criança do segundo responsável cadastrada com ID válido.");

        // =====================================================================
        // BLOCO 3 — Catálogo
        // =====================================================================
        Console.WriteLine("\n--- Bloco 3: Catálogo ---");

        // 3-01. GET /api/disciplina retorna 200
        using var respDisc = await GetAutenticado(client, "/api/disciplina", jwt);
        Verificar(respDisc.StatusCode == HttpStatusCode.OK,
            "GET /api/disciplina retorna 200.");

        // 3-02. Exatamente 2 disciplinas
        var disciplinas = JsonNode.Parse(await respDisc.Content.ReadAsStringAsync())?.AsArray();
        Verificar(disciplinas?.Count == 2,
            "Catálogo contém exatamente 2 disciplinas.");

        // 3-03. Matemática e Português presentes
        var discMat  = disciplinas!.FirstOrDefault(d => d?["nome"]?.GetValue<string>() == "Matemática");
        var discPort = disciplinas!.FirstOrDefault(d => d?["nome"]?.GetValue<string>() == "Português");
        Verificar(discMat != null && discPort != null,
            "Catálogo contém Matemática e Português.");

        // 3-04. Cada disciplina declara 4 fases
        Verificar(discMat!["quantidadeFases"]?.GetValue<int>() == 4 &&
                  discPort!["quantidadeFases"]?.GetValue<int>() == 4,
            "Cada disciplina declara quantidadeFases = 4.");

        var discMatId  = discMat["id"]!.GetValue<int>();
        var discPortId = discPort["id"]!.GetValue<int>();

        // 3-05. GET /api/disciplina/{id} retorna disciplina correta
        using var respDiscId = await GetAutenticado(client, $"/api/disciplina/{discMatId}", jwt);
        var discIdCorpo = JsonNode.Parse(await respDiscId.Content.ReadAsStringAsync());
        Verificar(respDiscId.StatusCode == HttpStatusCode.OK &&
                  discIdCorpo?["id"]?.GetValue<int>() == discMatId &&
                  discIdCorpo?["nome"]?.GetValue<string>() == "Matemática",
            "GET /api/disciplina/{id} retorna a disciplina correta.");

        // 3-06. Disciplina inexistente → 404
        using var respDiscInex = await GetAutenticado(client, "/api/disciplina/999999", jwt);
        Verificar(respDiscInex.StatusCode == HttpStatusCode.NotFound,
            "Disciplina inexistente retorna 404.");

        // 3-07. GET /api/disciplina/{id}/fases retorna 200
        using var respFasesMat = await GetAutenticado(client, $"/api/disciplina/{discMatId}/fases", jwt);
        Verificar(respFasesMat.StatusCode == HttpStatusCode.OK,
            "GET /api/disciplina/{id}/fases retorna 200.");

        // 3-08. Matemática tem 4 fases
        var fasesMat = JsonNode.Parse(await respFasesMat.Content.ReadAsStringAsync())?.AsArray();
        Verificar(fasesMat?.Count == 4,
            "Matemática tem exatamente 4 fases.");

        // 3-09. Nomes esperados das fases de Matemática
        var nomesFasesMat = fasesMat!.Select(f => f?["nome"]?.GetValue<string>() ?? "").ToHashSet();
        Verificar(
            nomesFasesMat.Contains("De 1 a 3") && nomesFasesMat.Contains("De 4 a 5") &&
            nomesFasesMat.Contains("De 6 a 8") && nomesFasesMat.Contains("De 9 a 10"),
            "Fases de Matemática têm os nomes esperados do MVP.");

        // 3-10. Português tem 4 fases com nomes esperados
        using var respFasesPort = await GetAutenticado(client, $"/api/disciplina/{discPortId}/fases", jwt);
        var fasesPort = JsonNode.Parse(await respFasesPort.Content.ReadAsStringAsync())?.AsArray();
        var nomesFasesPort = fasesPort!.Select(f => f?["nome"]?.GetValue<string>() ?? "").ToHashSet();
        Verificar(fasesPort.Count == 4 &&
            nomesFasesPort.Contains("A casa") && nomesFasesPort.Contains("A bola") &&
            nomesFasesPort.Contains("O pato") && nomesFasesPort.Contains("Três sílabas"),
            "Português tem 4 fases com os nomes esperados do MVP.");

        // 3-11. Disciplina inexistente nas fases → 404
        using var respFasesInex = await GetAutenticado(client, "/api/disciplina/999999/fases", jwt);
        Verificar(respFasesInex.StatusCode == HttpStatusCode.NotFound,
            "Fases de disciplina inexistente retornam 404.");

        // 3-12. Fases ordenadas por ID crescente
        var idsFasesMat = fasesMat.Select(f => f!["id"]!.GetValue<int>()).ToList();
        Verificar(idsFasesMat.SequenceEqual(idsFasesMat.OrderBy(x => x)),
            "Fases de Matemática retornam ordenadas por ID crescente.");

        // 3-13 a 3-14. Vínculo fase → disciplina
        var primeiraFaseMat  = fasesMat[0]!;
        var primeiraFasePort = fasesPort[0]!;
        var primeiraFaseMatId  = primeiraFaseMat["id"]!.GetValue<int>();
        var primeiraFasePortId = primeiraFasePort["id"]!.GetValue<int>();
        Verificar(primeiraFaseMat["disciplinaId"]?.GetValue<int>() == discMatId,
            "Primeira fase de Matemática referencia a disciplina correta.");
        Verificar(primeiraFasePort["disciplinaId"]?.GetValue<int>() == discPortId,
            "Primeira fase de Português referencia a disciplina correta.");

        // 3-15. GET /api/atividade retorna 200
        using var respAtiv = await GetAutenticado(client, "/api/atividade", jwt);
        Verificar(respAtiv.StatusCode == HttpStatusCode.OK,
            "GET /api/atividade retorna 200.");

        // 3-16. Catálogo geral contém exatamente 8 atividades gerais (criancaId nulo)
        var todasAtiv = JsonNode.Parse(await respAtiv.Content.ReadAsStringAsync())?.AsArray();
        var atividadesGerais = todasAtiv!
            .Where(a => a?["criancaId"] == null).ToList();
        Verificar(atividadesGerais.Count == 8,
            "Catálogo geral contém exatamente 8 atividades gerais.");

        // 3-17. Todas as atividades gerais têm vínculos de disciplina válidos
        var discIds = new HashSet<int> { discMatId, discPortId };
        Verificar(atividadesGerais.All(a =>
            a!["faseId"]?.GetValue<int>() > 0 &&
            a["disciplinaId"]?.GetValue<int>() is int dId && discIds.Contains(dId)),
            "Todas as atividades gerais têm vínculo válido com disciplina.");

        // 3-18. Cada uma das 8 fases tem exatamente 1 atividade geral
        var todasFasesIds = fasesMat.Concat(fasesPort)
            .Select(f => f!["id"]!.GetValue<int>()).ToHashSet();
        var fasesComAtividade = atividadesGerais
            .Select(a => a!["faseId"]!.GetValue<int>()).ToHashSet();
        Verificar(todasFasesIds.SetEquals(fasesComAtividade),
            "Cada uma das 8 fases tem exatamente uma atividade geral.");

        // 3-19. GET /api/atividade/fase/{faseId} retorna 200
        using var respAtivFase = await GetAutenticado(client, $"/api/atividade/fase/{primeiraFaseMatId}", jwt);
        Verificar(respAtivFase.StatusCode == HttpStatusCode.OK,
            "GET /api/atividade/fase/{id} retorna 200.");

        // 3-20. Atividades da fase pertencem à fase consultada
        var ativFaseMat = JsonNode.Parse(await respAtivFase.Content.ReadAsStringAsync())?.AsArray();
        Verificar(ativFaseMat?.Count >= 1 &&
                  ativFaseMat!.All(a => a!["faseId"]?.GetValue<int>() == primeiraFaseMatId),
            "Atividades retornadas pertencem à fase consultada.");

        // 3-21. Fase inexistente → 404
        using var respFaseInex = await GetAutenticado(client, "/api/atividade/fase/999999", jwt);
        Verificar(respFaseInex.StatusCode == HttpStatusCode.NotFound,
            "Atividades de fase inexistente retornam 404.");

        // Obter IDs de atividade para os testes seguintes (a partir do catálogo real)
        var atividadeMatId  = ativFaseMat![0]!["id"]!.GetValue<int>();
        using var respAtivFasePort = await GetAutenticado(client, $"/api/atividade/fase/{primeiraFasePortId}", jwt);
        var ativFasePort = JsonNode.Parse(await respAtivFasePort.Content.ReadAsStringAsync())?.AsArray();
        var atividadePortId = ativFasePort![0]!["id"]!.GetValue<int>();

        // 3-22. GET /api/atividade/{id} retorna vínculos consistentes
        using var respAtivId = await GetAutenticado(client, $"/api/atividade/{atividadeMatId}", jwt);
        var ativIdCorpo = JsonNode.Parse(await respAtivId.Content.ReadAsStringAsync());
        Verificar(respAtivId.StatusCode == HttpStatusCode.OK &&
                  ativIdCorpo?["id"]?.GetValue<int>() == atividadeMatId &&
                  ativIdCorpo?["faseId"]?.GetValue<int>() == primeiraFaseMatId &&
                  ativIdCorpo?["disciplinaId"]?.GetValue<int>() == discMatId,
            "GET /api/atividade/{id} retorna vínculos consistentes com catálogo.");

        // 3-23. Atividade inexistente → 404
        using var respAtivInex = await GetAutenticado(client, "/api/atividade/999999", jwt);
        Verificar(respAtivInex.StatusCode == HttpStatusCode.NotFound,
            "Atividade inexistente retorna 404.");

        // 3-24. criancaId=0 → 400
        using var respAtivCriancaZero = await GetAutenticado(client, "/api/atividade?criancaId=0", jwt);
        Verificar(respAtivCriancaZero.StatusCode == HttpStatusCode.BadRequest,
            "GET /api/atividade?criancaId=0 retorna 400.");

        // =====================================================================
        // BLOCO 4 — Dados de uso e idempotência
        // =====================================================================
        Console.WriteLine("\n--- Bloco 4: Dados de uso e idempotência ---");

        // Datas: fim <= agora, início < fim, duração < 24 h
        var fim1  = DateTimeOffset.UtcNow.AddMinutes(-2);
        var ini1  = fim1.AddMinutes(-5);
        var fim2  = DateTimeOffset.UtcNow.AddMinutes(-10);
        var ini2  = fim2.AddMinutes(-5);

        var corpoMat = new
        {
            atividadeId             = atividadeMatId,
            nivelJogado             = "fase1",
            quantidadeFasesDesbloqueadas = 1,
            inicioAtividade         = ini1.ToString("o"),
            fimAtividade            = fim1.ToString("o"),
            pausas                  = "00:00:00"
        };

        // 4-01. Registro inicial → 201
        using var respTent1 = await PostarAsync(
            client, $"/api/crianca/{criancaId}/dados-uso", jwt, corpoMat);
        Verificar(respTent1.StatusCode == HttpStatusCode.Created,
            "Registro de tentativa concluída retorna 201.");

        // 4-02. Corpo da resposta contém ID, atividadeId, faseId, disciplinaId e nome
        var corpoReg = JsonNode.Parse(await respTent1.Content.ReadAsStringAsync());
        var registroId = corpoReg?["id"]?.GetValue<int>() ?? 0;
        Verificar(registroId > 0 &&
                  corpoReg!["atividadeId"]?.GetValue<int>() == atividadeMatId &&
                  corpoReg["faseId"]?.GetValue<int>() == primeiraFaseMatId &&
                  corpoReg["disciplinaId"]?.GetValue<int>() == discMatId &&
                  !string.IsNullOrWhiteSpace(corpoReg["atividade"]?.GetValue<string>()),
            "Resposta 201 contém ID, atividadeId, faseId, disciplinaId e nome da atividade.");

        // 4-03. Reenvio idêntico → 200 (idempotência)
        using var respReenv1 = await PostarAsync(
            client, $"/api/crianca/{criancaId}/dados-uso", jwt, corpoMat);
        Verificar(respReenv1.StatusCode == HttpStatusCode.OK,
            "Reenvio idêntico retorna 200.");

        // 4-04. Reenvio idêntico retorna o mesmo ID
        var corpoReenv1 = JsonNode.Parse(await respReenv1.Content.ReadAsStringAsync());
        Verificar(corpoReenv1?["id"]?.GetValue<int>() == registroId,
            "Reenvio idêntico retorna o mesmo ID do registro original.");

        // 4-05. Ausência de duplicata confirmada no banco
        var qtdNoBanco = await ContarRegistrosAsync(criancaId, atividadeMatId, ini1, fim1);
        Verificar(qtdNoBanco == 1,
            "Banco contém exatamente 1 registro após criação + reenvio idêntico.");

        // 4-06. Reenvio conflitante (mesmo intervalo, nível diferente) → 409
        // "outroNivel" tem 10 chars, dentro do StringLength(10) do DTO.
        var corpoConflito = new
        {
            atividadeId             = atividadeMatId,
            nivelJogado             = "outroNivel",
            quantidadeFasesDesbloqueadas = 1,
            inicioAtividade         = ini1.ToString("o"),
            fimAtividade            = fim1.ToString("o"),
            pausas                  = "00:00:00"
        };
        using var respConflito = await PostarAsync(
            client, $"/api/crianca/{criancaId}/dados-uso", jwt, corpoConflito);
        Verificar(respConflito.StatusCode == HttpStatusCode.Conflict,
            "Reenvio com intervalo idêntico mas dados diferentes retorna 409.");

        // 4-07. Segunda tentativa (Português) → 201
        var corpoPort = new
        {
            atividadeId             = atividadePortId,
            nivelJogado             = "basico",
            quantidadeFasesDesbloqueadas = 1,
            inicioAtividade         = ini2.ToString("o"),
            fimAtividade            = fim2.ToString("o"),
            pausas                  = "00:00:00"
        };
        using var respTent2 = await PostarAsync(
            client, $"/api/crianca/{criancaId}/dados-uso", jwt, corpoPort);
        Verificar(respTent2.StatusCode == HttpStatusCode.Created,
            "Segunda tentativa (atividade de Português) retorna 201.");

        // 4-08. Intervalo inválido (fim < início) → 400
        var corpoIntervInv = new
        {
            atividadeId             = atividadeMatId,
            nivelJogado             = "fase1",
            quantidadeFasesDesbloqueadas = 1,
            inicioAtividade         = fim1.ToString("o"),   // fim antes do início
            fimAtividade            = ini1.ToString("o"),
            pausas                  = "00:00:00"
        };
        using var respIntervInv = await PostarAsync(
            client, $"/api/crianca/{criancaId}/dados-uso", jwt, corpoIntervInv);
        Verificar(respIntervInv.StatusCode == HttpStatusCode.BadRequest,
            "Intervalo inválido (fim < início) retorna 400.");

        // 4-09. Atividade inexistente → 404
        var corpoAtivInex = new
        {
            atividadeId             = 999999,
            nivelJogado             = "fase1",
            quantidadeFasesDesbloqueadas = 1,
            inicioAtividade         = ini1.AddMinutes(-30).ToString("o"),
            fimAtividade            = fim1.AddMinutes(-30).ToString("o"),
            pausas                  = "00:00:00"
        };
        using var respAtivInex2 = await PostarAsync(
            client, $"/api/crianca/{criancaId}/dados-uso", jwt, corpoAtivInex);
        Verificar(respAtivInex2.StatusCode == HttpStatusCode.NotFound,
            "Atividade inexistente no registro de uso retorna 404.");

        // 4-10. Acesso cruzado (criança de outro responsável) → 404
        using var respCruzado = await PostarAsync(
            client, $"/api/crianca/{criancaOutraId}/dados-uso", jwt, corpoMat);
        Verificar(respCruzado.StatusCode == HttpStatusCode.NotFound,
            "Registro de uso para criança de outro responsável retorna 404.");

        // 4-11. JWT ausente → 401
        using var respSemJwtUso = await PostarAsync(
            client, $"/api/crianca/{criancaId}/dados-uso", null, corpoMat);
        Verificar(respSemJwtUso.StatusCode == HttpStatusCode.Unauthorized,
            "Registro de uso sem JWT retorna 401.");

        // =====================================================================
        // BLOCO 5 — Histórico paginado
        // =====================================================================
        Console.WriteLine("\n--- Bloco 5: Histórico paginado ---");

        // 5-01. GET retorna 200
        using var respHist = await GetAutenticado(
            client, $"/api/crianca/{criancaId}/dados-uso", jwt);
        Verificar(respHist.StatusCode == HttpStatusCode.OK,
            "GET /api/crianca/{id}/dados-uso retorna 200.");

        // 5-02 a 5-05. Estrutura e conteúdo da primeira página
        var hist = JsonNode.Parse(await respHist.Content.ReadAsStringAsync());
        var itens = hist?["itens"]?.AsArray();
        Verificar(itens?.Count >= 2,
            "Histórico contém ao menos 2 registros (Matemática e Português).");
        Verificar(hist?["pagina"]?.GetValue<int>() == 1,
            "Histórico retorna pagina = 1.");
        Verificar(hist?["tamanhoPagina"]?.GetValue<int>() == 50,
            "Histórico retorna tamanhoPagina = 50 (padrão).");
        Verificar(hist?["temMais"] != null,
            "Histórico contém campo temMais.");

        // 5-06. Tentativa registrada aparece no histórico com vínculos corretos
        var itemMat = itens!.FirstOrDefault(i => i?["id"]?.GetValue<int>() == registroId);
        Verificar(itemMat != null &&
                  itemMat!["atividadeId"]?.GetValue<int>() == atividadeMatId &&
                  itemMat["faseId"]?.GetValue<int>() == primeiraFaseMatId &&
                  itemMat["disciplinaId"]?.GetValue<int>() == discMatId,
            "Tentativa aparece no histórico com atividadeId, faseId e disciplinaId corretos.");

        // 5-07. Histórico ordenado por fimAtividade decrescente
        if (itens!.Count >= 2)
        {
            var fins = itens
                .Select(i => DateTime.Parse(i?["fimAtividade"]?.GetValue<string>() ?? ""))
                .ToList();
            Verificar(fins.SequenceEqual(fins.OrderByDescending(x => x)),
                "Histórico ordenado por fimAtividade decrescente.");
        }

        // 5-08. Paginação: tamanhoPagina=1 retorna 1 item e temMais=true
        using var respHistPag1 = await GetAutenticado(
            client, $"/api/crianca/{criancaId}/dados-uso?pagina=1&tamanhoPagina=1", jwt);
        var histPag1 = JsonNode.Parse(await respHistPag1.Content.ReadAsStringAsync());
        Verificar(histPag1?["itens"]?.AsArray().Count == 1 &&
                  histPag1?["temMais"]?.GetValue<bool>() == true,
            "Paginação com tamanhoPagina=1 retorna 1 item e temMais=true.");

        // 5-09. Página 2 com tamanhoPagina=1 retorna 1 item
        using var respHistPag2 = await GetAutenticado(
            client, $"/api/crianca/{criancaId}/dados-uso?pagina=2&tamanhoPagina=1", jwt);
        var histPag2 = JsonNode.Parse(await respHistPag2.Content.ReadAsStringAsync());
        Verificar(histPag2?["itens"]?.AsArray().Count == 1,
            "Página 2 com tamanhoPagina=1 retorna o segundo item.");

        // 5-10. tamanhoPagina=0 → 400
        using var respHistTamInv = await GetAutenticado(
            client, $"/api/crianca/{criancaId}/dados-uso?tamanhoPagina=0", jwt);
        Verificar(respHistTamInv.StatusCode == HttpStatusCode.BadRequest,
            "tamanhoPagina=0 retorna 400.");

        // 5-11. tamanhoPagina=101 → 400 (acima do limite máximo de 100)
        using var respHistTamMax = await GetAutenticado(
            client, $"/api/crianca/{criancaId}/dados-uso?tamanhoPagina=101", jwt);
        Verificar(respHistTamMax.StatusCode == HttpStatusCode.BadRequest,
            "tamanhoPagina=101 retorna 400.");

        // 5-12. Criança inexistente → 404
        using var respHistInex = await GetAutenticado(
            client, "/api/crianca/999999/dados-uso", jwt);
        Verificar(respHistInex.StatusCode == HttpStatusCode.NotFound,
            "Histórico de criança inexistente retorna 404.");

        // 5-13. Acesso cruzado no histórico → 404
        using var respHistCruz = await GetAutenticado(
            client, $"/api/crianca/{criancaOutraId}/dados-uso", jwt);
        Verificar(respHistCruz.StatusCode == HttpStatusCode.NotFound,
            "Histórico de criança de outro responsável retorna 404.");

        // 5-14. Sem JWT → 401
        using var respHistSemJwt = await client.GetAsync(
            $"/api/crianca/{criancaId}/dados-uso");
        Verificar(respHistSemJwt.StatusCode == HttpStatusCode.Unauthorized,
            "Histórico sem JWT retorna 401.");

        // =====================================================================
        // BLOCO 6 — Progresso
        // =====================================================================
        Console.WriteLine("\n--- Bloco 6: Progresso ---");

        // 6-01. GET retorna 200 com criancaId correto
        using var respProg = await GetAutenticado(
            client, $"/api/crianca/{criancaId}/progresso", jwt);
        var prog = JsonNode.Parse(await respProg.Content.ReadAsStringAsync());
        Verificar(respProg.StatusCode == HttpStatusCode.OK &&
                  prog?["criancaId"]?.GetValue<int>() == criancaId,
            "GET /api/crianca/{id}/progresso retorna 200 com criancaId correto.");

        // 6-02. atividadesConcluidas contém Matemática com vínculos corretos
        var atConcl = prog?["atividadesConcluidas"]?.AsArray();
        var aMatConcl = atConcl?.FirstOrDefault(
            a => a?["atividadeId"]?.GetValue<int>() == atividadeMatId);
        Verificar(atConcl != null && aMatConcl != null &&
                  aMatConcl!["faseId"]?.GetValue<int>() == primeiraFaseMatId &&
                  aMatConcl["disciplinaId"]?.GetValue<int>() == discMatId,
            "Matemática aparece em atividadesConcluidas com faseId e disciplinaId corretos.");

        // 6-03. atividadesConcluidas contém Português
        var aPortConcl = atConcl!.FirstOrDefault(
            a => a?["atividadeId"]?.GetValue<int>() == atividadePortId);
        Verificar(aPortConcl != null,
            "Português aparece em atividadesConcluidas.");

        // 6-04 a 6-06. Resumo geral
        var resumo = prog?["resumo"];
        Verificar(resumo?["tentativasConcluidas"]?.GetValue<long>() == 2,
            "Resumo contabiliza exatamente 2 tentativas concluídas.");
        Verificar(resumo?["atividadesConcluidas"]?.GetValue<int>() == 2,
            "Resumo contabiliza exatamente 2 atividades distintas concluídas.");
        Verificar(resumo?["tempoUsoTotalSegundos"]?.GetValue<long>() > 0,
            "Resumo contabiliza tempo de uso positivo.");

        // 6-07. porDisciplina: Matemática com 1 tentativa
        var porDisc = prog?["porDisciplina"]?.AsArray();
        var dMatProg = porDisc?.FirstOrDefault(
            d => d?["disciplinaId"]?.GetValue<int>() == discMatId);
        Verificar(dMatProg != null &&
                  dMatProg!["resumo"]?["tentativasConcluidas"]?.GetValue<long>() == 1,
            "porDisciplina: Matemática contabiliza 1 tentativa.");

        // 6-08. porFase contém a fase de Matemática
        var porFase = prog?["porFase"]?.AsArray();
        Verificar(porFase?.Any(f => f?["faseId"]?.GetValue<int>() == primeiraFaseMatId) == true,
            "porFase contém entrada para a fase de Matemática.");

        // 6-09. Idempotência pós-reenvio: terceiro envio idêntico → 200
        using var respReenv2 = await PostarAsync(
            client, $"/api/crianca/{criancaId}/dados-uso", jwt, corpoMat);
        Verificar(respReenv2.StatusCode == HttpStatusCode.OK,
            "Terceiro envio idêntico retorna 200.");

        // 6-10 a 6-11. Progresso inalterado após reenvio
        using var respProgApos = await GetAutenticado(
            client, $"/api/crianca/{criancaId}/progresso", jwt);
        var progApos = JsonNode.Parse(await respProgApos.Content.ReadAsStringAsync());
        Verificar(progApos?["resumo"]?["tentativasConcluidas"]?.GetValue<long>() == 2,
            "Progresso permanece em 2 tentativas após reenvio idêntico.");
        Verificar(progApos?["atividadesConcluidas"]?.AsArray().Count == 2,
            "atividadesConcluidas permanece com 2 itens após reenvio idêntico.");

        // 6-12. Criança inexistente → 404
        using var respProgInex = await GetAutenticado(
            client, "/api/crianca/999999/progresso", jwt);
        Verificar(respProgInex.StatusCode == HttpStatusCode.NotFound,
            "Progresso de criança inexistente retorna 404.");

        // 6-13. Acesso cruzado no progresso → 404
        using var respProgCruz = await GetAutenticado(
            client, $"/api/crianca/{criancaOutraId}/progresso", jwt);
        Verificar(respProgCruz.StatusCode == HttpStatusCode.NotFound,
            "Progresso de criança de outro responsável retorna 404.");

        // 6-14. Sem JWT → 401
        using var respProgSemJwt = await client.GetAsync(
            $"/api/crianca/{criancaId}/progresso");
        Verificar(respProgSemJwt.StatusCode == HttpStatusCode.Unauthorized,
            "Progresso sem JWT retorna 401.");

        // =====================================================================
        // BLOCO 7 — Consistência cruzada
        // =====================================================================
        Console.WriteLine("\n--- Bloco 7: Consistência cruzada ---");

        // 7-01. Exatamente 2 registros no banco (sem duplicatas)
        var totalBanco = await ContarTodosRegistrosAsync(criancaId);
        Verificar(totalBanco == 2,
            "Banco contém exatamente 2 registros de uso para a criança (sem duplicatas).");

        // 7-02. IDs de atividade do histórico existem no catálogo
        var idsHist = itens!
            .Select(i => i?["atividadeId"]?.GetValue<int>() ?? 0)
            .ToHashSet();
        var idsCat = atividadesGerais
            .Select(a => a!["id"]!.GetValue<int>())
            .ToHashSet();
        Verificar(idsHist.IsSubsetOf(idsCat),
            "Todos os atividadeId do histórico existem no catálogo.");

        // 7-03. disciplinaId do histórico referem disciplinas do catálogo
        Verificar(itens.All(i =>
            i?["disciplinaId"]?.GetValue<int>() is int dId2 && discIds.Contains(dId2)),
            "Todos os disciplinaId do histórico referem disciplinas do catálogo.");

        // 7-04. atividadesConcluidas é consistente com as atividades do histórico
        var idsProg = atConcl!
            .Select(a => a?["atividadeId"]?.GetValue<int>() ?? 0)
            .ToHashSet();
        Verificar(idsHist.SetEquals(idsProg),
            "atividadesConcluidas é consistente com as atividades do histórico.");
    }

    // =========================================================================
    // Inicialização do backend
    // Padrão idêntico ao BackendLocal.IniciarAsync da suíte de Recomendação.
    // O argumento "api" faz o processo filho invocar o entrypoint do backend.
    // O bloco de guarda no topo deste arquivo impede recursão.
    // =========================================================================
    private static async Task<BackendTeste> IniciarBackendAsync()
    {
        using var reserva = new TcpListener(System.Net.IPAddress.Loopback, 0);
        reserva.Start();
        var endereco = $"http://127.0.0.1:{((System.Net.IPEndPoint)reserva.LocalEndpoint).Port}";
        reserva.Stop();

        var inicio = new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute   = false,
            CreateNoWindow    = true,
            RedirectStandardOutput = true,
            RedirectStandardError  = true
        };

        // Quando executado via "dotnet run", ProcessPath é o dotnet.exe;
        // passamos a DLL do backend como primeiro argumento.
        if (Path.GetFileNameWithoutExtension(inicio.FileName)
                .Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            inicio.ArgumentList.Add(
                typeof(IlumineEduca_backend.Data.IlumineEducaContext)
                    .Assembly.Location);
        }

        // "api" desvia o entrypoint do backend para o host ASP.NET Core
        inicio.ArgumentList.Add("api");
        inicio.ArgumentList.Add(
            $"--applicationName={typeof(IlumineEduca_backend.Data.IlumineEducaContext).Assembly.GetName().Name}");
        inicio.ArgumentList.Add("--environment=Development");
        inicio.ArgumentList.Add($"--urls={endereco}");

        // Banco de teste exclusivo — argumento tem precedência sobre User Secrets
        inicio.ArgumentList.Add(
            $"--ConnectionStrings:DefaultConnection={ConexaoTeste}");

        // IA e Foundry explicitamente desabilitados via argumento e variável de ambiente
        inicio.ArgumentList.Add("--IA:Enabled=false");
        inicio.ArgumentList.Add("--Foundry:Enabled=false");

        // Impede hostingStartup externos (como BackendLocalStartup da outra suíte)
        inicio.ArgumentList.Add("--preventHostingStartup=true");

        // Log mínimo para não poluir a saída
        inicio.ArgumentList.Add("--Logging:LogLevel:Default=Warning");

        // Chave JWT exclusiva desta suíte — sobrescreve User Secrets e variáveis de ambiente
        inicio.Environment["Jwt__Key"] = Convert.ToBase64String(Chave);

        // Neutralizar variáveis de ambiente que poderiam redirecionar conexão ou habilitar IA.
        // Argumento de linha de comando tem precedência mais alta no ASP.NET Core,
        // mas zeramos as variáveis correspondentes para eliminar ambiguidade.
        //
        // Chaves confirmadas em Program.cs e AcessoIa.cs do backend:
        //   "ConnectionStrings:DefaultConnection"  → env: ConnectionStrings__DefaultConnection
        //   "Jwt:Key"                              → env: Jwt__Key
        //   "IA:Enabled"                           → env: IA__Enabled
        //   "Foundry:Enabled"                      → env: Foundry__Enabled
        inicio.Environment["ConnectionStrings__DefaultConnection"] = ConexaoTeste;
        inicio.Environment["IA__Enabled"]      = "false";
        inicio.Environment["Foundry__Enabled"] = "false";
        // Impede que ASPNETCORE_URLS herdado do ambiente pai sobreponha --urls
        inicio.Environment["ASPNETCORE_URLS"] = endereco;
        inicio.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";

        var processo = Process.Start(inicio)
            ?? throw new InvalidOperationException("Não foi possível iniciar o backend de testes.");

        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(endereco),
            Timeout     = TimeSpan.FromSeconds(30)
        };

        var backend = new BackendTeste(processo, client);
        // Consumir stdout e stderr continuamente em background para evitar que o
        // buffer do pipe encha e bloqueie o processo filho (deadlock clássico de
        // RedirectStandardOutput sem leitura ativa).
        var tarefaStdout = new System.Text.StringBuilder();
        var tarefaStderr = new System.Text.StringBuilder();
        var consumirStdout = Task.Run(async () =>
        {
            while (await processo.StandardOutput.ReadLineAsync() is { } linha)
                tarefaStdout.AppendLine(linha);
        });
        var consumirStderr = Task.Run(async () =>
        {
            while (await processo.StandardError.ReadLineAsync() is { } linha)
                tarefaStderr.AppendLine(linha);
        });

        try
        {
            for (var i = 0; i < 50; i++)
            {
                if (processo.HasExited)
                {
                    await Task.WhenAll(consumirStdout, consumirStderr);
                    throw new InvalidOperationException(
                        $"Backend encerrou ao iniciar (código {processo.ExitCode})." +
                        $"\nStdOut: {tarefaStdout}" +
                        $"\nStdErr: {tarefaStderr}");
                }

                try
                {
                    using var probe = await client.GetAsync("/api/status");
                    if (probe.IsSuccessStatusCode)
                        return backend;
                }
                catch (HttpRequestException) { }
                await Task.Delay(100);
            }

            throw new TimeoutException("Backend não iniciou em 5 segundos.");
        }
        catch
        {
            backend.Dispose();
            throw;
        }
    }

    // =========================================================================
    // Auxiliares HTTP
    // =========================================================================
    private static async Task<HttpResponseMessage> PostarAsync(
        HttpClient client, string rota, string? jwt, object dados)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, rota)
        {
            Content = JsonContent.Create(dados)
        };
        if (jwt is not null)
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        return await client.SendAsync(req);
    }

    private static async Task<HttpResponseMessage> GetAutenticado(
        HttpClient client, string rota, string? jwt)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, rota);
        if (jwt is not null)
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        return await client.SendAsync(req);
    }

    // =========================================================================
    // Consultas diretas ao banco (para verificações de ausência de duplicatas)
    // =========================================================================
    private static async Task<int> ContarRegistrosAsync(
        int criancaId, int atividadeId,
        DateTimeOffset inicioOffset, DateTimeOffset fimOffset)
    {
        // O serviço arredonda DateTimeOffset para SqlDateTime antes de gravar;
        // fazemos o mesmo aqui para a comparação ser exata.
        var inicio = new SqlDateTime(inicioOffset.UtcDateTime).Value;
        var fim    = new SqlDateTime(fimOffset.UtcDateTime).Value;

        await using var conexao = new SqlConnection(ConexaoTeste);
        await conexao.OpenAsync();

        // Verificar LocalDB e nome do banco antes de consultar
        await using var cmdVerif = conexao.CreateCommand();
        cmdVerif.CommandText =
            "SELECT COALESCE(CONVERT(int,SERVERPROPERTY('IsLocalDB')),0), DB_NAME();";
        await using var leitor = await cmdVerif.ExecuteReaderAsync();
        await leitor.ReadAsync();
        if (leitor.GetInt32(0) != 1 || leitor.GetString(1) != BancoTeste)
            throw new InvalidOperationException("Consulta direta fora do banco de testes.");
        await leitor.CloseAsync();

        await using var cmd = conexao.CreateCommand();
        cmd.CommandText =
            "SELECT COUNT(*) FROM dbo.DadosUso " +
            "WHERE criancaId=@c AND atividadeId=@a AND inicioAtividade=@i AND fimAtividade=@f;";
        cmd.Parameters.Add("@c", SqlDbType.Int).Value    = criancaId;
        cmd.Parameters.Add("@a", SqlDbType.Int).Value    = atividadeId;
        cmd.Parameters.Add("@i", SqlDbType.DateTime).Value = inicio;
        cmd.Parameters.Add("@f", SqlDbType.DateTime).Value = fim;
        return (int)(await cmd.ExecuteScalarAsync())!;
    }

    private static async Task<int> ContarTodosRegistrosAsync(int criancaId)
    {
        await using var conexao = new SqlConnection(ConexaoTeste);
        await conexao.OpenAsync();

        await using var cmdVerif = conexao.CreateCommand();
        cmdVerif.CommandText =
            "SELECT COALESCE(CONVERT(int,SERVERPROPERTY('IsLocalDB')),0), DB_NAME();";
        await using var leitor = await cmdVerif.ExecuteReaderAsync();
        await leitor.ReadAsync();
        if (leitor.GetInt32(0) != 1 || leitor.GetString(1) != BancoTeste)
            throw new InvalidOperationException("Consulta direta fora do banco de testes.");
        await leitor.CloseAsync();

        await using var cmd = conexao.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM dbo.DadosUso WHERE criancaId=@c;";
        cmd.Parameters.Add("@c", SqlDbType.Int).Value = criancaId;
        return (int)(await cmd.ExecuteScalarAsync())!;
    }

    // =========================================================================
    // Auxiliares gerais
    // =========================================================================
    private static string Conexao(string banco)
    {
        var instancia = ObterNomeInstancia();
        return $@"Server=(localdb)\{instancia};Database={banco};" +
               @"Integrated Security=true;Encrypt=false;Connect Timeout=15";
    }

    private static void Verificar(bool passou, string descricao)
    {
        if (!passou)
            throw new InvalidOperationException($"FALHOU: {descricao}");
        _verificacoes++;
        Console.WriteLine($"OK {_verificacoes:D2} {descricao}");
    }

    // =========================================================================
    // Encapsulamento do processo backend
    // =========================================================================
    private sealed class BackendTeste(Process processo, HttpClient client) : IDisposable
    {
        public HttpClient Client => client;

        public void Dispose()
        {
            client.Dispose();
            if (!processo.HasExited)
            {
                processo.Kill(entireProcessTree: true);
                processo.WaitForExit();
            }
            processo.Dispose();
        }
    }
}
