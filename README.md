<div align="center">

# Ilumine.Educa — Backend

**API educacional para uma aprendizagem mais acessível e inclusiva.**

![C#](https://img.shields.io/badge/C%23-512BD4?style=flat-square&logo=dotnet&logoColor=white)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?style=flat-square&logo=dotnet)
![ASP.NET Core](https://img.shields.io/badge/ASP.NET_Core-Web_API-512BD4?style=flat-square)
![EF Core](https://img.shields.io/badge/Entity_Framework-Core-512BD4?style=flat-square)
![SQL Server](https://img.shields.io/badge/SQL_Server-Database-BD2025?style=flat-square)
![Azure](https://img.shields.io/badge/Microsoft_Azure-Cloud-0078D4?style=flat-square)
![JWT](https://img.shields.io/badge/JWT-Authentication-333333?style=flat-square)

[Sobre](#sobre-o-projeto) · [Arquitetura](#arquitetura) · [API](#documentação-da-api) · [Execução local](#execução-local) · [Segurança](#segurança)

</div>

> **Nota de documentação:** esta versão foi elaborada a partir do histórico de desenvolvimento e das informações fornecidas pela equipe. A branch `main` não pôde ser inspecionada nesta elaboração. Os detalhes assinalados como pendentes devem ser conferidos no código antes da publicação definitiva.

## Sobre o projeto

O **Ilumine.Educa** é uma plataforma educacional desenvolvida como projeto de conclusão do Instituto PROA, destinada a auxiliar a aprendizagem de crianças neurodivergentes de **4 a 14 anos**, especialmente aquelas com Transtorno do Espectro Autista (TEA), Transtorno do Déficit de Atenção e Hiperatividade (TDAH) ou Transtorno Específico da Aprendizagem (TEAp).

A proposta combina atividades lúdicas nas áreas de português, matemática, lógica e comunicação, recursos de acessibilidade e acompanhamento educacional, além de funcionalidades de inteligência artificial voltadas ao apoio à aprendizagem e à alfabetização.

A plataforma possui finalidade educacional. Não realiza diagnóstico clínico nem substitui o acompanhamento de profissionais da educação ou da saúde.

## Objetivo do backend

Este repositório concentra a API responsável pelo processamento das requisições, aplicação das regras de negócio, autenticação, persistência de dados e integração com serviços externos. O frontend atua como consumidor independente da API.

## Índice

- [Funcionalidades](#funcionalidades)
- [Tecnologias](#tecnologias)
- [Arquitetura](#arquitetura)
- [Estrutura do projeto](#estrutura-do-projeto)
- [Banco de dados](#banco-de-dados)
- [Inteligência artificial](#inteligência-artificial)
- [Documentação da API](#documentação-da-api)
- [Segurança](#segurança)
- [Execução local](#execução-local)
- [Testes e qualidade](#testes-e-qualidade)
- [Implantação](#implantação)
- [Documentação complementar](#documentação-complementar)
- [Limitações e evoluções](#limitações-e-evoluções)
- [Contribuição](#contribuição)
- [Autoria e licença](#autoria-e-licença)

## Funcionalidades

### Fluxos registrados durante o desenvolvimento

- Cadastro de responsáveis e autenticação por JWT.
- Criação e consulta de perfis infantis vinculados ao responsável.
- Validação da faixa etária de 4 a 14 anos, inclusive.
- Configurações individuais de acessibilidade.
- Verificação de disponibilidade da API e conectividade com o banco de dados.

### Escopo adicional relatado pela equipe

Os recursos abaixo fazem parte do escopo informado e precisam ser confrontados com a versão atual da API para confirmar seus contratos, disponibilidade e restrições:

- Gerenciamento de termos de uso e catálogo de disciplinas, fases e atividades.
- Registro de utilização, histórico e acompanhamento do progresso educacional.
- Idempotência dos registros de atividades e isolamento entre contas.
- Assistente educacional Lume e recomendações inteligentes de atividades.
- Recomendações alternativas baseadas em regras.

## Tecnologias

| Tecnologia | Finalidade |
| --- | --- |
| C# e .NET 10 | Linguagem e plataforma de execução |
| ASP.NET Core Web API | API HTTP e processamento de requisições |
| Entity Framework Core | Mapeamento objeto-relacional e acesso a dados |
| Microsoft SQL Server | Persistência relacional |
| SQL Server LocalDB | Ambiente local de desenvolvimento e testes |
| Azure SQL Database | Banco de dados em nuvem |
| Azure App Service | Hospedagem da API |
| JWT | Autenticação baseada em tokens |
| OpenAPI | Descrição dos contratos HTTP |
| Git e GitHub | Controle de versão e colaboração |

Microsoft Foundry, Azure Managed Identity, GitHub Actions e scripts PowerShell também foram relatados no escopo técnico. As dependências, versões e configurações efetivas desses componentes devem ser verificadas nos arquivos do repositório.

## Arquitetura

A organização conhecida utiliza controllers, serviços, DTOs e modelos associados ao Entity Framework Core. A separação permite distinguir a interface HTTP, as regras de negócio e a persistência dos dados.

O diagrama abaixo representa a arquitetura conceitual relatada; não implica que todos os controllers utilizem a mesma camada de serviços.

```mermaid
flowchart LR
    Client[Cliente HTTP] -->|HTTPS / JSON| API[ASP.NET Core Web API]
    subgraph Backend
        API --> Controllers[Controllers]
        Controllers --> Services[Services]
        Services --> EF[Entity Framework Core]
    end
    EF --> DB[(SQL Server / Azure SQL)]
    Services -. Integração de IA relatada .-> AI[Microsoft Foundry]
```

| Componente | Responsabilidade |
| --- | --- |
| Controllers | Receber requisições, aplicar regras de acesso e retornar respostas HTTP |
| Services | Organizar operações e regras de negócio |
| DTOs | Representar dados de entrada e saída da API |
| Models | Representar as entidades persistidas |
| DbContext | Configurar o mapeamento relacional e o acesso a dados |
| Program.cs | Configurar serviços, dependências e pipeline HTTP |

Não se atribui ao projeto um padrão como Clean Architecture, DDD ou microsserviços sem evidência no código.

## Estrutura do projeto

Os seguintes componentes foram identificados no histórico de desenvolvimento. A listagem representa componentes conhecidos, não uma reprodução da árvore atual da branch `main`:

```text
IlumineEduca_backend/
├── Program.cs
├── Controllers/
│   ├── AuthController.cs
│   ├── CriancaController.cs
│   ├── ResponsavelController.cs
│   └── StatusController.cs
├── Models/
├── DTOs/             # CadastroResponsavelDTO.cs
├── Services/         # ResponsavelService.cs
└── ...               # Demais arquivos a conferir
```

O contexto `IlumineEducaContext` é responsável pela integração com o banco de dados. O caminho exato do contexto, dos projetos de teste, scripts SQL e workflows deve ser conferido no repositório.

## Banco de dados

O backend utiliza Microsoft SQL Server integrado ao Entity Framework Core. Durante o desenvolvimento, foram utilizados SQL Server LocalDB para testes isolados e Azure SQL Database para a implantação em nuvem.

### Entidades conhecidas

| Entidade | Finalidade |
| --- | --- |
| `Responsavel` | Conta do responsável pela criança |
| `Crianca` | Perfil infantil vinculado a um responsável |
| `Acessibilidade` | Preferências de acessibilidade do perfil |
| `Disciplina` | Organização dos conteúdos educacionais |
| `Fase` | Organização das etapas das atividades |
| `Atividade` | Representação das atividades educacionais |
| `DadosUso` | Dados de utilização da plataforma |
| `TermoDeUso` | Registros relacionados aos termos de uso |

### Relacionamentos conhecidos

```mermaid
erDiagram
    RESPONSAVEL ||--o{ CRIANCA : possui
    RESPONSAVEL ||--o{ TERMO_DE_USO : relaciona
    CRIANCA ||--o{ ACESSIBILIDADE : configura
```

O diagrama representa as relações observadas no histórico das classes geradas pelo EF Core, incluindo coleções de acessibilidade. A cardinalidade definitiva, as restrições de unicidade, as chaves estrangeiras e as demais relações do catálogo devem ser validadas no esquema SQL e no `IlumineEducaContext` atualizado.

## Inteligência artificial

### Lume

O **Lume** é o assistente educacional proposto para apoiar a experiência de aprendizagem. A integração relatada utiliza modelos disponibilizados pelo Microsoft Foundry, sem pressupor treinamento de um modelo próprio.

### Recomendações de atividades

O fluxo funcional informado considera o contexto educacional para sugerir atividades, validar as recomendações em relação ao catálogo e utilizar uma alternativa baseada em regras quando a integração com IA estiver indisponível.

```mermaid
flowchart TD
    A[Solicitação de recomendação] --> B[Contexto educacional e catálogo]
    B --> C[Provedor de IA]
    C --> D{Recomendação válida?}
    D -->|Sim| E[Retornar atividade]
    D -->|Não ou indisponibilidade| F[Fallback baseado em regras]
    F --> E
```

Este diagrama descreve o fluxo funcional relatado, não uma auditoria da implementação.

Antes de disponibilizar a documentação definitiva, devem ser confirmados os mecanismos de autorização, os limites de requisições, a configuração de timeout, o tratamento de erros, o controle de chamadas e a minimização de dados enviados ao provedor. Não se presume acesso irrestrito à IA: funcionalidades de demonstração podem estar limitadas a contas autorizadas.

## Documentação da API

### Endereços informados

- [API publicada](https://ilumine-educa-api-f9cyewdcaaedhjfz.spaincentral-01.azurewebsites.net/)
- [Verificação de disponibilidade](https://ilumine-educa-api-f9cyewdcaaedhjfz.spaincentral-01.azurewebsites.net/api/status)

A disponibilidade atual desses endereços não foi testada nesta elaboração.

### Endpoints registrados em testes anteriores

| Método | Rota | Descrição | Autenticação | Resultado anteriormente observado |
| --- | --- | --- | --- | --- |
| `GET` | `/api/status` | Consultar disponibilidade da API | A confirmar | — |
| `GET` | `/api/database/teste` | Verificar conectividade com o banco | A confirmar | Conexão positiva |
| `POST` | `/api/responsavel/cadastro` | Cadastrar responsável | Não | `200` |
| `POST` | `/api/auth/login` | Autenticar responsável | Não | `200` |
| `GET` | `/api/auth/me` | Consultar usuário autenticado | Bearer JWT | `200` |
| `POST` | `/api/crianca` | Criar perfil infantil | Bearer JWT | `200` |
| `GET` | `/api/crianca` | Listar perfis infantis | Bearer JWT | `200` |
| `PUT` | `/api/crianca/{id}/acessibilidade` | Atualizar acessibilidade | Bearer JWT | `200` |

Os códigos acima são registros históricos, não uma especificação exaustiva do comportamento atual. Os endpoints de catálogo, termos de uso, utilização, histórico, progresso, Lume e recomendação devem ser extraídos da especificação OpenAPI e dos controllers atualizados, evitando rotas inventadas.

### Autenticação

As rotas protegidas utilizam o token recebido no login como credencial Bearer:

```http
Authorization: Bearer <TOKEN_JWT>
Content-Type: application/json
```

### Cadastro de perfil infantil

Exemplo ilustrativo baseado nos campos anteriormente utilizados em testes. Enviar para `POST /api/crianca` com um token válido, exclusivamente em ambiente local de testes:

```json
{
  "nomeCompleto": "Perfil Fictício",
  "dataNascimento": "2018-06-15",
  "gosto": "Animais",
  "tempoIntervalo": 10
}
```

O tipo, unidade e obrigatoriedade de `tempoIntervalo`, além das validações dos demais campos, precisam ser conferidos no DTO atual.

### Configurações de acessibilidade

Exemplo ilustrativo para `PUT /api/crianca/{id}/acessibilidade`:

```json
{
  "fonteAmpliada": true,
  "darkMode": false,
  "coresQuentes": false,
  "audio": true
}
```

### Códigos HTTP

| Código | Significado geral |
| --- | --- |
| `200 OK` | Operação concluída com sucesso |
| `400 Bad Request` | Requisição inválida |
| `401 Unauthorized` | Credenciais ausentes ou inválidas |
| `403 Forbidden` | Acesso não autorizado ao recurso |
| `404 Not Found` | Recurso ou rota não encontrado |
| `415 Unsupported Media Type` | Formato de conteúdo não aceito |
| `429 Too Many Requests` | Limite de requisições atingido, quando aplicável |
| `500 Internal Server Error` | Erro interno do servidor |

A tabela apresenta semântica HTTP geral. A ocorrência de cada código por endpoint deve ser validada nos contratos reais.

## Segurança

Como a plataforma lida com informações relacionadas ao público infantil, a proteção dos dados e a autorização dos recursos são requisitos centrais.

O histórico do projeto registra autenticação JWT e operações de perfil infantil associadas ao responsável. A revisão técnica deve verificar se o isolamento é aplicado a todas as operações, incluindo consulta, alteração, histórico e recomendação.

Pontos de revisão para a versão definitiva:

- Algoritmo de armazenamento de senhas e política de credenciais.
- Validação e expiração de tokens JWT.
- Autorização por recurso e isolamento de dados entre responsáveis.
- CORS, HTTPS e limitação de requisições.
- Configuração segura de segredos e identidade gerenciada no Azure.
- Controle de acesso à IA, minimização de dados e tratamento de erros.

Credenciais reais, tokens, chaves de assinatura e strings de conexão não devem ser versionados. Utilize User Secrets em desenvolvimento e mecanismos seguros de configuração no ambiente de produção. Esta documentação não declara conformidade integral com a LGPD nem certificação de segurança.

## Execução local

### Pré-requisitos

- SDK do .NET 10.
- Git.
- SQL Server LocalDB em Windows ou uma instância SQL Server exclusiva para desenvolvimento.
- Visual Studio ou outro editor compatível com C#.

### 1. Clonar o repositório

```powershell
git clone --branch main https://github.com/ilumine-educa/IlumineEduca_backend.git
cd IlumineEduca_backend
```

### 2. Identificar a solution e o projeto Web API

```powershell
Get-ChildItem -Recurse -Include *.sln,*.slnx,*.csproj
```

A partir da pasta que contém a solution, restaurar as dependências e compilar:

```powershell
dotnet restore
dotnet build --no-restore
```

Caso existam múltiplas solutions ou projetos, informe o caminho correspondente aos comandos.

### 3. Configurar o ambiente local

No PowerShell, configure o ambiente de desenvolvimento:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
```

Na pasta do projeto Web API, utilize User Secrets, quando configurado no projeto:

```powershell
dotnet user-secrets list
```

Configure as chaves efetivamente lidas pelo `Program.cs` e pelas classes de configuração, sem copiar valores de produção. Exemplo de string de conexão exclusivamente local:

```text
Server=(localdb)\MSSQLLocalDB;Database=IlumineEduca_Test;Trusted_Connection=True;
```

O nome da chave de configuração da conexão e as chaves JWT devem ser conferidos nos arquivos do projeto. Não utilize credenciais fictícias como chaves de produção.

### 4. Preparar o banco de testes

Crie uma base isolada denominada `IlumineEduca_Test` e utilize os scripts SQL ou o procedimento de inicialização existente no repositório, após revisão. Não execute migrations ou scaffolding contra o banco de produção.

Antes de iniciar a API, confirme que a conexão efetiva aponta apenas para a instância e o banco locais. Configure o provedor de IA para testes simulados ou desabilite chamadas externas de acordo com as opções disponíveis no código.

### 5. Executar a aplicação

Na pasta do projeto Web API:

```powershell
dotnet run
```

Consulte no terminal o endereço local escolhido pela aplicação. A rota OpenAPI registrada durante o desenvolvimento foi `/openapi/v1.json`; sua disponibilidade depende da configuração atual e do ambiente.

### 6. Executar testes

Somente depois de verificar o isolamento do banco e dos serviços externos, execute, a partir da solution:

```powershell
dotnet test
```

Se as verificações forem implementadas como scripts independentes, utilize o procedimento documentado pelo repositório. Não execute testes que alterem o Azure SQL ou realizem chamadas reais ao Foundry.

## Testes e qualidade

A equipe relatou os seguintes resultados durante o desenvolvimento:

| Grupo de verificações | Quantidade relatada |
| --- | ---: |
| Inteligência artificial e recomendação | 77 |
| Catálogo, dados de uso, histórico e progresso | 82 |
| Total | 159 |

**Resultados ainda não auditados nesta documentação.** As quantidades representam verificações relatadas, não necessariamente métodos de teste individuais. A aprovação dos resultados, a cobertura e a divisão entre testes automatizados, scripts de integração, provedores simulados e validações reais dependem dos relatórios e arquivos atualizados.

## Implantação

A infraestrutura de produção relatada utiliza Azure App Service para hospedar a API e Azure SQL Database para persistência. O Microsoft Foundry integra o escopo de serviços de inteligência artificial.

| Ambiente | Finalidade |
| --- | --- |
| Desenvolvimento | Implementação e execução local |
| Testes | Validação isolada, com banco dedicado e provedores simulados quando disponíveis |
| Produção | API hospedada no Azure App Service e persistência no Azure SQL |

O uso de GitHub Actions e Azure Managed Identity foi informado, mas seus workflows, permissões, etapas de build e procedimentos de implantação devem ser confirmados no repositório. Nenhum deploy é necessário para utilizar este guia.

## Documentação complementar

- [Repositório do backend](https://github.com/ilumine-educa/IlumineEduca_backend)
- [Repositório do frontend (consumidor externo)](https://github.com/ilumine-educa/Ilumine_front)

A especificação OpenAPI exportada, scripts SQL e relatórios de testes devem ser vinculados por caminhos relativos assim que os respectivos nomes e localizações forem confirmados. Não foram incluídos links relativos hipotéticos.

## Limitações e evoluções

O Ilumine.Educa foi desenvolvido como projeto educacional com escopo de MVP. O amadurecimento do backend pode envolver revisão contínua de acessibilidade, segurança e privacidade, ampliação de testes de regressão, aprimoramento das recomendações e avaliação educacional com profissionais qualificados.

A disponibilidade das funcionalidades de IA pode depender da configuração do ambiente, da autorização da conta e da disponibilidade do provedor. Não se presume eficácia clínica ou educacional comprovada sem avaliação específica.

## Contribuição

Para contribuir com o desenvolvimento, siga as orientações da equipe responsável, utilize branches independentes, mantenha as alterações restritas ao escopo definido e valide as funcionalidades em ambiente isolado antes de solicitar uma revisão. Não inclua credenciais, dados pessoais reais ou arquivos de configuração privados nas contribuições.

## Autoria e licença

Projeto desenvolvido pela equipe **Ilumine.Educa** no Instituto PROA, na trilha de Programação e Desenvolvimento de Sistemas, em 2026.

- [Organização Ilumine.Educa no GitHub](https://github.com/ilumine-educa)

A lista nominal de colaboradores e a existência de uma licença de software devem ser verificadas na versão atual do repositório. A ausência de uma licença nesta documentação não implica autorização para redistribuir ou reutilizar o código.

---

<div align="center">

**Ilumine.Educa** · Tecnologia a serviço de uma educação mais inclusiva.

</div>
