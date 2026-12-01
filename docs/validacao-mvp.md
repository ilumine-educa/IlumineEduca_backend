# Validação do MVP Ilumine.Educa

Branch `feature/ia-finalizacao`, base `2d7bb71`. Referência de validação: etapas 1–3 concluídas em ambiente local e simulado. Apresentação prevista para 02/12/2026.

## Resultado das suítes

| Suíte | Arquivo | Verificações | Resultado |
| --- | --- | --- | --- |
| IA simulada — Lume e recomendação | `Tests/Recomendacao/Program.cs` | 77 | APROVADO |
| Catálogo, dados de uso e progresso | `Tests/CatalogoDadosUso/Program.cs` | 82 | APROVADO |
| **Total** | | **159** | **APROVADO** |

As suítes usam SQL Server LocalDB, dados fictícios e provedor HTTP simulado em loopback. Nenhuma chamada real ao Foundry foi realizada nesta validação. Nenhum acesso ao banco Azure foi realizado.

## Consolidação em Release — 30/11/2026

- A cópia de validação combina as alterações locais da branch de entrega com o kit do commit `a5c7de1`. Os conjuntos de arquivos são disjuntos. O OpenAPI local e o do commit-base têm 21 caminhos e 37 schemas.
- Backend e projetos de teste compilados em Release com zero erros. Permaneceram três avisos de nulidade no código de testes de catálogo. A auditoria NuGet de dependências diretas e transitivas foi concluída sem avisos de vulnerabilidade e sem `NU1900`.
- A suíte de catálogo foi repetida porque depende do SQL atualizado pelo kit. As 82 verificações passaram e o banco temporário foi excluído. O ensaio HTTPS do kit também passou com a conta fictícia local, incluindo CORS, acessibilidade, termos, catálogo, reenvio idempotente, histórico e progresso.
- O roteiro `--demo` mostrou o Lume simulado nas quatro faixas etárias e as origens `ia` e `regras`. As 77 verificações da suíte completa de IA são o resultado da execução anterior.
- O pacote local de publicação foi gerado e conferido. A comunicação com o frontend publicado e o ensaio pelo navegador na máquina da apresentação continuam pendentes.

## Funcionalidades validadas por simulação

### Autenticação e perfis

- Cadastro de responsável com e-mail único, senha com hash e retorno de ID: OK.
- Login com JWT de 1 hora, issuer `IlumineEduca`, audience `IlumineEducaFrontend`: OK.
- Faixa etária de 4 a 14 anos (inclusive) validada nos limites exatos: OK.
- Acesso cruzado entre responsáveis retorna 404 indistinguível de inexistente: OK.
- JWT ausente, inválido ou sem `sub` numérico retorna 401: OK.

### Catálogo MVP

O catálogo é inserido pelo script `Database/IlumineEduca_CatalogoMvp.sql` em um banco vazio. Os IDs são gerados pelo banco e variam entre ambientes. O frontend deve sempre obter IDs dinamicamente pelas rotas de catálogo.

| Disciplina | Fases | Jogo | Habilidade |
| --- | --- | --- | --- |
| Matemática | De 1 a 3 · De 4 a 5 · De 6 a 8 · De 9 a 10 | Conte e Descubra | Contagem de objetos |
| Português | A casa · A bola · O pato · Três sílabas | Monte a Palavra | Ordenação de sílabas |

- Duas disciplinas, 8 fases e 8 atividades gerais (1 por fase): OK.
- Fases ordenadas por ID crescente dentro de cada disciplina: OK.
- Cada atividade geral tem `criancaId = null` e vínculo correto com disciplina e fase: OK.
- Disciplina/fase/atividade inexistente retorna 404: OK.

### Dados de uso, idempotência e histórico

- `POST /api/crianca/{id}/dados-uso` retorna **201** na criação: OK.
- Reenvio idêntico (mesmo `atividadeId`, `inicioAtividade`, `fimAtividade`, `nivelJogado`, `quantidadeFasesDesbloqueadas`, `pausas`) retorna **200** com o mesmo ID: OK.
- Reenvio com mesmo intervalo mas dados diferentes retorna **409**: OK.
- Ausência de duplicatas confirmada diretamente no banco: OK.
- Histórico paginado ordenado por `fimAtividade` decrescente, com `temMais`: OK.
- `tamanhoPagina` fora de [1, 100] retorna 400: OK.
- Acesso cruzado no histórico retorna 404: OK.

### Progresso

- `atividadesConcluidas` lista atividades com ao menos uma tentativa válida: OK.
- `porDisciplina` e `porFase` agregam tentativas e tempo em segundos: OK.
- Reenvio idêntico não altera contagens de progresso: OK.
- Acesso cruzado no progresso retorna 404: OK.

### Lume — `POST /api/ia/perguntar`

Validado com provedor simulado. Comportamento real com o Foundry validado em ensaio anterior (ver `docs/ia-finalizacao.md`).

- Personalização por faixa etária (4 perfis), interesse e preferências de apresentação: OK.
- Contexto mínimo: sem nomes, datas, IDs persistidos ou diagnósticos: OK.
- `store: false`, `stream: false`, `max_output_tokens: 400`, `tool_choice: none` em todas as requisições: OK.
- Conta não autorizada retorna 404 antes de consultar o provedor: OK.
- Perfil de outro responsável retorna 404 antes de consultar o provedor: OK.
- Conteúdo bloqueado, recusa, guardrail e filtro parcial retornam 400 com mensagem segura: OK.
- 429 remoto retorna 502 com mensagem: OK.
- Orçamento esgotado retorna 503: OK.
- Foundry desabilitado retorna 503: OK.
- IA desabilitada (padrão) retorna 404 em ambos os ambientes: OK.

### Recomendação — `POST /api/ia/recomendar-atividade`

- Seleção pelo provedor simulado com origem `ia`, todos os campos mapeados: OK.
- Fallback determinístico com origem `regras` em todos os cenários de falha: OK.
- Referências temporárias (GUIDs) distintas por requisição: OK.
- Contexto minimizado enviado ao provedor: sem texto do catálogo, IDs persistidos ou dados pessoais: OK.
- `nivelDificuldade` N/D retornado como `null`: OK.
- Justificativa calculada localmente pelo backend: OK.
- Revalidação de catálogo após seleção remota: OK.
- Progresso inalterado após recomendações: OK.
- 204 quando não há candidatas elegíveis (sem chamar o provedor): OK.
- Rate limiting compartilhado entre Lume e recomendação: OK.
- Diagnóstico técnico evento 4101 com todos os campos e motivos: OK.

Cenários de fallback validados por simulação:

| Motivo | Etapa | Verificação |
| --- | --- | --- |
| `ProvedorDesabilitado` | `Preparacao` | OK |
| `OrcamentoEsgotado` | `Orcamento` | OK |
| `TempoLimite` (cabeçalhos) | `AguardandoCabecalhos` | OK |
| `TempoLimite` (corpo) | `LeituraResposta` | OK |
| `FalhaCredencial` | `Credencial` | OK |
| `JsonRespostaInvalido` | `InterpretacaoResposta` | OK |
| `RespostaIncompleta` | `InterpretacaoResposta` | OK |
| `LimiteTokensSaida` | `InterpretacaoResposta` | OK |
| `RespostaSemTexto` | `InterpretacaoResposta` | OK |
| `ConteudoBloqueado` | `InterpretacaoResposta` | OK |
| `RespostaAcimaDoLimite` | `LeituraResposta` | OK |
| `HttpRemoto` | `InterpretacaoResposta` | OK |
| `JsonSelecaoInvalido` | `InterpretacaoSelecao` | OK |
| `FormatoSelecaoInvalido` | `InterpretacaoSelecao` | OK |
| `ReferenciaInvalida` | `ValidacaoReferencia` | OK |
| `AtividadePerdeuElegibilidade` | `RevalidacaoCatalogo` | OK |
| `CancelamentoCliente` | `AguardandoCabecalhos` | OK |

## Limitações dos testes simulados

Os cenários abaixo dependem de testes reais com o Foundry e estão pendentes de execução autorizada.

| Comportamento | Status |
| --- | --- |
| Seleção de atividade aceita pelo Foundry real (`origemRecomendacao: ia`) | PENDENTE — último ensaio retornou `regras`/`TempoLimite`; causa não determinada |
| Latência de resposta do Foundry em Spain Central | PENDENTE — 16,7 s de espera nos cabeçalhos no último ensaio com prazo de 25 s |
| Adequação das respostas do Lume às quatro faixas etárias em PT-BR | PENDENTE — validado em ensaio anterior apenas para a pergunta de contagem |
| Comportamento de segurança para frases preocupantes em PT-BR | PENDENTE — confirmado em caso único fictício no ensaio anterior |
| Telemetria e monitoramento de abuso no Foundry | PENDENTE — requer acesso ao portal Azure |
| Identidade gerenciada do App Service com o endpoint do Foundry | PENDENTE — requer deploy autorizado |
| Acesso por conta de demonstração no banco Azure (IlumineEducaDTB) | PENDENTE — requer autorização e conta fictícia configurada |

## Endpoints para o frontend

Todos os endpoints requerem `Authorization: Bearer <token>`, exceto cadastro e login.

### Autenticação

```
POST /api/responsavel/cadastro    Cadastrar responsável
POST /api/auth/login              Login — retorna {"token": "..."}
GET  /api/auth/me                 ID do responsável autenticado
GET  /api/responsavel/perfil      Perfil completo do responsável
PUT  /api/responsavel/perfil      Atualizar perfil
```

### Perfis infantis

```
POST   /api/crianca               Cadastrar (faixa 4–14 anos) → 201
GET    /api/crianca               Listar perfis do responsável
GET    /api/crianca/{id}          Consultar perfil
PUT    /api/crianca/{id}          Atualizar perfil
DELETE /api/crianca/{id}          Excluir (sem dependências) → 204, 409 se tiver dados
```

### Catálogo

Os IDs variam por ambiente. Obtenha-os dinamicamente antes de usar em outros endpoints.

```
GET /api/disciplina                          Lista disciplinas (quantidadeFases informado)
GET /api/disciplina/{id}                     Detalhe da disciplina
GET /api/disciplina/{disciplinaId}/fases     Fases da disciplina, ordenadas por ID crescente
GET /api/fase/{id}                           Detalhe da fase
GET /api/atividade                           Catálogo geral (?criancaId=N inclui atividades do perfil)
GET /api/atividade/fase/{faseId}             Atividades de uma fase
GET /api/atividade/{id}                      Detalhe da atividade
```

Campos da atividade: `id`, `faseId`, `disciplinaId`, `criancaId` (null = geral), `nome`, `habilidade`, `descricao`, `duracaoMinutos`, `nivelDificuldade` (`"N/D"` quando ausente).

### Dados de uso

```
POST /api/crianca/{id}/dados-uso    Registrar tentativa concluída
GET  /api/crianca/{id}/dados-uso    Histórico paginado (?pagina=1&tamanhoPagina=50)
GET  /api/crianca/{id}/progresso    Progresso agregado por disciplina, fase e nível
```

**POST — corpo:**
```json
{
  "atividadeId": 1,
  "nivelJogado": "fase1",
  "quantidadeFasesDesbloqueadas": 1,
  "inicioAtividade": "2026-11-30T10:00:00+00:00",
  "fimAtividade":   "2026-11-30T10:05:00+00:00",
  "pausas": "00:00:00"
}
```

O primeiro envio retorna **201** e o reenvio idêntico retorna **200**, com o mesmo ID em `DadosUsoRespostaDTO`. Para o mesmo perfil, a API usa `atividadeId`, `inicioAtividade` e `fimAtividade` para localizar a tentativa. Se os demais campos divergirem, retorna **409**. Informe `inicioAtividade` e `fimAtividade` com fuso horário.

**Progresso — campos relevantes:**
- `atividadesConcluidas`: array de `{atividadeId, nome, faseId, disciplinaId}` — uma entrada por atividade com ao menos uma tentativa válida. Use para verificar conclusão no frontend.
- `resumo.tentativasConcluidas`, `resumo.atividadesConcluidas`, `resumo.tempoUsoTotalSegundos`: totais gerais.
- `porDisciplina[].resumo`, `porFase[].resumo`: subtotais por disciplina e fase.

### Inteligência artificial (somente contas autorizadas)

As duas rotas requerem habilitação explícita no App Service (`IA__Enabled=true`, `IA__AllowedResponsavelIds`). Em ambiente de demonstração restrito, a conta deve estar na lista autorizada. As cotas são compartilhadas: 5 req/min por responsável e 100 req/24h por processo.

```
POST /api/ia/perguntar              Pergunta ao Lume
POST /api/ia/recomendar-atividade   Recomendação adaptativa de atividade
```

**POST /api/ia/perguntar — corpo:**
```json
{ "mensagem": "Como contar até 5?", "criancaId": 1 }
```
`criancaId` é opcional. Com ele, o Lume adapta a linguagem à faixa etária e ao histórico do perfil. Sem ele, responde sem personalização. Resposta: `{"resposta": "..."}`. Em erro: `{"mensagem": "..."}`.

Códigos HTTP: 200 (OK) · 400 (entrada inválida ou conteúdo bloqueado) · 401 · 404 (IA indisponível neste ambiente, criança inexistente ou de outro responsável) · 429 (cota esgotada) · 503 (Foundry indisponível ou orçamento esgotado) · 502/504 (falha de comunicação com o Foundry).

**POST /api/ia/recomendar-atividade — corpo:**
```json
{ "criancaId": 1, "disciplinaId": 2 }
```
`disciplinaId` é opcional. Sem ele, considera todas as disciplinas. Resposta 200:
```json
{
  "atividadeId": 3,
  "faseId": 1,
  "disciplinaId": 2,
  "nomeAtividade": "Conte e Descubra",
  "nivelDificuldade": null,
  "justificativa": "Experimente uma atividade para começar a praticar esta disciplina.",
  "origemRecomendacao": "regras"
}
```
`origemRecomendacao` é `"ia"` (seleção do Foundry validada pelo backend) ou `"regras"` (algoritmo determinístico). `nivelDificuldade` é `null` quando o catálogo registra `"N/D"`. A criança continua podendo escolher atividades manualmente.

Codes: 200 · 204 (sem candidatas elegíveis) · 400 · 401 · 404 (IA indisponível, criança inexistente ou de outro responsável) · 415 · 429 · 500.

## Plano de integração das branches e publicação

### Estado das branches

| Branch | Commit | Situação |
| --- | --- | --- |
| `feature/ia-finalizacao` | `2d7bb71` + alterações locais | Branch de entrega. 159 verificações aprovadas. |
| `integration/mvp` | `a5c7de1` | Inclui kit de implantação (scripts, guia, SQL de demo). Sem código C# novo além do commit-base. |
| `feature/catalogo-mvp` | `6c60b9b` | Merged em `integration/mvp`. Sem código pendente. |
| `feature/hardening-mvp` | `66fdcab` | Merged na base da branch atual. Sem pendências. |
| `codex/mvp-backend` | `0f75f16` | Worktree de trabalho do Codex. Verificar antes de descartar. |

### Passos necessários antes de publicar

1. **Autorização de merge.** Integrar as alterações locais de `feature/ia-finalizacao` em `integration/mvp` ou diretamente em `main`, mediante revisão e aprovação do responsável.
2. **Banco Azure (IlumineEducaDTB).** Com autorização, confirmar o banco conectado e conferir as duas disciplinas, oito fases e oito atividades gerais com seus vínculos. Usar a prévia `Aplicar=0` para comparar o catálogo quando necessário. Qualquer escrita depende de uma necessidade comprovada e de autorização específica. Veja as seções 5 e 6 de [GuiaImplantacao.md](GuiaImplantacao.md).
3. **Configuração do App Service.** Verificar `ConnectionStrings__DefaultConnection` apontando para `IlumineEducaDTB`, `Jwt__Key` com chave de produção (Base64, ≥ 32 bytes), `Cors__AllowedOrigins` com a origem Vercel e `TermosDeUso__Versao`/`TermosDeUso__Validade` com os valores oficiais. Habilitar a IA para demonstração em ambiente restrito com dados fictícios e autorização específica, conforme [a configuração da demonstração](ia-finalizacao.md#configuração-da-api-e-do-app-service).
4. **Identidade gerenciada.** Confirmar que o App Service tem identidade gerenciada atribuída pelo sistema e acesso de invocação ao agente Lume no Foundry (RBAC no escopo do agente ou do projeto).
5. **Conta fictícia de demonstração.** Com autorização para o ambiente de demonstração, identificar ou cadastrar uma conta fictícia e incluir seu ID em `IA__AllowedResponsavelIds` antes de habilitar a IA.
6. **Validação pós-deploy.** Seguir o roteiro da seção 4 do guia de implantação: `GET /api/status`, login de conta fictícia, catálogo, registro de tentativa, histórico e progresso. Para IA: pergunta simples e recomendação com conta autorizada.
7. **Teste real com Foundry.** Com autorização de consumo, fazer uma pergunta ao Lume e pedir uma recomendação com a conta fictícia permitida. Conferir `origemRecomendacao` e o evento `4101` em caso de fallback.

### Avisos de compilação (5 ativos)

| Aviso | Localização | Relevância |
| --- | --- | --- |
| `NU1900` (×2 na execução anterior) | Projeto backend e projeto de testes | A fonte de auditoria estava inacessível na execução anterior. A consulta oficial foi concluída na consolidação em Release. |
| `CS8602` (×2) | `Tests/CatalogoDadosUso/Program.cs` linhas 412 e 448 | Desreferência de `JsonNode?` após `Verificar(...)` que lança exceção se nulo. Não alcançável em runtime. Aceitável em código de testes com JSON dinâmico. |
| `CS8604` (×1) | `Tests/CatalogoDadosUso/Program.cs` linha 459 | Argumento possivelmente nulo em `Select` sobre `JsonArray?` já verificado. Mesmo padrão da suíte `Recomendacao.Integracao` (sem supressão explícita). Aceitável. |

Os três `CS86xx` estão no código de testes e apontam verificações de nulidade que o compilador não reconhece. `NU1900` indica que a auditoria não conseguiu obter dados de vulnerabilidade. O resultado da auditoria depende de uma consulta bem-sucedida à fonte do NuGet.

## Pendências antes de 02/12/2026

| Pendência | Prioridade | Responsável |
| --- | --- | --- |
| Validar catálogo no banco Azure (IlumineEducaDTB) | Alta | Operador autorizado |
| Configurar conta fictícia e habilitar IA no App Service | Alta | Operador autorizado |
| Confirmar identidade gerenciada App Service → Foundry | Alta | Operador autorizado |
| Testar recomendação real com Foundry (latência pendente) | Média | Equipe técnica |
| Merge e deploy de `feature/ia-finalizacao` | Alta | Responsável pelo release |
| Ensaio offline no computador da apresentação | Alta | Equipe de apresentação |
| Confirmar versão implantada no App Service | Alta | Equipe técnica |
| Validar `GET /api/disciplina` no ambiente publicado | Alta | Equipe técnica |
