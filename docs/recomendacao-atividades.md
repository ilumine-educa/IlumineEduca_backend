# Recomendação adaptativa de atividades

## Diagnóstico inicial

O backend relaciona disciplina, fase, atividade e dados de uso. As atividades gerais têm `CriancaId` nulo. As personalizadas pertencem ao perfil indicado nessa coluna. O histórico registra tentativas concluídas por atividade, disciplina e nível jogado. O esquema guarda campos de acertos e erros na fase do catálogo e carece de resultados individuais por tentativa.

O catálogo de referência descreve duas trilhas, oito fases e oito atividades gerais para Monte a Palavra e Conte e Descubra. No fluxo atual do front-end, a primeira fase de cada trilha está disponível. A API lista as fases por ID crescente em cada disciplina. O banco guarda uma quantidade de fases reportada pelo cliente em cada tentativa. Esse valor não é um mapa validado de desbloqueios por criança. O MVP segue a primeira fase da ordem usada pela API. O catálogo sinaliza dificuldade ausente com `N/D`.

## Serviços e critérios

1. O controller usa o `sub` do JWT e a política `LimiteIA`. O serviço consulta o perfil pela combinação de criança e responsável. Só depois carrega catálogo e tentativas. A política é a mesma do Lume, com 5 pedidos por minuto por usuário e 100 por 24 horas por processo.
2. São elegíveis atividades gerais ou do próprio perfil, ligadas à primeira fase da disciplina e incluídas no filtro opcional. Todas as consultas ao histórico são limitadas à criança do responsável e a atividades gerais ou desse perfil. Cada tentativa válida termina depois do início e até o momento da consulta.
3. As candidatas são ordenadas primeiro por atividade ainda não realizada, depois por menor quantidade de tentativas na disciplina, menor quantidade na atividade e, para desempate, pelos IDs da disciplina e da atividade. O serviço usa tentativas para favorecer variedade e revisão. Tempo de uso, pausas, nível jogado e contagens reportadas de desbloqueio ficam fora da seleção. O nível jogado em um registro é diferente da dificuldade cadastrada na atividade.
4. O serviço envia ao Lume até 20 candidatas dessa ordem. A mensagem inclui a faixa `4–6`, `7–10` ou `11–14` quando aplicável, a posição disponível na trilha, contagens agregadas, referências da requisição e uma justificativa educacional aprovada para cada candidata. Disciplinas e dificuldades cadastradas são representadas por categorias locais à consulta. Ausência de nível vai como `null`. Nomes, datas, IDs persistidos, texto do catálogo, preferências livres, diagnósticos e dados médicos ficam fora. O catálogo carece de critérios de idade por atividade, de modo que a faixa é contexto para a IA.
5. A saída deve ser um único objeto JSON com exatamente duas propriedades de texto, `referencia` e `justificativa`. A referência deve constar entre as candidatas da mesma requisição e a justificativa deve ser idêntica à aprovada para aquela candidata. O serviço reconsulta a atividade com os mesmos filtros, confirma seus dados atuais e retorna os campos do banco. A justificativa usa um dos motivos educacionais referentes a iniciar uma disciplina, variar a prática ou revisar conteúdo.
6. Se o provedor falhar, exceder o prazo de 8 segundos, retornar uma saída inválida ou indicar uma atividade que deixou de ser elegível, o serviço consulta as candidatas atuais e devolve a primeira pela ordenação determinística. Essa saída tem origem `regras`. Uma seleção do Lume que passa na validação tem origem `ia`. Se não houver opção, a API retorna `204`. A rota e o serviço ficam disponíveis somente em `Development`.

Recomendar é uma operação de consulta ao catálogo e histórico. A sugestão preserva atividades, fases, tentativas e progresso. A criança continua podendo escolher entre as opções disponíveis.

## Contrato HTTP

`POST /api/ia/recomendar-atividade` requer `Authorization: Bearer <JWT>` e corpo JSON. `criancaId` é obrigatório. `disciplinaId` pode ser omitido ou enviado como `null` para abranger todas as disciplinas. IDs informados são números inteiros de 1 a 2147483647.

```http
POST /api/ia/recomendar-atividade
Authorization: Bearer <JWT>
Content-Type: application/json

{"criancaId": 1, "disciplinaId": 2}
```

Exemplo ilustrativo de resposta `200`. Os IDs e o nome vêm do catálogo do ambiente.

```json
{
  "atividadeId": 12,
  "faseId": 4,
  "disciplinaId": 2,
  "nomeAtividade": "Conte e Descubra",
  "nivelDificuldade": null,
  "justificativa": "Experimente uma atividade para começar a praticar esta disciplina.",
  "origemRecomendacao": "ia"
}
```

| Status | Comportamento |
| --- | --- |
| `200` | Sugestão JSON com os sete campos do exemplo. A origem é `ia` ou `regras`. A dificuldade é uma string cadastrada ou `null`. |
| `204` | Corpo vazio. Nenhuma candidata elegível ou disciplina informada inexistente. |
| `400` | `ValidationProblemDetails` para JSON ou campos inválidos. |
| `401` | JWT ausente, inválido, expirado ou sem `sub` numérico positivo. O corpo pode estar vazio. |
| `404` | `ProblemDetails` para criança inexistente ou de outro responsável. Fora de `Development`, a rota está ausente e retorna `404` vazio. |
| `415` | Tipo de conteúdo incompatível. |
| `429` | Uma das cotas compartilhadas se esgotou. O código do cliente deve aceitar corpo vazio. |
| `500` | Falha interna, como indisponibilidade do banco. O código do cliente deve aceitar corpo vazio. |

A especificação completa está em [IlumineEduca_OpenAPI_v1.json](IlumineEduca_OpenAPI_v1.json). O backend também a publica em `/openapi/v1.json` no ambiente de desenvolvimento. A operação anuncia os servidores locais.

## Integração com o front-end

1. Em desenvolvimento, envie o JWT do responsável e o ID do perfil ativo. Inclua `disciplinaId` quando o pedido partir de uma trilha selecionada.
2. No `200`, exiba `nomeAtividade` e `justificativa` como sugestão. Oculte o nível se o valor for `null`. Para abrir o jogo, use o mapeamento entre `atividadeId`, `faseId`, `disciplinaId` e as rotas do catálogo do ambiente. A posição do jogo na URL vem do mapa da trilha.
3. No `204`, siga com a seleção manual. Para `401`, siga o fluxo de autenticação. Para `404`, encerre a sugestão nesse perfil. Para `429` ou falha interna, mantenha a seleção manual disponível e evite reenvios automáticos.
4. Verifique a disponibilidade com as regras de navegação antes de abrir o jogo e mantenha as outras atividades disponíveis. A abertura da sugestão e o registro de uma tentativa concluída continuam ações distintas. Em produção, omita o recurso de sugestão, pois a rota só existe em desenvolvimento.

`POST /api/ia/perguntar` também exige JWT e só processa perguntas em `Development`. Continue enviando `mensagem` com até 1.000 caracteres e lendo `resposta` no JSON de sucesso. Envie o ID do perfil ativo em `criancaId` para personalizar. O campo pode ser omitido ou enviado como `null`. Um perfil alheio ou inexistente recebe o mesmo `404`. O histórico do catálogo pode fornecer as categorias de contagem e formação de palavras. As duas rotas compartilham as cotas de 5 solicitações por minuto por responsável e 100 solicitações por 24 horas por processo. Em `Production`, a rota de pergunta preserva o `404` para chamadas autenticadas e válidas. O endpoint de OpenAPI também fica restrito a `Development`.

## Arquivos

| Arquivo | Finalidade |
| --- | --- |
| `Controllers/RecomendacaoAtividadeController.cs` | Rota autenticada, cota e restrição de ambiente. |
| `Services/RecomendacaoAtividadeService.cs` | Elegibilidade, contexto do provedor, validação e alternativa por regras. |
| `DTOs/RecomendacaoAtividadeDTOs.cs` | Contratos JSON e enumeração de origem. |
| `Program.cs` | Registros do controller e serviço, servidores locais no OpenAPI e credencial padrão substituível pela suíte. |
| `IlumineEduca_backend.csproj` | Exclui a pasta de testes dos itens do projeto web. |
| `Tests/Recomendacao/` | Projeto executável de integração, credencial e provedor locais, cenários HTTP e dados fictícios. |
| `docs/IlumineEduca_OpenAPI_v1.json` | Exportação completa da API de desenvolvimento. |
| `docs/recomendacao-atividades.md` | Contrato, integração e resultados da validação. |

## Validação

A conexão com `(localdb)\MSSQLLocalDB` foi confirmada antes de criar `IlumineEduca_Recomendacao_Test`. Uma nova conexão confirmou o nome do banco antes da aplicação do esquema existente de oito tabelas. A suíte verificou o destino antes das gravações de fixtures. A API e o simulador HTTP rodaram em loopback, com credencial e JWT fictícios.

| Verificações | Resultado |
| --- | --- |
| 1–6 e 11–12 | Criança sem histórico válido, histórico de matemática, histórico de português, seleção de atividade geral e própria, dificuldade ausente e cadastrada, e referências temporárias. O corpo enviado ao simulador continha somente os campos permitidos. |
| 7–10 | Catálogo sem candidata, disciplina inexistente e disciplina nula. OpenAPI com JWT, origens, respostas e servidores locais. |
| 13–15 e 17–21 | Atividade inexistente, atividade de outro perfil, fase bloqueada, JSON malformado, indisponibilidade, justificativa indevida, campo duplicado e perda de elegibilidade durante a consulta. As respostas inválidas ou indisponíveis usaram regras. |
| 16 | A resposta de progresso e o total de tentativas foram idênticos antes e depois das recomendações. |
| 22–25 | Criança de outro responsável e criança inexistente com `404` equivalente. JWT ausente, inválido e sem `sub` com `401`. Corpo inválido com `400` e formato incompatível com `415`. Nenhuma dessas requisições chegou ao provedor. |
| 26–28 | As duas rotas compartilharam a cota individual de 5 e a global de 100. Ambas retornaram `429` ao esgotar a cota correspondente. |
| 29 | `Production` retornou `404` com e sem JWT, sem consulta ao provedor e sem alternativa por regras. |

O backend e o executável de testes compilaram em Debug e Release com zero avisos e zero erros. As 29 verificações passaram nas duas configurações. Para repetir a suíte no banco de teste já preparado, execute na raiz da worktree.

```powershell
dotnet build .\IlumineEduca_backend.slnx -c Debug
dotnet build .\IlumineEduca_backend.slnx -c Release
dotnet run --project .\Tests\Recomendacao\Recomendacao.Integracao.csproj -c Debug
```

Para usar o banco auxiliar da integração, prepare um banco vazio com o [esquema local](../Database/IlumineEduca_Schema.sql) e defina `ILUMINE_RECOMENDACAO_BANCO_TESTE=IlumineEduca_Integration_Test_Recomendacao` no processo de teste. A suíte confirma a instância e o catálogo antes de gravar as fixtures.

## Integração com a personalização e pendências de produção

- A API integrada registra os dois serviços e usa `TryAddSingleton<TokenCredential>` para que a suíte possa fornecer uma credencial simulada. A recomendação chama `PerguntarAsync` com `contexto: null`. O provedor recebe somente o conteúdo minimizado preparado pela recomendação. O OpenAPI é gerado pelo backend integrado.
- O catálogo carece de uma ordem persistida independente do ID, um vínculo formal com as rotas do jogo e um mapa confiável de fases liberadas por perfil. Confirme esses pontos com o front-end antes de recomendar fases posteriores ou catálogos populados em outra ordem.
- O histórico permite sugerir variedade ou revisão. Ele é insuficiente para medir aprendizagem, adequação por idade, desempenho em uma tentativa ou dificuldades específicas de aprendizagem.
- O Foundry real não foi chamado. Antes de uma eventual liberação, valide o comportamento do provedor com dados sintéticos, a qualidade das sugestões, o tratamento do contexto educacional e o orçamento de IA em múltiplas instâncias. A configuração atual mantém a rota desabilitada fora de desenvolvimento.
