using Azure.Core;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using IlumineEduca_backend.DTOs;

namespace IlumineEduca_backend.Services
{
    public class InteligenciaArtificialService
    {
        private readonly HttpClient _httpClient;
        private readonly TokenCredential _credential;
        private readonly string _endpoint;
        private readonly string _scope;

        public InteligenciaArtificialService(
            HttpClient httpClient,
            IConfiguration configuration,
            TokenCredential credential)
        {
            _httpClient = httpClient;
            _credential = credential;

            _endpoint = configuration["Foundry:Endpoint"]
                ?? throw new InvalidOperationException(
                    "Endpoint do Foundry não configurado.");

            _scope = configuration["Foundry:Scope"]
                ?? throw new InvalidOperationException(
                    "Scope do Foundry não configurado.");
        }

        public async Task<IaRespostaDTO> PerguntarAsync(
            IaPerguntaDTO dto,
            CancellationToken cancellationToken = default)
        {
            // Obter o token de acesso ao Azure
            var token = await _credential.GetTokenAsync(
                new TokenRequestContext(new[] { _scope }),
                cancellationToken);

            // Preparar a requisição
            using var request = new HttpRequestMessage(
                HttpMethod.Post, _endpoint);

            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", token.Token);

            request.Content = JsonContent.Create(new
            {
                input = dto.Mensagem,
                stream = false
            });

            // Enviar a mensagem ao Lume
            using var response = await _httpClient.SendAsync(
                request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var corpoErro = await response.Content
                    .ReadAsStringAsync(cancellationToken);

                try
                {
                    using var jsonErro = JsonDocument.Parse(corpoErro);

                    if (jsonErro.RootElement.TryGetProperty("error", out var erro)
                        && erro.TryGetProperty("code", out var codigo)
                        && codigo.GetString() == "content_filter")
                    {
                        throw new ConteudoBloqueadoException();
                    }
                }
                catch (JsonException)
                {
                    // Continua tratando como falha de comunicação.
                }

                throw new HttpRequestException(
                    "Não foi possível consultar o Lume.",
                    null,
                    response.StatusCode);
            }

            // Interpretar o JSON retornado
            using var json = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);


            var root = json.RootElement;

            // Verificar bloqueios de conteúdo
            if (root.TryGetProperty("content_filters", out var filters))
            {
                foreach (var filter in filters.EnumerateArray())
                {
                    if (filter.TryGetProperty("blocked", out var blocked)
                        && blocked.ValueKind == JsonValueKind.True)
                    {
                        throw new ConteudoBloqueadoException();
                    }
                }
            }

            // Verificar se o Lume concluiu a resposta
            if (!root.TryGetProperty("status", out var status)
                || status.GetString() != "completed")
            {
                throw new InvalidOperationException(
                    "O Lume não concluiu a resposta.");
            }


            // Extrair somente o texto da resposta
            var textos = new List<string>();

            foreach (var item in root.GetProperty("output").EnumerateArray())
            {
                if (!item.TryGetProperty("type", out var tipo)
                    || tipo.GetString() != "message")
                {
                    continue;
                }

                foreach (var content in item.GetProperty("content").EnumerateArray())
                {
                    if (content.GetProperty("type").GetString() == "output_text")
                    {
                        var texto = content.GetProperty("text").GetString();

                        if (!string.IsNullOrWhiteSpace(texto))
                        {
                            textos.Add(texto);
                        }
                    }
                }
            }

            if (textos.Count == 0)
            {
                throw new InvalidOperationException(
                    "O Lume não retornou uma resposta válida.");
            }

            return new IaRespostaDTO
            {
                Resposta = string.Join("\n", textos)
            };
        }
    }
}
