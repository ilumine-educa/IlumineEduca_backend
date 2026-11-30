# Catálogo do MVP Ilumine.Educa

O catálogo local reúne as duas trilhas que têm disciplina e fases definidas no front-end. São oito fases e uma atividade geral por fase. Encaixe divertido e Vamos Conversar também estão implementados, mas a associação obrigatória a uma fase depende de decisão do produto.

## Diagnóstico

| Fonte local | Evidência |
| --- | --- |
| Backend `integration/mvp` em `b7eda9b` | A worktree de entrega é `IlumineEduca_catalogo_mvp`, na branch `feature/catalogo-mvp`. A especificação OpenAPI de referência tem 27 operações. O contexto EF, a inicialização da API e o script de esquema careciam de população do catálogo. |
| `Ilumine_front`, `main` em `e678141`, com alterações locais | Referência escolhida para os jogos por conter as quatro implementações e o fluxo de integração com o backend. As definições da trilha e o jogo de formas estão versionados em `e678141`. A inspeção também considerou o estado local das páginas e da integração. |
| `Ilumine_front_DadosLocais`, `main` em `fd6d970` | Variante com as mesmas oito fases, progresso gravado no armazenamento local e jogo de comunicação. Serve de confirmação para os nomes e conteúdos das trilhas. |
| `ilumineEduca_front-end`, `main` em `495bc72` e `29559cf` | As duas cópias locais do repositório informado são anteriores ao front-end de referência. Em `29559cf`, os seis cartões tinham links sem páginas de jogo correspondentes. Pintando o mundo, O mestre mandou, Cores e formas e Peças e descobertas apareceram apenas nesses cartões. Os tempos sugeridos ali pertencem ao protótipo e não foram usados. |

Antes da aplicação, `IlumineEduca_Test` em `(localdb)\MSSQLLocalDB` tinha 4 disciplinas, 8 fases, 4 atividades gerais, 8 personalizadas e 18 registros de uso. As linhas gerais eram fixtures de regressão, com ID próprio, dificuldade `iniciante` e duração de cinco minutos. Nenhum nome, ID ou vínculo delas correspondia às duas trilhas do front-end.

## Catálogo e mapeamento da API

A base das rotas é `/escolher-jogo/{idResp}/{idKid}`. O número no caminho é a posição da fase no front-end. Os três IDs são os retornados no LocalDB e podem variar em outro ambiente. Na API, use `atividadeId` como chave da tentativa. Cada atividade representa a execução da fase completa, que pode conter vários desafios.

| Jogo | Caminho após a base | Fase | `disciplinaId` | `faseId` | `atividadeId` |
| --- | --- | --- | ---: | ---: | ---: |
| Monte a Palavra | `/trilha/portugues/1` | A casa | 6 | 13 | 17 |
| Monte a Palavra | `/trilha/portugues/2` | A bola | 6 | 14 | 18 |
| Monte a Palavra | `/trilha/portugues/3` | O pato | 6 | 15 | 19 |
| Monte a Palavra | `/trilha/portugues/4` | Três sílabas | 6 | 16 | 20 |
| Conte e Descubra | `/trilha/matematica/1` | De 1 a 3 | 5 | 9 | 13 |
| Conte e Descubra | `/trilha/matematica/2` | De 4 a 5 | 5 | 10 | 14 |
| Conte e Descubra | `/trilha/matematica/3` | De 6 a 8 | 5 | 11 | 15 |
| Conte e Descubra | `/trilha/matematica/4` | De 9 a 10 | 5 | 12 | 16 |
| Encaixe divertido | `/rapidos` | Três rodadas de associação de formas. Sem disciplina ou fase de trilha. | — | — | — |
| Vamos Conversar | `/comunicacao` | Composição livre de frases com figuras e áudio opcional. Sem disciplina, fase de trilha ou evento de conclusão definido. | — | — | — |

A fonte das trilhas é `src/lib/trilha/lessons.ts`, com execução pelo `LessonGame`. As unidades da trilha organizam a navegação. A habilidade cadastrada descreve a mecânica observada em cada jogo, ordenação de sílabas ou contagem de objetos. O esquema exige duração e dificuldade. `00:00:00` e `N/D` sinalizam campos ausentes na fonte. Os contadores obrigatórios de acertos e erros de fases novas começam em zero.

## Relacionamentos e população

- `Disciplina → Fase → Atividade → DadosUso` usa chaves estrangeiras e IDs gerados pelo banco. Os DTOs de atividade e histórico expõem os IDs da fase e da disciplina. O progresso usa esses vínculos para agregar tentativas concluídas por atividade, disciplina, fase e `nivelJogado`. O nível informado numa tentativa é um campo próprio do registro de uso.
- `Atividade.CriancaId` nulo indica atividade geral. Quando preenchido, a listagem por perfil exige a criança do responsável e inclui apenas as personalizadas do perfil solicitado. A consulta direta verifica o responsável da criança vinculada. A tentativa exige que a atividade seja geral ou do próprio perfil da tentativa. A API atual oferece leitura de atividades personalizadas.
- [IlumineEduca_CatalogoMvp.sql](IlumineEduca_CatalogoMvp.sql) usa a estrutura existente e uma transação serializável com bloqueio para execuções simultâneas. Reutiliza disciplina pelo nome, fase pela disciplina e nome, e atividade geral pela fase e nome. Aborta em caso de associação ambígua, grafia divergente, fases extras ou game existente fora da trilha. A prévia mostra pendências, IDs encontrados e metadados vigentes.
- O script insere somente registros ausentes e preserva metadados, atividades personalizadas e históricos existentes. Roda por comando explícito fora da API. O código C#, os contratos HTTP, o esquema e as migrations seguem na versão de referência.

## Resultados locais

| Medida | Antes | Após o catálogo | Após os testes HTTP |
| --- | ---: | ---: | ---: |
| Disciplinas | 4 | 6 | 6 |
| Fases | 8 | 16 | 16 |
| Atividades gerais | 4 | 12 | 12 |
| Atividades personalizadas | 8 | 8 | 10 |
| Registros de uso | 18 | 18 | 21 |

- Prévia inicial. 2 disciplinas, 8 fases e 8 atividades pendentes, zero inserções. Primeira aplicação. As 18 linhas previstas foram inseridas. A segunda aplicação e duas reaplicações concorrentes inseriram zero e devolveram o mesmo mapeamento.
- Preservação. O conteúdo das linhas anteriores de disciplina, fase, atividade e uso foi conferido por hash antes e depois da população. Os testes HTTP adicionaram 2 responsáveis, 3 perfis infantis, 2 atividades personalizadas e 3 tentativas fictícias. Duas das tentativas usaram atividades do novo catálogo.
- Guardas. Nome de banco, tipo de instância e modo inválidos foram recusados. Uma quantidade de fases divergente e uma atividade vinculada fora da trilha foram simuladas em transação e recusadas. O rollback preservou a associação original, inclusive a tentativa vinculada.
- Compilações .NET 10. Debug e Release aprovadas, ambas com zero avisos e zero erros.

### Verificações HTTP e de persistência

As 147 verificações incluem códigos HTTP, conteúdo das respostas e a conferência dos vínculos persistidos. A API de teste foi iniciada no loopback com o ambiente ASP.NET Core chamado `Production` e conectada ao LocalDB.

| Fluxo | Verificações | Resultado |
| --- | ---: | --- |
| Inicialização, autenticação, idade e Lume | 19 | Conexão local confirmada. Rotas protegidas retornaram 401 sem sessão. Cadastro sintético e login retornaram 201 e 200. Idades 4 e 14 foram aceitas e 3 e 15 recusadas. Lume retornou 404 com sessão no ambiente `Production`. |
| Catálogo | 68 | Os seis endpoints de listagem e detalhe validaram as duas disciplinas e as oito fases e atividades. As fases vieram na ordem esperada no banco local. IDs inexistentes retornaram 404 e `criancaId=0` retornou 400. |
| Atividades personalizadas | 23 | As atividades fictícias só apareceram no escopo do próprio perfil na listagem geral com `criancaId` e na listagem por fase. Consultas cruzadas entre os responsáveis retornaram 404. O perfil irmão ficou fora da listagem. |
| Dados de uso e progresso | 37 | Duas tentativas gerais e uma personalizada retornaram 201. Reenvios retornaram 200 com os mesmos IDs e uma alteração no mesmo intervalo retornou 409. A API devolveu IDs de atividade, fase e disciplina, histórico paginado e 315 segundos agregados em três tentativas, duas fases e duas disciplinas. Acesso cruzado retornou 404. Zero vínculos de uso órfãos. |

## Limitações e pendências

- A equipe precisa confirmar qual commit do front-end seguirá para o MVP. A cópia usada na validação das rotas tem alterações locais e o histórico do repositório informado é anterior.
- A equipe precisa definir disciplina e fase para Encaixe divertido e Vamos Conversar caso devam aparecer no catálogo da API. O critério de conclusão de Vamos Conversar também precisa ser definido antes de registrar uma tentativa desse jogo.
- No front-end de integração, `loadTrail` sempre retorna zero fases concluídas. A primeira fase de cada trilha é acessível e as demais têm conteúdo implementado, mas ficam bloqueadas nesse fluxo. O front-end ainda precisa consultar o catálogo e o progresso e enviar tentativas com os IDs do ambiente. A validação de uso foi feita diretamente pela API.
- Consumidores devem identificar uma atividade por ID ou pelo par fase e nome, já que o mesmo nome de jogo aparece nas quatro fases da trilha. As posições e os IDs de fase podem divergir em um banco com população parcial preexistente. A prévia gera o mapa que deve ser usado no ambiente de destino.
- A duração zero e `N/D` podem aparecer nas respostas. Cabe à equipe definir como exibir campos sem valor e fornecer valores aprovados se forem necessários. Registros antigos de disciplinas, fases ou jogos com outros nomes ficam visíveis nas rotas atuais. A equipe deve comparar a prévia com o inventário do ambiente de destino para identificar esses casos.

## Aplicação posterior em produção

Procedimento preparado para execução futura pelo operador autorizado. O DACPAC cria o esquema. O script do catálogo insere os dados iniciais. Sua opção `LocalDB=0` exige Azure SQL Database e confere o nome do banco na conexão ativa. A execução foi validada em LocalDB. A compatibilidade com Azure SQL foi revisada no código.

1. Confirme o commit do front-end e o conjunto de atividades que seguirá para o MVP. Use o cliente `sqlcmd` em uma sessão nova, com as opções de autenticação aprovadas para o ambiente. Confirme pela conexão ativa se o servidor, o banco e o esquema correspondem ao destino pretendido.
2. Na pasta do backend, preencha `$servidor`, `$banco` e `$autenticacao` com o destino autorizado e as opções de autenticação do ambiente. Execute primeiro a prévia.

   ```powershell
   sqlcmd -S $servidor -d $banco @autenticacao -b -f 65001 -i Database\IlumineEduca_CatalogoMvp.sql -v "BancoEsperado=$banco" "LocalDB=0" "Aplicar=0"
   ```

3. Compare o resultado com o inventário do destino. Confira vínculos, IDs existentes, nomes alternativos, descrições, níveis e duração. Encaminhe divergências e ambiguidades para decisão humana com atenção ao histórico ligado aos IDs. Confira o plano de recuperação do banco antes da gravação.
4. Após revisar a prévia, execute o mesmo comando com `Aplicar=1`. Registre as contagens e o mapa emitido. O script desfaz a transação se uma validação ou gravação falhar.
5. Execute a prévia novamente e confirme zero pendências. Valide `GET /api/disciplina`, `GET /api/disciplina/{id}/fases` e `GET /api/atividade/fase/{id}` com o mapa do destino. Confirme que os IDs preexistentes continuam resolvendo para as mesmas atividades e relacionamentos.

Para reproduzir a prévia local na worktree integrada, use o banco isolado já preparado com `LocalDB=1` e `Aplicar=0`. O script também aceita o banco anterior `IlumineEduca_Test` e nomes com o prefixo `IlumineEduca_Integration_Test_` seguido por 32 caracteres hexadecimais minúsculos.

```powershell
sqlcmd -S '(localdb)\MSSQLLocalDB' -E -d IlumineEduca_Integration_Test -b -f 65001 -i Database\IlumineEduca_CatalogoMvp.sql -v BancoEsperado=IlumineEduca_Integration_Test LocalDB=1 Aplicar=0
```
