#Requires -Version 7.4
$ErrorActionPreference = 'Stop'

$repositorio = Split-Path -Parent $PSScriptRoot
$instancia = 'IlumineEducaDemo'
$banco = 'IlumineEduca_Demo'
$sqlcmd = (Get-Command sqlcmd -CommandType Application -TotalCount 1).Source
$localdb = (Get-Command SqlLocalDB -CommandType Application -TotalCount 1).Source

$instancias = & $localdb info
if ($LASTEXITCODE -ne 0) { throw 'Não foi possível listar as instâncias LocalDB deste usuário.' }
if ($instancia -notin $instancias) {
    & $localdb create $instancia | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "Não foi possível criar a instância $instancia." }
}
& $localdb start $instancia | Out-Host
if ($LASTEXITCODE -ne 0) { throw "Não foi possível iniciar a instância $instancia." }

Push-Location $repositorio
$codificacao = [Console]::OutputEncoding
try {
    [Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
    $saida = & $sqlcmd -S "(localdb)\$instancia" -E -C -d master -l 30 -b -r 1 -f 65001 -h -1 -W -s '|' -i 'Database/IlumineEduca_Demo.sql' -v "BancoEsperado=$banco" 'LocalDB=1' 'Aplicar=1'
    if ($LASTEXITCODE -ne 0) { throw "Falha ao preparar $banco. Confira a mensagem do SQL Server." }
} finally {
    [Console]::OutputEncoding = $codificacao
    Pop-Location
}

$colunas = 'slug', 'ordem', 'disciplina', 'fase', 'jogo', 'disciplinaId', 'faseId', 'atividadeId',
    'descricaoDisciplina', 'habilidade', 'descricaoAtividade', 'duracaoMinutos', 'nivelDificuldade'
$mapa = $saida | Where-Object { $_ -match '^(matematica|portugues)\|' } |
    ConvertFrom-Csv -Delimiter '|' -Header $colunas
if (@($mapa).Count -ne 8 -or @($mapa | Where-Object { [int]$_.atividadeId -le 0 }).Count -gt 0) {
    throw 'O catálogo não retornou o mapa completo de oito atividades.'
}

$pasta = Join-Path $repositorio 'artifacts'
New-Item -ItemType Directory -Path $pasta -Force | Out-Null
$mapa | Select-Object -Property $colunas[0..7] |
    Export-Csv -LiteralPath (Join-Path $pasta 'MapaCatalogoLocal.csv') -Encoding utf8BOM -NoTypeInformation
Write-Host "Banco $banco pronto. Mapa gerado em artifacts/MapaCatalogoLocal.csv."
