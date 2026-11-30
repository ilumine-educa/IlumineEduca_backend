# Guia de implantação do Ilumine.Educa

Backend ASP.NET Core .NET 10, branch `integration/mvp`, referência `2d7bb71`. A contingência usa HTTPS em `https://localhost:7226` e o banco `IlumineEduca_Demo` numa instância SQL Server LocalDB exclusiva do usuário do Windows.

## 1. Preparar outro computador

1. Instale Git, [PowerShell 7.4 ou superior](https://learn.microsoft.com/pt-br/powershell/scripting/install/installing-powershell-on-windows), [SDK .NET 10](https://dotnet.microsoft.com/pt-br/download/dotnet/10.0), [SQL Server Express com LocalDB](https://learn.microsoft.com/pt-br/sql/database-engine/configure-windows/sql-server-express-localdb) e [sqlcmd ODBC](https://learn.microsoft.com/pt-br/sql/tools/sqlcmd/sqlcmd-download-install) no Windows. Abra o PowerShell 7. Se o terminal abrir no Windows PowerShell 5.1 e `pwsh` não for reconhecido, siga o procedimento abaixo para a versão da Microsoft Store.
2. Clone o backend enquanto houver acesso ao GitHub. Depois, extraia as pastas `scripts`, `Database` e `docs` do ZIP na raiz do clone, aceitando a substituição dos arquivos com o mesmo nome. O ZIP distribui os arquivos de implantação. O código vem da referência do GitHub.

   ```powershell
   git clone --branch integration/mvp https://github.com/ilumine-educa/IlumineEduca_backend.git
   Set-Location IlumineEduca_backend
   git switch --detach 2d7bb71
   ```

3. Na raiz do backend, instale ou confie no certificado de desenvolvimento se o terminal indicar que falta um certificado confiável. Aceite o diálogo do Windows. Prepare as dependências e o banco enquanto ainda houver internet.

   ```powershell
   dotnet dev-certs https --trust
   .\scripts\Verificar-Dependencias.ps1
   .\scripts\Configurar-Banco.ps1
   dotnet restore .\IlumineEduca_backend.csproj
   .\scripts\Testar-Api.ps1
   ```

4. Inicie a API e deixe o terminal aberto. Use outro terminal para o frontend. `Ctrl+C` encerra a API.

   ```powershell
   .\scripts\Iniciar-Api.ps1 -SemCompilar
   # Em outro terminal PowerShell:
   Invoke-RestMethod https://localhost:7226/api/status
   ```

   Execute o `Invoke-RestMethod` no segundo terminal. `Iniciar-Api.ps1` compila sem restaurar por padrão. `-Restaurar` restaura e compila, e `-SemCompilar` usa a última compilação Release. As rotas e os corpos das requisições estão na [especificação OpenAPI](IlumineEduca_OpenAPI_v1.json).

### PowerShell 7 instalado pela Microsoft Store

No terminal 5.1, chame o alias do seu usuário pelo caminho completo. O comando funciona mesmo quando esse terminal não encontra `pwsh` no PATH.

```powershell
& "$env:LOCALAPPDATA\Microsoft\WindowsApps\pwsh.exe" -NoProfile
$PSVersionTable.PSVersion
```

O primeiro comando abre a sessão do PowerShell 7. Confirme que a versão exibida é 7.4 ou superior. Em seguida, execute os comandos do guia nessa sessão, na raiz do backend. Se o arquivo do alias estiver ausente, confira o pacote com `Get-AppxPackage -Name Microsoft.PowerShell` e verifique se o alias de execução do PowerShell está habilitado para o usuário do Windows.

## 2. Banco, catálogo e conta da demonstração

- `Configurar-Banco.ps1` cria ou inicia a instância `IlumineEducaDemo` e usa a autenticação do usuário do Windows. Cria `IlumineEduca_Demo` se ele estiver ausente. Um banco homônimo sem a marca de criação do kit é recusado. A preparação usa o [esquema original](../Database/IlumineEduca_Schema.sql) e o [catálogo MVP](../Database/IlumineEduca_CatalogoMvp.sql). Reexecutar o comando reaplica apenas os registros de catálogo ausentes e atualiza `artifacts/MapaCatalogoLocal.csv`.
- `Testar-Api.ps1` inicia uma API de teste numa porta temporária em loopback. Prepara a conta `responsavel.demo@example.invalid` e o perfil fictício **Crianca Demonstracao**. O teste configura acessibilidade, registra o aceite e deixa uma tentativa no histórico. Reexecuções usam os mesmos dados de demonstração.
- A senha é gerada no computador e protegida pelo usuário atual do Windows em `artifacts/ContaDemo.clixml`. Para colá-la no formulário em uma sessão privada, use o comando abaixo antes de compartilhar a tela. Após colar, limpe a área de transferência com `Set-Clipboard -Value ''`. Preserve o arquivo no checkout que você usa para a apresentação.

  ```powershell
  (Import-Clixml .\artifacts\ContaDemo.clixml).GetNetworkCredential().Password | Set-Clipboard
  ```

- `Configurar-Ambiente.ps1` prepara as variáveis da sessão, caso você precise iniciar outro processo manualmente. `Iniciar-Api.ps1` aplica a mesma configuração diretamente ao processo da API. Ela define `ConnectionStrings__DefaultConnection`, `Jwt__Key`, `Cors__AllowedOrigins` e `TermosDeUso__Versao`/`TermosDeUso__Validade`. Uma nova chave JWT local é gerada a cada início, por isso faça login novamente após reiniciar. O modo `Production` preserva as proteções da API e o comportamento existente das rotas de IA nesse modo. O serviço local escuta em loopback.
- Para consultar o catálogo, faça login, chame `GET /api/disciplina`, depois `GET /api/disciplina/{disciplinaId}/fases` e `GET /api/atividade/fase/{faseId}` com `Authorization: Bearer <token>`. Consulte o CSV para as duas trilhas e use o `atividadeId` do ambiente em `POST /api/crianca/{criancaId}/dados-uso`.

## 3. Frontend e apresentação de 02/12/2026

1. Obtenha o checkout do Next.js aprovado pela equipe e use a versão de Node e o gerenciador de pacotes definidos nesse repositório. Para um projeto com `package-lock.json`, rode `npm ci` enquanto houver internet.
2. Na raiz do frontend, use `git grep -l -e 'NEXT_PUBLIC_' -e 'azurewebsites.net'` para encontrar o cliente da API e a variável já usada pelo projeto. No arquivo local `.env.local`, aponte essa variável para `https://localhost:7226`. Se o cliente acrescenta somente o nome do recurso, use `https://localhost:7226/api` como base. Por exemplo, se o código lê `NEXT_PUBLIC_API_URL`, use `NEXT_PUBLIC_API_URL=https://localhost:7226` quando as rotas já começam com `/api`. Se a URL estiver fixa no código, use o roteiro pela API e peça à equipe a revisão configurável do frontend para a demonstração completa. [Variáveis de ambiente no Next.js](https://nextjs.org/docs/app/guides/environment-variables)
3. Rode `npm run dev` em um segundo terminal e abra `http://localhost:3000`. Se for usar `npm run build` e `npm run start`, defina as variáveis `NEXT_PUBLIC_` antes do build. Abra `https://localhost:7226/api/status` no mesmo navegador para confirmar a confiança no certificado. O frontend local deve usar a origem exata `http://localhost:3000`. A URL pública da Vercel continua sendo a entrada da versão publicada.
4. Na máquina da apresentação, desconecte Wi-Fi e cabo depois de instalar os pacotes e preparar o frontend. Rode `.\scripts\Testar-Api.ps1 -SemCompilar`, depois inicie a API e o Next.js local. Ensaie login, perfil, preferências de acessibilidade, termos, abertura de uma atividade e visualização do progresso. Confira fontes, áudio e imagens do frontend, que podem depender da conexão conforme a versão.
5. Use `.\scripts\Testar-Api.ps1 -SemCompilar` como roteiro de reserva para mostrar a API no terminal. O CSV do catálogo e a especificação OpenAPI também abrem sem internet.

## 4. Acessos para operar o ambiente publicado

- **GitHub.** Um administrador da organização convida o integrante para a equipe do repositório. `Read` permite clonar e acompanhar Actions. `Write` permite contribuir com branches e executar o workflow manual, quando habilitado. Revisões e merge seguem as regras de proteção de `main`. Confirme acesso ao [repositório do backend](https://github.com/ilumine-educa/IlumineEduca_backend) e ao [PR #1](https://github.com/ilumine-educa/IlumineEduca_backend/pull/1). [Funções de repositório no GitHub](https://docs.github.com/en/organizations/managing-user-access-to-your-organizations-repositories/managing-repository-roles/repository-roles-for-an-organization)
- **Azure.** O administrador convida a conta de trabalho para o tenant Microsoft Entra. Conceda `Reader` para diagnóstico e acesso de publicação restrito ao recurso App Service para a identidade de deploy, por exemplo `Website Contributor` no app. O administrador do Azure SQL precisa conceder acesso SQL dentro do banco à identidade que vai consultá-lo ou configurá-lo. Use uma identidade de implantação de esquema separada da identidade da aplicação, que precisa apenas ler e gravar nas tabelas usadas pela API. [Identidades gerenciadas no App Service](https://learn.microsoft.com/en-us/azure/app-service/overview-managed-identity)
- **OIDC.** Confira no GitHub os secrets `AZURE_CLIENT_ID`, `AZURE_TENANT_ID` e `AZURE_SUBSCRIPTION_ID`. A identidade federada do Azure deve aceitar o repositório e o subject correspondente à branch `main` do workflow. Confira a regra aplicada à organização e os identificadores do repositório se a federação usar claims imutáveis. [OIDC do GitHub para Azure](https://docs.github.com/en/actions/how-tos/secure-your-work/security-harden-deployments/oidc-in-azure)

## 5. Retomar o Azure SQL original

Procedimento para o operador autorizado quando o banco voltar a responder.

1. Confirme assinatura, servidor, banco, conectividade de rede e identidade usados pelo App Service. Em uma sessão autorizada, rode `SELECT DB_NAME()` e confira em `sys.tables` as oito tabelas do esquema. Compare os IDs do catálogo no destino com a prévia da próxima seção.
2. Se o esquema estiver íntegro, use o banco existente e preserve seu histórico. Confira a conexão `DefaultConnection` do App Service e restaure a configuração aprovada caso ela tenha mudado. Use uma configuração do aplicativo chamada `ConnectionStrings__DefaultConnection` ou uma entrada `DefaultConnection` do tipo SQL Azure em **Connection strings**. Guarde valores no App Service ou em referência ao Key Vault. [Configuração do App Service](https://learn.microsoft.com/en-us/azure/app-service/configure-common)
3. Confira `GET /api/status`, `GET /api/database/teste` e as leituras autenticadas do catálogo. Se houver divergências de esquema ou dados, encaminhe o diagnóstico ao responsável pelo banco antes de qualquer aplicação de DACPAC.

## 6. Criar um novo Azure SQL gratuito

1. Em uma assinatura elegível, abra a criação de **Azure SQL Database** e selecione a oferta gratuita **General Purpose / Serverless**. Confirme que a oferta está aplicada e selecione **Auto-pause the database until next month** para interromper o uso ao atingir a franquia, com 100.000 segundos de vCore, 32 GB de dados e 32 GB de backup mensais por banco. Confirme a estimativa e a regra de cobrança antes de criar. [Oferta gratuita do Azure SQL](https://learn.microsoft.com/en-us/azure/azure-sql/database/free-tier)
2. Use um banco vazio com nome distinto e um administrador Microsoft Entra autorizado. Preserve as restrições de rede e habilite somente o caminho de rede aprovado entre o operador, o App Service e o banco. Para a identidade gerenciada do App Service, o administrador cria um usuário SQL com `CREATE USER [nome-da-identidade] FROM EXTERNAL PROVIDER` e concede leitura e escrita necessárias. [Acesso do App Service ao Azure SQL](https://learn.microsoft.com/en-us/azure/app-service/tutorial-connect-msi-sql-database)
3. Instale [SqlPackage](https://learn.microsoft.com/en-us/sql/tools/sqlpackage/sqlpackage-download). No computador do operador, autentique-se com a identidade Entra que tem permissão de publicar o esquema. Substitua os dois valores de exemplo abaixo. Gere e revise o relatório antes de rodar o segundo comando. Use o segundo comando para o banco novo e vazio.

   ```powershell
   $servidor = 'SEU-SERVIDOR.database.windows.net'
   $banco = 'SEU-BANCO-NOVO'
   $conexao = "Server=tcp:$servidor,1433;Database=$banco;Authentication=Active Directory Interactive;Encrypt=True;TrustServerCertificate=False"
   New-Item -ItemType Directory -Path artifacts -Force | Out-Null
   SqlPackage /Action:DeployReport /SourceFile:Database/IlumineEduca.dacpac "/TargetConnectionString:$conexao" /OutputPath:artifacts/RelatorioEsquema.xml /p:BlockOnPossibleDataLoss=True /p:DropObjectsNotInSource=False
   SqlPackage /Action:Publish /SourceFile:Database/IlumineEduca.dacpac "/TargetConnectionString:$conexao" /p:BlockOnPossibleDataLoss=True /p:DropObjectsNotInSource=False
   ```

   O [DACPAC](../Database/IlumineEduca.dacpac) contém as oito tabelas e seus relacionamentos. O manifesto registra a contagem da origem e informa `ContainsExportedData=false`. O pacote contém apenas esquema e metadados. O `IlumineEduca_Schema.sql` é a alternativa específica para LocalDB. [Opções do SqlPackage Publish](https://learn.microsoft.com/en-us/sql/tools/sqlpackage/sqlpackage-publish)
4. Em uma sessão `sqlcmd` ODBC com autenticação Microsoft Entra autorizada, confira o servidor e rode a prévia do catálogo. Compare as pendências e os vínculos antes de repetir com `Aplicar=1`. Rode a prévia de novo e confirme zero pendências. Salve o mapeamento do destino.

   ```powershell
   sqlcmd -S "tcp:$servidor,1433" -d $banco -G -U 'SEU-USUARIO-ENTRA' -N -b -f 65001 -i Database/IlumineEduca_CatalogoMvp.sql -v "BancoEsperado=$banco" LocalDB=0 Aplicar=0
   ```

   Use um nome de banco composto de letras, números, hífen ou sublinhado nos comandos com variáveis `sqlcmd`. O operador autorizado do banco original também pode gerar essa prévia com os valores daquele ambiente.
5. Configure `DefaultConnection` do App Service para o destino revisado. Uma conexão por identidade gerenciada usa `Authentication=Active Directory Managed Identity;Encrypt=True;TrustServerCertificate=False` e o servidor e banco aprovados. Confira `Jwt__Key` com a chave de produção aprovada em Base64 com pelo menos 32 bytes decodificados, `Cors__AllowedOrigins` com a origem Vercel autorizada e `TermosDeUso__Versao`/`TermosDeUso__Validade` com os valores oficiais, usando a data `yyyy-MM-dd`. Valide novamente a API e o banco.

## 7. Publicação pelo PR e GitHub Actions

1. O responsável pelo release revisa o [PR #1](https://github.com/ilumine-educa/IlumineEduca_backend/pull/1), confirma base `main`, referência revisada e aprovação dos testes mínimos, e registra a configuração e o último SHA estável. O workflow atual executa o deploy no `push` para `main`, após o merge autorizado. O PR segue as verificações exigidas pela branch.
2. Em **Actions**, acompanhe **Build and Deploy Ilumine.Educa API**. O job de build restaura o .NET 10, compila em Release e publica o artefato `ilumine-educa-api`. O job de deploy requer `main`, autentica via OIDC e publica no app `ilumine-educa-api`. O workflow não prepara o SQL, portanto conclua a verificação do banco antes da publicação.
3. O operador com acesso de escrita pode usar **Run workflow** na `main` para publicar o SHA atual dessa branch, quando o workflow estiver disponível na branch padrão. Confira o SHA antes de executar. [Execução manual no GitHub Actions](https://docs.github.com/en/actions/how-tos/manage-workflow-runs/manually-run-a-workflow)
4. Depois da publicação, valide status e banco, login de conta de teste autorizada, perfil, acessibilidade, aceite, disciplinas e atividades. Registre uma tentativa fictícia quando o ambiente permitir gravações de teste e consulte o progresso. Faça as mesmas verificações básicas pela interface Vercel.

## 8. Testes mínimos, rollback e problemas comuns

| Cenário | Passos |
| --- | --- |
| Teste local | Rode `.\scripts\Testar-Api.ps1`. A suíte verifica HTTPS, conexão SQL, autenticação, CORS, cadastro, perfil, acessibilidade, termos, catálogo, atividades, histórico e progresso. A aplicação de teste usa um proxy loopback sem serviço para destinos HTTP externos. |
| Recuo local | Pare a API com `Ctrl+C`. Preserve o banco e a credencial local. Prepare o checkout da referência estável em outra pasta, aplique os arquivos de implantação correspondentes e recompile. Use a credencial original se estiver usando a mesma conta Windows e a mesma instância. |
| Recuo do código publicado | Identifique o último SHA saudável. Abra e aprove um PR de reversão da mudança problemática para `main` e acompanhe a nova publicação. Se o incidente foi de configuração, o operador autorizado restaura os valores anteriores pelo App Service e valida os endpoints. |
| Recuperação do banco | Valide antes o ponto de restauro suportado pelo plano e o impacto sobre os dados recentes. Restaure para outro banco elegível, confira esquema, catálogo e dados, e autorize eventual troca da conexão após revisar o impacto. |
| LocalDB ausente ou inacessível | Abra o PowerShell 7 no mesmo usuário Windows que instalou e executa o ambiente. Confira `SqlLocalDB versions` e `SqlLocalDB info IlumineEducaDemo`. Rode novamente `Configurar-Banco.ps1`. Se houver recusa de um banco homônimo, preserve-o e faça a demonstração com outro usuário Windows. |
| Certificado ou porta | Execute `dotnet dev-certs https --check --trust` e confie no certificado local, se necessário. Se a porta 7226 estiver ocupada, use `.\scripts\Iniciar-Api.ps1 -Porta 7228` e ajuste a URL do frontend. |
| Pacotes ausentes | Restaure com `dotnet restore .\IlumineEduca_backend.csproj` com acesso ao NuGet e recompile antes de se desconectar. |
| Política de scripts | Confira `Get-ExecutionPolicy -List` e use o processo de assinatura ou liberação aprovado pela organização. |
| Login ou CORS | Após reiniciar a API, faça login de novo. Confira o endereço da API e a origem `http://localhost:3000`. Se a credencial local sumir, recupere o CLIXML original no mesmo usuário e computador ou cadastre outra conta fictícia pela interface. Para repetir o script com a conta padrão sem o arquivo original, prepare a demonstração em outro usuário Windows. |
| SQL publicado com 503 | Confira rede, identidade, validade da configuração, nome do banco e disponibilidade/franquia na instância Azure. Para a apresentação, use a contingência LocalDB. |

## 9. Arquivos de transferência

| Destino | Arquivos |
| --- | --- |
| GitHub | Os cinco scripts PowerShell em `scripts/`, este guia, `Database/IlumineEduca_Demo.sql` e a atualização de `Database/IlumineEduca_CatalogoMvp.sql`. Mantenha versionados o DACPAC, o esquema SQL e a especificação OpenAPI já rastreados. |
| Compartilhamento com a equipe | `artifacts/IlumineEduca-Kit-Transferencia.zip`. O ZIP contém os scripts, os quatro arquivos de banco necessários, o guia e a especificação OpenAPI. Distribua pelo canal da equipe e gere os arquivos locais no destino. |
| Apenas no computador ou no serviço autorizado | `artifacts/ContaDemo.clixml`, `artifacts/MapaCatalogoLocal.csv`, logs e relatórios gerados, arquivos e backups LocalDB, certificados, `.env.local`, arquivos privados como `appsettings.Local.json` e `appsettings.Development.json`, User Secrets, tokens e chaves. Deixe também as saídas de build, testes e IDE fora do Git. |

## 10. Verificação de 30/11/2026

- A instalação LocalDB criou o esquema, populou o catálogo e gerou o mapa. Reaplicar o catálogo manteve os mesmos IDs. Reexecutar os testes HTTP manteve uma conta, um perfil, um aceite e uma tentativa fictícia.
- Uma cópia de validação foi compilada em Release com o cache NuGet local. A API respondeu por HTTPS na porta 7226 com conexão ao banco. O teste funcional usou loopback, sem restauração de pacotes e com o tráfego HTTP externo direcionado para um proxy local sem serviço. O SqlPackage leu o DACPAC e gerou o relatório de comparação. O alias da Microsoft Store, chamado a partir do Windows PowerShell 5.1, iniciou o backend com o PowerShell 7.7.0.
- Ainda é preciso ensaiar numa segunda máquina, desligar a rede e testar com o checkout aprovado do frontend. Os procedimentos de Azure e GitHub Actions aguardam o operador autorizado.
