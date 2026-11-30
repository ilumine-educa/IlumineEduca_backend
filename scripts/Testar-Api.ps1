#Requires -Version 7.4
[CmdletBinding()]
param(
    [switch] $SemCompilar
)
$ErrorActionPreference = 'Stop'

$repositorio = Split-Path -Parent $PSScriptRoot
$pasta = Join-Path $repositorio 'artifacts'
$caminhoMapa = Join-Path $pasta 'MapaCatalogoLocal.csv'
if (-not (Test-Path -LiteralPath $caminhoMapa)) { throw 'Execute Configurar-Banco.ps1 primeiro.' }
$mapa = Import-Csv -LiteralPath $caminhoMapa
if ($mapa.Count -ne 8) { throw 'Mapa incompleto. Execute Configurar-Banco.ps1 novamente.' }

$arquivoConta = Join-Path $pasta 'ContaDemo.clixml'
$email = 'responsavel.demo@example.invalid'
if (-not (Test-Path -LiteralPath $arquivoConta)) {
    $senhaGerada = [Convert]::ToHexString([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
    $segura = ConvertTo-SecureString $senhaGerada -AsPlainText -Force
    [pscredential]::new($email, $segura) | Export-Clixml -LiteralPath $arquivoConta -NoClobber
    Remove-Variable senhaGerada, segura
}
$conta = Import-Clixml -LiteralPath $arquivoConta
if ($conta -isnot [pscredential] -or $conta.UserName -cne $email) {
    throw 'A credencial local da demonstração está inválida. Consulte o guia.'
}

$cabecalhos = @{}

function Confirmar([bool] $Condicao, [string] $Descricao) {
    if (-not $Condicao) { throw "Falha: $Descricao" }
}

function Consultar-Api([string] $Metodo, [string] $Rota, [int[]] $Esperados, [hashtable] $Corpo) {
    $parametros = @{
        Uri = "$endereco$Rota"
        Method = $Metodo
        Headers = $cabecalhos
        NoProxy = $true
        MaximumRedirection = 0
        TimeoutSec = 20
        SkipHttpErrorCheck = $true
    }
    if ($null -ne $Corpo) {
        $parametros.Body = $Corpo | ConvertTo-Json -Compress
        $parametros.ContentType = 'application/json; charset=utf-8'
    }
    $resposta = Invoke-WebRequest @parametros
    Confirmar ($resposta.StatusCode -in $Esperados) "$Metodo $Rota retornou HTTP $($resposta.StatusCode), esperado $($Esperados -join ' ou ')."
    if ($resposta.Content) { return ,($resposta.Content | ConvertFrom-Json -NoEnumerate) }
}

$processo = & (Join-Path $PSScriptRoot 'Iniciar-Api.ps1') -Porta 0 -EmSegundoPlano -SemInternet -SemCompilar:$SemCompilar
try {
    # Só envia as credenciais quando este processo informa em qual porta ele próprio abriu.
    $stderr = $processo.StandardError.ReadToEndAsync()
    $prazo = [DateTime]::UtcNow.AddSeconds(30)
    do {
        $restante = $prazo - [DateTime]::UtcNow
        if ($restante -le [TimeSpan]::Zero) { throw 'Tempo excedido aguardando a API local.' }
        $linha = $processo.StandardOutput.ReadLineAsync().WaitAsync($restante).GetAwaiter().GetResult()
        if ($null -eq $linha) { throw 'A API não abriu uma porta HTTPS. Verifique o certificado e a configuração local.' }
    } until ($linha -match 'Now listening on: https://127\.0\.0\.1:(\d+)$')
    $endereco = "https://localhost:$($Matches[1])"
    $stdout = $processo.StandardOutput.ReadToEndAsync()

    Confirmar ((Consultar-Api GET '/api/status' 200).status -eq 'Online') 'Status da API.'
    Confirmar ((Consultar-Api GET '/api/database/teste' 200).conectado -eq $true) 'Conexão com o LocalDB.'
    Consultar-Api GET '/api/disciplina' 401 | Out-Null
    $preflight = Invoke-WebRequest "$endereco/api/auth/login" -Method Options -NoProxy -MaximumRedirection 0 -TimeoutSec 20 -Headers @{
        Origin = 'http://localhost:3000'
        'Access-Control-Request-Method' = 'POST'
        'Access-Control-Request-Headers' = 'content-type,authorization'
    }
    Confirmar ($preflight.Headers['Access-Control-Allow-Origin'] -contains 'http://localhost:3000') 'CORS do frontend local.'
    Write-Host 'OK — HTTPS, banco, autenticação obrigatória e CORS.'

    $login = @{ email = $email; senha = $conta.GetNetworkCredential().Password }
    try {
        $cadastro = Consultar-Api POST '/api/responsavel/cadastro' @(201, 409) ($login + @{ nome = 'Responsavel Demonstracao' })
        $sessao = Consultar-Api POST '/api/auth/login' 200 $login
    } finally {
        $login.Clear()
    }
    Confirmar (-not [string]::IsNullOrWhiteSpace($sessao.token)) 'Login com JWT.'
    $cabecalhos.Authorization = "Bearer $($sessao.token)"
    $responsavelId = [int](Consultar-Api GET '/api/auth/me' 200).responsavelId
    Confirmar ($responsavelId -gt 0) 'Sessão do responsável.'
    if ($cadastro.id) { Confirmar ($cadastro.id -eq $responsavelId) 'Conta cadastrada corresponde à sessão.' }

    $nomeCrianca = 'Crianca Demonstracao'
    $criancas = Consultar-Api GET '/api/crianca' 200
    $crianca = $criancas | Where-Object nomeCompleto -EQ $nomeCrianca | Select-Object -First 1
    if (-not $crianca) {
        $crianca = Consultar-Api POST '/api/crianca' 201 @{
            nomeCompleto = $nomeCrianca
            dataNascimento = [DateTime]::UtcNow.AddYears(-8).ToString('yyyy-MM-dd')
            gosto = 'Livros e quebra-cabecas'
            tempoIntervalo = '00:15:00'
        }
    }
    $criancaId = [int]$crianca.id
    Confirmar ($criancaId -gt 0) 'Cadastro ou reuso do perfil infantil fictício.'
    Confirmar ((Consultar-Api GET "/api/crianca/$criancaId" 200).nomeCompleto -eq $nomeCrianca) 'Leitura do perfil.'
    Write-Host "OK — cadastro/login e perfil infantil. Responsável $responsavelId, criança $criancaId."

    $rotaAcessibilidade = "/api/crianca/$criancaId/acessibilidade"
    $preferencias = @{ fonteAmpliada = $true; darkMode = $false; coresQuentes = $true; audio = $false }
    Consultar-Api PUT $rotaAcessibilidade 200 $preferencias | Out-Null
    $acessibilidade = Consultar-Api GET $rotaAcessibilidade 200
    foreach ($chave in $preferencias.Keys) {
        Confirmar ($acessibilidade.$chave -eq $preferencias[$chave]) "Preferência de acessibilidade $chave."
    }

    $termo = Consultar-Api GET '/api/termos-de-uso' 200
    $versao = $termo.termoVigente.versaoConsentimento
    Confirmar ($versao -eq 1) 'Versão de demonstração dos termos.'
    $aceite = Consultar-Api POST '/api/termos-de-uso' @(200, 201) @{ versaoConsentimento = $versao; aceita = $true }
    Confirmar ($aceite.aceitacaoResponsavel -eq $true) 'Aceite explícito gravado.'
    $termo = Consultar-Api GET '/api/termos-de-uso' 200
    Confirmar ($termo.aceites.id -contains $aceite.id) 'Aceite persistido no histórico.'
    Write-Host 'OK — preferências de acessibilidade e aceite dos termos.'

    $disciplinas = Consultar-Api GET '/api/disciplina' 200
    $atividades = Consultar-Api GET "/api/atividade?criancaId=$criancaId" 200
    foreach ($trilha in $mapa | Group-Object disciplinaId) {
        $disciplinaId = [int]$trilha.Name
        Confirmar ($disciplinas.id -contains $disciplinaId) "Disciplina $disciplinaId na listagem."
        Confirmar ((Consultar-Api GET "/api/disciplina/$disciplinaId" 200).nome -ceq $trilha.Group[0].disciplina) "Nome da disciplina $disciplinaId."
        $fases = Consultar-Api GET "/api/disciplina/$disciplinaId/fases" 200
        Confirmar ($fases.Count -eq $trilha.Count) "Contagem de fases da disciplina $disciplinaId."
        foreach ($linhaMapa in $trilha.Group) {
            $faseId = [int]$linhaMapa.faseId
            $atividadeId = [int]$linhaMapa.atividadeId
            Confirmar ($fases.id -contains $faseId) "Fase $faseId na trilha."
            Confirmar ((Consultar-Api GET "/api/fase/$faseId" 200).nome -ceq $linhaMapa.fase) "Nome da fase $faseId."
            Confirmar ($atividades.id -contains $atividadeId) "Atividade $atividadeId na listagem."
            $porFase = Consultar-Api GET "/api/atividade/fase/$faseId" 200
            Confirmar ($porFase.id -contains $atividadeId) "Atividade $atividadeId vinculada à fase $faseId."
            Confirmar ((Consultar-Api GET "/api/atividade/$atividadeId" 200).nome -ceq $linhaMapa.jogo) "Nome da atividade $atividadeId."
        }
    }
    Write-Host 'OK — catálogo MVP, duas disciplinas, oito fases e oito atividades.'

    # O horário é estável por perfil, inclusive após reiniciar a API em outro dia.
    $inicio = [DateTimeOffset]::new([DateTime]::ParseExact($crianca.dataCriacaoPerfil, 'yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture), [TimeSpan]::Zero).AddHours(-1)
    $tentativa = @{
        atividadeId = [int]$mapa[0].atividadeId
        nivelJogado = 'demo'
        quantidadeFasesDesbloqueadas = 1
        inicioAtividade = $inicio.ToString('o')
        fimAtividade = $inicio.AddMinutes(2).ToString('o')
        pausas = '00:00:15'
    }
    $uso = Consultar-Api POST "/api/crianca/$criancaId/dados-uso" @(200, 201) $tentativa
    $reenvio = Consultar-Api POST "/api/crianca/$criancaId/dados-uso" 200 $tentativa
    Confirmar ($uso.id -gt 0 -and $reenvio.id -eq $uso.id) 'Registro de tentativa e reenvio idempotente.'
    $historico = Consultar-Api GET "/api/crianca/$criancaId/dados-uso?tamanhoPagina=100" 200
    Confirmar ($historico.itens.id -contains $uso.id) 'Tentativa disponível no histórico.'
    $progresso = Consultar-Api GET "/api/crianca/$criancaId/progresso" 200
    Confirmar ($progresso.resumo.tentativasConcluidas -ge 1 -and $progresso.resumo.tempoUsoTotalSegundos -ge 105) 'Tentativas e tempo no progresso.'
    Confirmar ($progresso.atividadesConcluidas.atividadeId -contains $tentativa.atividadeId) 'Atividade concluída disponível no progresso.'
    Write-Host 'OK — tentativa, histórico e progresso.'
    Write-Host "Conta da apresentação: $email. Senha protegida no Windows em artifacts/ContaDemo.clixml."
} finally {
    if (-not $processo.HasExited) {
        $processo.Kill($true)
        $processo.WaitForExit()
    }
    $processo.Dispose()
}
