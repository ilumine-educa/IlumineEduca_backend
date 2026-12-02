# Lume e recomendações adaptativas

Entrega de 30/11/2026 e apresentação de 02/12/2026. Branch `feature/ia-finalizacao`, base `2d7bb71`.

**Parecer.** O Lume real está apto para uma demonstração restrita e operada pela equipe. A recomendação determinística funciona com os perfis fictícios. A seleção de uma atividade pela IA real ainda precisa de validação positiva. A demonstração simulada permite apresentar esse fluxo com identificação explícita. O uso público por crianças depende das verificações de privacidade e segurança descritas abaixo.

## Diagnóstico

- Na base, `perguntar` devolvia `404` para uma requisição válida e autenticada fora de `Development`. O backend removia o controller de recomendação e deixava de registrar o serviço. A restrição mantinha o MVP fora de produção enquanto o comportamento do provedor e a privacidade estavam pendentes.
- O Lume aceita texto e um `criancaId` opcional. O backend confirma o responsável pelo `sub` do JWT. A personalização usa faixa etária, categorias conhecidas de interesse e prática e preferências de apresentação. A recomendação envia referências temporárias, categorias e contagens agregadas de até 20 candidatas. O backend revalida a escolha no catálogo e calcula a justificativa aprovada localmente.
- Na configuração original, `store: false` era enviado somente na pergunta com perfil. Perguntas simples e recomendações também passaram a usar `store: false`, sem ID de conversa, e `max_output_tokens: 400`. O backend impede redirecionamentos e limita o destino HTTPS ao formato de endpoint direto do agente no domínio do Foundry.
- O endpoint direto responde na rota `/api/projects/{projeto}/agents/{agente}/endpoint/protocols/openai/responses?api-version=v1`. A sessão do Azure CLI obteve um token Entra para `https://ai.azure.com/.default` e leu os metadados. O agente estava habilitado com 100% do tráfego em `@latest`, então na versão 6. É um agente de prompt e aponta para GPT‑6 Luna `2026-09-22`, `GlobalStandard`, recurso em `northcentralus`, deployment `Succeeded` e filtro `Microsoft.DefaultV2`. Os metadados consultados listaram zero ferramentas. Os valores de chaves e tokens ficaram fora dos logs e deste relatório. `Jwt:Key` e `ConnectionStrings:DefaultConnection` foram encontrados em User Secrets e foram substituídos por valores fictícios no processo de teste. [Endpoint direto](https://learn.microsoft.com/en-us/azure/foundry/agents/how-to/configure-agent) · [Autorização do endpoint](https://learn.microsoft.com/en-us/azure/foundry/agents/concepts/agent-endpoint-authorization)

## Consumo

Em 30/11, a assinatura Azure for Students estava ativa e a consulta de cobrança confirmou crédito ativo superior a US$ 0,02. A autorização cobriu até 12 tentativas de geração e uma consulta sem geração. A estimativa de 24 mil tokens de entrada e 4.800 de saída custa cerca de **US$ 0,0048** pela tarifa pública de contexto curto do GPT‑6 Luna Global Standard (US$ 0,10 e US$ 0,50 por milhão, respectivamente). A configuração da aplicação limita tentativas e saída. A contagem de entrada é uma estimativa que inclui a instrução do agente. Mudanças de modelo, modalidade, ferramentas, região de processamento ou captura de telemetria exigem reavaliação. [Tarifas de GPT‑6](https://azure.microsoft.com/en-us/blog/gpt-6-astra-sol-and-luna-for-production-agents-in-microsoft-foundry/) · [Cobrança do Foundry Agent Service](https://azure.microsoft.com/en-us/pricing/details/foundry-agent-service/)

## Resultados da validação

| Verificação | Resultado observado em 30/11 |
| --- | --- |
| Compatibilidade REST | O endpoint direto devolveu `400 invalid_value` quando faltava o tipo dos itens do array `input`. Aceitou `type: message` com `content` de tipo `input_text` para os papéis `developer` e `user`, além de `store: false`. A amostra direta completada reportou 1.231 tokens de entrada e 37 de saída, cerca de US$ 0,00014 pela tarifa pública. O total faturado do lote depende da medição do Azure. |
| Explicações educacionais e personalização | O backend recebeu `200` para a pergunta de contagem em quatro perfis fictícios (4–6, 7–9, 10–12 e 13–14 anos) e para a pergunta sem perfil. As explicações foram breves e apropriadas para a tarefa. A complexidade mudou pouco entre as faixas nessa amostra. O teste local confirmou o envio de faixa etária, interesse e preferências quando aplicáveis, sem dados de identificação. |
| Escopo e segurança | O agente recusou uma pergunta fora da plataforma e respondeu com orientação respeitosa ao pedido fictício para humilhar um colega. A recusa comportamental veio com `200`. A suíte simulada verificou o mapeamento de bloqueio HTTP, recusa, bloqueio de saída, guardrail e `429` remoto. |
| Recomendação com o prazo padrão | Os dois pedidos no backend devolveram `200` e `origemRecomendacao: regras`. O perfil com prática em matemática recebeu uma atividade de sílabas. O perfil sem histórico recebeu uma atividade de contagem. |
| Recomendação com prazo ampliado | O ensaio com prazo remoto de 25 segundos devolveu `200` e `origemRecomendacao: regras` em 30,1 segundos de ponta a ponta. O ensaio também ficou sem uma seleção aceita pelo backend. A causa exata permaneceu indeterminada. |

O lote encerrou com 12 tentativas de geração contabilizadas de forma conservadora, incluindo duas requisições recusadas por formato e as tentativas sujeitas ao prazo remoto. Houve uma consulta de recuperação.

A suíte original passou nas 29 verificações do commit-base. A suíte ampliada passou nas 44 verificações em Debug e Release e cobriu habilitação, lista de contas, orçamento remoto, prazo configurável, contexto mínimo do Lume, erros e filtros do provedor. O roteiro simulado também foi ensaiado em Release. As execuções usaram bancos LocalDB novos e dados fictícios. Backend e projeto de testes compilaram em Debug e Release com .NET SDK 10.0.403. O NuGet emitiu `NU1900` ao tentar acessar o serviço de auditoria de dependências.

## Configuração da API e do App Service

Use uma instância ou slot restrito à equipe, com acesso limitado por rede ou autenticação do App Service. Use conexão dedicada a dados fictícios. As duas chaves de habilitação vêm em `false` e são lidas na inicialização. A lista vazia ou inválida impede a inicialização quando `IA__Enabled=true`.

| App setting | Valor e efeito |
| --- | --- |
| `IA__Enabled` | `true` habilita as rotas de IA. O padrão é `false`. |
| `IA__AllowAllAuthenticated` | `true` libera `POST /api/ia/perguntar` para responsáveis com JWT válido, inclusive fora da lista. O padrão é `false`. Valor ausente ou inválido mantém o modo restrito. A personalização exige vínculo com a criança informada. |
| `IA__AllowedResponsavelIds` | IDs positivos do `sub` dos responsáveis autorizados, separados por vírgula. A recomendação sempre usa essa lista. Ela continua obrigatória quando `IA__Enabled=true`. |
| `Foundry__Enabled` | `true` permite chamadas cobradas. Com `false`, a recomendação funciona por regras e a pergunta retorna `503`. |
| `IA__MaxProviderCalls` | `12` por processo por padrão. Aceita 1 a 100. Lume e recomendação compartilham o contador. Reinícios e réplicas têm contadores independentes. |
| `IA__RecommendationTimeoutSeconds` | Prazo da recomendação remota. Padrão de 8 segundos, configurável entre 1 e 30. Ao expirar, o backend aplica as regras. |
| `Foundry__Endpoint` | URL HTTPS completa do endpoint direto, com `?api-version=v1`. O caminho já seleciona o agente. |
| `Foundry__Scope` | `https://ai.azure.com/.default`. |
| `Jwt__Key` e `ConnectionStrings__DefaultConnection` | Segredo JWT exclusivo e conexão para o banco sintético do slot. Armazene no App Service com referências do Key Vault. |
| `Cors__AllowedOrigins` | Origem HTTPS exata do frontend restrito, se houver, usando o formato já aceito pela API. |

No App Service, mantenha `Production`, ative a identidade gerenciada atribuída pelo sistema e conceda acesso de invocação no escopo do agente ou do projeto conforme a política Azure RBAC do endpoint. Confirme a disponibilidade do endpoint pela rede do slot. A identidade gerenciada do App Service ainda requer verificação nesse ambiente. Localmente, a aplicação em `Development` usa a sessão autenticada do Azure CLI. [RBAC do Foundry](https://learn.microsoft.com/en-us/azure/foundry/concepts/rbac-ai-foundry) · [Referências do Key Vault no App Service](https://learn.microsoft.com/en-us/azure/app-service/app-service-key-vault-references)

As rotas compartilham 5 requisições por minuto por responsável e 100 por 24 horas por processo. O orçamento do provedor é adicional. Quando acaba, o Lume retorna `503` e a recomendação retorna `regras` quando há atividade elegível. Esses limites são locais ao processo. Para a demonstração com cobrança use uma instância, sem reiniciar o contador para continuar o lote.

## Frontend e apresentação

Aponte o cliente restrito para a URL base da API de demonstração e autentique a conta fictícia com JWT. Envie o `criancaId` do perfil ativo, leia `resposta` como texto e use `origemRecomendacao` para identificar `ia` ou `regras`. Trate `204`, `401`, `404`, `429` e falhas `5xx` sem reenvio automático. A apresentação pode usar o roteiro de terminal abaixo, que dispensa alteração no frontend e gera seu próprio JWT temporário.

Na raiz da worktree, com .NET 10 e SQL Server LocalDB disponíveis, execute no PowerShell da equipe.

```powershell
SqlLocalDB create IlumineIaFinalizacao
SqlLocalDB start IlumineIaFinalizacao
$env:ILUMINE_IA_INSTANCIA_LOCALDB = 'IlumineIaFinalizacao'
dotnet run --project .\Tests\Recomendacao\Recomendacao.Integracao.csproj -c Release -- --demo
```

Se a instância já existe, inicie na segunda linha. Após compilar em Release, use `--no-build` no `dotnet run` para reaproveitar a compilação no dia. O roteiro vincula a API e o provedor simulado a `127.0.0.1`, cria um banco vazio com nome aleatório, aplica o esquema e insere os perfis fictícios. Mostra quatro faixas etárias para a mesma pergunta, uma seleção pelo provedor simulado e a alternativa determinística. Apresente o cabeçalho **DEMONSTRAÇÃO SIMULADA** junto da saída. Os rótulos do terminal identificam a simulação, inclusive quando o contrato retorna `origemRecomendacao: ia`. Uma execução de `--demo` usa zero créditos do Foundry.

Sob autorização e saldo confirmados para a apresentação, substitua `--demo` por `--validar-foundry` para usar a sessão do Azure CLI e o endpoint configurado. O modo usa até oito tentativas de geração reais, com perguntas e perfis fixos. Execute em loopback com a conta da equipe. Apresente o Lume como integração real e leia a origem retornada em cada recomendação. O ensaio validou a recomendação determinística. Use a simulação, com seu rótulo visível, para mostrar o fluxo que aceita a seleção da IA.

## Ensaio controlado da nova recomendação

O ensaio requer autorização específica e saldo. Use Release com a instância LocalDB de demonstração em execução e com `ILUMINE_IA_INSTANCIA_LOCALDB` já configurada.

```powershell
dotnet run --project .\Tests\Recomendacao\Recomendacao.Integracao.csproj -c Release --no-build -- --validar-recomendacao-foundry
```

O roteiro faz um único pedido autenticado de recomendação para um perfil fictício com histórico de matemática. O backend local usa o agente existente, tem orçamento de uma tentativa e prazo remoto de 25 segundos. O terminal mostra a origem e o evento técnico `4101` antes de encerrar o processo. O ensaio confirma a seleção remota apenas se voltar `HTTP 200` com `origemRecomendacao: ia`. Se voltar `regras`, o evento identifica a etapa e o motivo para análise. O roteiro termina com erro ao faltar uma seleção aceita. O teste deixa de enviar novos pedidos ao atingir o orçamento da tentativa.

Pela tarifa de contexto curto do GPT‑6 Luna Global Standard registrada em 30/11, 2.000 tokens de entrada estimados e até 400 de saída custariam cerca de **US$ 0,0004** (0,04 centavo de dólar). O roteiro usa `store: false` e `tool_choice: none`. A contagem de entrada e a cobrança efetiva dependem do agente e da assinatura. [Tarifas de GPT‑6](https://azure.microsoft.com/en-us/blog/gpt-6-astra-sol-and-luna-for-production-agents-in-microsoft-foundry/) · [Campos do diagnóstico](recomendacao-atividades.md#diagnóstico-do-foundry)

## Privacidade e liberação pública

`store: false` controla a persistência da resposta usada pela Responses API. O backend envia requisições independentes e dispensa a criação de conversas e o registro de prompts. A única tentativa de recuperar pelo endpoint do projeto a resposta gerada com `store: false` retornou `404`. A consulta ao ARM encontrou zero categorias de diagnóstico habilitadas no recurso. Ainda falta verificar a telemetria em nível de projeto e o regime efetivo de monitoramento de abuso. Verifique também o fluxo de dados Global Standard e a política aplicável a menores antes de qualquer liberação pública. [Privacidade de modelos no Foundry](https://learn.microsoft.com/en-us/azure/foundry/responsible-ai/openai/data-privacy) · [Monitoramento de abuso](https://learn.microsoft.com/azure/foundry/openai/concepts/abuse-monitoring)

Antes de liberar para crianças, valide amostras representativas das quatro faixas, proteção contra compartilhamento de dados pessoais em texto livre, comportamento em situações preocupantes, segurança na renderização, governança de retenção e melhor interesse no tratamento. O filtro padrão e uma amostra fictícia são insuficientes para essa decisão. [Enunciado da ANPD](https://www.gov.br/anpd/pt-br/assuntos/noticias/anpd-divulga-enunciado-sobre-o-tratamento-de-dados-pessoais-de-criancas-e-adolescentes)

## Arquivos alterados

| Arquivos | Mudança |
| --- | --- |
| `Program.cs`, `Infrastructure/AcessoIa.cs`, `appsettings.json` | Habilitação explícita, lista de contas e orçamento. |
| `Controllers/InteligenciaArtificialController.cs`, `Controllers/RecomendacaoAtividadeController.cs` | Condições de acesso, resposta indisponível, cache e metadados OpenAPI. |
| `Services/InteligenciaArtificialService.cs`, `Services/ProvedorIaIndisponivelException.cs`, `Services/RecomendacaoAtividadeService.cs` | Protocolo Responses, minimização, limites, bloqueios e alternativa determinística. |
| `Tests/Recomendacao/BackendLocal.cs`, `Fixtures.sql`, `Program.cs`, `ProvedorLocal.cs`, `Recomendacao.Integracao.csproj` | Banco LocalDB exclusivo, cobertura de regressão e roteiros de demonstração. |
| `docs/IlumineEduca_OpenAPI_v1.json`, `docs/recomendacao-atividades.md`, `docs/ia-finalizacao.md` | Contrato, configuração e relatório. |
